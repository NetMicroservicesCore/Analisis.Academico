using System.Text.Json;
using Panorama.Application.Matricula;

namespace Analisis.Academico.Services;

public record Lote(string Id, string Periodo, string Huella, DateTime Vence, string Estado, InformeCarga? Informe = null, string? Nota = null, DateTime? Actualizado = null);
public sealed class AlmacenCarga(ConfiguracionCarga config) : BackgroundService
{
    private string Raiz => string.IsNullOrWhiteSpace(config.DirectorioTemporal)
        ? Path.Combine(Path.GetTempPath(), "sammvs-importacion") : Path.GetFullPath(config.DirectorioTemporal);
    public string Carpeta(Guid sesion) => Path.Combine(Raiz, sesion.ToString("N"));
    public FileStream Bloquear(string dir)
    {
        Directory.CreateDirectory(dir);
        return new FileStream(Path.Combine(dir, "operacion.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    public Lote? Leer(string dir)
    {
        var path = Path.Combine(dir, "lote.json");
        if (!File.Exists(path)) return null;
        using var entrada = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var lote = JsonSerializer.Deserialize<Lote>(entrada);
        return lote?.Vence > DateTime.UtcNow ? lote : null;
    }
    public static void Salvar(string dir, Lote lote)
    {
        var path = Path.Combine(dir, "lote.json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(lote));
        File.Move(path + ".tmp", path, true);
    }
    public static string Archivo(string dir, string id) => Path.Combine(dir, id + ".xlsx");
    public static void Limpiar(string dir)
    {
        foreach (var p in Directory.EnumerateFiles(dir).Where(p => Path.GetFileName(p) != "operacion.lock")) File.Delete(p);
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var reloj = new PeriodicTimer(TimeSpan.FromMinutes(10));
        while (await reloj.WaitForNextTickAsync(stoppingToken))
        {
            if (!Directory.Exists(Raiz)) continue;
            foreach (var dir in Directory.EnumerateDirectories(Raiz))
            {
                try
                {
                    using var guard = Bloquear(dir);
                    if (Leer(dir) == null) Limpiar(dir);
                }
                catch (IOException) { /* Otra réplica está procesando el lote. */ }
            }
        }
    }
}
