using Panorama.Domain.Bachilleratos;

namespace Panorama.Application.Bachilleratos;

public record CorteRanking(Grupo[] Grupos, Dictionary<string, int> Exclusiones, int SinPrograma,
    int Version, Dictionary<string, string> Decisiones);

public interface IFuenteRanking
{
    Task<string[]> CarrerasAsync(string periodo, CancellationToken ct);
    Task<CorteRanking> LeerAsync(string periodo, string? carrera, CancellationToken ct);
    Task<bool> AprobarAsync(string periodo, int version, string origen, string nombre, CancellationToken ct);
}

public record InformeRanking(string? Periodo, IReadOnlyList<string> Periodos, string? Carrera, string[] Carreras,
    Ranking Resultado, Dictionary<string, int> Exclusiones, int SinPrograma, int Version);

public class FiltroRankingInvalidoException : Exception;

public class ConsultarRanking(IConsultaBachilleratos catalogo, IFuenteRanking fuente)
{
    public async Task<InformeRanking> EjecutarAsync(string? periodo, string? carrera, CancellationToken ct)
    {
        var periodos = await catalogo.PeriodosAsync(ct);
        periodo ??= periodos.FirstOrDefault();
        if (periodo != null && !periodos.Contains(periodo)) throw new FiltroRankingInvalidoException();
        string[] carreras = periodo == null ? [] : await fuente.CarrerasAsync(periodo, ct);
        if (carrera != null && !carreras.Contains(carrera)) throw new FiltroRankingInvalidoException();
        var corte = periodo == null ? new CorteRanking([], [], 0, 0, []) : await fuente.LeerAsync(periodo, carrera, ct);
        var resultado = CalculoRanking.Calcular(corte.Grupos, corte.Decisiones);
        return new(periodo, periodos, carrera, carreras, resultado, corte.Exclusiones, corte.SinPrograma, corte.Version);
    }

    public async Task<bool> AprobarAsync(string periodo, string? carrera, int version, string origen, string nombre, CancellationToken ct)
    {
        var informe = await EjecutarAsync(periodo, carrera, ct);
        var variante = informe.Resultado.Variantes.FirstOrDefault(v => v.Origen.Id == origen);
        if (variante == null || nombre.Length > 200 || CalculoRanking.Normalizar(nombre).Length == 0)
            throw new FiltroRankingInvalidoException();
        nombre = nombre.Trim();
        if (variante.Revisada && variante.Nombre == nombre) return true;
        return informe.Version == version && await fuente.AprobarAsync(periodo, version, origen, nombre, ct);
    }
}
