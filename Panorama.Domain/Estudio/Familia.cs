using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Panorama.Domain.Estudio;

/// <summary>Rango institucional en pesos. El orden es ordinal y el máximo nulo indica extremo abierto.</summary>
public record Rango(int Orden, int Minimo, int? Maximo, int Nivel)
{
    public string Etiqueta => Maximo == null ? $"Desde ${Minimo}" : $"${Minimo} a ${Maximo}";
}

/// <summary>Clasificación de ingreso familiar y presencia documental, sin inferir convivencia.</summary>
public static partial class Familia
{
    private static readonly int[] Limites = [1000, 2001, 3001, 4001, 5001, 6001, 7001, 8001, 9001, 10001, 12501, 15001, 17501, 20001];
    public static readonly IReadOnlyList<Rango> Rangos = Array.AsReadOnly(Limites.Select((m, i) =>
        new Rango(i + 1, m, i + 1 < Limites.Length ? Limites[i + 1] - 1 : null, m <= 3000 ? 0 : m <= 6000 ? 1 : m <= 10000 ? 2 : 3)).ToArray());
    public static readonly string[] Niveles = ["Hasta $3,000", "$3,001–6,000", "$6,001–10,000", "Más de $10,000"];
    public static readonly string[] Estructuras = ["Ambos", "Un solo progenitor"];

    /// <summary>Identifica espacios y signos entre letras al comprobar marcadores de ausencia.</summary>
    [GeneratedRegex(@"[^\p{L}]+")]
    private static partial Regex Separadores();

    /// <summary>Devuelve presencia si quedan al menos seis letras y el texto completo no es un marcador de ausencia.</summary>
    public static bool TieneRegistro(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return false;
        var texto = Separadores().Replace(SinAcentos(valor), " ").Trim();
        return texto.Count(char.IsLetter) >= 6 && texto is not ("NO APLICA" or "NINGUNO" or "NO TIENE" or
            "SIN DATOS" or "FINADO" or "NO HAY" or "SIN PADRE");
    }

    /// <summary>Normaliza mayúsculas y marcas diacríticas sin modificar el campo original.</summary>
    private static string SinAcentos(string texto) => new(texto.ToUpperInvariant().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());

    /// <summary>Devuelve 0 para ambos registros, 1 para uno y null si ninguno se identifica.</summary>
    public static int? Estructura(string? padre, string? madre) => (TieneRegistro(padre), TieneRegistro(madre)) switch
    {
        (true, true) => 0,
        (false, false) => null,
        _ => 1
    };

    /// <summary>Reconoce solo los catorce intervalos observados en Atlas. Rechaza categorías desconocidas o límites contradictorios.</summary>
    public static Rango? Ingreso(string? etiqueta, int? minimo = null, int? maximo = null)
    {
        if (string.IsNullOrWhiteSpace(etiqueta)) return null;
        string clave = new(SinAcentos(etiqueta).Where(c => !char.IsWhiteSpace(c) && c != '$' && c != ',').ToArray());
        return Rangos.FirstOrDefault(r => (minimo == null || r.Minimo == minimo) && (maximo == null || r.Maximo == maximo)
            && clave == (r.Maximo == null ? $"{r.Minimo}OMAS" : $"{r.Minimo}A{r.Maximo}"));
    }

    /// <summary>Calcula la partición sobre los cuatro conteos de M, sin consultar eventos. Desempata hacia el nivel inferior.</summary>
    public static Particion Fusionar(int[] conteos)
    {
        if (conteos.Length != 4 || conteos.Any(x => x < 0)) throw new ArgumentException("Se requieren cuatro conteos.");
        var bloques = conteos.Select((n, i) => new Bloque(i, i, n)).ToList();
        List<string> pasos = [];
        while (bloques.Count > 1 && bloques.Min(b => b.N) < 30)
        {
            int i = bloques.FindIndex(b => b.N == bloques.Min(x => x.N));
            int j = i == 0 ? 1 : i == bloques.Count - 1 || bloques[i - 1].N <= bloques[i + 1].N ? i - 1 : i + 1;
            int izq = Math.Min(i, j);
            var a = bloques[izq];
            var b = bloques[izq + 1];
            var nuevo = new Bloque(a.Desde, b.Hasta, a.N + b.N);
            pasos.Add($"{a.Nombre} ({a.N}) + {b.Nombre} ({b.N}) → {nuevo.Nombre} ({nuevo.N})");
            bloques[izq] = nuevo;
            bloques.RemoveAt(izq + 1);
        }
        return new(bloques.ToArray(), pasos.ToArray());
    }
}

/// <summary>Niveles adyacentes fusionados y su tamaño en la muestra completa M.</summary>
public record Bloque(int Desde, int Hasta, int N)
{
    public string Nombre => Desde == Hasta ? Familia.Niveles[Desde] : (Desde, Hasta) switch
    {
        (0, 1) => "Hasta $6,000",
        (0, 2) => "Hasta $10,000",
        (0, 3) => "Todos los ingresos",
        (1, 2) => "$3,001–10,000",
        (1, 3) => "Más de $3,000",
        _ => "Más de $6,000"
    };
}

/// <summary>Partición única aplicada a todos los umbrales del periodo.</summary>
public record Particion(Bloque[] Bloques, string[] Pasos)
{
    /// <summary>Localiza el nivel final (base cero) de un rango clasificado.</summary>
    public int Indice(Rango rango) => Array.FindIndex(Bloques, b => b.Desde <= rango.Nivel && rango.Nivel <= b.Hasta);
}
