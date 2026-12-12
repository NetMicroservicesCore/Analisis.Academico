using Analisis.Academico.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Panorama.Application.Bachilleratos;

namespace Analisis.Academico.Controllers;

public class BahilleratosManagerController(IConsultaBachilleratos consulta, IMemoryCache cache, ILogger<BahilleratosManagerController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Manager(string? periodo, string? carrera, string? plantel, int pagina = 1, CancellationToken ct = default)
    {
        try
        {
            if (carrera != null && !CarrerasManager.Permitidas.Contains(carrera)) return BadRequest("Carrera fuera del alcance de Manager.");
            var periodos = await consulta.PeriodosAsync(ct);
            periodo ??= periodos.FirstOrDefault();
            var resultado = periodo != null && periodos.Contains(periodo)
                ? await cache.GetOrCreateAsync(("bachilleratos", periodo, carrera), async entrada =>
                {
                    entrada.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
                    return await consulta.ConsultarAsync(periodo, ct, carrera);
                }) : null;
            resultado ??= new ResultadoPlanteles([], 0);
            var seleccion = resultado.Planteles.FirstOrDefault(p => p.Id == plantel);
            var ranking = resultado.Planteles.Where(p => p.Estudiantes > 0).ToArray();
            var visibles = ranking.Where(p => seleccion == null || p.Id == seleccion.Id).ToArray();
            int total = visibles.Length;
            int tamano = ManagerViewModel.TamanoPagina;
            pagina = Math.Clamp(pagina, 1, Math.Max(1, (total + tamano - 1) / tamano));
            return View(new ManagerViewModel(periodo, periodos, visibles.Skip((pagina - 1) * tamano)
                .Take(tamano).ToArray(), total, seleccion == null ? resultado.Excluidos : seleccion.Total - seleccion.Estudiantes, pagina)
            {
                Carrera = carrera, Seleccion = seleccion, Opciones = resultado.Planteles.OrderBy(p => p.Escuela).ThenBy(p => p.Ubicacion).ToArray(),
                Mayor = ranking.FirstOrDefault()?.Media, Menor = ranking.LastOrDefault()?.Media
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning("Consulta de bachilleratos no disponible ({Tipo})", ex.GetType().Name);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View(new ManagerViewModel(periodo, [], [], 0, 0, 1, true));
        }
    }
}
