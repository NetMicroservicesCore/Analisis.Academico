using Analisis.Academico.Services;
using Analisis.Academico.Extensions;
using Panorama.Application.Matricula;
using Panorama.Infrastructure.Matricula;
using Panorama.Application;
using Panorama.Infrastructure;
using Panorama.Application.Bachilleratos;
using Panorama.Infrastructure.Bachilleratos;
using Panorama.Application.Estudio;
using Panorama.Infrastructure.Estudio;

var builder = WebApplication.CreateBuilder(args);

// El proceso de despliegue termina antes de exponer rutas HTTP.
if (args.Contains("--seguridad-migrar"))
{
    await Analisis.Academico.Extensions.DespliegueSeguridad.MigrarAsync(builder.Configuration);
    return;
}

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSeguridadAcademica(builder.Configuration);
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IFuentePanorama, FuenteDemostracion>();
builder.Services.AddScoped<ConsultarPanorama>();
builder.Services.AddSingleton<ConsultaBachilleratosAtlas>();
builder.Services.AddSingleton<IConsultaBachilleratos>(sp => sp.GetRequiredService<ConsultaBachilleratosAtlas>());
builder.Services.AddSingleton<IFuenteRanking, FuenteRankingAtlas>();
builder.Services.AddScoped<ConsultarRanking>();
// CU-05 reutiliza la conexión de Bachilleratos y aísla sus reglas de aportación y exportación.
builder.Services.AddSingleton<IFuenteAnalitica, FuenteAnaliticaAtlas>();
builder.Services.AddSingleton<IExportadorAnalitica, ExportadorAnalitica>();
builder.Services.AddScoped<ConsultarAnalitica>();
// CU-04 usa la conexión de Bachilleratos y una regla de cohorte independiente por periodo.
builder.Services.AddSingleton(builder.Configuration.GetSection("EstudioAcademico").Get<OpcionesEstudio>() ?? new());
builder.Services.AddSingleton<IFuenteEstudio, FuenteEstudioAtlas>();
builder.Services.AddSingleton<IMotorLogistico, MotorLogistico>();
builder.Services.AddScoped<ConsultarEstudioAcademico>();

builder.Services.AddSingleton(sp =>
{
    var cfg=sp.GetRequiredService<IConfiguration>();
    var options=cfg.GetSection("Importacion").Get<ConfiguracionCarga>() ?? new();
    options.Periodos=cfg.GetSection("Importacion:Periodos").Get<string[]>() ?? ["2026-3"];
    // Respeta la conexión explícita del entorno de pruebas o despliegue antes de usar la sección institucional.
    options.Conexion = cfg.GetConnectionString("MatriculaAtlas") ?? cfg["MongoDb:ConnectionString"] ?? options.Conexion;
    // Usa el destino específico de la importación si está definido, o la base institucional de appsettings.
    options.BaseDatos = cfg["Importacion:BaseDatos"] ?? cfg["MongoDb:Database"] ?? options.BaseDatos;
    return options;
});
builder.Services.AddSingleton<IImportadorMatricula, ImportadorMatricula>();
builder.Services.AddSingleton<AlmacenCarga>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<AlmacenCarga>());
var app = builder.Build();
// Operación de TI sin endpoint web ni credenciales predeterminadas.
if (args.Contains("--primer-administrador"))
{
    await DespliegueSeguridad.AdministradorAsync(app.Services);
    return;
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseSeguridadAcademica();


app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
