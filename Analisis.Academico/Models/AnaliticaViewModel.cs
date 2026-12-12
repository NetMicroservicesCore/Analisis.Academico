using System.Globalization;
using Panorama.Application.Bachilleratos;
using Panorama.Domain.Bachilleratos;

namespace Analisis.Academico.Models;

/// <summary>Presentación de las tres comparaciones y de una sola página de variantes de origen.</summary>
public record AnaliticaViewModel(string? Periodo, string? Carrera, InformeAnalitica? Informe, int Pagina,
    int Variantes, int Pendientes, bool Abrir, bool Revision)
{
    public const int Tamano = 10;
    /// <summary>Permite volver a mostrar la muestra insuficiente y la revisión de equivalencias en CU-05.</summary>
    public static bool MostrarDetallesDeRevision => false;
    public int Inicio => (Pagina - 1) * Tamano;

    /// <summary>Acota la solicitud a páginas de diez sin recalcular los indicadores sobre la página.</summary>
    public static AnaliticaViewModel Crear(InformeAnalitica informe, int? pagina, bool revision)
    {
        var r = informe.Resultado;
        int n = r.Variantes.Length;
        int p = Math.Clamp(pagina ?? 1, 1, Math.Max(1, (n + Tamano - 1) / Tamano));
        var visibles = r.Variantes.Skip((p - 1) * Tamano).Take(Tamano).ToArray();
        return new(informe.Periodo, informe.Carrera, informe with { Resultado = r with { Variantes = visibles } }, p, n, r.Pendientes, pagina.HasValue, revision);
    }

    /// <summary>Formatea una nota previamente redondeada a un decimal. Ausencia y cero no son equivalentes.</summary>
    public static string Nota(decimal? valor) => valor?.ToString("F1", CultureInfo.InvariantCulture) ?? "Sin promedio";

    /// <summary>Porcentaje CSS de la escala compartida desde cero, con separador decimal invariable.</summary>
    public static string Ancho(decimal valor, decimal maximo = 10) =>
        (100 * valor / maximo).ToString("0.####", CultureInfo.InvariantCulture) + "%";

    /// <summary>Compone la única frase porcentual del tablero con concordancia según el número real de líderes.</summary>
    public static string Concentracion(Analitica r) => r.Lideres.Length == 1 ?
        $"1 bachillerato aporta el {r.Porcentaje}% de los alumnos" : $"{r.Lideres.Length} bachilleratos aportan el {r.Porcentaje}% de los alumnos";

    /// <summary>Explica el hallazgo únicamente para líderes elegibles por debajo de la referencia visible.</summary>
    public static string Seguimiento(Analitica r)
    {
        var nombres = r.Seguimiento.Select(nombre =>
        {
            int coma = nombre.IndexOf(", ", StringComparison.Ordinal);
            return coma < 0 ? nombre : $"{nombre[..coma]} ({nombre[(coma + 2)..]})";
        }).ToArray();
        if (nombres.Length == 0) return "";
        string lista = nombres.Length == 1 ? nombres[0] : string.Join(", ", nombres[..^1]) + " y " + nombres[^1];
        string inicio = r.Lideres.Length >= 3 ? "Entre los tres planteles que más alumnos aportan, " : "";
        return $"{inicio}{lista} {(nombres.Length == 1 ? "tiene un promedio inferior" : "tienen promedios inferiores")} al general de {Nota(r.General)}. Conviene revisar las acciones de nivelación en estos casos.";
    }
}

/// <summary>Datos de cada lista de posiciones, incluidas las situaciones de empate general.</summary>
public record ListaAnalitica(string Titulo, Aportacion[] Filas, decimal? General, bool Inferiores, bool Empate);

/// <summary>Resumen accesible por barra. Una nota faltante no se representa como cero.</summary>
public record FichaBarra(Aportacion Fila, int Minimo);

/// <summary>Formulario de aprobación. La identidad canónica se vuelve a calcular en servidor.</summary>
public sealed class RevisionAnaliticaForm
{
    public required string Periodo { get; init; }
    public string? Carrera { get; init; }
    public int Pagina { get; init; }
    public int Version { get; init; }
    public required string Origen { get; init; }
    public required string Nombre { get; init; }
    public string? Alias { get; init; }
    public required string Clave { get; init; }
}
