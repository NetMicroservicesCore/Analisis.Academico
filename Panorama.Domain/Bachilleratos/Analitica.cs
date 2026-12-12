using System.Globalization;
using System.Text.RegularExpressions;

namespace Panorama.Domain.Bachilleratos;

/// <summary>Una matrícula conciliada, sin identificadores. Una nota ausente sigue aportando al volumen.</summary>
public record Aporte(string Carrera, Origen? Origen, decimal? Nota);

/// <summary>Decisiones versionadas de CU-03 y alias de presentación de CU-05 por identidad canónica.</summary>
public record Equivalencias(int Version, Dictionary<string, string> Nombres, Dictionary<string, string> Alias);

/// <summary>Nombre resuelto y etiqueta de pantalla para una variante, incluida su clasificación como modalidad.</summary>
public record RevisionPlantel(Variante Variante, string Corto, string? Modalidad, string Alias);

/// <summary>Totales de una procedencia. La media solo se define si existe al menos una nota válida.</summary>
public record Aportacion(string Id, string Nombre, string Corto, string Ubicacion, int Total, int Validos, decimal Suma,
    int? Volumen = null, int? Superior = null, int? Inferior = null)
{
    public int Faltantes => Total - Validos;
    public decimal? Media => Validos == 0 ? null : Suma / Validos;
    public decimal? Visible => Media is decimal m ? Math.Round(m, 1, MidpointRounding.AwayFromZero) : null;
}

/// <summary>Resultados del filtro. Las posiciones se conservan independientemente de la página de variantes.</summary>
public record Analitica(int Total, int Validos, int Minimo, decimal? General, Aportacion[] Planteles,
    Aportacion[] Modalidades, Aportacion Desconocida, RevisionPlantel[] Variantes, Aportacion[] Lideres,
    Aportacion? Otros, Aportacion[] Mejores, Aportacion[] Menores, bool Empate, decimal? Porcentaje,
    decimal? Mediana, string[] Etiquetas, string[] Seguimiento)
{
    public int Elegibles => Planteles.Count(p => p.Validos >= Minimo);
    public int Pendientes => Variantes.Count(v => v.Variante.Pendiente);
    public bool Referencial => Minimo == 5;
}

/// <summary>Reglas de procedencia, participación, comparación y cuadrantes de CU-05.</summary>
public static partial class CalculoAnalitica
{
    public const string Abierta = "PREPARATORIA ABIERTA";
    public const string Acuerdo = "ACUERDO NUMERO 286";

    /// <summary>Reconoce solo etiquetas canónicas ya resueltas por familia y número.</summary>
    [GeneratedRegex(@"^(CETIS|CBTIS|CONALEP) [0-9]+$")]
    private static partial Regex Numerada();

    /// <summary>Reconoce variantes de Sara Robert para proponer una revisión de localidad y conservar los originales.</summary>
    [GeneratedRegex(@"^(?:PREP(?:ARATORIA)? FEDERAL POR COOPERACION )?PROF(?:R|RA|A) SARA ROBERT$")]
    private static partial Regex SaraRobert();

    /// <summary>Clasifica por texto completo para no excluir planteles con coincidencias parciales.</summary>
    public static string? Modalidad(string nombre) => CalculoRanking.Normalizar(nombre) switch
    {
        Abierta => Abierta,
        Acuerdo => Acuerdo,
        _ => null
    };

    /// <summary>Aplica la decisión compartida, detecta modalidades y propone Sara Robert sin fusionar nombres dudosos automáticamente.</summary>
    public static Variante ResolverPlantel(Origen origen, int cantidad, IReadOnlyDictionary<string, string> decisiones)
    {
        string normal = CalculoRanking.Normalizar(origen.Escuela);
        string abreviada = normal
            .Replace("CENTRO DE BACHILLERATO TECNOLOGICO INDUSTRIAL Y DE SERVICIOS ", "CBTIS ")
            .Replace("CENTRO DE ESTUDIOS TECNOLOGICOS INDUSTRIAL Y DE SERVICIOS ", "CETIS ")
            .Replace("COLEGIO NACIONAL DE EDUCACION PROFESIONAL TECNICA ", "CONALEP ");
        var v = CalculoRanking.Resolver(origen, cantidad, decisiones, abreviada);
        var tipo = Modalidad(v.Nombre);
        if (tipo != null)
            return v with { Id = tipo, Nombre = tipo, Regla = "Modalidad", Pendiente = false };
        if (!v.Revisada && SaraRobert().IsMatch(normal))
            return v with { Propuesta = "PREP FEDERAL POR COOPERACION PROFA SARA ROBERT", Regla = "Verificar Sara Robert", Pendiente = true };
        if (!v.Revisada && normal.Contains("ABIERTA"))
            return v with { Propuesta = Abierta, Regla = "Verificar modalidad", Pendiente = true };
        if (!v.Revisada && abreviada.Contains("CONALEP") && !Numerada().IsMatch(v.Nombre))
            return v with { Regla = "Verificar número de plantel", Pendiente = true };
        return v;
    }

    /// <summary>Genera una etiqueta compacta sin cambiar la identidad, con prioridad para el alias confirmado.</summary>
    private static string NombreCorto(Variante v, string alias)
    {
        if (alias.Length > 0) return alias;
        if (v.Nombre.StartsWith("CBT ", StringComparison.Ordinal) && CalculoRanking.Normalizar(v.Origen.Municipio) == "APAXCO")
            return "CBT Apaxco";
        if (Numerada().IsMatch(v.Nombre) && v.Origen.Municipio.Length > 0)
        {
            string municipio = CalculoRanking.Normalizar(v.Origen.Municipio) switch
            {
                "TEPEJI DEL RIO DE OCAMPO" => "Tepeji",
                "TULA DE ALLENDE" => "Tula",
                _ => CultureInfo.GetCultureInfo("es-MX").TextInfo.ToTitleCase(v.Origen.Municipio.ToLowerInvariant())
            };
            return v.Nombre + ", " + municipio;
        }
        return v.Nombre.Length <= 38 ? v.Nombre : v.Nombre[..35].TrimEnd() + "…";
    }

    /// <summary>Agrega sin promediar medias. Cada observación conserva peso uno al calcular la nota.</summary>
    private static Aportacion Agrupar(string id, string nombre, string corto, string ubicacion, IEnumerable<Aporte> grupo)
    {
        int total = 0, validos = 0;
        decimal suma = 0;
        foreach (var alumno in grupo)
        {
            total++;
            if (alumno.Nota is not decimal nota) continue;
            validos++;
            suma += nota;
        }
        return new(id, nombre, corto, ubicacion, total, validos, suma);
    }

    /// <summary>Ordena por las medias completas y resuelve empates en ambos sentidos por volumen, nombre, localidad e id.</summary>
    private static Dictionary<string, int> Posiciones(Aportacion[] filas, bool mejores) =>
        (mejores ? filas.OrderByDescending(x => x.Media) : filas.OrderBy(x => x.Media))
            .ThenByDescending(x => x.Total).ThenBy(x => x.Nombre, StringComparer.Ordinal)
            .ThenBy(x => x.Ubicacion, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal)
            .Select((x, i) => (x.Id, Posicion: i + 1)).ToDictionary(x => x.Id, x => x.Posicion);

    /// <summary>Procesa las cuatro carreras antes del filtro. Una cobertura incompleta deja la referencia sin valor.</summary>
    public static Analitica Calcular(Aporte[] periodo, string? carrera, Equivalencias revision, bool completo)
    {
        decimal? media = completo ? periodo.Average(x => x.Nota) : null;
        decimal? general = media.HasValue ? Math.Round(media.Value, 1, MidpointRounding.AwayFromZero) : null;
        int minimo = carrera == null ? 10 : 5;
        var datos = periodo.Where(a => carrera == null || a.Carrera == carrera).ToArray();
        var origenes = datos.Where(x => x.Origen != null).GroupBy(x => x.Origen!)
            .Select(g => ResolverPlantel(g.Key, g.Count(), revision.Nombres))
            .OrderBy(v => v.Origen.Escuela, StringComparer.Ordinal).ThenBy(v => v.Origen.Ubicacion, StringComparer.Ordinal)
            .ThenBy(v => v.Origen.Id, StringComparer.Ordinal).ToArray();
        var mapa = origenes.ToDictionary(v => v.Origen);
        var canonicos = origenes.OrderByDescending(v => v.Revisada).ThenByDescending(v => v.Origen.Escuela.Length)
            .DistinctBy(v => v.Id).ToDictionary(v => v.Id);
        var cortos = canonicos.Values.ToDictionary(v => v.Id, v => NombreCorto(v, revision.Alias.GetValueOrDefault(v.Id, "")));
        foreach (var repetido in cortos.GroupBy(x => x.Value, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToArray())
        {
            int orden = 0;
            foreach (var item in repetido.OrderBy(x => x.Key, StringComparer.Ordinal))
                cortos[item.Key] = $"{item.Value} · {canonicos[item.Key].Origen.Municipio} ({++orden})";
        }
        var variantes = origenes.Select(v => new RevisionPlantel(v, cortos[v.Id], Modalidad(v.Nombre), revision.Alias.GetValueOrDefault(v.Id, ""))).ToArray();
        var grupos = datos.Where(x => x.Origen != null).ToLookup(x => mapa[x.Origen!].Id);
        var modalidades = new[] { Abierta, Acuerdo }.Select(m => Agrupar(m, m, m, "", grupos[m])).ToArray();
        var desconocida = Agrupar("?", "Procedencia sin identificar", "Procedencia sin identificar", "", datos.Where(x => x.Origen == null));
        var planteles = canonicos.Values.Where(v => Modalidad(v.Nombre) == null)
            .Select(v => Agrupar(v.Id, v.Revisada ? v.Nombre : v.Origen.Escuela, cortos[v.Id], v.Origen.Ubicacion, grupos[v.Id]))
            .OrderByDescending(x => x.Total).ThenBy(x => x.Nombre, StringComparer.Ordinal)
            .ThenBy(x => x.Ubicacion, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray();
        var candidatos = planteles.Where(x => x.Validos >= minimo).ToArray();
        bool empate = candidatos.Length > 0 && candidatos.All(x => x.Media == candidatos[0].Media);
        var arriba = Posiciones(candidatos, true);
        var abajo = Posiciones(candidatos, false);
        planteles = planteles.Select((x, i) => x with
        {
            Volumen = i + 1,
            Superior = !empate && arriba.TryGetValue(x.Id, out int sup) ? sup : null,
            Inferior = !empate && abajo.TryGetValue(x.Id, out int inf) ? inf : null
        }).ToArray();
        var elegibles = planteles.Where(x => x.Validos >= minimo).ToArray();
        var lideres = planteles.Take(10).ToArray();
        var resto = planteles.Skip(10).ToArray();
        string otros = $"Otros bachilleratos ({resto.Length})";
        Aportacion? gris = resto.Length == 0 ? null : new("otros", otros, otros, "", resto.Sum(x => x.Total), resto.Sum(x => x.Validos), resto.Sum(x => x.Suma));
        decimal? porcentaje = lideres.Length == 0 ? null : Math.Round(100m * lideres.Sum(x => x.Total) / datos.Length, 0, MidpointRounding.AwayFromZero);
        var seguimiento = lideres.Take(3).Where(x => x.Validos >= minimo && x.Visible < general).Select(x => x.Corto).ToArray();
        int n = elegibles.Length;
        decimal? mediana = n == 0 ? null : (elegibles[n / 2].Total + elegibles[(n - 1) / 2].Total) / 2m;
        var etiquetas = general == null ? [] : elegibles.Take(4)
            .Concat(elegibles.Skip(4).OrderByDescending(x => Math.Abs(x.Media!.Value - general.Value)).Take(4)).Select(x => x.Id).ToArray();
        return new(datos.Length, datos.Count(x => x.Nota.HasValue), minimo, general, planteles, modalidades, desconocida, variantes,
            lideres, gris, elegibles.OrderBy(x => x.Superior).Take(5).ToArray(),
            empate ? [] : elegibles.OrderBy(x => x.Inferior).Take(5).ToArray(), empate, porcentaje, mediana, etiquetas, seguimiento);
    }
}
