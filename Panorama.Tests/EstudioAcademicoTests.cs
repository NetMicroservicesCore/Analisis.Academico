using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Bachilleratos;
using Panorama.Application.Estudio;
using Panorama.Application.Matricula;
using Panorama.Domain.Estudio;
using Panorama.Infrastructure.Bachilleratos;
using Panorama.Infrastructure.Estudio;
using Xunit;

namespace Panorama.Tests;

/// <summary>Verificaciones reproducibles de CU-04 sobre datos no institucionales.</summary>
public class EstudioAcademicoTests
{
    /// <summary>CA-04-04. Los marcadores y las letras determinan presencia, independientemente del sexo del progenitor.</summary>
    [Fact]
    public void Familia_NormalizaYSeparaAusencias()
    {
        foreach (var ausente in new[] { "", "Án-gel", "No aplica", "Ninguno", "NO TIENE", "Sin datos", "FINADO", "No hay", "SIN PADRE" })
        {
            Assert.Null(Familia.Estructura(ausente, null));
            Assert.Equal(1, Familia.Estructura("Ángela", ausente));
            Assert.Equal(1, Familia.Estructura(ausente, "Ángela"));
        }
        Assert.Equal(0, Familia.Estructura("Ángela", "Rodrigo"));
    }

    /// <summary>CA-04-03 y 05. Los cortes son estrictos para bajo, inclusivos para alto y las fusiones son contiguas.</summary>
    [Fact]
    public void CortesYFusion_RespetanLimites()
    {
        foreach (decimal corte in new[] { 7m, 7.5m, 8m })
        {
            var x = new Observacion(0, false, corte, 0, null);
            Assert.False(x.Evento(corte));
            Assert.True((x with { Nota = corte - .01m }).Evento(corte));
            Assert.True((x with { Nota = 9 }).Evento(null));
        }
        Assert.Equal(14, Familia.Ingreso("20001 Ó Más")!.Orden);
        Assert.Equal(3, Familia.Ingreso("$10001 A$12500")!.Nivel);
        Assert.Null(Familia.Ingreso("3000 A 7000"));
        Assert.Null(Familia.Ingreso("3001 A 4000", 4001));
        Assert.Equal(new[] { 69, 70, 30 }, Familia.Fusionar([40, 29, 70, 30]).Bloques.Select(b => b.N));
        Assert.Single(Familia.Fusionar([0, 0, 0, 0]).Bloques);
    }

    /// <summary>Genera la cohorte balanceada del ejemplo, opcionalmente con efecto opuesto entre niveles.</summary>
    private static Cohorte Ejemplo(bool interaccion = false)
    {
        List<Observacion> filas = [];
        foreach (var nivel in Familia.Rangos.GroupBy(r => r.Nivel).Select(g => g.First()))
            for (int sexo = 0; sexo < 2; sexo++)
                for (int carrera = 0; carrera < 4; carrera++)
                    for (int familia = 0; familia < 2; familia++)
                        for (int j = 0; j < 10; j++)
                        {
                            int bajos = familia == 0 ? 2 : !interaccion ? 4 : nivel.Nivel < 2 ? 1 : 7;
                            filas.Add(new(carrera, sexo == 1, j < bajos ? 6.9m : j < 8 ? 8 : 9, familia, nivel));
                        }
        return new(filas.ToArray(), [], []);
    }

    /// <summary>CA-04-07 a 09. Reproduce Fisher, Wilson, OR, Wald y contraste de sensibilidad en los mismos 640 casos.</summary>
    [Fact]
    public void Ejemplo_AjusteBalanceado_ConservaOR()
    {
        var servicio = new ConsultarEstudioAcademico(null!, null!, new MotorLogistico(), new());
        var informe = servicio.Analizar(Ejemplo(), default);
        Assert.Equal(640, informe.Base.M);
        Assert.Equal(7.98m, informe.Estructuras[0].Media);
        Assert.Equal(7.76m, informe.Estructuras[1].Media);
        Assert.Equal(.1598474599, informe.Bajo.Cruda.Ambos.Inferior!.Value, 9);
        Assert.Equal(4.469204631e-8, informe.Bajo.Cruda.Fisher!.Value, 13);
        Assert.Equal(1, informe.Bajo.Interaccion!.P, 6);
        Assert.Equal(1, informe.Alto.Ajustados[0].OR, 6);
        Assert.All(informe.Sensibilidad, m =>
        {
            Assert.Null(m.Error);
            Assert.Equal(8d / 3, m.Ajustados[0].OR, 6);
            Assert.Equal(1.8723647668, m.Ajustados[0].Inferior, 6);
            Assert.Equal(3.7979304232, m.Ajustados[0].Superior, 6);
        });
        var prueba = servicio.Analizar(Ejemplo(true), default).Bajo.Interaccion!;
        Assert.True(prueba.P < 0.05);
        Assert.Equal(4, prueba.Efectos.Length);
        Assert.True(prueba.Efectos[0].OR < 1 && prueba.Efectos[3].OR > 1);
    }

    /// <summary>CA-04-06 y 08. Conserva descriptivos con faltantes y rechaza separación, rango insuficiente y eventos constantes.</summary>
    [Fact]
    public void Incompletos_YSeparacion_SeDiagnostican()
    {
        var motor = new MotorLogistico();
        var servicio = new ConsultarEstudioAcademico(null!, null!, motor, new());
        var r = servicio.Analizar(new([new(0, true, 7, 1, null), new(1, false, 9, null, Familia.Rangos[0])], [], []), default);
        Assert.Equal((2, 1, 1, 0), (r.Base.P, r.Base.F, r.Base.I, r.Base.M));
        Assert.NotNull(r.Bajo.Error);
        Assert.True(Estadistica.Wilson(0, 10).Superior > 0);
        Assert.True(Estadistica.Wilson(10, 10).Inferior < 1);
        Assert.Null(Estadistica.Wilson(0, 0).Valor);
        Assert.NotNull(motor.AjustarLogistica([new([1, 0], 10, 0), new([1, 1], 10, 10)], default).Error);
        Assert.NotNull(motor.AjustarLogistica([new([1, 0], 10, 5)], default).Error);
        Assert.NotNull(motor.AjustarLogistica([new([1], 10, 0)], default).Error);
    }

    /// <summary>CA-04-09. Las notas en los límites cambian los conteos sin cambiar las filas de los ajustes.</summary>
    [Fact]
    public void Sensibilidad_CambiaEventosSinModificarM()
    {
        var servicio = new ConsultarEstudioAcademico(null!, null!, new MotorLogistico(), new());
        var corte = Ejemplo();
        corte.Datos[0] = corte.Datos[0] with { Nota = 7m };
        corte.Datos[5] = corte.Datos[5] with { Nota = 7.5m };
        var r = servicio.Analizar(corte, default);
        Assert.Equal(new[] { 191, 192, 193 }, r.Sensibilidad.Select(m => m.Eventos));
        Assert.Equal(640, r.Base.M);
        Assert.All(r.Sensibilidad, m => Assert.Null(m.Error));
    }

    /// <summary>CA-04-02. Solo una configuración explícita por periodo puede rotular una cohorte como certificada.</summary>
    [Theory]
    [InlineData("PrimerCuatrimestre", "aproximación")]
    [InlineData("Certificada", "certificado")]
    [InlineData("SinRegla", "pendiente")]
    public async Task Cohorte_DistingueCriterioPorPeriodo(string regla, string esperado)
    {
        var fuente = new Fuente(false);
        var opciones = new OpcionesEstudio { Cohortes = { ["2026-3"] = regla } };
        var servicio = new ConsultarEstudioAcademico(fuente, fuente, new MotorLogistico(), opciones);
        Assert.Contains(esperado, (await servicio.EjecutarAsync(null, default)).Criterio);
    }

    /// <summary>Doble de catálogo y lectura sin red para navegar el flujo MVC y simular una desconexión.</summary>
    private sealed class Fuente(bool falla) : IConsultaBachilleratos, IFuenteEstudio
    {
        /// <inheritdoc/>
        public Task<IReadOnlyList<string>> PeriodosAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>(["2026-3"]);
        /// <inheritdoc/>
        public Task<ResultadoPlanteles> ConsultarAsync(string periodo, CancellationToken ct, string? carrera = null) =>
            Task.FromResult(new ResultadoPlanteles([], 0));
        /// <inheritdoc/>
        public Task<Cohorte> LeerCohorteAsync(string periodo, bool primerCuatrimestre, CancellationToken ct) =>
            falla ? throw new InvalidOperationException("confidencial") : Task.FromResult(Ejemplo());
    }

    /// <summary>CA-04-01, 10 y 12. El informe agregado y el fallo 503 conservan el periodo sin filtrar detalles internos.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Mvc_Estudio_RespetaContrato(bool falla)
    {
        using var host = new HostPruebas();
        var fuente = new Fuente(falla);
        using var web = host.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.AddSingleton<IConsultaBachilleratos>(fuente);
            s.AddSingleton<IFuenteEstudio>(fuente);
        }));
        using var cliente = web.CreateClient();
        const string ruta = "/BahilleratosManager/EstudioAcademico";
        var manager = await cliente.GetStringAsync("/BahilleratosManager/Manager");
        Assert.Contains("Academico-Familiar", manager);
        Assert.Contains(ruta, manager);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.GetAsync(ruta + "?periodo=extrano")).StatusCode);
        var resp = await cliente.GetAsync(ruta);
        var html = await resp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("confidencial", html);
        if (falla)
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, resp.StatusCode);
            Assert.Contains("Reintentar", html);
            return;
        }
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("2.67 [1.87", html);
        Assert.Contains("grafica-ingreso", html);
        Assert.Contains("grafica-carrera", html);
        Assert.Contains("pendiente de validaci", html);
        Assert.DoesNotContain("nombrePadre", html);
    }

    /// <summary>CA-04-02 a 06. Replica aislada con programa parecido, sexo Otro, duplicados y referencias ausentes.</summary>
    [ImportacionMatriculaTests.ReplicaFact]
    public async Task Atlas_FiltraPorNombreExacto_YConciliaPerdidas()
    {
        var uri = Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")!;
        var cliente = new MongoClient(uri);
        var db = cliente.GetDatabase("sammvs_test_" + Guid.NewGuid().ToString("N"));
        // Obtiene únicamente colecciones de la base temporal de esta prueba.
        IMongoCollection<BsonDocument> Col(string nombre) => db.GetCollection<BsonDocument>(nombre);
        try
        {
            await Col("programas_educativos").InsertManyAsync(CarrerasManager.Permitidas.Append(CarrerasManager.Permitidas[0] + " EXTRA")
                .Select((nombre, i) => new BsonDocument { { "_id", i }, { "programaEducativo", nombre } }));
            await Col("grupos").InsertOneAsync(BsonDocument.Parse("{_id:1,cuatrimestre:1}"));
            await Col("alumnos").InsertManyAsync(Enumerable.Range(1, 12).Select(i => new BsonDocument
            {
                {"_id",i},{"matricula",i==11?"10":i.ToString()},{"grupoId",i==12?2:1},{"programaEducativoId",i==9?4:0},
                {"periodoEscolar",i==8?"2026-2":"2026-3"},{"sexo",i==5?"Otro":" Mujer "},{"descripcionPrograma",CarrerasManager.Permitidas[0]}
            }));
            var notas = new BsonValue[] { 0, 0.01, "7,5", 10, 7, "7..2", 10.01, 8, 8, 7, 8, 9 };
            await Col("datos_bachillerato").InsertManyAsync(notas.Select((x, i) => new BsonDocument { { "alumnoId", i + 1 }, { "promedioGeneral", x } }));
            await Col("padres_familia").InsertManyAsync([BsonDocument.Parse("{alumnoId:2,nombrePadre:'Ficticio',ingresosFamiliares:'$1000 A $2000'}"),
                BsonDocument.Parse("{alumnoId:3,nombreMadre:'Ficticia'}"),BsonDocument.Parse("{alumnoId:4}"),BsonDocument.Parse("{alumnoId:4}")]);
            var fuente = new FuenteEstudioAtlas(new ConsultaBachilleratosAtlas(new ConfiguracionCarga { Conexion = uri, BaseDatos = db.DatabaseNamespace.DatabaseName }));
            var c = await fuente.LeerCohorteAsync("2026-3", true, default);
            var d = c.Flujo[0];
            Assert.Equal((10, 9, 2, 3, 1, 3, 1), (d.Seleccionados, d.Elegibles, d.Identidad, d.Nota, d.Sexo, d.Validos, d.Completos));
            Assert.All(c.Datos, x => Assert.True(x.Mujer));
            Assert.Equal(1, c.Incidencias["Documentos familiares múltiples"]);
            Assert.Equal(4, (await fuente.LeerCohorteAsync("2026-3", false, default)).Datos.Length);
        }
        finally { await cliente.DropDatabaseAsync(db.DatabaseNamespace.DatabaseName); }
    }
}
