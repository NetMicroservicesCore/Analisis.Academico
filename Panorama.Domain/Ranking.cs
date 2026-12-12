using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Panorama.Domain.Bachilleratos;

public record Origen(string Escuela, string Municipio, string Estado, string Pais)
{
    public string Ubicacion => string.Join(", ", new[] { Municipio, Estado, Pais }.Select(x => x.Length == 0 ? "Sin dato" : x));
    public string Id => Clave(Escuela, Municipio, Estado, Pais);
    public static string Clave(params string[] valores) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(valores))));
}

public record Grupo(Origen Origen, string Sexo, int N, decimal Suma, decimal Cuadrados);
public record Variante(Origen Origen, int N, string Normalizada, string Propuesta, string Regla,
    string Nombre, string Id, bool Revisada, bool Pendiente);
public record FilaRanking(string Id, string Escuela, string Ubicacion, int N, decimal Bruto,
    decimal Residuo, decimal? Factor, decimal? Ajustado, decimal? Margen,
    int? PosicionBruta = null, int? Posicion = null)
{
    public int? Cambio => PosicionBruta - Posicion;
}

public record Ranking(FilaRanking[] Filas, Variante[] Variantes, int N, int EscuelasEstimacion,
    decimal? Media, decimal? Hombres, decimal? Mujeres, decimal? Sigma2, decimal? TauOriginal)
{
    public decimal? Tau2 => TauOriginal is decimal t ? Math.Max(0, t) : null;
}

public static partial class CalculoRanking
{
    [GeneratedRegex(@"[^\p{L}\p{Nd}]+")]
    private static partial Regex Separadores();
    [GeneratedRegex(@"\b(C *E *T *I *S|C *B *T *I *S|C *O *N *A *L *E *P) *(?:(?:NUMERO|NUM|NO|N|PLANTEL) *)?0*(\d+)\b")]
    private static partial Regex Familia();
    [GeneratedRegex(@"\d+")]
    private static partial Regex Numeros();

    public static string Normalizar(string valor) => Separadores().Replace(
        new string(valor.ToUpperInvariant().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()), " ").Trim();

    /// <summary>Identifica la variante por nombre y ubicación y aplica la revisión vigente del periodo para CU-03 y CU-05.</summary>
    public static Variante Resolver(Origen origen, int cantidad, IReadOnlyDictionary<string, string> decisiones,
        string? denominacionAbreviada = null)
    {
        string normal = Normalizar(origen.Escuela);
        var familia = Familia().Match(denominacionAbreviada ?? normal);
        bool numerada = familia.Success && Numeros().Count(normal) == 1;
        string propuesta = numerada ? familia.Groups[1].Value.Replace(" ", "") + " " + familia.Groups[2].Value : normal;
        bool revisada = decisiones.TryGetValue(origen.Id, out var decision);
        string nombre = decision ?? propuesta;
        // Distinguir una selección canónica de una clave original enviada desde Manager.
        string id = "r-" + Origen.Clave(Normalizar(nombre), Normalizar(origen.Municipio), Normalizar(origen.Estado), Normalizar(origen.Pais));
        bool dudosa = !numerada && Numeros().IsMatch(normal) || origen.Municipio.Length == 0;
        return new(origen, cantidad, normal, propuesta, numerada ? "Familia y número" : "Nombre normalizado",
            nombre, id, revisada, !revisada && dudosa);
    }

    // Se trabaja con momentos por sexo y variante, sin trasladar expedientes al dominio.
    public static Ranking Calcular(Grupo[] grupos, IReadOnlyDictionary<string, string> decisiones)
    {
        var variantes = grupos.GroupBy(g => g.Origen).Select(g => Resolver(g.Key, g.Sum(x => x.N), decisiones))
            .OrderBy(v => v.Origen.Escuela).ThenBy(v => v.Origen.Ubicacion).ToArray();
        var mapa = variantes.ToDictionary(v => v.Origen);
        int n = grupos.Sum(g => g.N);
        if (n == 0) return new([], [], 0, 0, null, null, null, null, null);

        var sexos = grupos.GroupBy(g => g.Sexo).Select(g => new
        {
            Sexo = g.Key,
            N = g.Sum(x => x.N),
            Suma = g.Sum(x => x.Suma),
            Q = g.Sum(x => x.Cuadrados)
        }).ToDictionary(g => g.Sexo);
        decimal? MediaSexo(string sexo) => sexos.TryGetValue(sexo, out var s) ? s.Suma / s.N : null;
        decimal media = grupos.Sum(g => g.Suma) / n;
        decimal? sigma = n < 2 ? null : Math.Max(0, sexos.Values.Sum(s => s.Q - s.Suma * s.Suma / s.N) / (n - 1));
        var escuelas = grupos.GroupBy(g => mapa[g.Origen].Id).Select(g =>
        {
            var v = mapa[g.First().Origen];
            int cantidad = g.Sum(x => x.N);
            decimal residuo = g.Sum(x => x.Suma - x.N * MediaSexo(x.Sexo)!.Value) / cantidad;
            return new FilaRanking(g.Key, v.Nombre, v.Origen.Ubicacion, cantidad, g.Sum(x => x.Suma) / cantidad,
                residuo, null, null, null);
        }).ToArray();

        var muestra = escuelas.Where(e => e.N >= 5).ToArray();
        decimal? estimacion = null;
        if (muestra.Length >= 2)
        {
            decimal centro = muestra.Average(e => e.Residuo);
            decimal varianza = muestra.Sum(e => (e.Residuo - centro) * (e.Residuo - centro)) / (muestra.Length - 1);
            estimacion = varianza - sigma * muestra.Average(e => 1m / e.N);
            decimal tau = Math.Max(0, estimacion!.Value);
            escuelas = escuelas.Select(e =>
            {
                decimal ruido = sigma!.Value / e.N;
                decimal b = tau == 0 ? 0 : tau / (tau + ruido);
                return e with
                {
                    Factor = b,
                    Ajustado = media + b * e.Residuo,
                    Margen = 1.96m * (decimal)Math.Sqrt((double)(b * ruido))
                };
            }).ToArray();
        }

        var elegibles = escuelas.Where(e => e.N >= 10 && e.Ajustado.HasValue).ToArray();
        var brutas = Posiciones(elegibles.Select(e => e.Bruto));
        var ajustadas = Posiciones(elegibles.Select(e => e.Ajustado!.Value));
        var filas = escuelas.Select(e => e.N < 10 || e.Ajustado == null ? e :
            e with { PosicionBruta = brutas[e.Bruto], Posicion = ajustadas[e.Ajustado.Value] })
            .OrderBy(e => e.N < 10).ThenByDescending(e => e.Ajustado).ThenBy(e => e.Escuela, StringComparer.Ordinal)
            .ThenBy(e => e.Id, StringComparer.Ordinal).ToArray();
        return new(filas, variantes, n, muestra.Length, media, MediaSexo("HOMBRE"), MediaSexo("MUJER"), sigma, estimacion);
    }

    private static Dictionary<decimal, int> Posiciones(IEnumerable<decimal> valores) =>
        valores.OrderDescending().Select((valor, i) => (valor, puesto: i + 1))
            .GroupBy(p => p.valor).ToDictionary(g => g.Key, g => g.First().puesto);
}
