using Analisis.Academico.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Panorama.Application.Seguridad;
using Panorama.Domain.Seguridad;
using System.Security.Claims;

namespace Analisis.Academico.Controllers;

/// <summary>Operaciones administrativas restringidas, independientes del modo de acceso académico.</summary>
[Authorize(Policy = "AdministrarUsuarios"), AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UsuariosController(IRepositorioUsuarios repo) : Controller
{
    /// <summary>Consulta solicitudes pendientes o titulares activos en páginas de diez.</summary>
    [HttpGet]
    public async Task<IActionResult> Pendientes(CancellationToken ct, int pagina = 1, EstadoCuenta estado = EstadoCuenta.Pendiente)
    {
        if (!ModelState.IsValid || pagina is < 1 or > 1000000 || estado is not (EstadoCuenta.Activa or EstadoCuenta.Pendiente)) return BadRequest();
        return View(new ListaUsuarios(await repo.ListarAsync(estado, pagina, ct), pagina, estado));
    }

    /// <summary>Activa una cuenta verificada y le asigna un rol permitido.</summary>
    [HttpPost]
    public Task<IActionResult> Aprobar(string id, long? version, Rol? rol, bool confirmar, CancellationToken ct) =>
        rol.HasValue && Enum.IsDefined(rol.Value) ? ResolverAsync(id, version, rol, confirmar, ct) : Task.FromResult<IActionResult>(BadRequest());

    /// <summary>Suspende una cuenta sin poder dejar al sistema sin administrador.</summary>
    [HttpPost]
    public Task<IActionResult> Suspender(string id, long? version, bool confirmar, CancellationToken ct) =>
        ResolverAsync(id, version, null, confirmar, ct);

    /// <summary>Exige confirmación y versión además de las políticas y antifalsificación.</summary>
    private async Task<IActionResult> ResolverAsync(string id, long? version, Rol? rol, bool confirmar, CancellationToken ct)
    {
        if (!ModelState.IsValid || !confirmar || version is null or < 0 || User.FindFirstValue(ClaimTypes.NameIdentifier) is not string actor)
            return BadRequest("Confirma la operación y proporciona una versión válida.");
        if (!await repo.ResolverAsync(actor, id, version.Value, rol, ct))
            return Conflict("La cuenta cambió, falta verificar el correo o es el último administrador. Actualiza la lista.");
        return RedirectToAction(nameof(Pendientes), new { estado = rol.HasValue ? EstadoCuenta.Pendiente : EstadoCuenta.Activa });
    }
}
