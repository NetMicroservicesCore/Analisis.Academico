using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Matricula;
using Panorama.Infrastructure.Bachilleratos;
using Xunit;

namespace Panorama.Tests;

public class ManagerBachilleratosTests
{
    [ImportacionMatriculaTests.ReplicaFact]
    public async Task AgrupaEspecialidades_OrdenaSinRedondear_YCuentaExclusionesUnaVez()
    {
        var uri = Environment.GetEnvironmentVariable("SAMMVS_TEST_MONGO")!;
        var cliente = new MongoClient(uri);
        var db = cliente.GetDatabase("sammvs_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            await db.GetCollection<BsonDocument>("programas_educativos").InsertOneAsync(new BsonDocument
                { { "_id", 10 }, { "programaEducativo", "LICENCIATURA EN CONTADURÍA" } });
            var alumnos = db.GetCollection<BsonDocument>("alumnos");
            await alumnos.InsertManyAsync(Enumerable.Range(1, 10).Select(i => new BsonDocument
                { { "_id", i }, { "programaEducativoId", i == 10 ? 11 : 10 }, { "edad", 18+i }, { "sexo", i==1 ? "Mujer" : "Hombre" }, { "periodoEscolar", i == 9 ? "2026-2" : "2026-3" } }));
            var escuelas = db.GetCollection<BsonDocument>("especialidades_bachillerato");
            BsonDocument Escuela(int id, string nombre, string municipio) => new()
                { { "_id", id }, { "escuela", nombre }, { "municipio", municipio } };
            await escuelas.InsertManyAsync([Escuela(1, "Plantel  Norte", "Centro"), Escuela(2, "PLANTEL NORTE", "Centro"),
                Escuela(3, "Plantel Norte", "Sur"), Escuela(4, "Cero", "Sur")]);
            BsonDocument Nota(int alumno, int escuela, double valor) => new()
                { { "alumnoId", alumno }, { "especialidadBachilleratoId", escuela }, { "promedioGeneral", valor } };
            await db.GetCollection<BsonDocument>("datos_bachillerato").InsertManyAsync([
                Nota(1,1,8), Nota(2,2,10), Nota(3,3,9.001), Nota(4,4,0), Nota(5,1,11),
                Nota(6,1,9), Nota(6,1,9), Nota(7,99,7), Nota(9,1,0), Nota(10,1,0)]);
            var consulta = new ConsultaBachilleratosAtlas(new ConfiguracionCarga { Conexion = uri, BaseDatos = db.DatabaseNamespace.DatabaseName });
            var resultado = await consulta.ConsultarAsync("2026-3", default);
            Assert.Equal(4, resultado.Excluidos);
            Assert.Equal(new decimal[] { 9.001m, 9m, 0m }, resultado.Planteles.Select(p => p.Media));
            Assert.Equal(new[] { 1, 2, 1 }, resultado.Planteles.Select(p => p.Estudiantes));
            var norte = resultado.Planteles[1];
            Assert.Equal(3, norte.Total);
            Assert.Equal(8m, norte.Minima);
            Assert.Equal(10m, norte.Maxima);
            Assert.Equal(2, norte.Hombres);
            Assert.Equal(1, norte.Mujeres);
            Assert.Equal((19m + 20m + 23m) / 3, norte.EdadMedia);
            Assert.Empty((await consulta.ConsultarAsync("2026-3", default, "LICENCIATURA EN ADMINISTRACIÓN")).Planteles);
            Assert.Equal(9.00m, resultado.Planteles[0].MediaVisible);
            Assert.Empty((await consulta.ConsultarAsync("sin-registros", default)).Planteles);
        }
        finally { await cliente.DropDatabaseAsync(db.DatabaseNamespace.DatabaseName); }
    }
}
