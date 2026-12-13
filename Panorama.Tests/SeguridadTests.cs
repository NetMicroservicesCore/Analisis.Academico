using System.Buffers.Binary;
using System.Net;
using System.Text.RegularExpressions;
using Analisis.Academico.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Seguridad;
using Panorama.Domain.Seguridad;
using Panorama.Infrastructure.Seguridad;
using SkiaSharp;
using Xunit;

namespace Panorama.Tests;

/// <summary>Ejercicios de CU-06 sin escrituras ni mensajes a servicios institucionales.</summary>
public class SeguridadTests
{
    /// <summary>CA-06-01,05,10,11. Recorre HTTP con cookies reales y un buzón sintético sin salidas SMTP.</summary>
    [ImportacionMatriculaTests.ReplicaFact]
    public async Task Mvc_AltaHastaSalidaConRolesYRetornoSeguro()
    {
        var uri = Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")!;
        var cliente = new MongoClient(uri);
        string nombre = "sammvs_test_" + Guid.NewGuid().ToString("N");
        try
        {
            var db = cliente.GetDatabase(nombre);
            await Seguridad001.AplicarAsync(db, default);
            using var host = new HostPruebas();
            var correo = new Correo();
            using var web = host.WithWebHostBuilder(b =>
            {
                b.UseSetting("ConnectionStrings:SeguridadAtlas", uri);
                b.UseSetting("Seguridad:BaseDatos", nombre);
                b.UseSetting("Seguridad:ExigirAcceso", "true");
                b.UseSetting("Seguridad:Origen", "https://localhost");
                b.UseSetting("Seguridad:Dominios:0", "example.invalid");
                b.UseSetting("Seguridad:Correo:Host", "smtp.example.invalid");
                b.UseSetting("Seguridad:Correo:Usuario", "demo");
                b.UseSetting("Seguridad:Correo:Clave", "simulada");
                b.UseSetting("Seguridad:Correo:Remitente", "avisos@example.invalid");
                b.ConfigureServices(s =>
                {
                    foreach (var servicio in s.Where(x => !x.IsKeyedService && x.ImplementationType == typeof(ServicioAvisos)).ToList())
                        s.Remove(servicio);
                    s.AddSingleton<IEmisorCorreo>(correo);
                });
            });
            using var navegador = web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
            using var scope = web.Services.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IRepositorioUsuarios>();
            Assert.Equal(HttpStatusCode.Redirect, (await navegador.GetAsync("/")).StatusCode);
            var registro = new Dictionary<string, string>
            {
                {"__RequestVerificationToken",await TokenAsync(navegador,"/Cuenta/Registro")},
                {"Usuario","usuario.mvc"},{"Clave","Mi clave de prueba Única 999"},{"Confirmacion","Mi clave de prueba Única 999"},
                {"Nombres","Prueba"},{"PrimerApellido","Sintética"},{"Correo","cuenta@example.invalid"},{"Rol","Administrador"}
            };
            var incorrecta = new Dictionary<string, string>(registro) { ["Confirmacion"] = "distinta", ["Correo"] = "demo@otro.invalid" };
            var invalida = await navegador.PostAsync("/Cuenta/Registro", new FormUrlEncodedContent(incorrecta));
            var texto = WebUtility.HtmlDecode(await invalida.Content.ReadAsStringAsync());
            Assert.Contains("Las contraseñas no coinciden", texto);
            Assert.Contains("correo institucional autorizado", texto);
            Assert.DoesNotContain(registro["Clave"], texto);
            Assert.Empty(await repo.ListarAsync(EstadoCuenta.Pendiente, 1, default));
            var alta = await navegador.PostAsync("/Cuenta/Registro", new FormUrlEncodedContent(registro));
            Assert.Equal(HttpStatusCode.Redirect, alta.StatusCode);
            var cuenta = Assert.Single(await repo.ListarAsync(EstadoCuenta.Pendiente, 1, default));
            Assert.Equal(Rol.Consulta, cuenta.Rol);
            var despachar = scope.ServiceProvider.GetRequiredService<DespacharAvisos>();
            Assert.True(await despachar.EjecutarAsync("https://localhost", default));
            string enlace = correo.Texto.Split(" en ")[1];
            string token = await TokenAsync(navegador, enlace);
            Assert.Null((await repo.LeerAsync(cuenta.Id, default))!.Verificado);
            var verificado = await navegador.PostAsync("/Cuenta/Verificar", new FormUrlEncodedContent(new Dictionary<string, string>
            {{"__RequestVerificationToken",token},{"token",enlace.Split("token=")[1]}}));
            Assert.Equal(HttpStatusCode.Redirect, verificado.StatusCode);
            cuenta = (await repo.LeerAsync(cuenta.Id, default))!;
            Assert.True(await repo.ResolverAsync(null, cuenta.Id, cuenta.Version, Rol.Administrador, default));
            var admin = cuenta.Id;
            var login = new Dictionary<string, string>
            {
                {"__RequestVerificationToken",await TokenAsync(navegador,"/Cuenta/Login")},
                {"Usuario",registro["Usuario"]},{"Clave",registro["Clave"]},{"returnUrl","https://example.invalid"}
            };
            var sesion = await navegador.PostAsync("/Cuenta/Login", new FormUrlEncodedContent(login));
            Assert.Equal("/", sesion.Headers.Location?.OriginalString);
            var cookie = sesion.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("__Host-SAMMVS.Auth="));
            Assert.Contains("secure", cookie.ToLowerInvariant());
            Assert.Contains("httponly", cookie.ToLowerInvariant());
            Assert.Contains("samesite=lax", cookie.ToLowerInvariant());
            Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync("/Usuarios/Pendientes")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync("/")).StatusCode);
            var fin = await navegador.PostAsync("/Cuenta/Salir", new FormUrlEncodedContent(new Dictionary<string, string>
                {{"__RequestVerificationToken",await TokenAsync(navegador,"/")}}));
            Assert.Equal(HttpStatusCode.Redirect, fin.StatusCode);
            Assert.Equal(HttpStatusCode.Redirect, (await navegador.GetAsync("/")).StatusCode);
            var hash = scope.ServiceProvider.GetRequiredService<IProtectorContrasenas>().Crear(registro["Clave"]);
            await repo.RegistrarAsync(new Alta("lector", "lector@example.invalid", "Demo", "Prueba", null, null, hash), default);
            var lector = Assert.Single(await repo.ListarAsync(EstadoCuenta.Pendiente, 1, default));
            Assert.True(await repo.VerificarAsync(new(lector.Id, lector.Correo, 0, DateTime.UtcNow.AddHours(1)), default));
            Assert.True(await repo.ResolverAsync(admin, lector.Id, 1, Rol.Consulta, default));
            login["Usuario"] = "lector";
            login["__RequestVerificationToken"] = await TokenAsync(navegador, "/Cuenta/Login");
            Assert.Equal(HttpStatusCode.Redirect, (await navegador.PostAsync("/Cuenta/Login", new FormUrlEncodedContent(login))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync("/")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await navegador.GetAsync("/Usuarios/Pendientes")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await navegador.GetAsync("/Matricula")).StatusCode);
            lector = (await repo.LeerAsync(lector.Id, default))!;
            Assert.True(await repo.ResolverAsync(admin, lector.Id, lector.Version, null, default));
            Assert.Equal(HttpStatusCode.Redirect, (await navegador.GetAsync("/")).StatusCode);
        }
        finally { await cliente.DropDatabaseAsync(nombre); }
    }

    /// <summary>Reloj UTC controlado para verificar el límite sin esperar diez minutos.</summary>
    private sealed class Reloj : TimeProvider
    {
        /// <summary>Instante inicial del ejemplo.</summary>
        public DateTimeOffset Instante { get; set; } = new(2026, 12, 13, 14, 3, 20, TimeSpan.Zero);
        /// <inheritdoc/>
        public override DateTimeOffset GetUtcNow() => Instante;
    }

    /// <summary>Captura de correo sintético para probar fallos sin SMTP.</summary>
    private sealed class Correo : IEmisorCorreo
    {
        /// <summary>Controla errores simulados.</summary>
        public bool Fallar { get; set; }
        /// <summary>Texto de la última entrega.</summary>
        public string Texto { get; private set; } = "";
        /// <inheritdoc/>
        public Task EnviarAsync(string correo, string asunto, string mensaje, string id, CancellationToken ct)
        {
            if (Fallar) throw new IOException();
            Texto = mensaje;
            return Task.CompletedTask;
        }
    }

    /// <summary>CA-06-06,07. Fallos consecutivos, reinicio y límites inclusivos del bloqueo.</summary>
    [Fact]
    public void Bloqueo_SoloQuintoFalloYDiezMinutosExactos()
    {
        var ahora = new Reloj().Instante.UtcDateTime;
        var cuenta = new CuentaUsuario("1", "demo", "demo@example.invalid", EstadoCuenta.Activa, Rol.Consulta, ahora, 0, 0, 0, null);
        for (int i = 1; i <= 4; i++)
        {
            cuenta = cuenta.Intentar(false, ahora);
            Assert.Null(cuenta.Hasta);
            Assert.Equal(i, cuenta.Fallos);
        }
        Assert.Equal(1, cuenta.Intentar(true, ahora).Intentar(false, ahora).Fallos);
        cuenta = cuenta.Intentar(false, ahora);
        Assert.Equal(ahora.AddMinutes(10), cuenta.Hasta);
        Assert.Same(cuenta, cuenta.Intentar(true, ahora.AddMinutes(10).AddMilliseconds(-1)));
        Assert.Same(cuenta, cuenta.Intentar(false, ahora.AddMinutes(3)));
        Assert.Equal(1, cuenta.Intentar(false, ahora.AddMinutes(10)).Fallos);
        Assert.Equal(0, cuenta.Intentar(true, ahora.AddMinutes(10)).Fallos);
    }

    /// <summary>CA-06-04. Comprueba formato V3, PRF, iteraciones y salt único con la configuración del host.</summary>
    [Fact]
    public void Hash_MismaClaveProduceSalesDiferentes()
    {
        using var host = new HostPruebas();
        var protector = host.Services.GetRequiredService<IProtectorContrasenas>();
        const string clave = "Prueba sintética de seguridad";
        var hash = protector.Crear(clave);
        var datos = Convert.FromBase64String(hash);
        Assert.Equal(1, datos[0]);
        Assert.Equal(2, BinaryPrimitives.ReadInt32BigEndian(datos.AsSpan(1)));
        Assert.True(BinaryPrimitives.ReadInt32BigEndian(datos.AsSpan(5)) >= 220000);
        Assert.True(BinaryPrimitives.ReadInt32BigEndian(datos.AsSpan(9)) >= 16);
        Assert.False(datos.AsSpan(13, 16).SequenceEqual(Convert.FromBase64String(protector.Crear(clave)).AsSpan(13, 16)));
        Assert.True(protector.Verificar(hash, clave).Correcta);
        Assert.False(protector.Verificar(hash, clave + " ").Correcta);
        Assert.False(protector.Verificar(null, clave).Correcta);
    }

    /// <summary>CA-06-03. Valida contenido real y dimensiones de la imagen de salida.</summary>
    [Fact]
    public async Task Foto_SoloAceptaFormatoRealYLimitaSalida()
    {
        using var original = new SKBitmap(640, 320);
        using var png = original.Encode(SKEncodedImageFormat.Png, 100);
        var procesador = new ProcesadorFoto();
        var foto = await procesador.ProcesarAsync(png.AsStream(), "foto.png", "image/png", default);
        using var salida = SKBitmap.Decode(foto);
        Assert.Equal((256, 128), (salida.Width, salida.Height));
        await Assert.ThrowsAsync<FotoInvalidaException>(() => procesador.ProcesarAsync(png.AsStream(), "foto.jpg", "image/jpeg", default));
        await Assert.ThrowsAsync<FotoInvalidaException>(() => procesador.ProcesarAsync(new MemoryStream([1, 2, 3]), "foto.jpg", "image/jpeg", default));
    }

    /// <summary>Extrae el token antifalsificación emitido por Razor para una solicitud del mismo cliente.</summary>
    private static async Task<string> TokenAsync(HttpClient cliente, string ruta)
    {
        var html = await cliente.GetStringAsync(ruta);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        return token;
    }

    /// <summary>CA-06-01,11,12. Panorama sigue público. Los POST requieren antifalsificación.</summary>
    [Fact]
    public async Task Evaluacion_InicioPublicoYAdministracionProtegida()
    {
        using var host = new HostPruebas();
        using var cliente = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await cliente.GetAsync("/Usuarios/Pendientes")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await cliente.GetAsync("/Cuenta/Foto")).StatusCode);
        foreach (var ruta in new[] { "/Cuenta/Login", "/Cuenta/Registro" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostAsync(ruta, null)).StatusCode);
            var token = await TokenAsync(cliente, ruta);
            var respuesta = await cliente.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>
            {{"__RequestVerificationToken",token},{"Usuario"," "},{"Clave"," "}}));
            var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
            Assert.Contains("Escribe tu usuario.", html);
            Assert.Contains("Escribe tu contraseña.", html);
            if (ruta.EndsWith("Registro")) Assert.Contains("Escribe tu nombre.", html);
        }
    }

    /// <summary>CA-06-02,05,08,09,10,13. Comprueba persistencia, concurrencia, avisos, verificación y revocación.</summary>
    [ImportacionMatriculaTests.ReplicaFact]
    public async Task Atlas_RegistroAprobacionBloqueoConAvisoUnico()
    {
        var cliente = new MongoClient(Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")!);
        var nombre = "sammvs_test_" + Guid.NewGuid().ToString("N");
        var db = cliente.GetDatabase(nombre);
        try
        {
            await Seguridad001.AplicarAsync(db, default);
            await Seguridad001.AplicarAsync(db, default);
            var reloj = new Reloj();
            var repo = new UsuariosAtlas(db, reloj);
            var correo = new Correo();
            var tokens = new ProtectorVerificacion(new EphemeralDataProtectionProvider());
            using var host = new HostPruebas();
            var claves = host.Services.GetRequiredService<IProtectorContrasenas>();
            var servicio = new SeguridadUsuarios(repo, claves, new ProcesadorFoto(), tokens, reloj);
            var despacho = new DespacharAvisos(repo, repo, tokens, correo, reloj);
            const string origen = "https://example.invalid";
            const string clave = "Una prueba de inicio sintética";
            var alta = new Alta("Demo", "demo@example.invalid", "Prueba", "Local", null, null, claves.Crear(clave));
            await Task.WhenAll(repo.RegistrarAsync(alta, default), repo.RegistrarAsync(alta with { Usuario = "DEMO" }, default));
            var cuenta = Assert.Single(await repo.ListarAsync(EstadoCuenta.Pendiente, 1, default));
            Assert.Null(await servicio.AutenticarAsync("demo", clave, default));
            Assert.False(await repo.ResolverAsync(null, cuenta.Id, 0, Rol.Administrador, default));
            Assert.True(await despacho.EjecutarAsync(origen, default));
            string anterior = correo.Texto.Split("token=")[1];
            reloj.Instante = reloj.Instante.AddMinutes(3);
            await repo.ReenviarAsync("DEMO@EXAMPLE.INVALID", default);
            Assert.False(await servicio.VerificarAsync(anterior, default));
            Assert.True(await despacho.EjecutarAsync(origen, default));
            string actual = correo.Texto.Split("token=")[1];
            Assert.True(await servicio.VerificarAsync(actual, default));
            Assert.False(await servicio.VerificarAsync(actual, default));
            Assert.Null(await servicio.AutenticarAsync("demo", clave, default));
            cuenta = (await repo.LeerAsync(cuenta.Id, default))!;
            Assert.True(await repo.ResolverAsync(null, cuenta.Id, cuenta.Version, Rol.Administrador, default));
            var segunda = new SeguridadUsuarios(new UsuariosAtlas(db, reloj), claves, new ProcesadorFoto(), tokens, reloj);
            await Task.WhenAll(Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? servicio : segunda).AutenticarAsync("demo", "incorrecta", default)));
            cuenta = (await repo.LeerAsync(cuenta.Id, default))!;
            Assert.Equal(5, cuenta.Fallos);
            Assert.Equal(reloj.Instante.AddMinutes(10).UtcDateTime, cuenta.Hasta);
            Assert.Null(await servicio.AutenticarAsync("demo", clave, default));
            correo.Fallar = true;
            await Assert.ThrowsAsync<SeguridadNoDisponibleException>(() => despacho.EjecutarAsync(origen, default));
            correo.Fallar = false;
            reloj.Instante = reloj.Instante.AddMinutes(2);
            Assert.True(await despacho.EjecutarAsync(origen, default));
            Assert.Contains("10 minutos", correo.Texto);
            Assert.False(await despacho.EjecutarAsync(origen, default));
            reloj.Instante = reloj.Instante.AddMinutes(8);
            var sesion = await servicio.AutenticarAsync("demo", clave, default);
            Assert.NotNull(sesion);
            Assert.Equal(0, sesion.Fallos);
            Assert.True(await servicio.ValidarSesionAsync(sesion.Id, "Administrador", sesion.Seguridad, default));
            Assert.False(await repo.ResolverAsync(sesion.Id, sesion.Id, sesion.Version, null, default));
            Assert.False(await servicio.ValidarSesionAsync(sesion.Id, "Consulta", sesion.Seguridad, default));
            var tabla = db.GetCollection<BsonDocument>("usuarios");
            await Assert.ThrowsAsync<MongoWriteException>(() => tabla.InsertOneAsync(new BsonDocument("usuario", "incompleto")));
        }
        finally { await cliente.DropDatabaseAsync(nombre); }
    }
}
