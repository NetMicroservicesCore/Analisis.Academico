using ClosedXML.Excel;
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

/// <summary>Comprueba los denominadores, la clasificación, el archivo y el origen de datos de CU-05.</summary>
public class AnaliticaTests
{
    /// <summary>Construye observaciones sin información personal con una cantidad conocida de notas.</summary>
    private static IEnumerable<Aporte> Grupo(string? nombre, int total, int validos, decimal nota, string carrera = "A") =>
        Enumerable.Range(0, total).Select(i => new Aporte(carrera,
            nombre == null ? null : new Origen(nombre, "Tula", "Hidalgo", "México"), i < validos ? nota : null));

    /// <summary>Ejecuta el cálculo sin decisiones previas.</summary>
    private static Analitica Informe(Aporte[] datos, string? carrera = null, bool completo = true) =>
        CalculoAnalitica.Calcular(datos, carrera, new(0, [], []), completo);

    /// <summary>CA-05-04 y CA-05-07. Reconcilia el ejemplo de cien alumnos.</summary>
    [Fact]
    public void Ejemplo_ConservaModalidadesEnElDenominador()
    {
        var r = Informe([.. Grupo("A", 24, 20, 8), .. Grupo("B", 16, 12, 9), .. Grupo("C", 15, 10, 7.8m),
            .. Grupo("D", 9, 9, 10), .. Grupo("E", 8, 0, 0),
            .. Enumerable.Range(1, 6).SelectMany(i => Grupo(((char)('L' - i)).ToString(), i, 0, 0)),
            .. Grupo("Preparatoria abierta", 5, 5, 7), .. Grupo(null, 2, 2, 8)]);
        Assert.Equal((100, 58, 3, 11), (r.Total, r.Validos, r.Elegibles, r.Planteles.Length));
        Assert.Equal(8.4m, r.General);
        Assert.Equal(92m, r.Porcentaje);
        Assert.Equal(1, r.Otros!.Total);
        Assert.Equal(16m, r.Mediana);
        Assert.Equal("B", r.Mejores.First().Nombre);
        Assert.Equal("C", r.Menores.First().Nombre);
        Assert.Equal(new[] { "A", "C" }, r.Seguimiento);
        Assert.Equal(5, r.Modalidades.Sum(x => x.Total));
        Assert.Equal(2, r.Desconocida.Total);
    }

    /// <summary>CA-05-05. Los errores se excluyen únicamente de la media.</summary>
    [Fact]
    public void Notas_InvalidasConservanVolumen()
    {
        BsonValue[] notas = [0, "", "7..2", 8, 10, 11];
        var r = Informe(Grupo("Norte", 6, 0, 0).Select((a, i) => a with { Nota = FuenteAnaliticaAtlas.ValidarPromedio(notas[i]) }).ToArray());
        var p = Assert.Single(r.Lideres);
        Assert.Equal((6, 2, 4), (p.Total, p.Validos, p.Faltantes));
        Assert.Equal(9m, p.Media);
        Assert.Null(r.Otros);
        Assert.Empty(r.Mejores);
        Assert.Null(Informe([]).Porcentaje);
        Assert.Null(Informe([]).General);
    }

    /// <summary>CA-05-06, 09 y 14. Verifica cortes, desempates, referencia fija y mediana par.</summary>
    [Fact]
    public void Filtro_CambiaMinimoYConservaReferencia()
    {
        Aporte[] datos = [.. new[] { 4, 5, 9, 10, 14, 15 }.SelectMany(n => Grupo("Plantel " + n, n, n, n == 15 ? 9 : 8)),
            .. Grupo("Sur", 2, 2, 10, "B")];
        var todas = Informe(datos);
        var una = Informe(datos, "A");
        Assert.Equal(3, todas.Elegibles);
        Assert.Equal(5, una.Elegibles);
        Assert.True(una.Referencial);
        Assert.Equal(todas.General, una.General);
        Assert.Equal(14, todas.Menores.First().Total);
        Assert.Equal(14, todas.Mejores[1].Total);
        Assert.Null(Informe(datos, completo: false).General);
        var iguales = Informe([.. Grupo("X", 10, 10, 8), .. Grupo("Y", 15, 15, 8)]);
        Assert.True(iguales.Empate);
        Assert.Empty(iguales.Menores);
        Assert.Equal(12.5m, iguales.Mediana);
    }

    /// <summary>CA-05-03. Solo fusiona siglas en la misma localidad y conserva la revisión manual.</summary>
    [Fact]
    public void Identidad_DistingueFamiliasYLocalidades()
    {
        var datos = new[] { "CBTIS 0200", "Centro de Bachillerato Tecnológico Industrial y de Servicios 200", "CETIS 200",
            "Prep. Federal por Cooperación Profa. Sara Robert", "Profr. Sara Robert" }.SelectMany(n => Grupo(n, 1, 1, 9)).ToList();
        datos.Add(datos[0] with { Origen = datos[0].Origen! with { Municipio = "Tepeji" } });
        var antes = Informe(datos.ToArray());
        Assert.Equal(5, antes.Planteles.Length);
        Assert.Equal(2, antes.Lideres[0].Total);
        var sara = antes.Variantes.Where(v => v.Variante.Regla == "Verificar Sara Robert").ToArray();
        Assert.Equal(2, sara.Length);
        var nombres = sara.ToDictionary(v => v.Variante.Origen.Id, v => v.Variante.Propuesta);
        var despues = CalculoAnalitica.Calcular(datos.ToArray(), null, new(1, nombres, []), true);
        Assert.Equal(4, despues.Planteles.Length);
        Assert.Equal(6, despues.Planteles.Sum(x => x.Total));
    }

    /// <summary>CA-05-12. Incluye más de 319 filas sin interpretar fórmulas.</summary>
    [Fact]
    public void Excel_ExportaTodasLasFilasComoValores()
    {
        var r = Informe([.. Enumerable.Range(1, 320).SelectMany(i => Grupo("Escuela " + i, 1, 0, 0)),
            .. Grupo("=1+1", 1, 1, 8), .. Grupo("Acuerdo número 286", 1, 1, 10)]);
        var bytes = new ExportadorAnalitica().GenerarTabla(new("2026-3", null, [], r, 0, 0, 0, 0), default);
        using var libro = new XLWorkbook(new MemoryStream(bytes));
        Assert.Equal(3, libro.Worksheets.Count);
        var hoja = libro.Worksheet("Bachilleratos");
        Assert.Equal(322, hoja.LastRowUsed()!.RowNumber());
        Assert.Contains(hoja.CellsUsed(), c => c.GetString() == "=1+1");
        Assert.DoesNotContain(hoja.CellsUsed(), c => c.HasFormula);
        Assert.Equal(1, r.Modalidades.Sum(m => m.Total));
        Assert.Equal(0, r.Elegibles);
    }

    /// <summary>Simula una consulta de solo lectura con un periodo sin información y otro desconectado.</summary>
    private sealed class FuenteMvc : IConsultaBachilleratos, IFuenteAnalitica
    {
        /// <inheritdoc/>
        public Task<IReadOnlyList<string>> PeriodosAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>(["2026-3", "2026-2", "2026-1"]);

        /// <inheritdoc/>
        public Task<ResultadoPlanteles> ConsultarAsync(string periodo, CancellationToken ct, string? carrera = null) =>
            throw new NotSupportedException();

        /// <inheritdoc/>
        public Task<bool> ConfirmarAsync(DecisionAnalitica decision, CancellationToken ct) =>
            throw new NotSupportedException();

        /// <inheritdoc/>
        public Task<CorteAnalitica> LeerAportacionesAsync(string periodo, CancellationToken ct)
        {
            if (periodo == "2026-1") throw new TimeoutException();
            var datos = periodo == "2026-2" ? [] : Enumerable.Range(1, 21)
                .SelectMany(i => Grupo("Centro " + i, i == 1 ? 10 : 1, i == 1 ? 10 : 1, 8)).ToArray();
            return Task.FromResult(new CorteAnalitica(CarrerasManager.Permitidas.ToArray(), datos, new(1, [], []), 0, 0, 0));
        }
    }

    /// <summary>CA-05-08, 11 y 13. Comprueba las secciones ocultas, estados MVC y rechazo de solicitudes sin token.</summary>
    [Fact]
    public async Task Mvc_OcultaDetallesDeRevisionInclusoAlSolicitarUnaPagina()
    {
        using var host = new HostPruebas();
        using var web = host.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            var fuente = new FuenteMvc();
            s.AddSingleton<IConsultaBachilleratos>(fuente);
            s.AddSingleton<IFuenteAnalitica>(fuente);
        }));
        using var client = web.CreateClient();
        const string ruta = "/BahilleratosManager/";
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(ruta + "analitica?paginaEquivalencias=2"));
        Assert.Contains("Único bachillerato con muestra suficiente", html);
        Assert.DoesNotContain("Bachilleratos con promedios más bajos", html);
        Assert.DoesNotContain("Muestra insuficiente", html);
        Assert.DoesNotContain("Revisar equivalencias", html);
        Assert.DoesNotContain("#equivalencias", html);
        Assert.DoesNotContain("id=\"equivalencias\"", html);
        Assert.Contains("Otras modalidades", html);
        Assert.Contains("Cantidad contra calidad", html);
        Assert.Contains("Descargar tabla", html);
        Assert.Contains("Sin alumnos", await client.GetStringAsync(ruta + "analitica?periodo=2026-2"));
        var error = await client.GetAsync(ruta + "analitica?periodo=2026-1");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Contains("Reintentar", await error.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(ruta + "analitica?carrera=Otra")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.GetAsync(ruta + "DescargarAnalitica?version=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(ruta + "RevisarAnalitica", null)).StatusCode);
    }

    /// <summary>CA-05-02, 04 y 11. Prueba igualdad exacta, duplicados y concurrencia en una base efímera.</summary>
    [ImportacionMatriculaTests.ReplicaFact]
    public async Task Mongo_FiltraConciliaYVersiona()
    {
        var uri = Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")!;
        var cliente = new MongoClient(uri);
        var db = cliente.GetDatabase("sammvs_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var carrera = CarrerasManager.Permitidas[0];
            await db.GetCollection<BsonDocument>("programas_educativos").InsertManyAsync([
                new() { { "_id", 1 }, { "programaEducativo", carrera } },
                new() { { "_id", 2 }, { "programaEducativo", carrera.ToLowerInvariant() }, { "descripcion", carrera } }]);
            await db.GetCollection<BsonDocument>("especialidades_bachillerato").InsertOneAsync(BsonDocument.Parse("{_id:1,escuela:'Norte',municipio:'Tula'}"));
            await db.GetCollection<BsonDocument>("alumnos").InsertManyAsync(Enumerable.Range(1, 7).Select(i => new BsonDocument
            {
                { "_id", i }, { "matricula", i == 2 ? "1" : i == 7 ? "6" : i.ToString() },
                { "programaEducativoId", i == 3 ? 2 : 1 }, { "periodoEscolar", i == 4 ? "2026-2" : "2026-3" }
            }));
            await db.GetCollection<BsonDocument>("datos_bachillerato").InsertManyAsync(new[] { 1, 1, 2, 3, 4, 6, 7 }.Select(i =>
                new BsonDocument { { "alumnoId", i }, { "especialidadBachilleratoId", 1 }, { "promedioGeneral", i == 7 ? 9 : 8 } }));
            var conexion = new ConsultaBachilleratosAtlas(new ConfiguracionCarga { Conexion = uri, BaseDatos = db.DatabaseNamespace.DatabaseName });
            var servicio = new ConsultarAnalitica(conexion, new FuenteAnaliticaAtlas(conexion));
            var informe = await servicio.EjecutarAsync("2026-3", null, default);
            Assert.Equal((2, 1, 2), (informe.Resultado.Total, informe.Duplicados, informe.Conflictos));
            Assert.Equal(1, informe.Resultado.Desconocida.Total);
            Assert.Null(informe.Resultado.General);
            await Assert.ThrowsAsync<FiltroRankingInvalidoException>(() => servicio.EjecutarAsync("2026-3", "Ajena", default));
            var id = Assert.Single(informe.Resultado.Variantes).Variante.Origen.Id;
            Assert.True(await servicio.ConfirmarEquivalenciaAsync("2026-3", carrera, 0, id, "Norte", "N", default));
            Assert.True(await servicio.ConfirmarEquivalenciaAsync("2026-3", carrera, 0, id, "Norte", "N", default));
            Assert.False(await servicio.ConfirmarEquivalenciaAsync("2026-3", carrera, 0, id, "Norte", "Otro", default));
            var resultado = await servicio.EjecutarAsync("2026-3", carrera, default);
            Assert.Equal(1, resultado.Version);
            Assert.Equal("N", Assert.Single(resultado.Resultado.Planteles).Corto);
        }
        finally { await cliente.DropDatabaseAsync(db.DatabaseNamespace.DatabaseName); }
    }
}
