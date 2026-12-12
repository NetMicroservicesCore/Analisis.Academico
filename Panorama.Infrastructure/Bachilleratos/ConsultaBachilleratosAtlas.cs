using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Bachilleratos;
using Panorama.Application.Matricula;

namespace Panorama.Infrastructure.Bachilleratos;

public sealed class ConsultaBachilleratosAtlas(ConfiguracionCarga configuracion) : IConsultaBachilleratos
{
    internal IMongoDatabase Base => _base.Value;
    private readonly Lazy<IMongoDatabase> _base = new(() =>
    {
        if (string.IsNullOrWhiteSpace(configuracion.Conexion) || string.IsNullOrWhiteSpace(configuracion.BaseDatos))
            throw new InvalidOperationException("Falta el destino de consulta.");
        var ajustes = MongoClientSettings.FromConnectionString(configuracion.Conexion);
        ajustes.ServerSelectionTimeout = TimeSpan.FromSeconds(20);
        return new MongoClient(ajustes).GetDatabase(configuracion.BaseDatos);
    });

    public async Task<IReadOnlyList<string>> PeriodosAsync(CancellationToken ct)
    {
        var alumnos = _base.Value.GetCollection<BsonDocument>("alumnos");
        using var cursor = await alumnos.DistinctAsync<string>("periodoEscolar",
            Builders<BsonDocument>.Filter.Type("periodoEscolar", BsonType.String), cancellationToken: ct);
        return (await cursor.ToListAsync(ct)).Where(p => !string.IsNullOrWhiteSpace(p)).OrderDescending(StringComparer.Ordinal).ToArray();
    }

    // Reúne palabras separadas por espacios sin perder acentos ni alterar la etiqueta del plantel.
    private static BsonDocument Etiqueta(string campo) => new("$reduce", new BsonDocument
    {
        { "input", new BsonDocument("$regexFindAll", new BsonDocument
            { { "input", new BsonDocument("$ifNull", new BsonArray { "$plantel." + campo, "" }) }, { "regex", @"[^\s\p{Z}]+" } }) },
        { "initialValue", "" },
        { "in", BsonDocument.Parse("""{ $concat: ["$$value", { $cond: [{ $eq: ["$$value", ""] }, "", " "] }, "$$this.match"] }""") }
    });

    public async Task<ResultadoPlanteles> ConsultarAsync(string periodo, CancellationToken ct, string? carrera = null)
    {
        var carreras = CarrerasManager.Permitidas.Where(p => carrera == null || p == carrera);
        var catalogo = _base.Value.GetCollection<BsonDocument>("programas_educativos");
        var ids = await catalogo.Find(Builders<BsonDocument>.Filter.In("programaEducativo", carreras),
            new FindOptions { Collation = new Collation("es", strength: CollationStrength.Secondary) })
            .Project(d => d["_id"]).ToListAsync(ct);
        BsonDocument[] etapas = [
            new("$match", new BsonDocument { { "periodoEscolar", periodo },
                { "programaEducativoId", new BsonDocument("$in", new BsonArray(ids)) } }),
            BsonDocument.Parse("""{ $lookup: { from: "datos_bachillerato", localField: "_id", foreignField: "alumnoId", as: "datos" } }"""),
            BsonDocument.Parse("""{ $project: { edad: 1, sexo: 1, dato: { $cond: [{ $eq: [{ $size: "$datos" }, 1] }, { $first: "$datos" }, null] } } }"""),
            BsonDocument.Parse("""{ $lookup: { from: "especialidades_bachillerato", localField: "dato.especialidadBachilleratoId", foreignField: "_id", as: "planteles" } }"""),
            BsonDocument.Parse("""{ $project: { edad: 1, sexo: 1, nota: "$dato.promedioGeneral", plantel: { $first: "$planteles" } } }"""),
            new("$project", new BsonDocument { { "edad", 1 }, { "sexo", 1 }, { "nota", 1 }, { "escuela", Etiqueta("escuela") },
                { "municipio", Etiqueta("municipio") }, { "estado", Etiqueta("estado") }, { "pais", Etiqueta("pais") } }),
            BsonDocument.Parse("""{ $set: { nota: { $cond: [{ $and: [{ $isNumber: "$nota" }, { $gte: ["$nota", 0] }, { $lte: ["$nota", 10] }] }, { $toDecimal: "$nota" }, null] }, edad: { $cond: [{ $and: [{ $isNumber: "$edad" }, { $gte: ["$edad", 0] }] }, "$edad", null] } } }"""),
            BsonDocument.Parse("""
                { $group: { _id: { escuela: "$escuela", municipio: "$municipio", estado: "$estado", pais: "$pais" },
                  total: { $sum: 1 }, notas: { $sum: { $cond: [{ $ne: ["$nota", null] }, 1, 0] } },
                  suma: { $sum: "$nota" }, minima: { $min: "$nota" }, maxima: { $max: "$nota" },
                  edades: { $sum: { $cond: [{ $ne: ["$edad", null] }, 1, 0] } }, sumaEdad: { $sum: "$edad" },
                  hombres: { $sum: { $cond: [{ $eq: ["$sexo","Hombre"] }, 1, 0] } },
                  mujeres: { $sum: { $cond: [{ $eq: ["$sexo","Mujer"] }, 1, 0] } } } }
                """)
        ];
        // La comparación binaria permite que ambos enlaces aprovechen sus índices institucionales.
        var filas = await _base.Value.GetCollection<BsonDocument>("alumnos")
            .Aggregate<BsonDocument>(etapas).ToListAsync(ct);
        static string Campo(BsonDocument fila, string nombre) => fila["_id"][nombre].AsString;
        static decimal? Nota(BsonValue v) => v.IsBsonNull ? null : v.ToDecimal();
        var grupos = filas.GroupBy(f => (Campo(f, "escuela").ToUpperInvariant(), Campo(f, "municipio").ToUpperInvariant(),
            Campo(f, "estado").ToUpperInvariant(), Campo(f, "pais").ToUpperInvariant()));
        var planteles = new List<PromedioPlantel>();
        int excluidos = 0;
        foreach (var grupo in grupos)
        {
            int total = grupo.Sum(f => f["total"].AsInt32);
            int notas = grupo.Sum(f => f["notas"].AsInt32);
            if (grupo.Key.Item1.Length == 0) { excluidos += total; continue; }
            excluidos += total - notas;
            int edades = grupo.Sum(f => f["edades"].AsInt32);
            var fila = grupo.First();
            var ubicacion = string.Join(", ", new[] { "municipio", "estado", "pais" }
                .Select(c => Campo(fila, c) is { Length: > 0 } valor ? valor : "Sin dato"));
            string clave = System.Text.Json.JsonSerializer.Serialize(new[] { grupo.Key.Item1, grupo.Key.Item2, grupo.Key.Item3, grupo.Key.Item4 });
            string id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(clave)));
            planteles.Add(new(Campo(fila, "escuela"), ubicacion, notas, notas == 0 ? 0 : grupo.Sum(f => f["suma"].ToDecimal()) / notas,
                id, total, grupo.Min(f => Nota(f["minima"])), grupo.Max(f => Nota(f["maxima"])),
                edades == 0 ? null : grupo.Sum(f => f["sumaEdad"].ToDecimal()) / edades,
                grupo.Sum(f => f["hombres"].AsInt32), grupo.Sum(f => f["mujeres"].AsInt32)));
        }
        var espanol = StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("es-MX"), true);
        return new(planteles.OrderByDescending(g => g.Media).ThenBy(g => g.Escuela, espanol)
            .ThenBy(g => g.Ubicacion, espanol).ToArray(), excluidos);
    }
}
