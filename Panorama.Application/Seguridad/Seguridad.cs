using Panorama.Domain.Seguridad;

namespace Panorama.Application.Seguridad;

/// <summary>Solicitud validada, sin contraseña en claro.</summary>
public sealed record Alta(string Usuario, string Correo, string Nombres, string PrimerApellido, string? SegundoApellido,
    byte[]? Foto, string Hash)
{
    /// <summary>Evita imprimir información de alta.</summary>
    public override string ToString() => nameof(Alta);
}

/// <summary>Vínculo protegido a una cuenta y versión concretas.</summary>
public record Verificacion(string Id, string Correo, long Version, DateTime Vence);

/// <summary>Evento reservado para un único envío en segundo plano.</summary>
public record Aviso(string Id, string Tipo, string UsuarioId, long Version, DateTime Vence, int Intento);

/// <summary>Resultado del verificador del framework.</summary>
public record Validacion(bool Correcta, string? NuevoHash);

/// <summary>Evita conceder acceso con un estado incierto.</summary>
public sealed class SeguridadNoDisponibleException : Exception;

/// <summary>Archivo no admitido, dañado o fuera de los límites.</summary>
public sealed class FotoInvalidaException : Exception;

/// <summary>Procesa únicamente imágenes admitidas conservando una miniatura privada.</summary>
public interface IProcesadorFoto
{
    /// <summary>Devuelve JPEG sin metadatos o lanza FotoInvalidaException.</summary>
    Task<byte[]> ProcesarAsync(Stream archivo, string nombre, string mime, CancellationToken ct);
}

/// <summary>Protección irreversible de credenciales con salt independiente.</summary>
public interface IProtectorContrasenas
{
    /// <summary>Genera un hash versionado.</summary>
    string Crear(string clave);
    /// <summary>Verifica también usuarios desconocidos con un hash ficticio.</summary>
    Validacion Verificar(string? hash, string clave);
}

/// <summary>Tokens de verificación de uso único.</summary>
public interface IProtectorVerificacion
{
    /// <summary>Firma y cifra el contenido del aviso.</summary>
    string Crear(Verificacion datos);
    /// <summary>Devuelve null ante una firma inválida.</summary>
    Verificacion? Leer(string token);
}

/// <summary>Entrega una comunicación institucional sin incluir credenciales.</summary>
public interface IEmisorCorreo
{
    /// <summary>Entrega al proveedor de correo con transporte seguro.</summary>
    Task EnviarAsync(string correo, string asunto, string mensaje, string id, CancellationToken ct);
}

/// <summary>Puerto transaccional de seguridad. Ninguna consulta devuelve un cursor del proveedor.</summary>
public interface IRepositorioUsuarios
{
    /// <summary>Guarda la solicitud y el primer aviso, tolerando duplicados sin sustituir datos.</summary>
    Task RegistrarAsync(Alta alta, CancellationToken ct);
    /// <summary>Lee solo los datos necesarios para comprobar la contraseña.</summary>
    Task<CuentaUsuario?> BuscarAsync(string usuarioNormalizado, CancellationToken ct);
    /// <summary>Consulta la cuenta por identidad interna sin credenciales.</summary>
    Task<CuentaUsuario?> LeerAsync(string id, CancellationToken ct);
    /// <summary>Devuelve una miniatura autorizada, o null si no existe.</summary>
    Task<byte[]?> FotoAsync(string id, CancellationToken ct);
    /// <summary>Confirma intento y auditoría si sigue vigente la versión. Devuelve falso en una carrera.</summary>
    Task<bool> IntentoAsync(CuentaUsuario siguiente, bool exito, string? nuevoHash, DateTime ahora, CancellationToken ct);
    /// <summary>Registra un evento sin campos libres proporcionados por el cliente.</summary>
    Task AuditarAsync(string? id, string evento, CancellationToken ct);
    /// <summary>Consume la verificación una sola vez.</summary>
    Task<bool> VerificarAsync(Verificacion token, CancellationToken ct);
    /// <summary>Invalida el enlace anterior antes de encolar uno nuevo.</summary>
    Task ReenviarAsync(string correoNormalizado, CancellationToken ct);
    /// <summary>Lista hasta once cuentas para paginar de diez en diez.</summary>
    Task<CuentaUsuario[]> ListarAsync(EstadoCuenta estado, int pagina, CancellationToken ct);
    /// <summary>Autoriza al actor y protege al último administrador. Actor nulo reservado al alta inicial por consola.</summary>
    Task<bool> ResolverAsync(string? actor, string id, long version, Rol? aprobacion, CancellationToken ct);
}

/// <summary>Cola persistente con reserva temporal y control de concurrencia.</summary>
public interface IBuzonSeguridad
{
    /// <summary>Obtiene el próximo evento pendiente.</summary>
    Task<Aviso?> ReservarAsync(CancellationToken ct);
    /// <summary>Finaliza el intento o difiere la entrega.</summary>
    Task CompletarAsync(Aviso aviso, bool cancelado, bool error, CancellationToken ct);
}

/// <summary>Coordina el alta, la autenticación y la validación de identidad en UTC.</summary>
public sealed class SeguridadUsuarios(IRepositorioUsuarios repo, IProtectorContrasenas claves, IProcesadorFoto fotos,
    IProtectorVerificacion tokens, TimeProvider reloj)
{
    /// <summary>Procesa la imagen antes de persistir credenciales. El formulario ya pasó la validación MVC.</summary>
    public async Task RegistrarAsync(string usuario, string correo, string nombres, string apellido, string? segundo,
        string clave, Stream? foto, string nombre, string mime, CancellationToken ct)
    {
        byte[]? imagen = foto == null ? null : await fotos.ProcesarAsync(foto, nombre, mime, ct);
        await repo.RegistrarAsync(new(usuario, correo, nombres, apellido, segundo, imagen, claves.Crear(clave)), ct);
    }

    /// <summary>Comprueba el plazo y solicita el consumo atómico de la versión protegida.</summary>
    public Task<bool> VerificarAsync(string token, CancellationToken ct) =>
        tokens.Leer(token) is { } v && v.Vence > reloj.GetUtcNow().UtcDateTime
            ? repo.VerificarAsync(v, ct) : Task.FromResult(false);

    /// <summary>Reevalúa cada conflicto de versión. Nunca entrega hash al host.</summary>
    /// <returns>Una cuenta sin hash tras confirmar el acceso o null para un rechazo ordinario.</returns>
    public async Task<CuentaUsuario?> AutenticarAsync(string usuario, string clave, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(clave)) return null;
        for (int i = 0; i < 8; i++)
        {
            ct.ThrowIfCancellationRequested();
            var cuenta = await repo.BuscarAsync(usuario.Trim().ToUpperInvariant(), ct);
            var resultado = claves.Verificar(cuenta?.Hash, clave);
            var ahora = reloj.GetUtcNow().UtcDateTime;
            if (cuenta == null || !cuenta.Admite(ahora))
            {
                await repo.AuditarAsync(cuenta?.Id, "AccesoDenegado", ct);
                return null;
            }
            var siguiente = cuenta.Intentar(resultado.Correcta, ahora) with { Hash = "" };
            if (await repo.IntentoAsync(siguiente, resultado.Correcta, resultado.NuevoHash, ahora, ct))
                return resultado.Correcta ? siguiente : null;
        }
        throw new SeguridadNoDisponibleException();
    }

    /// <summary>Comprueba revocación y rol sin invalidar sesiones legítimas por bloqueos transitorios.</summary>
    public async Task<bool> ValidarSesionAsync(string id, string rol, long version, CancellationToken ct)
    {
        var cuenta = await repo.LeerAsync(id, ct);
        return cuenta is { Estado: EstadoCuenta.Activa, Verificado: not null } &&
            cuenta.Seguridad == version && cuenta.Rol.ToString() == rol;
    }
}

/// <summary>Entrega avisos vigentes y descarta verificaciones sustituidas.</summary>
public sealed class DespacharAvisos(IBuzonSeguridad buzon, IRepositorioUsuarios repo, IProtectorVerificacion tokens,
    IEmisorCorreo emisor, TimeProvider reloj)
{
    /// <summary>Procesa una reserva. El envío se produce fuera de la transacción de alta o bloqueo.</summary>
    /// <returns>Falso si no había avisos disponibles.</returns>
    public async Task<bool> EjecutarAsync(string origen, CancellationToken ct)
    {
        var a = await buzon.ReservarAsync(ct);
        if (a == null) return false;
        var usuario = await repo.LeerAsync(a.UsuarioId, ct);
        var ahora = reloj.GetUtcNow().UtcDateTime;
        bool verificar = a.Tipo == "Verificacion";
        if (usuario == null || (verificar && (usuario.Seguridad != a.Version || usuario.Verificado != null || a.Vence <= ahora)))
        {
            await buzon.CompletarAsync(a, true, false, ct);
            return true;
        }
        string mensaje;
        if (verificar)
        {
            string token = tokens.Crear(new(usuario.Id, usuario.Correo, a.Version, a.Vence));
            mensaje = $"Verifica tu correo institucional en {origen.TrimEnd('/')}/Cuenta/Verificar?token={Uri.EscapeDataString(token)}";
        }
        else
        {
            var hora = TimeZoneInfo.ConvertTimeFromUtc(a.Vence, TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
            mensaje = "Tu acceso a SAMMVS se bloqueó durante 10 minutos tras cinco intentos fallidos. " +
                (a.Vence > ahora ? "Podrás volver a intentarlo a partir de " : "El bloqueo terminó el ") +
                $"{hora:dd/MM/yyyy HH:mm:ss} (hora de Ciudad de México). Si no reconoces estos intentos, contacta a soporte.";
        }
        try
        {
            await emisor.EnviarAsync(usuario.Correo, verificar ? "Verifica tu correo en SAMMVS" : "Bloqueo temporal en SAMMVS", mensaje, a.Id, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            await buzon.CompletarAsync(a, false, true, ct);
            throw new SeguridadNoDisponibleException();
        }
        await buzon.CompletarAsync(a, false, false, ct);
        return true;
    }
}
