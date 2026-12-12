using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Bachilleratos;
using Panorama.Application.Estudio;
using Panorama.Domain.Estudio;
using Panorama.Infrastructure.Bachilleratos;

namespace Panorama.Infrastructure.Estudio;

/// <summary>Adaptador de lectura de CU-04. Limita campos en MongoDB y descarta los nombres antes de salir de Infrastructure.</summary>
public sealed class FuenteEstudioAtlas(ConsultaBachilleratosAtlas conexion) : IFuenteEstudio
{
    /// <summary>Resuelve por igualdad binaria los identificadores de cada programa permitido sin usar descripciones.</summary>
    private async Task<Dictionary<BsonValue, int>> ResolverProgramasAsync(CancellationToken ct)
    {
        var programas = conexion.Base.GetCollection<BsonDocument>("programas_educativos");
        var nombres = CarrerasManager.Permitidas.ToList();
        var docs = await programas.Find(Builders<BsonDocument>.Filter.In("programaEducativo", nombres),
                new FindOptions { Collation = Collation.Simple })
            .Project(Builders<BsonDocument>.Projection.Include("programaEducativo")).ToListAsync(ct);
        return docs.Where(d => d["programaEducativo"].IsString)
            .ToDictionary(d => d["_id"], d => nombres.IndexOf(d["programaEducativo"].AsString));
    }

    /// <summary>Filtra el periodo y los programas antes de unir. Nunca expande enlaces múltiples en varias observaciones.</summary>
    private static BsonDocument[] Etapas(string periodo, IEnumerable<BsonValue> ids) =>
    [
        new("$match", new BsonDocument { { "periodoEscolar", periodo }, { "programaEducativoId", new BsonDocument("$in", new BsonArray(ids)) } }),
        BsonDocument.Parse("{ $project:{ matricula:1, sexo:1, grupoId:1, programaEducativoId:1 } }"),
        BsonDocument.Parse("{ $lookup:{ from:'grupos',localField:'grupoId',foreignField:'_id',as:'grupo' } }"),
        BsonDocument.Parse("{ $lookup:{ from:'datos_bachillerato',localField:'_id',foreignField:'alumnoId',as:'notas' } }"),
        BsonDocument.Parse("{ $lookup:{ from:'padres_familia',localField:'_id',foreignField:'alumnoId',as:'familia' } }"),
        BsonDocument.Parse("""
        { $project:{ _id:0, matricula:1, sexo:1, programaEducativoId:1,
            cuatrimestre:{ $first:'$grupo.cuatrimestre' }, antecedentes:{ $size:'$notas' },
            promedio:{ $first:'$notas.promedioGeneral' }, familias:{ $size:'$familia' },
            padre:{ $first:'$familia.nombrePadre' }, madre:{ $first:'$familia.nombreMadre' },
            ingreso:{ $first:'$familia.ingresosFamiliares' }, minimo:{ $first:'$familia.ingresoMinimo' },
            maximo:{ $first:'$familia.ingresoMaximo' } } }
        """)
    ];

    /// <summary>Obtiene texto opcional sin convertir documentos o valores de tipo inesperado.</summary>
    private static string Texto(BsonDocument doc, string campo) =>
        doc.GetValue(campo, BsonNull.Value) is BsonString valor ? valor.Value.Trim() : "";

    /// <summary>Clave privada para detectar repeticiones en el corte. Conserva ceros de claves de texto.</summary>
    private static string Matricula(BsonDocument d) => d.GetValue("matricula", BsonNull.Value) is BsonInt32 or BsonInt64
        ? d["matricula"].ToString()! : Texto(d, "matricula");

    /// <summary>Lee enteros BSON opcionales de la categoría y el cuatrimestre.</summary>
    private static int? Entero(BsonDocument d, string campo) =>
        d.GetValue(campo, BsonNull.Value) is BsonValue v && v.IsNumeric &&
        int.TryParse(v.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>Admite solo números finitos o decimales simples entre cero exclusivo y diez inclusivo.</summary>
    private static decimal? ValidarPromedio(BsonValue valor)
    {
        if (valor.IsNumeric)
        {
            try
            {
                decimal nota = valor.ToDecimal();
                return nota is > 0 and <= 10 ? nota : null;
            }
            catch (Exception e) when (e is OverflowException or FormatException or InvalidCastException) { return null; }
        }
        return valor.IsString && decimal.TryParse(valor.AsString.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var n) && n is > 0 and <= 10 ? n : null;
    }

    /// <inheritdoc/>
    public async Task<Cohorte> LeerCohorteAsync(string periodo, bool primerCuatrimestre, CancellationToken ct)
    {
        var programas = await ResolverProgramasAsync(ct);
        var documentos = await conexion.Base.GetCollection<BsonDocument>("alumnos")
            .Aggregate<BsonDocument>(Etapas(periodo, programas.Keys), new AggregateOptions { Collation = Collation.Simple }).ToListAsync(ct);
        var elegibles = documentos.Where(d => !primerCuatrimestre || Entero(d, "cuatrimestre") == 1).ToArray();
        var repetidas = elegibles.GroupBy(Matricula).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        List<Depuracion> flujo = [];
        List<Observacion> datos = [];
        Dictionary<string, int> incidencias = [];
        /// <summary>Acumula un motivo agregado sin guardar el contenido de la fila.</summary>
        void Contar(string motivo) => incidencias[motivo] = incidencias.GetValueOrDefault(motivo) + 1;

        for (int i = 0; i < CarrerasManager.Permitidas.Count; i++)
        {
            var seleccion = documentos.Where(d => programas[d["programaEducativoId"]] == i).ToArray();
            var filas = elegibles.Where(d => programas[d["programaEducativoId"]] == i).ToArray();
            int identidad = 0, antecedente = 0, nota = 0, sexo = 0;
            foreach (var d in filas)
            {
                ct.ThrowIfCancellationRequested();
                var clave = Matricula(d);
                if (clave.Length == 0 || repetidas.Contains(clave)) { identidad++; continue; }
                if (d["antecedentes"].AsInt32 != 1) { antecedente++; continue; }
                var promedio = ValidarPromedio(d.GetValue("promedio", BsonNull.Value));
                if (!promedio.HasValue) { nota++; continue; }
                string s = Texto(d, "sexo").ToUpperInvariant();
                if (s is not ("HOMBRE" or "MUJER"))
                {
                    sexo++;
                    Contar(s switch { "OTRO" => "Sexo otro", "" => "Sin sexo", _ => "Sexo desconocido" });
                    continue;
                }
                int? estructura = null;
                Rango? ingreso = null;
                if (d["familias"].AsInt32 == 1)
                {
                    estructura = Familia.Estructura(Texto(d, "padre"), Texto(d, "madre"));
                    if (estructura == null) Contar("Sin progenitores identificables");
                    ingreso = Familia.Ingreso(Texto(d, "ingreso"), Entero(d, "minimo"), Entero(d, "maximo"));
                    if (ingreso == null) Contar(Texto(d, "ingreso") == "" ? "Ingreso ausente" : "Rango desconocido o contradictorio");
                }
                else Contar(d["familias"].AsInt32 == 0 ? "Sin documento familiar" : "Documentos familiares múltiples");
                datos.Add(new(i, s == "MUJER", promedio.Value, estructura, ingreso));
            }
            var p = datos.Where(x => x.Carrera == i).ToArray();
            flujo.Add(new(CarrerasManager.Permitidas[i], seleccion.Length, filas.Length, identidad, antecedente, nota, sexo,
                p.Length, p.Count(x => x.Estructura == null), p.Count(x => x.Ingreso == null),
                p.Count(x => x.Estructura != null && x.Ingreso != null),
                seleccion.Count(d => Entero(d, "cuatrimestre") == null), programas.ContainsValue(i)));
        }
        return new(datos.ToArray(), flujo.ToArray(), incidencias);
    }
}
