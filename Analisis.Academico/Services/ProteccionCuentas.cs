using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Panorama.Application.Seguridad;
using System.Security.Cryptography;
using System.Text.Json;

namespace Analisis.Academico.Services;

/// <summary>Credencial técnica sin campos personales para usar el formato IdentityV3.</summary>
public sealed class ProtectorContrasenas(IPasswordHasher<ProtectorContrasenas> hasher) : IProtectorContrasenas
{
    private readonly string _ficticio = hasher.HashPassword(null!, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    /// <inheritdoc/>
    public string Crear(string clave) => hasher.HashPassword(this, clave);

    /// <inheritdoc/>
    public Validacion Verificar(string? hash, string clave)
    {
        var estado = hasher.VerifyHashedPassword(this, hash ?? _ficticio, clave);
        return new(hash != null && estado != PasswordVerificationResult.Failed,
            estado == PasswordVerificationResult.SuccessRehashNeeded ? Crear(clave) : null);
    }
}

/// <summary>Separa el propósito criptográfico de alta del utilizado para las cookies.</summary>
public sealed class ProtectorVerificacion(IDataProtectionProvider proveedor) : IProtectorVerificacion
{
    private readonly IDataProtector _protector = proveedor.CreateProtector("SAMMVS.CU06.Verificacion.v1");
    /// <inheritdoc/>
    public string Crear(Verificacion datos) => _protector.Protect(JsonSerializer.Serialize(datos));
    /// <inheritdoc/>
    public Verificacion? Leer(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 2048) return null;
        try { return JsonSerializer.Deserialize<Verificacion>(_protector.Unprotect(token)); }
        catch (Exception e) when (e is CryptographicException or JsonException or FormatException) { return null; }
    }
}

/// <summary>Consume el buzón sin bloquear el inicio del host ni conservar una dependencia scoped.</summary>
public sealed class ServicioAvisos(IServiceScopeFactory scopes, OpcionesSeguridad opciones, ILogger<ServicioAvisos> logger) : BackgroundService
{
    /// <summary>Procesa avisos disponibles y espera al vaciar la cola o tras un error transitorio.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var servicio = scope.ServiceProvider.GetRequiredService<DespacharAvisos>();
                if (await servicio.EjecutarAsync(opciones.Origen, stoppingToken)) continue;
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Entrega CU-06 pendiente. Revisar avisos fallidos ({Tipo})", e.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }
}

/// <summary>Parámetros de activación del módulo opcional de cuentas.</summary>
public sealed class OpcionesSeguridad
{
    /// <summary>Protege los módulos académicos solo mediante activación institucional explícita.</summary>
    public bool ExigirAcceso { get; set; }
    /// <summary>Origen HTTPS público validado para construir vínculos.</summary>
    public string Origen { get; set; } = "";
    /// <summary>Dominios exactos que pueden solicitar acceso.</summary>
    public string[] Dominios { get; set; } = [];
    /// <summary>Indica que se proporcionó conexión técnica independiente.</summary>
    public bool Disponible { get; internal set; }
    /// <summary>Indica que se pueden enviar correos y recibir solicitudes.</summary>
    public bool AltaHabilitada { get; internal set; }
}
