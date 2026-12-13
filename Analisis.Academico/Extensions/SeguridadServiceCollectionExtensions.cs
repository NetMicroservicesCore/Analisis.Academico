using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Analisis.Academico.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using MongoDB.Driver;
using Panorama.Application.Seguridad;
using Panorama.Infrastructure.Seguridad;

namespace Analisis.Academico.Extensions;

/// <summary>Compone CU-06 sin imponer sesión en el modo de evaluación.</summary>
public static class SeguridadServiceCollectionExtensions
{
    /// <summary>Registra los adaptadores independientes y las políticas de seguridad.</summary>
    /// <returns>Servicios del host para permitir composición fluida.</returns>
    public static IServiceCollection AddSeguridadAcademica(this IServiceCollection servicios, IConfiguration cfg)
    {
        var opciones = cfg.GetSection("Seguridad").Get<OpcionesSeguridad>() ?? new();
        var correo = cfg.GetSection("Seguridad:Correo").Get<ConfiguracionCorreo>() ?? new();
        var uri = cfg.GetConnectionString("SeguridadAtlas");
        // Evitar registrar la cadena de consulta del vínculo de verificación en el diagnóstico HTTP.
        servicios.AddLogging(log => log.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning));
        opciones.Disponible = !string.IsNullOrWhiteSpace(uri);
        opciones.AltaHabilitada = opciones.Disponible && correo.Configurado &&
            opciones.Dominios.Any(d => Uri.CheckHostName(d) == UriHostNameType.Dns) &&
            Uri.TryCreate(opciones.Origen, UriKind.Absolute, out var origen) && origen.Scheme == "https" &&
            origen.UserInfo.Length == 0 && origen.Query.Length == 0 && origen.Fragment.Length == 0;
        if (opciones.ExigirAcceso && !opciones.AltaHabilitada)
            throw new InvalidOperationException("Falta configurar SeguridadAtlas, dominios, origen HTTPS o correo de CU-06.");
        servicios.AddSingleton(opciones);
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddProteccionCuentas(cfg);
        servicios.AddAntiforgery(o =>
        {
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            o.Cookie.SameSite = SameSiteMode.Strict;
        });
        servicios.Configure<PasswordHasherOptions>(o =>
        {
            o.CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3;
            o.IterationCount = 220000;
        });
        servicios.AddSingleton<IPasswordHasher<ProtectorContrasenas>, PasswordHasher<ProtectorContrasenas>>();
        servicios.AddSingleton<IProtectorContrasenas, ProtectorContrasenas>();
        servicios.AddSingleton<IProtectorVerificacion, ProtectorVerificacion>();
        servicios.AddSingleton<IProcesadorFoto, ProcesadorFoto>();
        if (opciones.Disponible)
        {
            servicios.AddPersistenciaSeguridadAtlas(uri!, cfg["Seguridad:BaseDatos"] ?? "sammvs_seguridad");
            servicios.AddScoped<SeguridadUsuarios>();
            if (opciones.AltaHabilitada)
            {
                servicios.AddSingleton(correo);
                servicios.AddSingleton<IEmisorCorreo, CorreoSeguro>();
                servicios.AddScoped<DespacharAvisos>();
                servicios.AddHostedService<ServicioAvisos>();
            }
        }
        servicios.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = 429;
            o.OnRejected = (context, ct) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                return new ValueTask(context.HttpContext.Response.WriteAsync("Demasiadas solicitudes. Espera un minuto.", ct));
            };
            foreach (var (nombre, limite) in new[] { ("login", 20), ("registro", 5), ("reenvio", 3) })
                o.AddPolicy(nombre, context => RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
                    { PermitLimit = limite, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        return servicios.AddAutenticacionAcademica().AddAutorizacionAcademica(opciones.ExigirAcceso);
    }

    /// <summary>En una granja exige ruta y certificado juntos. Conserva el proveedor local del host en modo de evaluación.</summary>
    private static void AddProteccionCuentas(this IServiceCollection servicios, IConfiguration cfg)
    {
        var proteccion = servicios.AddDataProtection();
        string? directorio = cfg["Seguridad:Claves:Directorio"];
        string? certificado = cfg["Seguridad:Claves:Certificado"];
        if (string.IsNullOrWhiteSpace(directorio) && string.IsNullOrWhiteSpace(certificado)) return;
        if (string.IsNullOrWhiteSpace(directorio) || !Path.IsPathFullyQualified(directorio) ||
            !Directory.Exists(directorio) || string.IsNullOrWhiteSpace(certificado) || !File.Exists(certificado) ||
            string.IsNullOrWhiteSpace(cfg["Seguridad:Claves:Aplicacion"]))
            throw new InvalidOperationException("Configuración incompleta del anillo de claves compartido.");
        var protector = X509CertificateLoader.LoadPkcs12FromFile(certificado, cfg["Seguridad:Claves:Contrasena"],
            X509KeyStorageFlags.EphemeralKeySet);
        if (!protector.HasPrivateKey || DateTime.UtcNow >= protector.NotAfter.ToUniversalTime())
            throw new InvalidOperationException("Certificado de protección inválido.");
        proteccion.SetApplicationName(cfg["Seguridad:Claves:Aplicacion"]!)
            .PersistKeysToFileSystem(new DirectoryInfo(directorio)).ProtectKeysWithCertificate(protector);
    }

    /// <summary>Registra un cliente para Seguridad sin recurrir a las credenciales académicas.</summary>
    private static IServiceCollection AddPersistenciaSeguridadAtlas(this IServiceCollection servicios, string uri, string baseDatos)
    {
        var settings = MongoClientSettings.FromConnectionString(uri);
        if (baseDatos != "sammvs_seguridad" && !baseDatos.StartsWith("sammvs_test_", StringComparison.Ordinal))
            throw new InvalidOperationException("Base de seguridad inválida.");
        if (!settings.UseTls && !settings.Servers.All(s => s.Host is "localhost" or "127.0.0.1" or "::1") || settings.AllowInsecureTls)
            throw new InvalidOperationException("Se requiere TLS con validación de certificado.");
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(6);
        settings.ConnectTimeout = TimeSpan.FromSeconds(6);
        settings.WriteConcern = WriteConcern.WMajority;
        settings.ReadPreference = ReadPreference.Primary;
        servicios.AddSingleton(sp => new UsuariosAtlas(new MongoClient(settings).GetDatabase(baseDatos), sp.GetRequiredService<TimeProvider>()));
        servicios.AddSingleton<IRepositorioUsuarios>(sp => sp.GetRequiredService<UsuariosAtlas>());
        return servicios.AddSingleton<IBuzonSeguridad>(sp => sp.GetRequiredService<UsuariosAtlas>());
    }

    /// <summary>Configura una cookie de sesión segura, renovable hasta el límite absoluto.</summary>
    private static IServiceCollection AddAutenticacionAcademica(this IServiceCollection servicios)
    {
        servicios.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
        {
            o.Cookie.Name = "__Host-SAMMVS.Auth";
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.HttpOnly = true;
            o.Cookie.Path = "/";
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.LoginPath = "/Cuenta/Login";
            o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
            o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            o.SlidingExpiration = true;
            o.Events.OnValidatePrincipal = ValidarAsync;
            o.Events.OnRedirectToAccessDenied = async ctx =>
            {
                ctx.Response.StatusCode = 403;
                var repo = ctx.HttpContext.RequestServices.GetService<IRepositorioUsuarios>();
                if (repo != null) await repo.AuditarAsync(ctx.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), "PermisoDenegado", ctx.HttpContext.RequestAborted);
                await ctx.Response.WriteAsync("Acceso denegado.");
            };
        });
        return servicios;
    }

    /// <summary>Rechaza identidades revocadas, mal formadas o anteriores al límite absoluto de ocho horas.</summary>
    private static async Task ValidarAsync(CookieValidatePrincipalContext ctx)
    {
        var servicios = ctx.HttpContext.RequestServices;
        var usuario = ctx.Principal;
        var servicio = servicios.GetService<SeguridadUsuarios>();
        if (servicio != null && usuario?.FindFirstValue(ClaimTypes.NameIdentifier) is string id &&
            usuario.FindFirstValue(ClaimTypes.Role) is string rol && long.TryParse(usuario.FindFirstValue("version"), out long version) &&
            long.TryParse(usuario.FindFirstValue("inicio"), CultureInfo.InvariantCulture, out long inicio) &&
            servicios.GetRequiredService<TimeProvider>().GetUtcNow().ToUnixTimeSeconds() - inicio is >= 0 and < 28800 &&
            await servicio.ValidarSesionAsync(id, rol, version, ctx.HttpContext.RequestAborted)) return;
        ctx.RejectPrincipal();
        await ctx.HttpContext.SignOutAsync();
    }

    /// <summary>Las cuentas y la administración siempre están protegidas. Las políticas académicas son optativas.</summary>
    private static IServiceCollection AddAutorizacionAcademica(this IServiceCollection servicios, bool exigir)
    {
        servicios.AddAuthorization(o =>
        {
            o.AddPolicy("ConsultarAcademico", p => p.RequireAuthenticatedUser().RequireRole("Consulta", "Operador", "Revisor", "Administrador"));
            o.AddPolicy("ImportarMatricula", p => p.RequireAuthenticatedUser().RequireRole("Operador", "Administrador"));
            o.AddPolicy("RevisarPlanteles", p => p.RequireAuthenticatedUser().RequireRole("Revisor", "Administrador"));
            o.AddPolicy("AdministrarUsuarios", p => p.RequireAuthenticatedUser().RequireRole("Administrador"));
            if (exigir) o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        });
        if (exigir) servicios.AddControllersWithViews(o =>
        {
            o.Conventions.Add(new PoliticasAcademicas());
        });
        return servicios;
    }
}

/// <summary>Asigna permisos en servidor sin alterar las rutas originales de los controladores.</summary>
internal sealed class PoliticasAcademicas : Microsoft.AspNetCore.Mvc.ApplicationModels.IApplicationModelConvention
{
    /// <summary>Asigna la política más específica a cada acción académica.</summary>
    public void Apply(Microsoft.AspNetCore.Mvc.ApplicationModels.ApplicationModel application)
    {
        foreach (var c in application.Controllers)
            foreach (var a in c.Actions)
            {
                if (c.ControllerName == "Home" && a.ActionName == "Error") continue;
                if (c.ControllerName is "Cuenta" or "Usuarios") continue;
                var politica = c.ControllerName == "Matricula" ? "ImportarMatricula" :
                    a.ActionName is "AprobarEquivalencia" or "RevisarAnalitica" ? "RevisarPlanteles" : "ConsultarAcademico";
                a.Filters.Add(new AuthorizeFilter(politica));
            }
    }
}

/// <summary>Canalización común del módulo.</summary>
public static class SeguridadApplicationBuilderExtensions
{
    /// <summary>Traduce la indisponibilidad de cuentas en 503 sin exponer excepciones ni secretos.</summary>
    public static IApplicationBuilder UseSeguridadAcademica(this IApplicationBuilder app)
    {
        app.Use(async (context, next) =>
        {
            if (context.User.Identity?.IsAuthenticated == true || context.Request.Cookies.ContainsKey("__Host-SAMMVS.Auth"))
                context.Response.Headers.CacheControl = "private, no-store";
            try { await next(); }
            catch (Exception ex) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested &&
                (ex is SeguridadNoDisponibleException || (ex is MongoException or TimeoutException &&
                (context.Request.Path.StartsWithSegments("/Cuenta") || context.Request.Path.StartsWithSegments("/Usuarios") ||
                 context.Request.Cookies.ContainsKey("__Host-SAMMVS.Auth")))))
            {
                context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("CU06")
                    .LogWarning("Servicio de cuentas no disponible ({Tipo}) {Solicitud}", ex.GetType().Name, context.TraceIdentifier);
                context.Response.Clear();
                context.Response.StatusCode = 503;
                context.Response.Headers.RetryAfter = "30";
                await context.Response.WriteAsync("Servicio de cuentas no disponible. Vuelve a intentarlo en 30 segundos.");
            }
        });
        return app.UseAuthentication().UseRateLimiter().UseAuthorization();
    }
}
