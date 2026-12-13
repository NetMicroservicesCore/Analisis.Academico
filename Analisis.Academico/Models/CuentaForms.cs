using System.ComponentModel.DataAnnotations;
using System.Text;
using Panorama.Domain.Seguridad;

namespace Analisis.Academico.Models;

/// <summary>Entrada común de autenticación. Los secretos se validan sin recortarlos.</summary>
public class LoginForm
{
    /// <summary>Nombre de acceso independiente del correo.</summary>
    [Required(ErrorMessage = "Escribe tu usuario."), RegularExpression(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{3,31}$", ErrorMessage = "Usa de 4 a 32 caracteres. Empieza con una letra o número y usa solo letras sin acentos, números, punto, guion o guion bajo.")]
    public string? Usuario { get; set; }

    /// <summary>Contraseña transitoria. No se refleja al volver a la vista.</summary>
    [Display(Name = "Contraseña"), Required(ErrorMessage = "Escribe tu contraseña."), DataType(DataType.Password)]
    public string? Clave { get; set; }

    /// <summary>Normaliza exclusivamente el identificador sin alterar la contraseña.</summary>
    public virtual void Normalizar()
    {
        Usuario = Usuario?.Trim();
    }
}

/// <summary>Campos de alta. Rol, estado e identificadores quedan fuera del enlace MVC.</summary>
public sealed class RegistroForm : LoginForm
{
    private const string Nombre = @"^(?=.*\p{L})[\p{L}\p{M} '\-’]+$";
    private const string ErrorNombre = "Usa letras, espacios, apóstrofo o guion.";

    /// <summary>Nombre personal para identificación administrativa.</summary>
    [Display(Name = "Nombre o nombres"), Required(ErrorMessage = "Escribe tu nombre."), StringLength(100, ErrorMessage = "Máximo 100 caracteres."), RegularExpression(Nombre, ErrorMessage = ErrorNombre)]
    public string? Nombres { get; set; }
    /// <summary>Primer apellido obligatorio.</summary>
    [Display(Name = "Primer apellido"), Required(ErrorMessage = "Escribe tu primer apellido."), StringLength(80, ErrorMessage = "Máximo 80 caracteres."), RegularExpression(Nombre, ErrorMessage = ErrorNombre)]
    public string? PrimerApellido { get; set; }
    /// <summary>Segundo apellido opcional.</summary>
    [Display(Name = "Segundo apellido (opcional)"), StringLength(80, ErrorMessage = "Máximo 80 caracteres."), RegularExpression(Nombre, ErrorMessage = ErrorNombre)]
    public string? SegundoApellido { get; set; }
    /// <summary>Dirección institucional que debe verificarse antes de la aprobación.</summary>
    [Display(Name = "Correo institucional"), Required(ErrorMessage = "Escribe tu correo institucional."), EmailAddress(ErrorMessage = "Escribe una dirección válida."), StringLength(254, ErrorMessage = "Máximo 254 caracteres.")]
    public string? Correo { get; set; }
    /// <summary>Comparación exacta en memoria.</summary>
    [Display(Name = "Confirmar contraseña"), Required(ErrorMessage = "Confirma tu contraseña."), DataType(DataType.Password), Compare(nameof(Clave), ErrorMessage = "Las contraseñas no coinciden.")]
    public string? Confirmacion { get; set; }
    /// <summary>Archivo enviado únicamente en la solicitud actual.</summary>
    public IFormFile? Foto { get; set; }

    /// <summary>Conserva los nombres en NFC y las direcciones sin espacios periféricos.</summary>
    public override void Normalizar()
    {
        base.Normalizar();
        Nombres = Nombres?.Trim().Normalize();
        PrimerApellido = PrimerApellido?.Trim().Normalize();
        SegundoApellido = string.IsNullOrWhiteSpace(SegundoApellido) ? null : SegundoApellido.Trim().Normalize();
        Correo = Correo?.Trim();
    }
}

/// <summary>Datos mínimos paginados para aprobar o suspender una cuenta.</summary>
public record ListaUsuarios(CuentaUsuario[] Filas, int Pagina, EstadoCuenta Estado);
