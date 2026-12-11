using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Analisis.Academico.Controllers;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Matricula;
using Panorama.Infrastructure.Matricula;
using Xunit;

namespace Panorama.Tests;

public class ImportacionMatriculaTests
{
    private const string Columnas = "Matricula|Correo Institucional|Status|NombreCompleto|ApPaterno|ApMaterno|Nombre|Sexo|Grupo|Cuatrimestre|NombreLargo|Abreviatura|Nivel|Campus|CURP|Nacionalidad|Municipio de Nacimiento|EstadoNacimiento|PaisNacimiento|Email|EstadoCivil|FechaNacimiento|Edad|NombreMadre|NivelEstudiosMadre|NombrePadre|NivelEstudiosPadre|IngresosFamiliares|PeriodoEgresoBachillerato|PeriodoIngresoBachillerato|PromedioGeneral|Tutor|Area|Tipo|Escuela|Estado|Pais|Municipio|Calle|Colonia|Municipio1|Estado1|Pais1|CodigoPostal|NoExterno|NoInterno|NombreRecados|TelefonoCasa|TelefonoMovil|TelefonoRecados|ProgramaEducativo|Descripcion";
    private static byte[] Libro(bool invalido = false, bool variantes = false)
    {
        using var wb = new XLWorkbook();
        var sheet = wb.AddWorksheet("Base de datos");
        var columnas = Columnas.Split('|').Reverse().ToArray();
        for (int c = 0; c < columnas.Length; c++)
        {
            string nombre = columnas[c];
            sheet.Cell(1, c + 1).Value = nombre;
            for (int f = 2; f <= 3; f++) sheet.Cell(f, c + 1).Value = nombre switch
            {
                "Matricula" => invalido ? "0001" : "000" + f,
                "Sexo" => f == 2 ? "MUJER" : "Otro",
                "Status" => f == 2 ? "Alta" : "Baja",
                "CURP" => new string('X', 17) + f,
                "Cuatrimestre" => 1,
                "Edad" => 20,
                "PromedioGeneral" => invalido ? 11 : 8,
                "FechaNacimiento" or "PeriodoIngresoBachillerato" => new DateTime(2000, 1, 1),
                "PeriodoEgresoBachillerato" => new DateTime(2020, 1, 1),
                "CodigoPostal" => "01234",
                "Municipio1" => "Domicilio",
                "Municipio de Nacimiento" => "Nacimiento",
                "Descripcion" => f == 2 ? "Desarrollo de software" : "Desarrollo de software (VS)",
                "ProgramaEducativo" => variantes || f == 2 ? "Programa A" : "",
                "Grupo" => "G1",
                _ => "Ejemplo"
            };
        }
        wb.AddWorksheet("Resumen").Cell(1, 1).Value = "Excluir";
        using var output = new MemoryStream(); wb.SaveAs(output); return output.ToArray();
    }
    [Fact]
    public async Task ReporteDeLibroInvalido_MuestraYDescargaSoloLasIncidenciasDelLote()
    {
        using var factory = new HostPruebas();
        using var navegador = factory.CreateClient();
        using var otro = factory.CreateClient();
        static string Campo(string pagina, string nombre) =>
            Regex.Match(pagina, $"name=\"{nombre}\"[^>]*value=\"([^\"]+)").Groups[1].Value;
        var inicio = await navegador.GetStringAsync("/Matricula");
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Libro(true)), "archivo", "revision.xlsx");
        form.Add(new StringContent("2026-3"), "periodo");
        form.Add(new StringContent(Campo(inicio, "__RequestVerificationToken")), "__RequestVerificationToken");
        var recibido = await navegador.PostAsync("/Matricula/Recibir", form);
        var pagina = await recibido.Content.ReadAsStringAsync();
        string folio = Campo(pagina, "id");
        Assert.NotEmpty(folio);
        string url = "/Matricula/DescargarIncidencias?id=" + folio;
        Assert.Equal(HttpStatusCode.NotFound, (await navegador.GetAsync(url)).StatusCode);
        var parametros = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["id"] = folio, ["__RequestVerificationToken"] = Campo(pagina, "__RequestVerificationToken")
        });
        var validado = await navegador.PostAsync("/Matricula/Validar", parametros);
        pagina = WebUtility.HtmlDecode(await validado.Content.ReadAsStringAsync());
        Assert.Contains("Descargar incidencias (CSV)", pagina);
        Assert.Contains("Cómo corregirla", pagina);
        var descarga = await navegador.GetAsync(url);
        descarga.EnsureSuccessStatusCode();
        Assert.Equal("text/csv", descarga.Content.Headers.ContentType?.MediaType);
        var csv = await descarga.Content.ReadAsStringAsync();
        foreach (var texto in new[] { "PromedioGeneral (", "Capture el promedio del certificado", "Identidad repetida dentro del libro." })
        {
            Assert.Contains(texto, pagina);
            Assert.Contains(texto, csv);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await otro.GetAsync(url)).StatusCode);
        await navegador.PostAsync("/Matricula/Cancelar", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["id"] = folio, ["__RequestVerificationToken"] = Campo(pagina, "__RequestVerificationToken")
        }));
        Assert.Equal(HttpStatusCode.NotFound, (await navegador.GetAsync(url)).StatusCode);
    }
    [Fact]
    public async Task LibroInvalido_UbicaErroresSinConexionAtlas()
    {
        var path = Path.GetTempFileName();
        try
        {
            var data = Libro(true); await File.WriteAllBytesAsync(path, data);
            var ctx = new ContextoCarga("prueba", "operador", "2026-3", Convert.ToHexString(SHA256.HashData(data)));
            var result = await new ImportadorMatricula(new()).ProcesarAsync(path, ctx, null, default);
            Assert.Equal(2, result.Invalidas);
            Assert.Contains(result.Incidencias, i => i.Columna == "PromedioGeneral");
            Assert.Contains(result.Incidencias, i => i.Codigo == "IDENTIDAD-DUP");
            Assert.False(result.Apto);
        }
        finally { File.Delete(path); }
    }
    [Fact]
    public async Task TransferenciaIncompleta_DescartaParcialSinHabilitarValidacion()
    {
        string raiz = Path.Combine(Path.GetTempPath(), "sammvs_test_" + Guid.NewGuid().ToString("N"));
        var config = new ConfiguracionCarga { DirectorioTemporal = raiz };
        using var almacen = new Analisis.Academico.Services.AlmacenCarga(config);
        try
        {
            var contexto = new Microsoft.AspNetCore.Http.DefaultHttpContext();
            var controller = new MatriculaController(config, almacen, new ImportadorMatricula(config),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<MatriculaController>.Instance)
            { ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = contexto } };
            using var stream = new MemoryStream(new byte[64]);
            var form = new Microsoft.AspNetCore.Http.FormFile(stream, 0, 1024, "archivo", "prueba.xlsx");
            await Assert.ThrowsAnyAsync<InvalidDataException>(() => controller.Recibir(form, "2026-3", default));
            string dir = Assert.Single(Directory.GetDirectories(raiz));
            Assert.Null(almacen.Leer(dir));
            Assert.Empty(Directory.GetFiles(dir, "*.part"));
            Assert.Empty(Directory.GetFiles(dir, "*.xlsx"));
        }
        finally { if (Directory.Exists(raiz)) Directory.Delete(raiz, true); }
    }
    public sealed class ReplicaFact : FactAttribute
    {
        public ReplicaFact()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")))
                Skip = "Requiere un replica set MongoDB de pruebas.";
        }
    }
    [ReplicaFact]
    public async Task Mvc_RecepcionValidacionConfirmacion_AislaYConcilia()
    {
        var conexion = Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")!;
        string nombre = "sammvs_test_" + Guid.NewGuid().ToString("N");
        var mongo = new MongoClient(conexion);
        var db = mongo.GetDatabase(nombre);
        string dir = Path.Combine(Path.GetTempPath(), nombre);
        try
        {
            using var factory = new HostPruebas().WithWebHostBuilder(b =>
            {
                b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Importacion:DirectorioTemporal"] = dir,
                    // Sustituye la base institucional por una base temporal exclusiva de esta prueba.
                    ["MongoDb:Database"] = nombre,
                    // Ejercita la misma clave de conexión que utiliza Atlas con una réplica de pruebas.
                    ["MongoDb:ConnectionString"] = conexion
                }));
            });
            using var http = factory.CreateClient();
            async Task<(string Html, string Token)> Pagina()
            {
                var html = await http.GetStringAsync("/Matricula");
                string token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)").Groups[1].Value;
                return (html, token);
            }
            async Task<HttpResponseMessage> Post(string accion, string id, string token) =>
                await http.PostAsync("/Matricula/" + accion, new FormUrlEncodedContent(new Dictionary<string, string> { { "id", id }, { "__RequestVerificationToken", token } }));
            var inicio = await Pagina();
            var data = Libro();
            using var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(data), "archivo", "sintetico.xlsx"); form.Add(new StringContent("2026-3"), "periodo");
            form.Add(new StringContent(inicio.Token), "__RequestVerificationToken");
            (await http.PostAsync("/Matricula/Recibir", form)).EnsureSuccessStatusCode();
            var rec = await Pagina();
            Assert.Contains("Recibido", rec.Html);
            string id = Regex.Match(rec.Html, "name=\"id\" value=\"([^\"]+)").Groups[1].Value;
            Assert.NotEmpty(id);
            Assert.Equal(HttpStatusCode.Conflict, (await Post("Confirmar", id, rec.Token)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post("Validar", id, "")).StatusCode);
            using var otro = factory.CreateClient();
            var ajeno = await otro.GetStringAsync("/Matricula"); Assert.DoesNotContain(id, ajeno);
            (await Post("Validar", id, rec.Token)).EnsureSuccessStatusCode();
            var listo = await Pagina(); Assert.Contains(">Listo<", listo.Html);
            Assert.Empty(await (await db.ListCollectionNamesAsync()).ToListAsync());
            (await Post("Confirmar", id, listo.Token)).EnsureSuccessStatusCode();
            var fin = await Pagina(); Assert.Contains("Acuse de guardado", fin.Html);
            (await Post("Confirmar", id, fin.Token)).EnsureSuccessStatusCode();
            var alumnos = await db.GetCollection<BsonDocument>("alumnos").Find(new BsonDocument()).Sort(new BsonDocument("_id", 1)).ToListAsync();
            Assert.Equal(2, alumnos.Count); Assert.Equal("0002", alumnos[0]["_id"].AsString);
            Assert.Equal("Mujer", alumnos[0]["sexo"].AsString); Assert.Equal("Otro", alumnos[1]["sexo"].AsString);
            Assert.True(alumnos[1]["programaEducativoId"].IsBsonNull); Assert.False(alumnos[0].Contains("modalidad"));
            Assert.Equal("Nacimiento", alumnos[0]["lugarNacimiento"]["municipio"].AsString);
            foreach (var col in new[] { "programas_educativos", "grupos", "especialidades_bachillerato" })
                Assert.Equal(1, await db.GetCollection<BsonDocument>(col).CountDocumentsAsync(new BsonDocument()));
            foreach (var col in new[] { "direcciones", "telefonos", "padres_familia", "datos_bachillerato" })
                Assert.Equal(2, await db.GetCollection<BsonDocument>(col).CountDocumentsAsync(new BsonDocument()));
            var domicilio = await db.GetCollection<BsonDocument>("direcciones").Find(new BsonDocument("alumnoId", "0002")).SingleAsync();
            Assert.Equal("Domicilio", domicilio["municipio"].AsString); Assert.Equal("01234", domicilio["codigoPostal"].AsString);
        }
        finally
        {
            await mongo.DropDatabaseAsync(nombre);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
    [ReplicaFact]
    public async Task Confirmar_FalloIntermedioRevierteYReintentoConservaUnAcuse()
    {
        var uri = Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")!;
        var client = new MongoClient(uri);
        var db = client.GetDatabase("sammvs_test_" + Guid.NewGuid().ToString("N"));
        var path = Path.GetTempFileName();
        try
        {
            var bytes = Libro(variantes: true);
            await File.WriteAllBytesAsync(path, bytes);
            var lote = new ContextoCarga("original", "escolar", "2026-3", Convert.ToHexString(SHA256.HashData(bytes)));
            var servicio = new ImportadorMatricula(new() { Conexion = uri, BaseDatos = db.DatabaseNamespace.DatabaseName });
            var plan = await servicio.ProcesarAsync(path, lote, null, default);
            Assert.True(plan.Apto);
            await db.RunCommandAsync<BsonDocument>(new BsonDocument{
                {"create","direcciones"},{"validator",new BsonDocument("campoPrueba",new BsonDocument("$exists",true))}});
            await Assert.ThrowsAnyAsync<MongoException>(() => servicio.ProcesarAsync(path, lote, plan.Firma, default));
            foreach (var nombre in plan.Colecciones.Keys)
                Assert.Equal(0, await db.GetCollection<BsonDocument>(nombre).CountDocumentsAsync(new BsonDocument()));
            await db.RunCommandAsync<BsonDocument>(new BsonDocument { { "collMod", "direcciones" }, { "validator", new BsonDocument() } });
            var resultados = await Task.WhenAll(Enumerable.Range(0, 2).Select(i =>
                servicio.ProcesarAsync(path, lote with { Folio = "intento" + i }, plan.Firma, default)));
            Assert.Equal(resultados[0].FolioGuardado, resultados[1].FolioGuardado);
            Assert.Equal(2, await db.GetCollection<BsonDocument>("alumnos").CountDocumentsAsync(new BsonDocument()));
            var variantesGuardadas = await db.GetCollection<BsonDocument>("alumnos").Find(new BsonDocument()).Sort(new BsonDocument("_id", 1)).ToListAsync();
            Assert.Equal(variantesGuardadas[0]["programaEducativoId"], variantesGuardadas[1]["programaEducativoId"]);
            Assert.Equal("Desarrollo de software", variantesGuardadas[0]["descripcionPrograma"].AsString);
            Assert.Equal("Desarrollo de software (VS)", variantesGuardadas[1]["descripcionPrograma"].AsString);
            Assert.Equal(1, await db.GetCollection<BsonDocument>("programas_educativos").CountDocumentsAsync(new BsonDocument()));
            var incompatible = await servicio.ProcesarAsync(path, lote with { Periodo = "otro-periodo" }, null, default);
            Assert.False(incompatible.Apto);
            Assert.Contains(incompatible.Incidencias, i => i.Codigo == "CONFLICTO");
        }
        finally { File.Delete(path); await client.DropDatabaseAsync(db.DatabaseNamespace.DatabaseName); }
    }
}
