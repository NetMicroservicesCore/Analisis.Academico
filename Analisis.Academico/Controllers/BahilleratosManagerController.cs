using Analisis.Academico.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Panorama.Application.Bachilleratos;
using System.Security.Cryptography;
using System.Text;
using Panorama.Application.Estudio;

namespace Analisis.Academico.Controllers;

public partial class BahilleratosManagerController(IConsultaBachilleratos consulta, IMemoryCache cache,
    ILogger<BahilleratosManagerController> logger, ConsultarRanking ranking, IConfiguration configuracion,
    ConsultarEstudioAcademico estudio, ConsultarAnalitica analisis, IExportadorAnalitica exportador) : Controller
{
    /// <summary>Presenta los agregados de CU-04 sin exponer expedientes ni detalles de conexión.</summary>
    /// <param name="periodo">Periodo institucional o el último disponible si se omite.</param>
    /// <param name="ct">Cancela la consulta y los modelos si se interrumpe la petición.</param>
    /// <returns>Vista estudio, HTTP 400 para periodos ajenos o 503 con reintento ante fallo de consulta.</returns>
    [HttpGet]
    public async Task<IActionResult> EstudioAcademico(string? periodo, CancellationToken ct = default)
    {
        try
        {
            var resultado = await estudio.EjecutarAsync(periodo, ct);
            return View("estudio", EstudioAcademicoViewModel.Crear(resultado));
        }
        catch (PeriodoEstudioInvalidoException)
        {
            //retornamos un mensaje de error en la peticion
            return BadRequest("Periodo fuera del catálogo del estudio.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning("Estudio académico no disponible ({Tipo})", ex.GetType().Name);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("estudio", new EstudioAcademicoViewModel(periodo, [], "", null, true));
        }
    }

    /// <summary>Oculta controles de escritura a perfiles de lectura cuando la protección académica está activa.</summary>
    private string? ClaveRevision => (!configuracion.GetValue<bool>("Seguridad:ExigirAcceso") ||
        User.IsInRole("Administrador") || User.IsInRole("Revisor")) &&
        configuracion["Ranking:ClaveRevision"] is { Length: >= 24 } clave ? clave : null;

    /// <summary>Valida la clave de revisión de CU-03 y CU-05 sin registrar su valor. Sin configuración no se permiten cambios.</summary>
    private bool PuedeRevisar(string? clave) => ClaveRevision is string secreto && !string.IsNullOrEmpty(clave) &&
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(clave)),
            SHA256.HashData(Encoding.UTF8.GetBytes(secreto)));

    [HttpGet]
    public async Task<IActionResult> rankin(string? periodo, string? carrera, string? plantel, int pagina = 1,
        int? paginaEquivalencias = null, CancellationToken ct = default)
    {
        try
        {
            var informe = await ranking.EjecutarAsync(periodo, carrera, ct);
            return View("rankin", new RankinViewModel(informe, plantel, pagina, ClaveRevision != null, paginaEquivalencias));
        }
        catch (FiltroRankingInvalidoException)
        {
            //en caso de ocurrir una    excepción de filtro inválido, retornamos un mensaje de error en la petición
            return BadRequest("Periodo o carrera fuera del catálogo de Ranking.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            ///se registra la excepción y se retorna un código de estado 503 indicando que el servicio no está disponible
            logger.LogWarning("Ranking no disponible ({Tipo})", ex.GetType().Name);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("rankin", new RankinViewModel(periodo, carrera, plantel, pagina, paginaEquivalencias));
        }
    }

    /// <summary>Aprueba la variante de Ranking con control de versión y redirige a la página revisada.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AprobarEquivalencia([FromForm] string periodo, [FromForm] string? carrera,
        [FromForm] int version, [FromForm] string origen, [FromForm] string nombre, [FromForm] string clave,
        [FromForm] int? paginaEquivalencias, CancellationToken ct)
    {
        if (!PuedeRevisar(clave))
            return StatusCode(StatusCodes.Status403Forbidden, "Revisión no autorizada. Vuelve al ranking y verifica la clave.");
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(nombre) || string.IsNullOrWhiteSpace(periodo))
            return BadRequest("Faltan datos para la revisión.");
        try
        {
            if (!await ranking.AprobarAsync(periodo, carrera, version, origen, nombre, ct))
                return Conflict("La revisión cambió. Actualiza el ranking antes de confirmar.");
            return RedirectToAction(nameof(rankin), "BahilleratosManager",
                new { periodo, carrera, plantel = origen, paginaEquivalencias }, "equivalencias");
        }
        catch (FiltroRankingInvalidoException)
        {
            //en caso de ocurrir una excepción de filtro inválido, retornamos un mensaje de error en la petición
            return BadRequest("Equivalencia o filtro inválido.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning("Revisión no disponible ({Tipo})", ex.GetType().Name);
            return StatusCode(503, "No se pudo confirmar la revisión. Actualiza el ranking.");
        }
    }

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
