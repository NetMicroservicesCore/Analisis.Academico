using System.Security.Cryptography;
using Analisis.Academico.Services;
using Microsoft.AspNetCore.Mvc;
using Panorama.Application.Matricula;

namespace Analisis.Academico.Controllers;

[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MatriculaController(ConfiguracionCarga config, AlmacenCarga almacen, IImportadorMatricula importador,
    ILogger<MatriculaController> log) : Controller
{
    public const long MaxBytes = 16 * 1024 * 1024;
    private string Carpeta
    {
        get
        {
            const string cookie = "SAMMVS.Carga";
            if (!Guid.TryParseExact(Request.Cookies[cookie], "N", out var sesion))
            {
                sesion = Guid.NewGuid();
                Response.Cookies.Append(cookie, sesion.ToString("N"), new CookieOptions
                {
                    HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict,
                    IsEssential = true, Path = Request.PathBase.HasValue ? Request.PathBase.Value : "/"
                });
            }
            // Aislar lotes por titular sin alterar las sesiones anónimas del modo de evaluación.
            if (User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value is string titular)
            {
                var clave = System.Text.Encoding.UTF8.GetBytes($"{sesion:N}:{titular}");
                sesion = new Guid(SHA256.HashData(clave).AsSpan(0, 16));
            }
            return almacen.Carpeta(sesion);
        }
    }
    private IActionResult Pantalla(Lote? lote)
    {
        ViewBag.Periodos = config.Periodos;
        return View("Index", lote);
    }
    [HttpGet]
    public IActionResult Index() => Pantalla(almacen.Leer(Carpeta));

    [HttpGet]
    public IActionResult DescargarIncidencias(string id)
    {
        var lote = almacen.Leer(Carpeta);
        if (lote?.Id != id || lote?.Informe is not { Incidencias.Count: > 0 } informe)
            return NotFound();
        return File(Analisis.Academico.Models.FilaIncidencia.Exportar(informe.Incidencias),
            "text/csv; charset=utf-8", $"incidencias-{lote.Id}.csv");
    }

    [HttpPost]
    [RequestSizeLimit(MaxBytes + 1024 * 1024)]
    public async Task<IActionResult> Recibir(IFormFile? archivo, string periodo, CancellationToken ct)
    {
        // MVC binds the complete multipart form before this action is invoked.
        if (archivo == null || archivo.Length < 1 || archivo.Length > MaxBytes ||
            !".xlsx".Equals(Path.GetExtension(archivo.FileName), StringComparison.OrdinalIgnoreCase) || !config.Periodos.Contains(periodo))
            return BadRequest("Seleccione un periodo permitido y un libro XLSX de hasta 16 MiB.");
        var dir = Carpeta;
        using var guard = IntentarBloqueo(dir);
        if (guard == null) return Conflict("Hay otra operación en curso.");
        if (almacen.Leer(dir)?.Estado == "Confirmando") return Conflict("Consulte el resultado del guardado anterior.");
        AlmacenCarga.Limpiar(dir);
        string id = Guid.NewGuid().ToString("N");
        string path = AlmacenCarga.Archivo(dir, id);
        try
        {
            await using (var destino = new FileStream(path + ".part", FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await archivo.CopyToAsync(destino, ct);
                if (destino.Length != archivo.Length) throw new InvalidDataException();
            }
            ct.ThrowIfCancellationRequested();
            System.IO.File.Move(path + ".part", path);
            await using var completo = System.IO.File.OpenRead(path);
            string hash = Convert.ToHexString(await SHA256.HashDataAsync(completo, ct));
            var lote = new Lote(id, periodo, hash, DateTime.UtcNow.AddHours(config.HorasRetencion), "Recibido");
            AlmacenCarga.Salvar(dir, lote);
            return RedirectToAction(nameof(Index));
        }
        catch
        {
            AlmacenCarga.Limpiar(dir);
            throw;
        }
    }

    [HttpPost]
    public Task<IActionResult> Validar(string id, CancellationToken ct) => Procesar(id, false, ct);
    [HttpPost]
    public Task<IActionResult> Confirmar(string id, CancellationToken ct) => Procesar(id, true, ct);
    [HttpPost]
    public IActionResult Cancelar(string id)
    {
        var dir = Carpeta;
        using var guard = IntentarBloqueo(dir);
        if (guard == null) return Conflict("Operación en curso.");
        var lote = almacen.Leer(dir);
        if (lote == null || lote.Id != id) return NotFound();
        if (lote.Estado == "Confirmando") return Conflict("Hay un guardado pendiente de conciliación.");
        AlmacenCarga.Limpiar(dir);
        return RedirectToAction(nameof(Index));
    }
    private FileStream? IntentarBloqueo(string dir)
    {
        try { return almacen.Bloquear(dir); }
        catch (IOException) { return null; }
    }
    private async Task<IActionResult> Procesar(string id, bool confirmar, CancellationToken ct)
    {
        var dir = Carpeta;
        using var guard = IntentarBloqueo(dir);
        if (guard == null) return Conflict("Ya existe una operación en curso. Consulte el lote.");
        var lote = almacen.Leer(dir);
        if (lote == null || lote.Id != id) return NotFound();
        if (confirmar && lote.Estado == "Guardado") return RedirectToAction(nameof(Index));
        if (confirmar && (lote.Estado is not ("Listo" or "Confirmando") || lote.Informe?.Firma == null) ||
            !confirmar && lote.Estado is not ("Recibido" or "Validando")) return Conflict("El estado del lote no permite esta operación.");
        string path = AlmacenCarga.Archivo(dir, id);
        lote = lote with { Estado = confirmar ? "Confirmando" : "Validando", Nota = null };
        AlmacenCarga.Salvar(dir, lote);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, confirmar ? CancellationToken.None : ct);
        try
        {
            var resultado = await importador.ProcesarAsync(path, new(id, "Anónimo", lote.Periodo, lote.Huella), confirmar ? lote.Informe!.Firma : null, limite.Token);
            var estado = resultado.FolioGuardado != null ? "Guardado" : !resultado.Apto ? "Requiere corrección" : resultado.Firma != null ? "Listo" : "Recibido";
            AlmacenCarga.Salvar(dir, lote with { Estado = estado, Informe = resultado, Actualizado = DateTime.UtcNow });
            if (estado is "Guardado" or "Requiere corrección") System.IO.File.Delete(path);
            log.LogInformation("Matrícula {Folio} {Estado}: {Filas} filas", id, estado, resultado.Leidas);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.LogWarning("Matrícula {Folio}: {Tipo} durante {Estado}", id, ex.GetType().Name, lote.Estado);
            var nota = confirmar ? "Resultado por conciliar. Reintente la confirmación con el mismo folio." :
                "No se completó la validación. Revise la configuración y disponibilidad del destino y reintente.";
            AlmacenCarga.Salvar(dir, lote with { Estado = confirmar ? "Confirmando" : "Recibido", Nota = nota });
        }
        return RedirectToAction(nameof(Index));
    }
}
