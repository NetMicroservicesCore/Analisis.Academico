using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Panorama.Application.Seguridad;

namespace Panorama.Infrastructure.Seguridad;

/// <summary>Configuración externa del remitente SMTP con TLS obligatorio.</summary>
public sealed class ConfiguracionCorreo
{
    /// <summary>Servidor institucional.</summary>
    public string Host { get; set; } = "";
    /// <summary>Puerto STARTTLS o TLS implícito en 465.</summary>
    public int Puerto { get; set; } = 587;
    /// <summary>Cuenta técnica del proveedor.</summary>
    public string Usuario { get; set; } = "";
    /// <summary>Secreto suministrado por el entorno.</summary>
    public string Clave { get; set; } = "";
    /// <summary>Remitente institucional autorizado.</summary>
    public string Remitente { get; set; } = "";
    /// <summary>Comprueba parámetros antes de reservar avisos.</summary>
    public bool Configurado => Puerto is > 0 and <= 65535 && MailboxAddress.TryParse(Remitente, out _) &&
        !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(Usuario) && !string.IsNullOrWhiteSpace(Clave);
}

/// <summary>Envía texto plano por SMTP autenticado y cifrado.</summary>
public sealed class CorreoSeguro(ConfiguracionCorreo opciones) : IEmisorCorreo
{
    /// <inheritdoc/>
    public async Task EnviarAsync(string correo, string asunto, string mensaje, string id, CancellationToken ct)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromSeconds(40));
        using var carta = new MimeMessage();
        carta.From.Add(MailboxAddress.Parse(opciones.Remitente));
        carta.To.Add(MailboxAddress.Parse(correo));
        carta.MessageId = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id))) + "@" + opciones.Remitente.Split('@').Last();
        carta.Subject = asunto;
        carta.Body = new TextPart("plain") { Text = mensaje };
        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(opciones.Host, opciones.Puerto, opciones.Puerto == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, limite.Token);
        await smtp.AuthenticateAsync(opciones.Usuario, opciones.Clave, limite.Token);
        await smtp.SendAsync(carta, limite.Token);
        await smtp.DisconnectAsync(true, limite.Token);
    }
}
