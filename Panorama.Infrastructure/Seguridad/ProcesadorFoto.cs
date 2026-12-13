using Panorama.Application.Seguridad;
using SkiaSharp;

namespace Panorama.Infrastructure.Seguridad;

/// <summary>Valida la cabecera antes de decodificar y genera un JPEG nuevo sin EXIF ni nombre original.</summary>
public sealed class ProcesadorFoto : IProcesadorFoto
{
    /// <inheritdoc/>
    public async Task<byte[]> ProcesarAsync(Stream archivo, string nombre, string mime, CancellationToken ct)
    {
        const int maximo = 2 * 1024 * 1024;
        byte[] datos = new byte[maximo + 1];
        int longitud = await archivo.ReadAtLeastAsync(datos, datos.Length, false, ct);
        if (longitud == 0 || longitud > maximo) throw new FotoInvalidaException();
        using var origen = SKData.CreateCopy(datos.AsSpan(0, longitud));
        using var codec = SKCodec.Create(origen) ?? throw new FotoInvalidaException();
        var ext = Path.GetExtension(nombre).ToLowerInvariant();
        bool formato = codec.EncodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => mime == "image/jpeg" && ext is ".jpg" or ".jpeg",
            SKEncodedImageFormat.Png => mime == "image/png" && ext == ".png" && datos.AsSpan(0, longitud).IndexOf("acTL"u8) < 0,
            _ => false
        };
        int w = codec.Info.Width, h = codec.Info.Height;
        if (!formato || w is <= 0 or > 4096 || h is <= 0 or > 4096 || w * h > 12000000 || codec.FrameCount > 1)
            throw new FotoInvalidaException();
        using var imagen = new SKBitmap(w, h);
        if (codec.GetPixels(imagen.Info, imagen.GetPixels()) != SKCodecResult.Success) throw new FotoInvalidaException();
        float escala = Math.Min(1f, 256f / Math.Max(w, h));
        bool girar = (int)codec.EncodedOrigin >= 5;
        int ancho = Math.Max(1, (int)Math.Round(escala * (girar ? h : w)));
        int alto = Math.Max(1, (int)Math.Round(escala * (girar ? w : h)));
        using var mini = new SKBitmap(ancho, alto);
        using var lienzo = new SKCanvas(mini);
        lienzo.Clear(SKColors.White);
        lienzo.Translate(ancho / 2f, alto / 2f);
        switch (codec.EncodedOrigin)
        {
            case SKEncodedOrigin.TopRight: lienzo.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: lienzo.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: lienzo.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: lienzo.RotateDegrees(90); lienzo.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: lienzo.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: lienzo.RotateDegrees(90); lienzo.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: lienzo.RotateDegrees(-90); break;
        }
        using var original = SKImage.FromBitmap(imagen);
        lienzo.DrawImage(original, SKRect.Create(-w * escala / 2, -h * escala / 2, w * escala, h * escala), new SKSamplingOptions(SKFilterMode.Linear));
        using var salida = mini.Encode(SKEncodedImageFormat.Jpeg, 85);
        if (salida == null || salida.Size > 131072) throw new FotoInvalidaException();
        return salida.ToArray();
    }
}
