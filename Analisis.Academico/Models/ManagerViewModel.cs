using Panorama.Application.Bachilleratos;

namespace Analisis.Academico.Models;

public record ManagerViewModel(string? Periodo, IReadOnlyList<string> Periodos, IReadOnlyList<PromedioPlantel> Filas,
    int Total, int Excluidos, int Pagina, bool Error = false)
{
    public string? Carrera { get; init; }
    public PromedioPlantel? Seleccion { get; init; }
    public IReadOnlyList<PromedioPlantel> Opciones { get; init; } = [];
    public decimal? Mayor { get; init; }
    public decimal? Menor { get; init; }
    public const int TamanoPagina = 20;
    public int Inicio => (Pagina - 1) * TamanoPagina + 1;
}
