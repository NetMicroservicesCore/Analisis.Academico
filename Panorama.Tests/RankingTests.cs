using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Bachilleratos;
using Panorama.Application.Matricula;
using Panorama.Domain.Bachilleratos;
using Panorama.Infrastructure.Bachilleratos;
using Xunit;

namespace Panorama.Tests;

public class RankingTests
{
    [Fact]
    public void CambioDePosicion_ComparaMismosElegiblesYRespetaEmpatesPorSexo()
    {
        var ranking = CalculoRanking.Calcular([G("A", 10, 9, "MUJER"), G("B", 10, 8),
            G("C", 10, 8, "MUJER"), G("D", 9, 4), G("E", 9, 10, "MUJER")], new Dictionary<string, string>());
        Assert.Equal(3, ranking.Filas.Count(f => f.Posicion != null));
        Assert.Equal("B", ranking.Filas[0].Escuela);
        Assert.Equal(1, ranking.Filas[0].Cambio);
        Assert.Equal(-1, ranking.Filas[1].Cambio);
        Assert.Equal(-1, ranking.Filas[2].Cambio);
    }

    private static Grupo G(string nombre, int n, decimal nota, string sexo = "HOMBRE", string municipio = "Centro") =>
        new(new(nombre, municipio, "Estado", "MX"), sexo, n, n * nota, n * nota * nota);

    [Fact]
    public void EjemploCU03_ReproduceVarianzasIntervalosYPosiciones()
    {
        var r = CalculoRanking.Calcular([G("Norte",5,9), G("Norte",5,10,"MUJER"),
            G("Sur",5,7), G("Sur",5,8,"MUJER")], new Dictionary<string, string>());
        Assert.Equal(8.5m, r.Media);
        Assert.Equal(20m / 19, r.Sigma2!.Value, 10);
        Assert.Equal(36m / 19, r.Tau2!.Value, 10);
        var norte = r.Filas[0];
        Assert.Equal(18m / 19, norte.Factor!.Value, 10);
        Assert.Equal(9.45m, norte.Ajustado!.Value, 2);
        Assert.Equal(10.07m, (norte.Ajustado + norte.Margen)!.Value, 2);
        Assert.Equal(6.93m, (r.Filas[1].Ajustado - r.Filas[1].Margen)!.Value, 2);
        Assert.Equal(2, r.Filas[1].Posicion);
        Assert.Equal(0, norte.Cambio);
    }

    [Fact]
    public void UmbralesYEmpates_IncluyenPlantelesPequenosSoloEnEstimacionAplicable()
    {
        var r = CalculoRanking.Calcular([G("A",1,10), G("B",4,6), G("C",5,8), G("D",9,7),
            G("E",10,9), G("F",10,9), G("G",10,8)], new Dictionary<string, string>());
        Assert.Equal(49, r.N);
        Assert.Equal(5, r.EscuelasEstimacion);
        Assert.Equal(new int?[] { 1, 1, 3, null, null, null, null }, r.Filas.Select(f => f.Posicion));
        Assert.Null(CalculoRanking.Calcular([G("A", 10, 9)], new Dictionary<string, string>()).Filas[0].Posicion);
        var iguales = CalculoRanking.Calcular([G("A", 10, 9), G("B", 10, 9)], new Dictionary<string, string>());
        Assert.All(iguales.Filas, f => Assert.Equal(0m, f.Margen));
        var negativa = CalculoRanking.Calcular([G("A", 5, 7), G("A", 5, 9), G("B", 10, 8)], new Dictionary<string, string>());
        Assert.True(negativa.TauOriginal < 0);
        Assert.Equal(0m, negativa.Tau2);
    }

    [Fact]
    public void Equivalencias_RespetanFamiliaUbicacionYDecisionManual()
    {
        var grupos = new[] { G("C.E.T.I.S. Núm. 091",6,9), G("CETIS 91",4,7), G("CBTIS 91",1,8),
            G("CETIS 91",3,8,"HOMBRE","Sur"), G("Preparatoria Oficial Núm. 80",6,8), G("Núm. 080",4,8) };
        var r = CalculoRanking.Calcular(grupos, new Dictionary<string, string>());
        Assert.Equal(5, r.Filas.Length);
        Assert.Equal(10, r.Filas[0].N);
        Assert.Equal(2, r.Variantes.Count(v => v.Pendiente));
        var corregido = CalculoRanking.Calcular(grupos, grupos.Skip(4).ToDictionary(g => g.Origen.Id, _ => "Prepa 80"));
        Assert.Equal(2, corregido.Filas.Count(f => f.Posicion.HasValue));
    }

    private sealed class Fuente(bool falla = false) : IConsultaBachilleratos, IFuenteRanking
    {
        public Task<IReadOnlyList<string>> PeriodosAsync(CancellationToken ct) =>
            falla ? throw new InvalidOperationException("dato-interno") : Task.FromResult<IReadOnlyList<string>>(["2026-3"]);
        public Task<ResultadoPlanteles> ConsultarAsync(string periodo, CancellationToken ct, string? carrera = null) =>
            Task.FromResult(new ResultadoPlanteles([], 0));
        public Task<CorteRanking> LeerAsync(string periodo, string? carrera, CancellationToken ct) =>
            Task.FromResult(new CorteRanking(Enumerable.Range(1, 22).Select(i => G("Plantel " + i, i == 22 ? 2 : 10, 10m - i / 10m)).ToArray(), [], [CarrerasManager.Permitidas[1]], 0, []));
        public Task<bool> AprobarAsync(string periodo, int version, string origen, string nombre, CancellationToken ct) =>
            throw new InvalidOperationException();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Mvc_EnlacePaginaDosYSinFuenteAlternativa(bool falla)
    {
        using var host = new HostPruebas();
        var fuente = new Fuente(falla);
        using var web = host.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.AddSingleton<IConsultaBachilleratos>(fuente);
            s.AddSingleton<IFuenteRanking>(fuente);
        }));
        using var client = web.CreateClient();
        const string ruta = "/BahilleratosManager/rankin";
        var response = await client.GetAsync(ruta + "?pagina=2");
        var html = await response.Content.ReadAsStringAsync();
        if (falla)
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains("Reintentar", html);
            Assert.DoesNotContain("dato-interno", html);
            return;
        }
        Assert.Contains(ruta, await client.GetStringAsync("/BahilleratosManager/Manager"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Planteles 21–21 de 21", html);
        Assert.Contains("PLANTEL 21", html.Split("id=\"posiciones\"")[1].Split("</table>")[0]);
        Assert.Contains("Muestra insuficiente (1)", html);
        Assert.Contains("id=\"embudo\"", html);
        Assert.Contains("id=\"comparacion\"", html);
        Assert.Contains("id=\"mejores\"", html);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(ruta + "?carrera=Desconocida")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/BahilleratosManager/AprobarEquivalencia", null)).StatusCode);
    }

    [Theory]
    [InlineData(1, 10, "1–10")]
    [InlineData(2, 10, "11–20")]
    [InlineData(99, 2, "21–22")]
    public async Task Equivalencias_PaginaSoloDiezEnServidor_YMantieneRanking(int pagina, int cantidad, string intervalo)
    {
        using var host = new HostPruebas();
        var fuente = new Fuente();
        using var web = host.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.AddSingleton<IConsultaBachilleratos>(fuente);
            s.AddSingleton<IFuenteRanking>(fuente);
        }));
        using var client = web.CreateClient();
        var html = await client.GetStringAsync($"/BahilleratosManager/rankin?pagina=2&paginaEquivalencias={pagina}");
        Assert.Contains("Planteles 21–21 de 21", html);
        var seccion = html.Split("id=\"equivalencias\"")[1];
        Assert.Contains($"Variantes {intervalo} de 22", seccion);
        Assert.Equal(cantidad, seccion.Split("<th scope=\"row\">").Length - 1);
        var ficha = html.Split("<dialog")[1].Split("</dialog>")[0];
        Assert.Equal(7, ficha.Split("<dd>").Length - 1);
        Assert.Contains("Documentos seleccionados</dt><dd>212", ficha);
        Assert.Contains("Escuelas con al menos cinco alumnos</dt><dd>21", ficha);
        Assert.Contains("Diferencia</dt><dd>Sin dato", ficha);
    }

    [ImportacionMatriculaTests.ReplicaFact]
    public async Task Mongo_FiltraAntesDeAgrupar_RechazaDuplicadosYVersionObsoleta()
    {
        var uri = Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")!;
        var cliente = new MongoClient(uri);
        var db = cliente.GetDatabase("sammvs_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            IMongoCollection<BsonDocument> Coleccion(string nombre) => db.GetCollection<BsonDocument>(nombre);
            string carrera = CarrerasManager.Permitidas[1];
            await Coleccion("programas_educativos").InsertManyAsync([
                new BsonDocument { { "_id", 1 }, { "programaEducativo", carrera.ToLowerInvariant() } },
                new BsonDocument { { "_id", 2 }, { "programaEducativo", CarrerasManager.Permitidas[2] } },
                new BsonDocument { { "_id", 3 }, { "programaEducativo", carrera + " EXTRA" } }]);
            await Coleccion("especialidades_bachillerato").InsertOneAsync(BsonDocument.Parse("{_id:1,escuela:'Norte',municipio:'Tula'}"));
            await Coleccion("alumnos").InsertManyAsync(Enumerable.Range(1, 13).Select(i => new BsonDocument
            {
                { "_id", i }, { "matricula", i == 12 ? "11" : i == 10 ? "1" : i.ToString() }, { "programaEducativoId", i == 12 ? 2 : i == 10 ? 3 : 1 },
                { "sexo", i == 8 ? "Otro" : i == 1 ? " mujer " : "HOMBRE" }, { "periodoEscolar", i == 13 ? "2026-2" : "2026-3" }
            }));
            BsonDocument Nota(int i, BsonValue n) => new() { { "alumnoId", i }, { "promedioGeneral", n }, { "especialidadBachilleratoId", i == 7 ? 99 : 1 } };
            await Coleccion("datos_bachillerato").InsertManyAsync([Nota(1,"9,5"),Nota(2,10),Nota(3,0),Nota(4,"7..2"),
                Nota(6,7),Nota(6,9),Nota(7,8),Nota(8,8),Nota(9,0.01),Nota(10,9),Nota(11,8),Nota(12,9),Nota(13,10)]);
            var origen = new ConsultaBachilleratosAtlas(new ConfiguracionCarga { Conexion = uri, BaseDatos = db.DatabaseNamespace.DatabaseName });
            var servicio = new ConsultarRanking(origen, new FuenteRankingAtlas(origen));
            var general = await servicio.EjecutarAsync("2026-3", null, default);
            Assert.Equal(3, general.Resultado.N);
            Assert.Equal(new[] { carrera, CarrerasManager.Permitidas[2] }, general.Carreras);
            await Assert.ThrowsAsync<FiltroRankingInvalidoException>(() => servicio.EjecutarAsync("2026-3", carrera + " EXTRA", default));
            await Assert.ThrowsAsync<FiltroRankingInvalidoException>(() => servicio.EjecutarAsync("2026-3", CarrerasManager.Permitidas[0], default));
            Assert.Equal(8, general.Exclusiones.Values.Sum());
            var filtrado = await servicio.EjecutarAsync("2026-3", carrera, default);
            Assert.Equal(3, filtrado.Resultado.N);
            Assert.Equal(1, filtrado.Exclusiones["Matrícula repetida"]);
            Assert.Equal(9.5m, filtrado.Resultado.Mujeres);
            var id = filtrado.Resultado.Variantes.Single().Origen.Id;
            Assert.True(await servicio.AprobarAsync("2026-3", carrera, 0, id, "Uno", default));
            Assert.True(await servicio.AprobarAsync("2026-3", carrera, 0, id, "Uno", default));
            Assert.False(await servicio.AprobarAsync("2026-3", carrera, 0, id, "Dos", default));
        }
        finally { await cliente.DropDatabaseAsync(db.DatabaseNamespace.DatabaseName); }
    }
}
