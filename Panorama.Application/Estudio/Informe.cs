using Panorama.Domain.Estudio;

namespace Panorama.Application.Estudio;

/// <summary>Configuración por periodo. Solo activar un criterio después de la validación institucional.</summary>
public sealed class OpcionesEstudio
{
    public Dictionary<string, string> Cohortes { get; set; } = [];
}

/// <summary>Registro de trabajo ya anonimizado. La estructura 1 indica un solo progenitor registrado.</summary>
public record Observacion(int Carrera, bool Mujer, decimal Nota, int? Estructura, Rango? Ingreso)
{
    /// <summary>Clasifica sobre la nota original. Corte nulo representa el evento alto (9 o más).</summary>
    public bool Evento(decimal? corte) => corte.HasValue ? Nota < corte.Value : Nota >= 9;
}

/// <summary>Conteos de exclusión mutuamente excluyentes hasta P. Los faltantes posteriores pueden coincidir.</summary>
public record Depuracion(string Carrera, int Seleccionados, int Elegibles, int Identidad, int Antecedente,
    int Nota, int Sexo, int Validos, int SinFamilia, int SinIngreso, int Completos, int SinGrupo, bool EnCatalogo);

/// <summary>Datos para el análisis en servidor. La presentación solo recibe el informe agregado.</summary>
public record Cohorte(Observacion[] Datos, Depuracion[] Flujo, Dictionary<string, int> Incidencias);

/// <summary>Puerto de lectura del módulo sobre la matrícula institucional.</summary>
public interface IFuenteEstudio
{
    /// <summary>Recupera el periodo y las cuatro carreras, aplica el criterio aprobado y descarta identificadores y nombres.</summary>
    Task<Cohorte> LeerCohorteAsync(string periodo, bool primerCuatrimestre, CancellationToken ct);
}

/// <summary>Descriptivos de un grupo. La media es nula para conjuntos vacíos.</summary>
public record Resumen(string Grupo, int N, decimal? Media, Tasa Bajo, Tasa Alto);
/// <summary>Dos proporciones para barras y tabla de consulta accesible.</summary>
public record Cruce(string Grupo, Tasa Ambos, Tasa Uno);
/// <summary>Comparación de dos proporciones con Fisher y diferencia en puntos porcentuales.</summary>
public record Comparacion(Tasa Ambos, Tasa Uno)
{
    public double? Fisher { get; } = Estadistica.Fisher(Ambos, Uno);
    public double? Diferencia => 100 * (Uno.Valor - Ambos.Valor);
}
/// <summary>Prueba global de estructura por ingreso y contrastes cuando hay evidencia de interacción.</summary>
public record Interaccion(double Estadistico, int Gl, double P, Contraste[] Efectos);
/// <summary>Resultados del evento en las poblaciones F y M, sin matrices ni filas individuales.</summary>
public record Modelo(string Evento, Comparacion Cruda, int Eventos, Contraste[] Ajustados, Contraste? SinIngreso,
    Interaccion? Interaccion, string? Error, string? ErrorReducido, string? ErrorInteraccion);
/// <summary>Salida agregada del caso de uso. Los conteos de rangos se alinean con los 14 órdenes institucionales.</summary>
public record Informe(CohorteResumen Base, Resumen[] Estructuras, Resumen[] Ingresos, Cruce[] PorIngreso, Cruce[] PorCarrera,
    Modelo Bajo, Modelo Alto, Modelo[] Sensibilidad, double?[] OrdenMedio);
/// <summary>Tamaños de población y trazabilidad de las exclusiones y fusiones de niveles.</summary>
public record CohorteResumen(int P, int F, int I, int M, Depuracion[] Flujo, Dictionary<string, int> Incidencias,
    Particion Particion, int[] Frecuencias);
/// <summary>Periodo efectivo y estado de la definición de ingreso que debe mostrarse al usuario.</summary>
public record ResultadoEstudio(string? Periodo, IReadOnlyList<string> Periodos, string Criterio, Informe? Informe);
/// <summary>El parámetro solicitado no pertenece al catálogo disponible.</summary>
public sealed class PeriodoEstudioInvalidoException : Exception;
