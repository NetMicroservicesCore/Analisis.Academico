using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using Analisis.Academico.Models;
using Analisis.Academico.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Panorama.Application.Seguridad;

namespace Analisis.Academico.Controllers;

/// <summary>Formularios MVC de CU-06, sin acceso directo al driver de MongoDB.</summary>
[Authorize, AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CuentaController(OpcionesSeguridad opciones, TimeProvider reloj,
    SeguridadUsuarios? servicio = null, IRepositorioUsuarios? repo = null) : Controller
{
    private const string Rechazo = "No pudimos iniciar sesión. Revisa tus datos. Si alcanzaste 5 intentos fallidos, espera 10 minutos desde el quinto fallo.";
    private const string NoDisponible = "El servicio de cuentas aún no está configurado. Puedes volver al inicio.";
    private static readonly HashSet<string> Comunes = new(StringComparer.OrdinalIgnoreCase)
    {
        "123456789012345","1234567890123456","12345678901234567890","passwordpassword","password12345678",
        "contraseñacontraseña","qwertyuiopasdfgh","qwertyuiopasdfghjkl","administrador123","iloveyouiloveyou",
        "changemechangeme","correct horse battery staple","thisisapassword","letmeinletmeinletmein"
    };

    /// <summary>Exige un formulario válido tras normalizar campos no secretos y descarta valores sensibles de ModelState.</summary>
    private void Validar(LoginForm datos)
    {
        bool errorEnlace = ModelState.Values.Any(v => v.Errors.Any(e => e.Exception != null));
        datos.Normalizar();
        ModelState.Clear();
        TryValidateModel(datos);
        if (errorEnlace) ModelState.AddModelError("", "Comprueba los campos del formulario.");
        if (datos.Clave?.Length > 256 || datos.Clave?.EnumerateRunes().Count() > 128)
            ModelState.AddModelError("Clave", "Máximo 128 caracteres.");
        if (datos is RegistroForm alta)
        {
            if (alta.Clave is { Length: > 0 and <= 256 } clave && (clave.EnumerateRunes().Count() < 15 || Comunes.Contains(clave.Trim()) ||
                clave.Distinct().Count() == 1 || clave.Equals(alta.Usuario, StringComparison.OrdinalIgnoreCase)))
                ModelState.AddModelError("Clave", "Usa una frase de al menos 15 caracteres que no sea común.");
            if (!string.IsNullOrEmpty(alta.Correo) && !CorreoPermitido(alta.Correo))
                ModelState.AddModelError("Correo", "Utiliza tu correo institucional autorizado.");
            if (alta.Foto is { Length: 0 or > 2097152 }) ModelState.AddModelError("Foto", "La foto debe tener contenido y pesar hasta 2 MiB.");
        }
    }

    /// <summary>Valida la dirección simple y su dominio exacto antes de cualquier envío.</summary>
    private bool CorreoPermitido(string correo) => correo.Length <= 254 && !correo.Any(char.IsControl) &&
        MailAddress.TryCreate(correo, out var mail) && mail.Address == correo &&
        (opciones.Dominios.Length == 0 || opciones.Dominios.Contains(mail.Host, StringComparer.OrdinalIgnoreCase));

    /// <summary>Elimina contraseñas y archivos antes de devolver el formulario.</summary>
    private IActionResult Formulario(LoginForm datos, bool indisponible = false)
    {
        datos.Clave = null;
        if (datos is RegistroForm alta) { alta.Confirmacion = null; alta.Foto = null; }
        if (indisponible)
        {
            Response.StatusCode = 503;
            ModelState.AddModelError("", NoDisponible);
        }
        return View(datos);
    }

    /// <summary>Muestra el registro incluso en modo de evaluación, indicando su disponibilidad.</summary>
    [HttpGet, AllowAnonymous]
    public IActionResult Registro() => View(new RegistroForm());

    /// <summary>Solicita una cuenta pendiente sin revelar duplicados ni aceptar roles desde el cliente.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("registro"), RequestSizeLimit(3145728)]
    public async Task<IActionResult> Registro([FromForm] RegistroForm datos, CancellationToken ct)
    {
        Validar(datos);
        if (!ModelState.IsValid) return Formulario(datos);
        if (!opciones.AltaHabilitada || servicio == null) return Formulario(datos, true);
        try
        {
            await using var archivo = datos.Foto?.OpenReadStream();
            await servicio.RegistrarAsync(datos.Usuario!, datos.Correo!, datos.Nombres!, datos.PrimerApellido!, datos.SegundoApellido,
                datos.Clave!, archivo, datos.Foto?.FileName ?? "", datos.Foto?.ContentType ?? "", ct);
            return RedirectToAction(nameof(SolicitudRecibida));
        }
        catch (FotoInvalidaException)
        {
            ModelState.AddModelError("Foto", "Selecciona una foto JPEG o PNG válida, sin animación, de hasta 4096 px por lado y 12 megapíxeles.");
            return Formulario(datos);
        }
    }

    /// <summary>Confirma sin identificar al titular.</summary>
    [HttpGet, AllowAnonymous]
    public IActionResult SolicitudRecibida() => View();

    /// <summary>Encola un nuevo enlace para una cuenta pendiente sin revelar su existencia.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("reenvio")]
    public async Task<IActionResult> ReenviarVerificacion([FromForm] string? correo, CancellationToken ct)
    {
        if (!opciones.AltaHabilitada || repo == null) return StatusCode(503, NoDisponible);
        if (correo != null && CorreoPermitido(correo.Trim())) await repo.ReenviarAsync(correo.Trim().ToUpperInvariant(), ct);
        return RedirectToAction(nameof(SolicitudRecibida));
    }

    /// <summary>Solicita confirmación explícita. Abrir el vínculo no consume la verificación.</summary>
    [HttpGet, AllowAnonymous]
    public IActionResult Verificar(string? token)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        ViewData["Token"] = token?.Length <= 2048 ? token : null;
        return View();
    }

    /// <summary>Consume un vínculo vigente y redirige sin conservar el token en la URL final.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("reenvio")]
    public async Task<IActionResult> Verificar([FromForm] string? token, CancellationToken ct)
    {
        if (servicio == null) return StatusCode(503, NoDisponible);
        TempData["Resultado"] = token != null && await servicio.VerificarAsync(token, ct) ?
            "Correo verificado. La cuenta queda pendiente de aprobación." : "El enlace venció, ya fue utilizado o no es válido.";
        return RedirectToAction(nameof(SolicitudRecibida));
    }

    /// <summary>Presenta el acceso voluntario y conserva únicamente un retorno local.</summary>
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        // No se puede usar TempData para el retorno porque el usuario aún no está autenticado.
        ViewData["Retorno"] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
        return View(new LoginForm());
    }

    /// <summary>Emite una cookie temporal solo después de confirmar el intento en Atlas.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("login"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Login([FromForm] LoginForm datos, [FromForm] string? returnUrl, CancellationToken ct)
    {
        ViewData["Retorno"] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
        Validar(datos);
        if (!ModelState.IsValid) return Formulario(datos);
        if (servicio == null) return Formulario(datos, true);
        var cuenta = await servicio.AutenticarAsync(datos.Usuario!, datos.Clave!, ct);
        if (cuenta == null)
        {
            ModelState.AddModelError("", Rechazo);
            return Formulario(datos);
        }
        var claims = new Claim[]
        {
            new(ClaimTypes.NameIdentifier,cuenta.Id),new(ClaimTypes.Name,cuenta.Usuario),new(ClaimTypes.Role,cuenta.Rol.ToString()),
            new("version",cuenta.Seguridad.ToString(CultureInfo.InvariantCulture)),
            new("inicio",reloj.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
        };
        var identidad = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identidad), new AuthenticationProperties { IsPersistent = false });
        Response.Cookies.Delete("SAMMVS.Carga");
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
    }

    /// <summary>Cierra la cookie y elimina la referencia local al lote de matrícula.</summary>
    [HttpPost]
    public async Task<IActionResult> Salir(CancellationToken ct)
    {
        await HttpContext.SignOutAsync();
        Response.Cookies.Delete("SAMMVS.Carga");
        if (repo != null) await repo.AuditarAsync(User.FindFirstValue(ClaimTypes.NameIdentifier), "Salida", ct);
        return RedirectToAction(nameof(Login));
    }

    /// <summary>Entrega únicamente la foto del titular autenticado.</summary>
    [HttpGet]
    public async Task<IActionResult> Foto(CancellationToken ct)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        var datos = repo == null ? null : await repo.FotoAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
        ///response.Headers.CacheControl = "no-store, no-cache, must-revalidate, proxy-revalidate";
        return datos == null ? NoContent() : File(datos, "image/jpeg");
    }

    /// <summary>Indica falta de permisos sin exponer detalles internos.</summary>
    [AllowAnonymous, HttpGet]
    public IActionResult AccesoDenegado() => StatusCode(403, "Acceso denegado.");
}
