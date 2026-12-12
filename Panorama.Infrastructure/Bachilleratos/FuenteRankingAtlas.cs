using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Bachilleratos;
using Panorama.Domain.Bachilleratos;

namespace Panorama.Infrastructure.Bachilleratos;

public class FuenteRankingAtlas(ConsultaBachilleratosAtlas consulta) : IFuenteRanking
{
    private IMongoCollection<BsonDocument> Alumnos => consulta.Base.GetCollection<BsonDocument>("alumnos");
    private IMongoCollection<BsonDocument> Revisiones => consulta.Base.GetCollection<BsonDocument>("equivalencias_ranking");

    public async Task<string[]> CarrerasAsync(string periodo, CancellationToken ct)
    {
        BsonDocument[] etapas = [
            new("$match", new BsonDocument("periodoEscolar", periodo)),
            BsonDocument.Parse("{ $group: { _id:'$programaEducativoId' } }"),
            BsonDocument.Parse("{ $lookup: { from:'programas_educativos', localField:'_id', foreignField:'_id', as:'programa' } }"),
            BsonDocument.Parse("{ $unwind:'$programa' }"),
            BsonDocument.Parse("{ $group: { _id:'$programa.programaEducativo' } }")
        ];
        var filas = await Alumnos.Aggregate<BsonDocument>(etapas).ToListAsync(ct);
        return filas.Where(f => f["_id"].IsString).Select(f => f["_id"].AsString)
            .Where(s => !string.IsNullOrWhiteSpace(s)).Order().ToArray();
    }

    // Las etapas constantes no interpolan filtros recibidos por HTTP.
    internal static BsonDocument[] Etapas(string periodo, string? carrera)
    {
        List<BsonDocument> etapas = [new("$match", new BsonDocument("periodoEscolar", periodo))];
        void Agregar(string json) => etapas.Add(BsonDocument.Parse(json));

        // Contar repeticiones en el periodo completo, antes de restringir la carrera.
        Agregar("""
            { $group: {
                _id: { $trim: { input: { $convert: { input:'$matricula', to:'string', onError:'', onNull:'' } } } },
                cantidad: { $sum:1 },
                alumnos: { $push: { id:'$_id', programa:'$programaEducativoId', sexo:'$sexo' } }
            } }
            """);
        Agregar("{ $unwind:'$alumnos' }");
        Agregar("{ $lookup: { from:'programas_educativos', localField:'alumnos.programa', foreignField:'_id', as:'programas' } }");
        if (carrera != null)
            etapas.Add(new("$match", new BsonDocument("programas.programaEducativo", carrera)));
        Agregar("{ $lookup: { from:'datos_bachillerato', localField:'alumnos.id', foreignField:'alumnoId', as:'datos' } }");
        Agregar("""
            { $project: {
                cantidad:1, sinPrograma:{ $eq:[{ $size:'$programas' },0] },
                sexo:{ $toUpper:{ $trim:{ input:{ $cond:[{ $eq:[{ $type:'$alumnos.sexo' },'string'] },'$alumnos.sexo',''] } } } },
                antecedentes:{ $size:'$datos' }, dato:{ $first:'$datos' }
            } }
            """);
        Agregar("{ $lookup: { from:'especialidades_bachillerato', localField:'dato.especialidadBachilleratoId', foreignField:'_id', as:'planteles' } }");
        Agregar("""
            { $set: {
                plantel:{ $first:'$planteles' },
                texto:{ $trim:{ input:{ $cond:[{ $eq:[{ $type:'$dato.promedioGeneral' },'string'] },'$dato.promedioGeneral',''] } } }
            } }
            """);
        Agregar("""
            { $set: { nota:{ $convert:{
                input:{ $cond:[{ $isNumber:'$dato.promedioGeneral' },'$dato.promedioGeneral',
                    { $cond:[{ $regexMatch:{ input:'$texto',regex:'^[0-9]+([.,][0-9]+)?$' } },
                        { $replaceAll:{ input:'$texto',find:',',replacement:'.' } },null] }] },
                to:'decimal',onError:null,onNull:null
            } } } }
            """);
        Agregar("""
            { $set: { motivo: { $switch: { branches:[
                { case:{ $eq:['$_id',''] }, then:'Sin matrícula' },
                { case:{ $gt:['$cantidad',1] }, then:'Matrícula repetida' },
                { case:{ $eq:['$antecedentes',0] }, then:'Sin antecedente' },
                { case:{ $gt:['$antecedentes',1] }, then:'Antecedentes múltiples' },
                { case:{ $not:[{ $and:[{ $gt:['$nota',0] },{ $lte:['$nota',10] }] }] }, then:'Promedio inválido' },
                { case:{ $eq:['$sexo','OTRO'] }, then:'Sexo otro' },
                { case:{ $eq:['$sexo',''] }, then:'Sin sexo' },
                { case:{ $not:[{ $in:['$sexo',['HOMBRE','MUJER']] }] }, then:'Sexo desconocido' },
                { case:{ $ne:[{ $size:'$planteles' },1] }, then:'Especialidad sin referencia' },
                { case:{ $ne:[{ $type:'$plantel.escuela' },'string'] }, then:'Escuela sin nombre' }
            ], default:'' } } } }
            """);
        Agregar("""
            { $group: {
                _id:{ motivo:'$motivo', variante:{ $cond:[{ $eq:['$motivo',''] },
                    { sexo:'$sexo', escuela:'$plantel.escuela', municipio:'$plantel.municipio',
                      estado:'$plantel.estado', pais:'$plantel.pais' }, null] } },
                n:{ $sum:1 }, sinPrograma:{ $sum:{ $cond:['$sinPrograma',1,0] } },
                suma:{ $sum:{ $cond:[{ $eq:['$motivo',''] },'$nota',0] } },
                cuadrados:{ $sum:{ $cond:[{ $eq:['$motivo',''] },{ $multiply:['$nota','$nota'] },0] } }
            } }
            """);
        return etapas.ToArray();
    }

    public async Task<CorteRanking> LeerAsync(string periodo, string? carrera, CancellationToken ct)
    {
        var revision = await Revisiones.Find(new BsonDocument("_id", periodo)).FirstOrDefaultAsync(ct);
        var decisiones = revision?["decisiones"].AsBsonDocument.Elements.ToDictionary(e => e.Name, e => e.Value.AsString) ?? [];
        var filas = await Alumnos.Aggregate<BsonDocument>(Etapas(periodo, carrera), new AggregateOptions { AllowDiskUse = true })
            .ToListAsync(ct);
        Dictionary<string, int> exclusiones = [];
        List<Grupo> grupos = [];
        int sinPrograma = 0;
        foreach (var fila in filas)
        {
            var clave = fila["_id"].AsBsonDocument;
            int n = fila["n"].ToInt32();
            sinPrograma += fila["sinPrograma"].ToInt32();
            string motivo = clave["motivo"].AsString;
            if (motivo == "")
            {
                var v = clave["variante"].AsBsonDocument;
                string Campo(string nombre) => v.GetValue(nombre, BsonNull.Value) is BsonString s
                    ? string.Join(" ", s.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : "";
                var origen = new Origen(Campo("escuela"), Campo("municipio"), Campo("estado"), Campo("pais"));
                if (CalculoRanking.Normalizar(origen.Escuela).Length > 0)
                {
                    grupos.Add(new(origen, Campo("sexo"), n, fila["suma"].ToDecimal(), fila["cuadrados"].ToDecimal()));
                    continue;
                }
                motivo = "Escuela sin nombre";
            }
            exclusiones[motivo] = exclusiones.GetValueOrDefault(motivo) + n;
        }
        return new(grupos.ToArray(), exclusiones, sinPrograma, revision?["version"].ToInt32() ?? 0, decisiones);
    }

    public async Task<bool> AprobarAsync(string periodo, int version, string origen, string nombre, CancellationToken ct)
    {
        // Una revisión por periodo. El filtro de versión impide sobrescribir cambios concurrentes.
        var filtro = new BsonDocument { { "_id", periodo }, { "version", version } };
        var cambio = Builders<BsonDocument>.Update.Set("decisiones." + origen, nombre)
            .Inc("version", 1).CurrentDate("actualizada");
        try
        {
            var r = await Revisiones.UpdateOneAsync(filtro, cambio, new UpdateOptions { IsUpsert = version == 0 }, ct);
            return r.ModifiedCount == 1 || r.UpsertedId != null;
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }
}
