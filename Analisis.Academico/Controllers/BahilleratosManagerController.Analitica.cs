using Analisis.Academico.Models;
using Microsoft.AspNetCore.Mvc;
using Panorama.Application.Bachilleratos;

namespace Analisis.Academico.Controllers;

/// <summary>Acciones MVC de CU-05 en el controlador compartido de Bachilleratos.</summary>
public partial class BahilleratosManagerController
{
    /// <summary>Consulta el periodo solicitado o el más reciente. La carrera es opcional y solo se pagina el detalle de variantes.</summary>
    /// <returns>La vista analitica, HTTP 400 ante filtros inválidos o 503 con reintento. Propaga la cancelación.</returns>
    [HttpGet]
    public async Task<IActionResult> analitica(string? periodo, string? carrera, CancellationToken ct = default, int? paginaEquivalencias = null)
    {
        try
        {
            var informe = await analisis.EjecutarAsync(periodo, carrera, ct);
            return View("analitica", AnaliticaViewModel.Crear(informe, paginaEquivalencias, ClaveRevision != null));
        }
        catch (FiltroRankingInvalidoException) { return BadRequest("Periodo o carrera fuera del catálogo de analítica."); }
        catch (Exception e) when (e is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning("Analítica no disponible ({Tipo})", e.GetType().Name);
            Response.StatusCode = 503;
            return View("analitica", new AnaliticaViewModel(periodo, carrera, null, paginaEquivalencias ?? 1, 0, 0, false, false));
        }
    }

    /// <summary>Genera el XLSX completo del periodo y la carrera. Una versión distinta de la vista requiere actualizar (409).</summary>
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DescargarAnalitica(string? periodo, string? carrera, int? version, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Parámetros de descarga inválidos.");
        try
        {
            var informe = await analisis.EjecutarAsync(periodo, carrera, ct);
            if (informe.Periodo == null) return NotFound("Sin periodo para descargar.");
            if (version.HasValue && informe.Version != version) return Conflict("Las equivalencias cambiaron. Actualiza la analítica antes de descargar.");
            string alcance = carrera == null ? "Todas" : carrera.Replace(' ', '-');
            return File(exportador.GenerarTabla(informe, ct), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Analitica-bachilleratos-{informe.Periodo}-{alcance}.xlsx");
        }
        catch (FiltroRankingInvalidoException) { return BadRequest("Filtros de descarga inválidos."); }
        catch (Exception e) when (e is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning("Descarga de analítica no disponible ({Tipo})", e.GetType().Name);
            return StatusCode(503, "No se pudo generar la tabla. Vuelve a intentarlo.");
        }
    }

    /// <summary>Confirma nombre y alias para el periodo con antifalsificación, clave y versión. Conserva filtro y página al volver.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RevisarAnalitica([FromForm] RevisionAnaliticaForm datos, CancellationToken ct)
    {
        if (!PuedeRevisar(datos.Clave)) return StatusCode(403, "Revisión no autorizada.");
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(datos.Periodo) || string.IsNullOrWhiteSpace(datos.Nombre))
            return BadRequest("Completa los datos de revisión.");
        try
        {
            if (!await analisis.ConfirmarEquivalenciaAsync(datos.Periodo, datos.Carrera, datos.Version, datos.Origen, datos.Nombre, datos.Alias, ct))
                return Conflict("La versión cambió. Actualiza la analítica antes de confirmar.");
            return RedirectToAction(nameof(analitica), "BahilleratosManager",
                new { periodo = datos.Periodo, carrera = datos.Carrera, paginaEquivalencias = datos.Pagina }, "equivalencias");
        }
        catch (FiltroRankingInvalidoException) { return BadRequest("Revisa el nombre, el alias y la variante seleccionada."); }
        catch (Exception e) when (e is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning("Revisión de analítica no disponible ({Tipo})", e.GetType().Name);
            return StatusCode(503, "No se pudo confirmar la revisión. Actualiza la consulta.");
        }
    }
}
