using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Seguridad;
using Panorama.Domain.Seguridad;

namespace Panorama.Infrastructure.Seguridad;

/// <summary>Adaptador transaccional para la base independiente de cuentas de SAMMVS.</summary>
public sealed class UsuariosAtlas(IMongoDatabase db, TimeProvider reloj) : IRepositorioUsuarios, IBuzonSeguridad
{
    /// <summary>Usuarios sin dependencia de las matrículas.</summary>
    private IMongoCollection<BsonDocument> Usuarios => db.GetCollection<BsonDocument>("usuarios");
    /// <summary>Buzón persistente.</summary>
    private IMongoCollection<BsonDocument> Avisos => db.GetCollection<BsonDocument>("avisos_seguridad");
    /// <summary>Bitácora de solo inserción para la aplicación.</summary>
    private IMongoCollection<BsonDocument> Auditoria => db.GetCollection<BsonDocument>("auditoria_seguridad");
    /// <summary>Reloj del proceso en UTC.</summary>
    private DateTime Ahora => reloj.GetUtcNow().UtcDateTime;
    /// <summary>Fecha opcional BSON.</summary>
    private static DateTime? Fecha(BsonDocument d, string campo) => d[campo].IsBsonNull ? null : d[campo].ToUniversalTime();
    /// <summary>Mapea explícitamente los datos de uso interno.</summary>
    private static CuentaUsuario Cuenta(BsonDocument d) => new(d["_id"].ToString()!, d["usuario"].AsString, d["correo"].AsString,
        Enum.Parse<EstadoCuenta>(d["estado"].AsString), Enum.Parse<Rol>(d["rol"].AsString), Fecha(d, "correoVerificadoUtc"),
        d["version"].AsInt64, d["versionSeguridad"].AsInt64, d["fallosConsecutivos"].AsInt32, Fecha(d, "bloqueadaHastaUtc"),
        d.GetValue("passwordHash", "").AsString);

    /// <summary>Limita la lectura a campos de identidad, estado y control de concurrencia.</summary>
    private static ProjectionDefinition<BsonDocument> Campos(bool hash = false)
    {
        var p = BsonDocument.Parse("{usuario:1,correo:1,estado:1,rol:1,correoVerificadoUtc:1,version:1,versionSeguridad:1,fallosConsecutivos:1,bloqueadaHastaUtc:1}");
        if (hash) p["passwordHash"] = 1;
        return p;
    }

    /// <summary>Ejecuta una transición con snapshot, mayoría y reintento de confirmación del driver.</summary>
    private async Task<bool> EscribirAsync(Func<IClientSessionHandle, CancellationToken, Task<bool>> accion, CancellationToken ct)
    {
        using var sesion = await db.Client.StartSessionAsync(cancellationToken: ct);
        return await sesion.WithTransactionAsync(accion, new TransactionOptions(ReadConcern.Snapshot, ReadPreference.Primary, WriteConcern.WMajority), ct);
    }

    /// <summary>Construye un registro de auditoría sin datos del formulario.</summary>
    private BsonDocument Evento(ObjectId? actor, ObjectId? cuenta, string tipo, string resultado = "Confirmado")
    {
        var id = Guid.NewGuid().ToString("N");
        return new() { {"_id",id},{"fechaUtc",Ahora},{"actorId",BsonValue.Create(actor)},{"cuentaId",BsonValue.Create(cuenta)},
            {"evento",tipo},{"resultado",resultado},{"correlacion",id} };
    }

    /// <summary>Genera una única clave por titular, transición y tipo de aviso.</summary>
    private Task EncolarAsync(IClientSessionHandle sesion, ObjectId id, long version, DateTime vence, string tipo, CancellationToken ct) =>
        Avisos.InsertOneAsync(sesion, new BsonDocument
        {
            {"_id",$"{id}-{tipo}-{version}"},{"usuarioId",id},{"tipo",tipo},{"version",version},{"creadoUtc",Ahora},
            {"venceUtc",vence},{"estado","Pendiente"},{"intentos",0},{"proximoIntentoUtc",Ahora},
            {"reservaHastaUtc",BsonNull.Value},{"enviadoUtc",BsonNull.Value},{"codigoError",BsonNull.Value}
        }, cancellationToken: ct);

    /// <inheritdoc/>
    public async Task RegistrarAsync(Alta alta, CancellationToken ct)
    {
        var id = ObjectId.GenerateNewId();
        var ahora = Ahora;
        var documento = new BsonDocument
        {
            {"_id",id},{"esquema",1},{"usuario",alta.Usuario},{"usuarioNormalizado",alta.Usuario.ToUpperInvariant()},
            {"correo",alta.Correo},{"correoNormalizado",alta.Correo.ToUpperInvariant()},{"nombres",alta.Nombres},
            {"primerApellido",alta.PrimerApellido},{"segundoApellido",BsonValue.Create(alta.SegundoApellido)},
            {"foto",BsonValue.Create(alta.Foto)},{"passwordHash",alta.Hash},{"estado","Pendiente"},{"rol","Consulta"},
            {"fallosConsecutivos",0},{"bloqueadaHastaUtc",BsonNull.Value},{"correoVerificadoUtc",BsonNull.Value},
            {"creadaUtc",ahora},{"actualizadaUtc",ahora},{"ultimoAccesoUtc",BsonNull.Value},{"version",0L},{"versionSeguridad",0L}
        };
        try
        {
            await EscribirAsync(async (s, t) =>
            {
                await Usuarios.InsertOneAsync(s, documento, cancellationToken: t);
                await EncolarAsync(s, id, 0, ahora.AddHours(24), "Verificacion", t);
                await Auditoria.InsertOneAsync(s, Evento(null, id, "Registro"), cancellationToken: t);
                return true;
            }, ct);
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            await AuditarAsync(null, "RegistroDuplicado", ct);
        }
    }

    /// <inheritdoc/>
    public async Task<CuentaUsuario?> BuscarAsync(string usuarioNormalizado, CancellationToken ct)
    {
        var d = await Usuarios.Find(new BsonDocument("usuarioNormalizado", usuarioNormalizado)).Project(Campos(true)).FirstOrDefaultAsync(ct);
        return d == null ? null : Cuenta(d);
    }

    /// <inheritdoc/>
    public async Task<CuentaUsuario?> LeerAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid)) return null;
        var d = await Usuarios.Find(new BsonDocument("_id", oid)).Project(Campos()).FirstOrDefaultAsync(ct);
        return d == null ? null : Cuenta(d);
    }

    /// <inheritdoc/>
    public async Task<byte[]?> FotoAsync(string id, CancellationToken ct)
    {
        var d = await Usuarios.Find(new BsonDocument("_id", ObjectId.Parse(id))).Project(new BsonDocument("foto", 1)).FirstOrDefaultAsync(ct);
        return d?["foto"] is BsonBinaryData foto ? foto.Bytes : null;
    }

    /// <inheritdoc/>
    public Task AuditarAsync(string? id, string evento, CancellationToken ct)
    {
        ObjectId? oid = ObjectId.TryParse(id, out var valor) ? valor : null;
        return Auditoria.InsertOneAsync(Evento(oid, oid, evento, evento == "Salida" ? "Confirmado" : "Rechazado"), cancellationToken: ct);
    }

    /// <inheritdoc/>
    public Task<bool> IntentoAsync(CuentaUsuario siguiente, bool exito, string? nuevoHash, DateTime ahora, CancellationToken ct) =>
        EscribirAsync(async (s, t) =>
        {
            var id = ObjectId.Parse(siguiente.Id);
            var filtro = new BsonDocument { { "_id", id }, { "version", siguiente.Version - 1 }, { "estado", "Activa" } };
            var cambio = Builders<BsonDocument>.Update.Set("actualizadaUtc", ahora).Set("fallosConsecutivos", siguiente.Fallos)
                .Set("bloqueadaHastaUtc", BsonValue.Create(siguiente.Hasta)).Inc("version", 1L);
            if (exito) cambio = cambio.Set("ultimoAccesoUtc", ahora);
            if (exito && nuevoHash != null) cambio = cambio.Set("passwordHash", nuevoHash);
            if ((await Usuarios.UpdateOneAsync(s, filtro, cambio, cancellationToken: t)).ModifiedCount != 1) return false;
            if (siguiente.Hasta is DateTime vence) await EncolarAsync(s, id, siguiente.Version, vence, "Bloqueo", t);
            await Auditoria.InsertOneAsync(s, Evento(id, id, exito ? "Acceso" : siguiente.Hasta.HasValue ? "Bloqueo" : "Fallo", exito ? "Confirmado" : "Rechazado"), cancellationToken: t);
            return true;
        }, ct);

    /// <inheritdoc/>
    public Task<bool> VerificarAsync(Verificacion token, CancellationToken ct) => EscribirAsync(async (s, t) =>
    {
        if (token.Vence <= Ahora || !ObjectId.TryParse(token.Id, out var id)) return false;
        var filtro = new BsonDocument { { "_id", id }, { "correo", token.Correo }, { "estado", "Pendiente" }, { "correoVerificadoUtc", BsonNull.Value }, { "versionSeguridad", token.Version } };
        var cambio = Builders<BsonDocument>.Update.Set("correoVerificadoUtc", Ahora).Set("actualizadaUtc", Ahora).Inc("version", 1L).Inc("versionSeguridad", 1L);
        if ((await Usuarios.UpdateOneAsync(s, filtro, cambio, cancellationToken: t)).ModifiedCount != 1) return false;
        await Auditoria.InsertOneAsync(s, Evento(id, id, "CorreoVerificado"), cancellationToken: t);
        return true;
    }, ct);

    /// <inheritdoc/>
    public Task ReenviarAsync(string correoNormalizado, CancellationToken ct) => EscribirAsync(async (s, t) =>
    {
        var filtro = new BsonDocument{{"correoNormalizado",correoNormalizado},{"estado","Pendiente"},{"correoVerificadoUtc",BsonNull.Value},
            {"actualizadaUtc",new BsonDocument("$lte",Ahora.AddMinutes(-2))}};
        var cambio = Builders<BsonDocument>.Update.Set("actualizadaUtc", Ahora).Inc("version", 1L).Inc("versionSeguridad", 1L);
        var d = await Usuarios.FindOneAndUpdateAsync(s, filtro, cambio, new FindOneAndUpdateOptions<BsonDocument>
        { ReturnDocument = ReturnDocument.After, Projection = new BsonDocument("versionSeguridad", 1) }, t);
        if (d == null) return false;
        await EncolarAsync(s, d["_id"].AsObjectId, d["versionSeguridad"].AsInt64, Ahora.AddHours(24), "Verificacion", t);
        return true;
    }, ct);

    /// <inheritdoc/>
    public async Task<CuentaUsuario[]> ListarAsync(EstadoCuenta estado, int pagina, CancellationToken ct)
    {
        var filas = await Usuarios.Find(new BsonDocument("estado", estado.ToString())).Project(Campos())
            .Sort(new BsonDocument { { "creadaUtc", 1 }, { "_id", 1 } }).Skip((pagina - 1) * 10).Limit(11).ToListAsync(ct);
        return filas.Select(Cuenta).ToArray();
    }

    /// <inheritdoc/>
    public Task<bool> ResolverAsync(string? actor, string id, long version, Rol? aprobacion, CancellationToken ct) => EscribirAsync(async (s, t) =>
    {
        if (!ObjectId.TryParse(id, out var oid) || aprobacion.HasValue && !Enum.IsDefined(aprobacion.Value)) return false;
        var control = db.GetCollection<BsonDocument>("control_seguridad");
        var resultado = await control.UpdateOneAsync(s, new BsonDocument("_id", "administradores"), Builders<BsonDocument>.Update.Inc("version", 1L), cancellationToken: t);
        if (resultado.ModifiedCount != 1) throw new SeguridadNoDisponibleException();
        var admins = new BsonDocument { { "rol", "Administrador" }, { "estado", "Activa" } };
        ObjectId? operador = null;
        if (actor == null)
        {
            if (aprobacion != Rol.Administrador || await Usuarios.Find(s, admins).AnyAsync(t)) return false;
        }
        else
        {
            if (!ObjectId.TryParse(actor, out var a) || !await Usuarios.Find(s, new BsonDocument(admins) { { "_id", a } }).AnyAsync(t)) return false;
            operador = a;
            if (aprobacion == null && !await Usuarios.Find(s, new BsonDocument(admins) { { "_id", new BsonDocument("$ne", oid) } }).AnyAsync(t)) return false;
        }
        var filtro = new BsonDocument{{"_id",oid},{"version",version},{"estado",aprobacion.HasValue?"Pendiente":"Activa"},
            {"correoVerificadoUtc",new BsonDocument("$type","date")}};
        var cambio = Builders<BsonDocument>.Update.Set("estado", aprobacion.HasValue ? "Activa" : "Suspendida")
            .Set("actualizadaUtc", Ahora).Inc("version", 1L).Inc("versionSeguridad", 1L);
        if (aprobacion.HasValue) cambio = cambio.Set("rol", aprobacion.Value.ToString());
        if ((await Usuarios.UpdateOneAsync(s, filtro, cambio, cancellationToken: t)).ModifiedCount != 1) return false;
        await Auditoria.InsertOneAsync(s, Evento(operador, oid, aprobacion.HasValue ? "Aprobacion-" + aprobacion : "Suspension"), cancellationToken: t);
        return true;
    }, ct);

    /// <inheritdoc/>
    public async Task<Aviso?> ReservarAsync(CancellationToken ct)
    {
        var ahora = Ahora;
        var filtro = new BsonDocument{{"estado","Pendiente"},{"proximoIntentoUtc",new BsonDocument("$lte",ahora)},
            {"$or",new BsonArray{new BsonDocument("reservaHastaUtc",BsonNull.Value),new BsonDocument("reservaHastaUtc",new BsonDocument("$lte",ahora))}}};
        var d = await Avisos.FindOneAndUpdateAsync(filtro, Builders<BsonDocument>.Update.Set("reservaHastaUtc", ahora.AddMinutes(2)).Inc("intentos", 1),
            new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After, Sort = new BsonDocument("proximoIntentoUtc", 1) }, ct);
        return d == null ? null : new(d["_id"].AsString, d["tipo"].AsString, d["usuarioId"].ToString()!, d["version"].AsInt64,
            d["venceUtc"].ToUniversalTime(), d["intentos"].AsInt32);
    }

    /// <inheritdoc/>
    public Task CompletarAsync(Aviso aviso, bool cancelado, bool error, CancellationToken ct)
    {
        var estado = cancelado ? "Cancelado" : !error ? "Enviado" : aviso.Intento >= 5 ? "Fallido" : "Pendiente";
        var cambio = Builders<BsonDocument>.Update.Set("estado", estado).Set("reservaHastaUtc", BsonNull.Value)
            .Set("codigoError", BsonValue.Create(error ? "SMTP" : null)).Set("proximoIntentoUtc", Ahora.AddMinutes(Math.Pow(2, Math.Min(5, aviso.Intento - 1))));
        if (estado == "Enviado") cambio = cambio.Set("enviadoUtc", Ahora);
        return Avisos.UpdateOneAsync(new BsonDocument { { "_id", aviso.Id }, { "intentos", aviso.Intento }, { "estado", "Pendiente" } }, cambio, cancellationToken: ct);
    }
}
