using Panorama.Application;

namespace Analisis.Academico.Models;

public record PanoramaViewModel(string Programa, string Periodo, IReadOnlyList<Opcion> Programas,
    IReadOnlyList<Opcion> Periodos, Informe? Informe, bool ErrorFuente);
