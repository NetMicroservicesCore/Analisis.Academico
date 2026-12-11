namespace Panorama.Application.Matricula;

public record Incidencia(int Fila, string Columna, string Codigo, string Mensaje, bool Aviso = false, string? Celda = null);
public record Conteos(int Altas, int Coincidencias);
public class InformeCarga
{
    public int Leidas { get; set; }
    public int Vacias { get; set; }
    public int Invalidas => Incidencias.Where(x => !x.Aviso && x.Fila > 1).Select(x => x.Fila).Distinct().Count();
    public int Validas => Leidas - Invalidas;
    public bool Apto => Leidas > 0 && Incidencias.All(i => i.Aviso);
    public List<Incidencia> Incidencias { get; set; } = [];
    public Dictionary<string, Conteos> Colecciones { get; set; } = [];
    public string? Firma { get; set; }
    public string? FolioGuardado { get; set; }
}
public record RangoIngreso(int Minimo, int? Maximo);
public class ConfiguracionCarga
{
    public string[] Periodos { get; set; } = ["2026-3"];
    public string DirectorioTemporal { get; set; } = "";
    public int HorasRetencion { get; set; } = 4;
    public int MaxFilas { get; set; } = 10000;
    public int MaxDocumentosPorLote { get; set; } = 80000;
    public long MaxBytesTransaccion { get; set; } = 32L * 1024 * 1024;
    public Dictionary<string,RangoIngreso> RangosIngreso { get; set; } = [];
    public Dictionary<string,DateTime> Cortes { get; set; } = [];
    public string BaseDatos { get; set; } = "";
    public string Conexion { get; set; } = "";
}
public record ContextoCarga(string Folio, string Operador, string Periodo, string Huella);
public interface IImportadorMatricula
{
    Task<InformeCarga> ProcesarAsync(string archivo, ContextoCarga lote, string? firmaConfirmada, CancellationToken ct);
}
