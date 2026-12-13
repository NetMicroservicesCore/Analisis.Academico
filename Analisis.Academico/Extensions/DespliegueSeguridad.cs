using Panorama.Infrastructure.Seguridad;
using MongoDB.Driver;

namespace Analisis.Academico.Extensions;

/// <summary>Comandos de mantenimiento de seguridad disponibles exclusivamente desde la consola.</summary>
internal static class DespliegueSeguridad
{
    /// <summary>Promueve por ID una cuenta pendiente con correo confirmado si no existe otro administrador.</summary>
    internal static async Task AdministradorAsync(IServiceProvider servicios)
    {
        using var scope = servicios.CreateScope();
        var repo = scope.ServiceProvider.GetService<Panorama.Application.Seguridad.IRepositorioUsuarios>();
        string id = Environment.GetEnvironmentVariable("SAMMVS_ADMIN_ID") ?? "";
        using var plazo = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            if (repo != null && await repo.LeerAsync(id, plazo.Token) is { Verificado: not null } cuenta &&
                await repo.ResolverAsync(null, id, cuenta.Version, Panorama.Domain.Seguridad.Rol.Administrador, plazo.Token))
            {
                Console.WriteLine("Administrador inicial habilitado.");
                return;
            }
        }
        catch (Exception e) { Console.Error.WriteLine(e.GetType().Name); }
        Console.Error.WriteLine("Alta inicial rechazada. Comprueba la configuración, el ID verificado y los administradores existentes.");
        Environment.ExitCode = 1;
    }

    /// <summary>Aplica el esquema en la base exclusiva con credenciales de despliegue y verifica una segunda ejecución.</summary>
    internal static async Task MigrarAsync(IConfiguration configuration)
    {
        try
        {
            var uri = configuration.GetConnectionString("DespliegueSeguridad") ?? throw new InvalidOperationException();
            var cliente = new MongoClient(uri);
            if (!cliente.Settings.UseTls || cliente.Settings.AllowInsecureTls) throw new InvalidOperationException();
            var db = cliente.GetDatabase("sammvs_seguridad");
            using var plazo = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            await Seguridad001.AplicarAsync(db, plazo.Token);
            await Seguridad001.AplicarAsync(db, plazo.Token);
            Console.WriteLine("Seguridad_001 verificada en sammvs_seguridad.");
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Fallo en Seguridad_001 ({e.GetType().Name}, código {(e as MongoCommandException)?.Code}).");
            Environment.ExitCode = 1;
        }
    }
}
