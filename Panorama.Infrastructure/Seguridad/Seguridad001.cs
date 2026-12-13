using MongoDB.Bson;
using MongoDB.Driver;

namespace Panorama.Infrastructure.Seguridad;

/// <summary>Aprovisiona la versión 1 mediante una credencial de despliegue, nunca al iniciar la web.</summary>
public static class Seguridad001
{
    /// <summary>Compone un objeto cerrado BSON a partir de tipos y enumeraciones.</summary>
    private static BsonDocument Esquema(string campos)
    {
        var propiedades = BsonDocument.Parse(campos);
        return new BsonDocument("$jsonSchema", new BsonDocument
        {
            { "bsonType", "object" }, { "additionalProperties", false },
            { "required", new BsonArray(propiedades.Names) }, { "properties", propiedades }
        });
    }

    /// <summary>Devuelve las cuatro definiciones y sus índices explícitos.</summary>
    private static IEnumerable<(string Nombre, BsonDocument Regla, BsonDocument[] Indices)> Definiciones()
    {
        using var archivo = typeof(Seguridad001).Assembly.GetManifestResourceStream("Seguridad.Usuarios.json")!;
        using var lector = new StreamReader(archivo);
        yield return ("usuarios", BsonDocument.Parse(lector.ReadToEnd()), [
            BsonDocument.Parse("{key:{usuarioNormalizado:1},name:'ux_usuario',unique:true}"),
            BsonDocument.Parse("{key:{correoNormalizado:1},name:'ux_correo',unique:true}"),
            BsonDocument.Parse("{key:{estado:1,creadaUtc:1,_id:1},name:'ix_solicitudes'}")]);
        yield return ("avisos_seguridad", Esquema("""
            { _id:{bsonType:'string'}, usuarioId:{bsonType:'objectId'}, tipo:{enum:['Verificacion','Bloqueo']},
              version:{bsonType:'long'}, creadoUtc:{bsonType:'date'}, venceUtc:{bsonType:'date'},
              estado:{enum:['Pendiente','Enviado','Fallido','Cancelado']}, intentos:{bsonType:'int',minimum:0},
              proximoIntentoUtc:{bsonType:'date'}, reservaHastaUtc:{bsonType:['date','null']},
              enviadoUtc:{bsonType:['date','null']}, codigoError:{bsonType:['string','null']} }
            """), [BsonDocument.Parse("{key:{estado:1,proximoIntentoUtc:1},name:'ix_envios'}")]);
        yield return ("auditoria_seguridad", Esquema("""
            { _id:{bsonType:'string'},fechaUtc:{bsonType:'date'},actorId:{bsonType:['objectId','null']},
              cuentaId:{bsonType:['objectId','null']}, evento:{bsonType:'string'},resultado:{bsonType:'string'},
              correlacion:{bsonType:'string'} }
            """), [BsonDocument.Parse("{key:{cuentaId:1,fechaUtc:-1},name:'ix_auditoria'}")]);
        yield return ("control_seguridad", Esquema("{_id:{enum:['administradores']},version:{bsonType:'long',minimum:0}}"), []);
    }

    /// <summary>Aplica o comprueba el esquema. Falla sin eliminar ni reemplazar objetos incompatibles.</summary>
    /// <param name="db">Base de seguridad de despliegue o réplica aislada.</param>
    /// <param name="ct">Interrumpe la operación entre comandos idempotentes.</param>
    public static async Task AplicarAsync(IMongoDatabase db, CancellationToken ct)
    {
        db = db.WithWriteConcern(WriteConcern.WMajority);
        using var cursor = await db.ListCollectionsAsync(cancellationToken: ct);
        var existentes = (await cursor.ToListAsync(ct)).ToDictionary(x => x["name"].AsString);
        foreach (var (nombre, regla, indices) in Definiciones())
        {
            if (!existentes.TryGetValue(nombre, out var coleccion))
            {
                await db.CreateCollectionAsync(nombre, new CreateCollectionOptions<BsonDocument>
                {
                    Validator = regla,
                    ValidationLevel = DocumentValidationLevel.Strict,
                    ValidationAction = DocumentValidationAction.Error
                }, ct);
            }
            else
            {
                var opciones = coleccion["options"].AsBsonDocument;
                if (!opciones.GetValue("validator", BsonNull.Value).Equals(regla) ||
                    opciones.GetValue("validationLevel", "strict") != "strict" ||
                    opciones.GetValue("validationAction", "error") != "error" || opciones.Contains("collation"))
                    throw new InvalidOperationException("Esquema incompatible en " + nombre);
            }
            var tabla = db.GetCollection<BsonDocument>(nombre);
            using var lista = await tabla.Indexes.ListAsync(ct);
            var previos = await lista.ToListAsync(ct);
            foreach (var indice in indices)
            {
                var existente = previos.FirstOrDefault(i => i["name"] == indice["name"]);
                if (existente == null)
                {
                    await tabla.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(indice["key"].AsBsonDocument,
                        new CreateIndexOptions { Name = indice["name"].AsString, Unique = indice.GetValue("unique", false).AsBoolean }), cancellationToken: ct);
                }
                else if (!existente["key"].Equals(indice["key"]) || existente.GetValue("unique", false) != indice.GetValue("unique", false)
                    || existente.Contains("partialFilterExpression") || existente.Contains("collation") || existente.GetValue("sparse", false).AsBoolean)
                    throw new InvalidOperationException("Índice incompatible en " + nombre);
            }
            if (nombre == "control_seguridad")
            {
                var clave = new BsonDocument("_id", "administradores");
                if (!await tabla.Find(clave).AnyAsync(ct))
                    await tabla.InsertOneAsync(new BsonDocument { { "_id", "administradores" }, { "version", 0L } }, cancellationToken: ct);
            }
        }
    }
}
