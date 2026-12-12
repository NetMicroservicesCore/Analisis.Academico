using Panorama.Domain.Bachilleratos;

namespace Panorama.Application.Bachilleratos;

/// <summary>Corte anonimizado de las carreras disponibles y diagnóstico de identidad del periodo.</summary>
public record CorteAnalitica(string[] Carreras, Aporte[] Alumnos, Equivalencias Revision, int SinClave, int Conflictos, int Duplicados);
/// <summary>Informe común para el tablero y el libro descargable. Solo contiene resultados agrupados.</summary>
public record InformeAnalitica(string? Periodo, string? Carrera, string[] Carreras, Analitica Resultado, int Version,
    int SinClave, int Conflictos, int Duplicados);
/// <summary>Decisión validada en servidor. La clave del plantel se deriva del nombre y ubicación de origen.</summary>
public record DecisionAnalitica(string Periodo, int Version, string Origen, string Nombre, string Plantel, string Alias);

/// <summary>Lectura del corte y persistencia condicional de decisiones compartidas con Ranking.</summary>
public interface IFuenteAnalitica
{
    /// <summary>Recupera todas las carreras autorizadas para conservar la referencia al filtrar. Admite cancelación.</summary>
    Task<CorteAnalitica> LeerAportacionesAsync(string periodo, CancellationToken ct);
    /// <summary>Confirma una revisión validada si coincide la versión, o devuelve falso ante conflicto.</summary>
    Task<bool> ConfirmarAsync(DecisionAnalitica decision, CancellationToken ct);
}

/// <summary>Contrato para generar la descarga exclusivamente a partir del informe agregado.</summary>
public interface IExportadorAnalitica
{
    /// <summary>Genera un libro XLSX con todas las filas del filtro y sin expedientes individuales.</summary>
    byte[] GenerarTabla(InformeAnalitica informe, CancellationToken ct);
}

/// <summary>Coordina la consulta, validación de filtros y revisión de variantes del CU-05.</summary>
public sealed class ConsultarAnalitica(IConsultaBachilleratos catalogo, IFuenteAnalitica fuente)
{
    /// <summary>Selecciona el último periodo si se omite. Rechaza filtros inexistentes sin ampliar el universo.</summary>
    private async Task<(string? Periodo, CorteAnalitica Corte)> LeerAsync(string? periodo, string? carrera, CancellationToken ct)
    {
        var periodos = await catalogo.PeriodosAsync(ct);
        periodo ??= periodos.FirstOrDefault();
        if (periodo != null && !periodos.Contains(periodo) || carrera != null && !CarrerasManager.Permitidas.Contains(carrera))
            throw new FiltroRankingInvalidoException();
        var corte = periodo == null ? new CorteAnalitica([], [], new(0, [], []), 0, 0, 0) : await fuente.LeerAportacionesAsync(periodo, ct);
        if (carrera != null && !corte.Carreras.Contains(carrera)) throw new FiltroRankingInvalidoException();
        return (periodo, corte);
    }

    /// <summary>Calcula una sola referencia y el informe completo sin limitarlo a las filas visibles.</summary>
    public async Task<InformeAnalitica> EjecutarAsync(string? periodo, string? carrera, CancellationToken ct)
    {
        var (efectivo, corte) = await LeerAsync(periodo, carrera, ct);
        ct.ThrowIfCancellationRequested();
        var resultado = CalculoAnalitica.Calcular(corte.Alumnos, carrera, corte.Revision,
            CarrerasManager.Permitidas.All(corte.Carreras.Contains));
        return new(efectivo, carrera, corte.Carreras, resultado, corte.Revision.Version, corte.SinClave, corte.Conflictos, corte.Duplicados);
    }

    /// <summary>Comprueba la variante en el alcance, resuelve la identidad destino y permite repetir la misma decisión sin incrementar versión.</summary>
    public async Task<bool> ConfirmarEquivalenciaAsync(string periodo, string? carrera, int version, string origen,
        string nombre, string? alias, CancellationToken ct)
    {
        var (_, corte) = await LeerAsync(periodo, carrera, ct);
        var fila = corte.Alumnos.FirstOrDefault(a => (carrera == null || a.Carrera == carrera) && a.Origen?.Id == origen)?.Origen;
        nombre = nombre.Trim();
        alias = alias?.Trim() ?? "";
        if (fila == null || nombre.Length > 200 || CalculoRanking.Normalizar(nombre).Length == 0 || alias.Length > 60 ||
            nombre.Any(char.IsControl) || alias.Any(char.IsControl)) throw new FiltroRankingInvalidoException();
        var v = CalculoAnalitica.ResolverPlantel(fila, 1, new Dictionary<string, string> { { origen, nombre } });
        if (CalculoAnalitica.Modalidad(v.Nombre) != null) alias = "";
        var anterior = corte.Revision.Nombres.GetValueOrDefault(origen);
        if (anterior == v.Nombre && corte.Revision.Alias.GetValueOrDefault(v.Id, "") == alias) return true;
        if (version != corte.Revision.Version) return false;
        return await fuente.ConfirmarAsync(new(periodo, version, origen, v.Nombre, v.Id, alias), ct);
    }
}
