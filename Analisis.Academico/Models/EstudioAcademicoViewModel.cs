using System.Globalization;
using Panorama.Application.Estudio;
using Panorama.Domain.Estudio;

namespace Analisis.Academico.Models;

/// <summary>Modelo compartido por cada par de barras y su tabla de respaldo.</summary>
public record GraficaEstudio(string Id, string Titulo, Cruce[] Filas, int N);

/// <summary>Modelo de presentación de CU-04. Solo expone agregados y metadatos del corte.</summary>
public record EstudioAcademicoViewModel(string? Periodo, IReadOnlyList<string> Periodos, string Criterio, Informe? Informe, bool Error = false)
{
    /// <summary>Traslada el informe ya calculado sin enviar datos individuales a Razor.</summary>
    public static EstudioAcademicoViewModel Crear(ResultadoEstudio resultado) =>
        new(resultado.Periodo, resultado.Periodos, resultado.Criterio, resultado.Informe);

    /// <summary>Aplica redondeo de presentación a cifras finitas. Los faltantes conservan su estado.</summary>
    public static string Numero(double? valor, int decimales = 2) => valor is double n && double.IsFinite(n)
        ? Math.Round(n, decimales, MidpointRounding.AwayFromZero).ToString("F" + decimales, CultureInfo.InvariantCulture) : "Sin dato";

    /// <summary>Presenta valores p menores a una milésima sin convertirlos en cero.</summary>
    public static string P(double? p) => p is < 0.001 ? "< 0.001" : Numero(p, 3);

    /// <summary>Convierte una proporción unitaria en porcentaje con un decimal.</summary>
    public static string Porcentaje(Tasa valor) => valor.N == 0 ? "Sin datos" : Numero(100 * valor.Valor, 1) + " %";

    /// <summary>Conserva el denominador y los límites porcentuales de Wilson para las tablas accesibles.</summary>
    public static string Detalle(Tasa t) => t.N == 0 ? "Sin datos" :
        $"{t.K}/{t.N} · {Porcentaje(t)} [{Numero(100 * t.Inferior, 1)}–{Numero(100 * t.Superior, 1)}]";

    /// <summary>Muestra OR y límites de Wald o una razón no estimable.</summary>
    public static string Momios(Contraste? c) => c == null ? "No estimable" :
        $"{Numero(c.OR)} [{Numero(c.Inferior)}–{Numero(c.Superior)}]";

    /// <summary>Compara dirección y magnitud sin elegir cortes por significación. No resume si faltan ajustes.</summary>
    public static string DescribirSensibilidad(Modelo[] modelos)
    {
        if (modelos.Any(m => m.Error != null))
            return "Falta al menos un ajuste. No se puede valorar la estabilidad en los tres umbrales.";
        var or = modelos.Select(m => m.Ajustados[0].OR).ToArray();
        string direccion = or.All(x => x > 1 + 1e-8) ? "Se observaron mayores momios en los tres cortes." :
            or.All(x => x < 1 - 1e-8) ? "Se observaron menores momios en los tres cortes." :
            "Los tres cortes no muestran una dirección común respecto de OR = 1.";
        return $"{direccion} Las OR van de {Numero(or.Min())} a {Numero(or.Max())}. Revisa los intervalos para valorar su precisión.";
    }
}
