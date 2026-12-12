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
    public int Inicio => (Pagina - 1) * ManagerViewModel.TamanoPagina;
    public FilaRanking[] Elegibles { get; } = [];
    public FilaRanking[] Visibles { get; } = [];
    public FilaRanking? Perfil { get; }

    public RankinViewModel(string? periodo, string? carrera, string? plantel, int pagina)
    {
        Periodo = periodo;
        Carrera = carrera;
        Plantel = plantel;
        Pagina = pagina;
    }

    public RankinViewModel(InformeRanking informe, string? plantel, int pagina, bool revision)
        : this(informe.Periodo, informe.Carrera, plantel, pagina)
    {
        Informe = informe;
        Revision = revision;
        var r = informe.Resultado;
        var ids = r.Variantes.Where(v => v.Origen.Id == plantel || v.Id == plantel).Select(v => v.Id).Distinct().ToArray();
        Plantel = ids.Length == 1 ? ids[0] : null;
        SinCorrespondencia = plantel != null && Plantel == null;
        var origenes = r.Variantes.Where(v => v.Id == Plantel).Select(v => v.Origen.Id).Distinct().ToArray();
        if (origenes.Length == 1 && CarreraManager != null) PlantelManager = origenes[0];
        Elegibles = r.Filas.Where(f => f.N >= 10).ToArray();
        int indice = Array.FindIndex(Elegibles, f => f.Id == Plantel);
        const int tamano = ManagerViewModel.TamanoPagina;
        Pagina = indice >= 0 ? indice / tamano + 1 : Math.Clamp(pagina, 1, Math.Max(1, (Elegibles.Length + tamano - 1) / tamano));
        Visibles = Elegibles.Skip(Inicio).Take(tamano).ToArray();
        Perfil = r.Filas.FirstOrDefault(f => f.Id == Plantel) ?? Visibles.FirstOrDefault() ?? r.Filas.FirstOrDefault();
    }
}
