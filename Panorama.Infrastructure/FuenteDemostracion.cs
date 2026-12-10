using Panorama.Application;
using Panorama.Domain;

namespace Panorama.Infrastructure;

public class FuenteDemostracion : IFuentePanorama
{
    public IReadOnlyList<Opcion> Programas { get; } = [
        new("sistemas", "Ingeniería en Sistemas"), new("gestion", "Gestión Empresarial")];
    public IReadOnlyList<Opcion> Periodos { get; } = [
        new("2026-2", "Mayo – agosto 2026"), new("2026-3", "Septiembre – diciembre 2026")];

    public Cohorte? Leer(string programa, string periodo) => (programa, periodo) switch
    {
        ("sistemas", "2026-2") => Crear(12, 8, true, true),
        ("gestion", "2026-2") => Crear(5, 4, false, true),
        ("sistemas", "2026-3") => Crear(9, 7, true, false),
        _ => null
    };

    private static Cohorte Crear(int mujeres, int hombres, bool sistemas, bool cerrada)
    {
        string[] materias = sistemas ? ["Algoritmos", "Matemáticas", "Redes"] : ["Administración", "Contabilidad", "Estadística"];
        (string Estado, string Municipio)[] origen = [("Hidalgo", "Pachuca"), ("Hidalgo", "Tulancingo"), ("Puebla", "Puebla")];
        var alumnos = new List<Inscripcion>();
        for (var i = 0; i < mujeres + hombres; i++)
        {
            var lugar = origen[i % origen.Length];
            string? baja = i == 2 ? "Cambio de residencia" : sistemas && i == 14 ? "Motivos económicos" : null;
            string? salida = cerrada && sistemas && i == 13 ? "Incorporación laboral" : null;
            Nota[] notas = baja is null ? materias.Select((m, j) =>
                new Nota(m, j == 0 && i % 5 == 0 ? 5 : 7 + (i + j) % 4)).ToArray() : [];
            alumnos.Add(new(i < mujeres, i % 2 == 0 ? "Grupo A" : "Grupo B", lugar.Estado, lugar.Municipio,
                18 + i % 5, 2025 - i % 4, i % 4 == 0 ? "Particular" : "Público",
                i == 0 ? null : i % 3 == 0 ? "Trabaja" : "No trabaja", baja, salida, notas));
        }
        return new(cerrada ? new(2026, 9, 15) : new(2026, 12, 10), cerrada, alumnos);
    }
}
