using Panorama.Application.Estudio;

namespace Panorama.Infrastructure.Estudio;

/// <summary>Motor binomial CU-04 v1. Newton con información de Fisher y reducción del paso sobre la log-verosimilitud.</summary>
public sealed class MotorLogistico : IMotorLogistico
{
    /// <inheritdoc/>
    public Ajuste AjustarLogistica(Celda[] datos, CancellationToken ct)
    {
        if (datos.Length == 0 || datos.All(d => d.K == 0) || datos.All(d => d.K == d.N))
            return Ajuste.Fallo("Sin variación del evento.");
        int p = datos[0].X.Length;
        var beta = new double[p];
        for (int iteracion = 0; iteracion < 60; iteracion++)
        {
            ct.ThrowIfCancellationRequested();
            var gradiente = new double[p];
            var informacion = new double[p, p];
            double logL = Evaluar(datos, beta, gradiente, informacion);
            var cov = Invertir(informacion);
            if (cov == null) return Ajuste.Fallo("Matriz singular o separación de los grupos.");
            var paso = new double[p];
            for (int i = 0; i < p; i++)
            {
                if (!double.IsFinite(cov[i, i]) || cov[i, i] <= 0 || cov[i, i] > 1e6)
                    return Ajuste.Fallo("Posible separación completa o cuasicompleta.");
                for (int j = 0; j < p; j++) paso[i] += cov[i, j] * gradiente[j];
            }
            if (paso.All(x => Math.Abs(x) < 1e-9)) return new(beta, cov, logL);
            double escala = 1;
            while (true)
            {
                var candidato = beta.Select((x, i) => x + escala * paso[i]).ToArray();
                if (Evaluar(datos, candidato) >= logL - 1e-10)
                {
                    beta = candidato;
                    break;
                }
                escala /= 2;
                if (escala < 1e-8) return Ajuste.Fallo("No se encontró un paso estable.");
            }
            if (beta.Any(x => !double.IsFinite(x) || Math.Abs(x) > 40))
                return Ajuste.Fallo("Separación o coeficientes inestables.");
        }
        return Ajuste.Fallo("Sin convergencia en 60 iteraciones.");
    }

    /// <summary>Log-verosimilitud sin constantes combinatorias. Si se solicitan, acumula score e información X'WX.</summary>
    private static double Evaluar(Celda[] datos, double[] beta, double[]? gradiente = null, double[,]? informacion = null)
    {
        double ll = 0;
        foreach (var d in datos)
        {
            double eta = 0;
            for (int i = 0; i < beta.Length; i++) eta += d.X[i] * beta[i];
            double e = Math.Exp(-Math.Abs(eta));
            ll += d.K * eta - d.N * (Math.Max(0, eta) + Math.Log(1 + e));
            if (gradiente == null || informacion == null) continue;
            double prob = (eta >= 0 ? 1 : e) / (1 + e);
            for (int i = 0; i < beta.Length; i++)
            {
                gradiente[i] += d.X[i] * (d.K - d.N * prob);
                for (int j = 0; j < beta.Length; j++)
                    informacion[i, j] += d.N * prob * (1 - prob) * d.X[i] * d.X[j];
            }
        }
        return ll;
    }

    /// <summary>Inversión por Gauss-Jordan con pivote parcial para matrices pequeñas. Devuelve null si falta rango.</summary>
    private static double[,]? Invertir(double[,] matriz)
    {
        int n = matriz.GetLength(0);
        var a = new double[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++) a[i, j] = matriz[i, j];
            a[i, n + i] = 1;
        }
        for (int i = 0; i < n; i++)
        {
            int pivote = i;
            for (int j = i + 1; j < n; j++)
                if (Math.Abs(a[j, i]) > Math.Abs(a[pivote, i])) pivote = j;
            double divisor = a[pivote, i];
            if (Math.Abs(divisor) < 1e-10) return null;
            for (int j = 0; j < 2 * n; j++)
            {
                (a[i, j], a[pivote, j]) = (a[pivote, j], a[i, j]);
                a[i, j] /= divisor;
            }
            for (int k = 0; k < n; k++)
            {
                if (i == k) continue;
                double factor = a[k, i];
                for (int j = 0; j < 2 * n; j++) a[k, j] -= factor * a[i, j];
            }
        }
        var inversa = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) inversa[i, j] = a[i, j + n];
        return inversa;
    }
}
