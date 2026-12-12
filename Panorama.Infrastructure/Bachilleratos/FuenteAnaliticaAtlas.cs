using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Bachilleratos;
using Panorama.Domain.Bachilleratos;

namespace Panorama.Infrastructure.Bachilleratos;

/// <summary>Adaptador de CU-05. Mantiene matrículas e identificadores BSON dentro del límite de lectura.</summary>
public sealed class FuenteAnaliticaAtlas(ConsultaBachilleratosAtlas conexion) : IFuenteAnalitica
{
    private IMongoCollection<BsonDocument> Revisiones => conexion.Base.GetCollection<BsonDocument>("equivalencias_ranking");

    /// <summary>Lee todos los identificadores de cada programa permitido mediante igualdad binaria sobre el nombre oficial.</summary>
    private async Task<Dictionary<BsonValue, string>> ResolverProgramasAsync(CancellationToken ct)
    {
        var filtro = Builders<BsonDocument>.Filter.In("programaEducativo", CarrerasManager.Permitidas);
        var programas = await conexion.Base.GetCollection<BsonDocument>("programas_educativos")
            .Find(filtro, new FindOptions { Collation = Collation.Simple })
            .Project(Builders<BsonDocument>.Projection.Include("programaEducativo")).ToListAsync(ct);
        return programas.Where(p => p["programaEducativo"].IsString).ToDictionary(p => p["_id"], p => p["programaEducativo"].AsString);
    }

    /// <summary>Preserva documentos con arreglos vacíos y evita multiplicar alumnos al enlazar especialidades.</summary>
    private static BsonDocument[] Etapas(string periodo, IEnumerable<BsonValue> programas) =>
    [
        new("$match",new BsonDocument{{"periodoEscolar",periodo},{"programaEducativoId",new BsonDocument("$in",new BsonArray(programas))}}),
        BsonDocument.Parse("{ $project:{ matricula:1, programaEducativoId:1 } }"),
        BsonDocument.Parse("{ $lookup:{from:'datos_bachillerato',localField:'_id',foreignField:'alumnoId',as:'datos'} }"),
        BsonDocument.Parse("{ $lookup:{from:'especialidades_bachillerato',localField:'datos.especialidadBachilleratoId',foreignField:'_id',as:'escuelas'} }"),
        BsonDocument.Parse("""
            { $project:{ _id:0, matricula:1, programaEducativoId:1,
                'datos.especialidadBachilleratoId':1, 'datos.promedioGeneral':1,
                'escuelas._id':1,'escuelas.escuela':1,'escuelas.municipio':1,'escuelas.estado':1,'escuelas.pais':1 } }
            """)
    ];

    /// <summary>Lee un campo de texto del catálogo con la misma compactación de espacios que CU-03.</summary>
    private static string Texto(BsonDocument doc, string campo) => doc.GetValue(campo, BsonNull.Value) is BsonString s
        ? string.Join(" ", s.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : "";

    /// <summary>Conserva ceros iniciales en la clave textual para conciliar duplicados sin exponer la matrícula.</summary>
    private static string Clave(BsonDocument doc) => doc.GetValue("matricula", BsonNull.Value) switch
    {
        BsonString s => s.Value.Trim(),
        BsonInt32 or BsonInt64 => doc["matricula"].ToString()!,
        _ => ""
    };

    /// <summary>Admite números finitos o texto decimal simple en (0,10]. Un valor inválido solo descarta la nota.</summary>
    public static decimal? ValidarPromedio(BsonValue valor)
    {
        if (valor.IsNumeric)
        {
            try
            {
                var n = valor.ToDecimal();
                return n is > 0 and <= 10 ? n : null;
            }
            catch (Exception e) when (e is OverflowException or InvalidCastException or FormatException) { return null; }
        }
        if (!valor.IsString) return null;
        string texto = valor.AsString.Trim().Replace(',', '.');
        return texto.Length > 0 && char.IsAsciiDigit(texto[0]) && char.IsAsciiDigit(texto[^1]) &&
            decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal nota) &&
            nota is > 0 and <= 10 ? nota : null;
    }

    /// <summary>Resuelve antecedentes sin escoger una escuela o nota arbitraria cuando se contradicen.</summary>
    private static Aporte Resolver(BsonDocument doc, string programa, Equivalencias eq)
    {
        var datos = doc["datos"].AsBsonArray.Select(x => x.AsBsonDocument).ToArray();
        var notas = datos.Select(x => ValidarPromedio(x.GetValue("promedioGeneral", BsonNull.Value))).Distinct().ToArray();
        var escuelas = doc["escuelas"].AsBsonArray.Select(x => x.AsBsonDocument).ToDictionary(x => x["_id"]);
        var origenes = new List<Origen>();
        foreach (var dato in datos)
        {
            if (!escuelas.TryGetValue(dato.GetValue("especialidadBachilleratoId", BsonNull.Value), out var e)) continue;
            var origen = new Origen(Texto(e, "escuela"), Texto(e, "municipio"), Texto(e, "estado"), Texto(e, "pais"));
            if (CalculoRanking.Normalizar(origen.Escuela).Length != 0) origenes.Add(origen);
        }
        Origen? plantel = null;
        if (origenes.Count == datos.Length && origenes.Count > 0 &&
            (origenes.Count == 1 || origenes.Select(o => CalculoAnalitica.ResolverPlantel(o, 1, eq.Nombres).Id).Distinct().Count() == 1))
            plantel = origenes.OrderBy(o => o.Escuela, StringComparer.Ordinal).First();
        return new(programa, plantel, notas.Length == 1 ? notas[0] : null);
    }

    /// <summary>Permite leer versiones previas al campo de nombres cortos sin modificar el documento.</summary>
    private static Dictionary<string, string> Mapa(BsonDocument? revision, string campo) =>
        revision?.GetValue(campo, BsonNull.Value) is BsonDocument d ? d.Elements.ToDictionary(x => x.Name, x => x.Value.AsString) : [];

    /// <inheritdoc/>
    public async Task<CorteAnalitica> LeerAportacionesAsync(string periodo, CancellationToken ct)
    {
        var programas = await ResolverProgramasAsync(ct);
        var rev = await Revisiones.Find(new BsonDocument("_id", periodo)).FirstOrDefaultAsync(ct);
        var eq = new Equivalencias(rev?["version"].ToInt32() ?? 0, Mapa(rev, "decisiones"), Mapa(rev, "alias"));
        var docs = await conexion.Base.GetCollection<BsonDocument>("alumnos")
            .Aggregate<BsonDocument>(Etapas(periodo, programas.Keys), new AggregateOptions { Collation = Collation.Simple }).ToListAsync(ct);
        int sinClave = 0, conflictos = 0, duplicados = 0;
        List<Aporte> alumnos = [];
        foreach (var grupo in docs.GroupBy(Clave))
        {
            ct.ThrowIfCancellationRequested();
            if (grupo.Key.Length == 0) { sinClave += grupo.Count(); continue; }
            var unicos = grupo.Select(d => Resolver(d, programas[d["programaEducativoId"]], eq)).Distinct().ToArray();
            if (unicos.Length != 1) { conflictos += grupo.Count(); continue; }
            alumnos.Add(unicos[0]);
            duplicados += grupo.Count() - 1;
        }
        return new(CarrerasManager.Permitidas.Where(programas.ContainsValue).ToArray(), alumnos.ToArray(), eq, sinClave, conflictos, duplicados);
    }

    /// <inheritdoc/>
    public async Task<bool> ConfirmarAsync(DecisionAnalitica d, CancellationToken ct)
    {
        var filtro = new BsonDocument { { "_id", d.Periodo }, { "version", d.Version } };
        var cambio = Builders<BsonDocument>.Update.Set("decisiones." + d.Origen, d.Nombre)
            .Set("alias." + d.Plantel, d.Alias).Inc("version", 1).CurrentDate("actualizada");
        try
        {
            var resultado = await Revisiones.UpdateOneAsync(filtro, cambio, new UpdateOptions { IsUpsert = d.Version == 0 }, ct);
            return resultado.ModifiedCount == 1 || resultado.UpsertedId != null;
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey) { return false; }
    }
}
