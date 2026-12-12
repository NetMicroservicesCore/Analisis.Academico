using Panorama.Application.Bachilleratos;
using Panorama.Domain.Bachilleratos;

namespace Analisis.Academico.Models;

public class RankinViewModel
{
    public InformeRanking? Informe { get; }
    public string? Periodo { get; }
    public string? Carrera { get; }
    public string? Plantel { get; }
    public string? CarreraManager => CarrerasManager.Permitidas.Contains(Carrera) ? Carrera : null;
    public string? PlantelManager { get; }
    public bool Revision { get; }
    public bool SinCorrespondencia { get; }
    public int Pagina { get; }
    public const int TamanoEquivalencias = 10;
    public int PaginaEquivalencias { get; }
    public int InicioEquivalencias => (PaginaEquivalencias - 1) * TamanoEquivalencias;
    public int TotalEquivalencias { get; }
    public int Pendientes { get; }
    public bool AbrirEquivalencias { get; }
    public int Inicio => (Pagina - 1) * ManagerViewModel.TamanoPagina;
    public FilaRanking[] Elegibles { get; } = [];
    public FilaRanking[] Visibles { get; } = [];
    public FilaRanking? Perfil { get; }

    public RankinViewModel(string? periodo, string? carrera, string? plantel, int pagina, int? paginaEquivalencias = null)
    {
        Periodo = periodo;
        Carrera = carrera;
        Plantel = plantel;
        Pagina = pagina;
        AbrirEquivalencias = paginaEquivalencias.HasValue;
        PaginaEquivalencias = paginaEquivalencias ?? 1;
    }

    public RankinViewModel(InformeRanking informe, string? plantel, int pagina, bool revision, int? paginaEquivalencias = null)
        : this(informe.Periodo, informe.Carrera, plantel, pagina, paginaEquivalencias)
    {
        Revision = revision;
        var r = informe.Resultado;
        // El ajuste necesita todas las variantes. Razor recibe únicamente la página solicitada.
        TotalEquivalencias = r.Variantes.Length;
        Pendientes = r.Variantes.Count(v => v.Pendiente);
        int paginas = Math.Max(1, (TotalEquivalencias + TamanoEquivalencias - 1) / TamanoEquivalencias);
        PaginaEquivalencias = Math.Clamp(PaginaEquivalencias, 1, paginas);
        var variantes = r.Variantes.Skip(InicioEquivalencias).Take(TamanoEquivalencias).ToArray();
        Informe = informe with { Resultado = r with { Variantes = variantes } };
        var ids = r.Variantes.Where(v => v.Origen.Id == plantel || v.Id == plantel).Select(v => v.Id).Distinct().ToArray();
        Plantel = ids.Length == 1 ? ids[0] : null;
        SinCorrespondencia = plantel != null && Plantel == null;
        var origenes = r.Variantes.Where(v => v.Id == Plantel).Select(v => v.Origen.Id).Distinct().ToArray();
        if (origenes.Length == 1) PlantelManager = origenes[0];
        Elegibles = r.Filas.Where(f => f.N >= 10).ToArray();
        int indice = Array.FindIndex(Elegibles, f => f.Id == Plantel);
        const int tamano = ManagerViewModel.TamanoPagina;
        Pagina = indice >= 0 ? indice / tamano + 1 : Math.Clamp(pagina, 1, Math.Max(1, (Elegibles.Length + tamano - 1) / tamano));
        Visibles = Elegibles.Skip(Inicio).Take(tamano).ToArray();
        Perfil = r.Filas.FirstOrDefault(f => f.Id == Plantel) ?? Visibles.FirstOrDefault() ?? r.Filas.FirstOrDefault();
    }
}
