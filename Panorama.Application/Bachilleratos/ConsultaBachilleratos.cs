namespace Panorama.Application.Bachilleratos;

public static class CarrerasManager
{
    public static IReadOnlyList<string> Permitidas { get; } = Array.AsReadOnly(new[]
    {
        "INGENIERÍA EN TECNOLOGÍAS DE LA INFORMACIÓN E INNOVACIÓN DIGITAL",
        "LICENCIATURA EN ADMINISTRACIÓN",
        "LICENCIATURA EN CONTADURÍA",
        "LICENCIATURA EN NEGOCIOS Y MERCADOTECNIA",
    });
}

public record PromedioPlantel(string Escuela, string Ubicacion, int Estudiantes, decimal Media, string Id, int Total, decimal? Minima, decimal? Maxima, decimal? EdadMedia, int Hombres, int Mujeres)
{
    public decimal MediaVisible => Math.Round(Media, 2, MidpointRounding.AwayFromZero);
}

public record ResultadoPlanteles(IReadOnlyList<PromedioPlantel> Planteles, int Excluidos);

public interface IConsultaBachilleratos
{
    Task<IReadOnlyList<string>> PeriodosAsync(CancellationToken ct);
    Task<ResultadoPlanteles> ConsultarAsync(string periodo, CancellationToken ct, string? carrera = null);
}
