using Panorama.Application;
using System.Diagnostics;
using Analisis.Academico.Models;
using Microsoft.AspNetCore.Mvc;

namespace Analisis.Academico.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        public IActionResult Index([FromServices] IFuentePanorama fuente, [FromServices] ConsultarPanorama consulta,
            string? programa, string? periodo)
        {
            programa ??= fuente.Programas[0].Id;
            periodo ??= fuente.Periodos[0].Id;
            if (!fuente.Programas.Any(p => p.Id == programa) || !fuente.Periodos.Any(p => p.Id == periodo))
            {
                return BadRequest("Programa o cuatrimestre desconocido.");
            }

            try
            {
                var informe = consulta.Ejecutar(programa, periodo);
                return View(new PanoramaViewModel(programa, periodo, fuente.Programas, fuente.Periodos, informe, false));
            }
            catch (Exception error) when (error is IOException or InvalidDataException)
            {
                _logger.LogError(error, "No se pudo leer la fuente del panorama académico.");
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return View(new PanoramaViewModel(programa, periodo, fuente.Programas, fuente.Periodos, null, true));
            }
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
