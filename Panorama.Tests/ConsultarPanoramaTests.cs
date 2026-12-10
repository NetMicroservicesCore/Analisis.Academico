using Panorama.Application;
using Panorama.Infrastructure;
using Xunit;

namespace Panorama.Tests;

public class ConsultarPanoramaTests
{
    private readonly ConsultarPanorama _consulta = new(new FuenteDemostracion());

    [Theory]
    [InlineData("sistemas", 12, 8, 18, 14, 4, 2, 1)]
    [InlineData("gestion", 5, 4, 8, 6, 2, 1, 0)]
    public void Consultar_PeriodoCerrado_CoincideConConteosDeReferencia(string programa,
        int mujeres, int hombres, int fin, int completos, int pendientes, int bajas, int salidas)
    {
        var informe = _consulta.Ejecutar(programa, "2026-2")!;
        Assert.Equal(new Conteo("Iniciaron", mujeres, hombres), informe.Indicadores[0].Dato);
        Assert.Equal(new[] { mujeres + hombres, fin, completos, pendientes, bajas, salidas },
            informe.Indicadores.Select(i => i.Dato!.Total));
        Assert.All(informe.Perfil.Values, filas => Assert.Equal(mujeres + hombres, filas.Sum(f => f.Total)));
        Assert.Contains(informe.Perfil["Condición laboral"], f => f.Nombre == "Sin dato" && f.Total == 1);
    }

    [Fact]
    public void Consultar_MuestraGestion_CalculaMediaDeAdministracion()
    {
        var informe = _consulta.Ejecutar("gestion", "2026-2")!;
        // Ocho calificaciones finales: 5, 8, 10, 7, 5, 9, 10, 7.
        Assert.Contains(new Promedio("Administración", 7.6m, 8), informe.Asignaturas);
    }

    [Fact]
    public void Consultar_CorteAbierto_DistinguePendienteDeSeleccionVacia()
    {
        Assert.Null(_consulta.Ejecutar("sistemas", "2026-3")!.Indicadores.Last().Dato);
        Assert.Null(_consulta.Ejecutar("gestion", "2026-3"));
    }
}
