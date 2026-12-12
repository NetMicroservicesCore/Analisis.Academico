namespace Panorama.Domain.Estudio;

/// <summary>Proporción y límites de Wilson en unidades de 0 a 1. Sin base, los tres son nulos.</summary>
public record Tasa(int K, int N, double? Valor, double? Inferior, double? Superior);

/// <summary>Comparaciones sobre conteos enteros sin redondear.</summary>
public static class Estadistica
{
    /// <summary>Intervalo de Wilson bilateral al 95 % para k eventos en n observaciones, incluidos los extremos.</summary>
    public static Tasa Wilson(int k, int n)
    {
        if (k < 0 || k > n) throw new ArgumentOutOfRangeException(nameof(k));
        if (n == 0) return new(0, 0, null, null, null);
        double p = (double)k / n, z = 1.96, a = z * z / n;
        double centro = (p + a / 2) / (1 + a);
        double margen = z * Math.Sqrt((p * (1 - p) + a / 4) / n) / (1 + a);
        return new(k, n, p, Math.Max(0, centro - margen), Math.Min(1, centro + margen));
    }

    /// <summary>Fisher bilateral en dos grupos independientes. Suma masas hipergeométricas no mayores a la observada.
    /// Usa logaritmos relativos al modo para evitar desbordamiento. Devuelve null ante márgenes degenerados.</summary>
    public static double? Fisher(Tasa a, Tasa b)
    {
        int k = a.K + b.K;
        int min = Math.Max(0, k - b.N), max = Math.Min(k, a.N);
        if (min == max) return null;
        var log = new double[max - min + 1];
        for (int i = min; i < max; i++)
            log[i - min + 1] = log[i - min] + Math.Log((double)(a.N - i) * (k - i) / ((i + 1d) * (b.N - k + i + 1d)));
        double pico = log.Max(), total = 0, cola = 0;
        foreach (double x in log)
        {
            double masa = Math.Exp(x - pico);
            total += masa;
            if (x <= log[a.K - min] + 1e-9) cola += masa;
        }
        return cola / total;
    }

    /// <summary>Cola de χ² con 1 a 3 grados de libertad para Wald y razón de verosimilitudes.
    /// Usa erfc por aproximación de Chebyshev y la recurrencia de la gamma incompleta.</summary>
    public static double Cola(double estadistico, int gl)
    {
        if (gl is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(gl));
        if (estadistico <= 0) return 1;
        double x = Math.Sqrt(estadistico / 2);
        if (gl == 2) return Math.Exp(-x * x);
        double t = 1 / (1 + 0.5 * x);
        double erfc = t * Math.Exp(-x * x - 1.26551223 + t * (1.00002368 + t * (0.37409196 +
            t * (0.09678418 + t * (-0.18628806 + t * (0.27886807 + t * (-1.13520398 +
            t * (1.48851587 + t * (-0.82215223 + t * 0.17087277)))))))));
        return Math.Min(1, erfc + (gl == 3 ? 2 * x * Math.Exp(-x * x) / Math.Sqrt(Math.PI) : 0));
    }
}
