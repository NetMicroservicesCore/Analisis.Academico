namespace Panorama.Domain;

public record Nota(string Asignatura, decimal Valor);

public record Inscripcion(bool EsMujer, string Grupo, string Estado, string Municipio,
    int Edad, int AnioEgreso, string Bachillerato, string? Trabajo, string? Baja,
    string? MotivoNoContinuidad, IReadOnlyList<Nota> Notas)
{
    public bool Concluyo => Baja is null;
    public int MateriasPendientes => Notas.Count(n => n.Valor < 6);
}

public record Cohorte(DateOnly Corte, bool ContinuidadCerrada, IReadOnlyList<Inscripcion> Alumnos);
