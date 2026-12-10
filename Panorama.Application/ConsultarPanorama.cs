using Panorama.Domain;

namespace Panorama.Application;

public record Opcion(string Id, string Nombre);
public interface IFuentePanorama
{
    IReadOnlyList<Opcion> Programas { get; }
    IReadOnlyList<Opcion> Periodos { get; }
    Cohorte? Leer(string programa, string periodo);
}

public record Conteo(string Nombre, int Mujeres, int Hombres)
{
    public int Total => Mujeres + Hombres;
}

public record Indicador(string Nombre, Conteo? Dato);
public record Promedio(string Nombre, decimal Valor, int Evaluaciones);
public record Informe(DateOnly Corte, IReadOnlyList<Indicador> Indicadores,
    IReadOnlyList<Conteo> Bajas, IReadOnlyList<Conteo> NoContinuidad,
    Dictionary<string, Conteo[]> Perfil, Dictionary<string, Conteo[]> Municipios,
    Promedio[] Asignaturas, Promedio[] Grupos);

public class ConsultarPanorama(IFuentePanorama fuente)
{
    public Informe? Ejecutar(string programa, string periodo)
    {
        var cohorte = fuente.Leer(programa, periodo);
        if (cohorte is null || cohorte.Alumnos.Count == 0) return null;

        var alumnos = cohorte.Alumnos;
        var concluyeron = alumnos.Where(a => a.Concluyo).ToArray();
        var bajas = alumnos.Where(a => a.Baja is not null);
        var salidas = concluyeron.Where(a => a.MotivoNoContinuidad is not null);
        Indicador[] indicadores = [
            Medir("Iniciaron", alumnos), Medir("Concluyeron", concluyeron),
            Medir("Acreditación completa", concluyeron.Where(a => a.Notas.Count > 0 && a.MateriasPendientes == 0)),
            Medir("Una o dos no acreditadas", concluyeron.Where(a => a.MateriasPendientes is 1 or 2)),
            Medir("Bajas", bajas), cohorte.ContinuidadCerrada ? Medir("No continuaron", salidas) : new("No continuaron", null)
        ];
        var perfil = new Dictionary<string, Conteo[]>
        {
            ["Edad"] = Distribuir(alumnos, a => a.Edad.ToString()).OrderBy(x => int.Parse(x.Nombre)).ToArray(),
            ["Origen"] = Distribuir(alumnos, a => a.Estado),
            ["Egreso del bachillerato"] = Distribuir(alumnos, a => a.AnioEgreso.ToString()),
            ["Tipo de bachillerato"] = Distribuir(alumnos, a => a.Bachillerato),
            ["Condición laboral"] = Distribuir(alumnos, a => a.Trabajo ?? "Sin dato")
        };
        var municipios = alumnos.GroupBy(a => a.Estado).ToDictionary(g => g.Key, g => Distribuir(g, a => a.Municipio));
        var notas = concluyeron.SelectMany(a => a.Notas.Select(n => (a.Grupo, Nota: n))).ToArray();
        return new(cohorte.Corte, indicadores, Distribuir(bajas, a => a.Baja!),
            cohorte.ContinuidadCerrada ? Distribuir(salidas, a => a.MotivoNoContinuidad!) : [],
            perfil, municipios, Promediar(notas.GroupBy(x => x.Nota.Asignatura, x => x.Nota.Valor)),
            Promediar(notas.GroupBy(x => x.Grupo, x => x.Nota.Valor)));
    }

    private static Conteo Contar(string nombre, IEnumerable<Inscripcion> alumnos)
    {
        var lista = alumnos.ToArray();
        int mujeres = lista.Count(a => a.EsMujer);
        return new(nombre, mujeres, lista.Length - mujeres);
    }

    private static Indicador Medir(string nombre, IEnumerable<Inscripcion> alumnos) => new(nombre, Contar(nombre, alumnos));

    private static Conteo[] Distribuir(IEnumerable<Inscripcion> alumnos, Func<Inscripcion, string> clave) =>
        alumnos.GroupBy(clave).OrderBy(g => g.Key).Select(g => Contar(g.Key, g)).ToArray();

    private static Promedio[] Promediar(IEnumerable<IGrouping<string, decimal>> grupos) =>
        grupos.OrderBy(g => g.Key).Select(g => new Promedio(g.Key, Math.Round(g.Average(), 1, MidpointRounding.AwayFromZero), g.Count())).ToArray();
}
