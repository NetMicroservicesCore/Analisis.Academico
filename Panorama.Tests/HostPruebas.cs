using Analisis.Academico.Controllers;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Panorama.Tests;

public class HostPruebas : WebApplicationFactory<HomeController>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(s =>
        {
            s.AddDataProtection().UseEphemeralDataProtectionProvider();
        });
    }
}
