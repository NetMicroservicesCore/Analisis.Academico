using Panorama.Domain.Estudio;

namespace Panorama.Application.Estudio;

/// <summary>Celda binomial con vector de indicadores, número de alumnos y número de eventos.</summary>
public record Celda(double[] X, int N, int K);

/// <summary>Contrato del ajuste agrupado. Devuelve diagnóstico explícito si el máximo finito no existe.</summary>
public interface IMotorLogistico
{
    /// <summary>Ajusta por máxima verosimilitud con cancelación. Cada celda incluye el intercepto.</summary>
    Ajuste AjustarLogistica(Celda[] datos, CancellationToken ct);
}

/// <summary>Contraste logístico con IC de Wald bilateral al 95 % y valor p.</summary>
public record Contraste(string Nombre, double OR, double Inferior, double Superior, double P);

/// <summary>Resultado interno del motor, sin datos individuales.</summary>
public record Ajuste(double[] Beta, double[,] Covarianza, double LogL, string? Error = null)
{
    /// <summary>Representa estimaciones no disponibles sin inventar coeficientes.</summary>
    public static Ajuste Fallo(string motivo) => new([], new double[0, 0], 0, motivo);

    /// <summary>Calcula OR para la suma de coeficientes indicados y su varianza completa, incluidas covarianzas.</summary>
    public Contraste EstimarContraste(string nombre, params int[] indices)
    {
        double beta = indices.Sum(i => Beta[i]);
        double varianza = indices.Sum(i => indices.Sum(j => Covarianza[i, j]));
        double margen = 1.96 * Math.Sqrt(varianza);
        return new(nombre, Math.Exp(beta), Math.Exp(beta - margen), Math.Exp(beta + margen),
            Estadistica.Cola(beta * beta / varianza, 1));
    }
}
