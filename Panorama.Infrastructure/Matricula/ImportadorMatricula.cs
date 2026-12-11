using System.Security.Cryptography;
using System.Text;
using MongoDB.Bson;
using MongoDB.Driver;
using Panorama.Application.Matricula;

namespace Panorama.Infrastructure.Matricula;

public sealed class ImportadorMatricula(ConfiguracionCarga config) : IImportadorMatricula
{
    // Distingue los acuses generados con la variante conservada por matrícula.
    private const string Version = "CU01-v2";
    private readonly Lazy<IMongoDatabase> _db = new(() =>
    {
        if (string.IsNullOrWhiteSpace(config.Conexion) || string.IsNullOrWhiteSpace(config.BaseDatos))
            throw new InvalidOperationException("Configurar el destino de matrícula.");
        var settings=MongoClientSettings.FromConnectionString(config.Conexion);
        settings.ServerSelectionTimeout=TimeSpan.FromSeconds(8);
        return new MongoClient(settings).GetDatabase(config.BaseDatos);
    });
    private static readonly Dictionary<string,string[]> Claves = new()
    {
        ["programas_educativos"]=["programaEducativo"],
        ["especialidades_bachillerato"]=["escuela","estado","municipio","pais","area","tipo"],
        ["grupos"]=["nombreGrupo","campus","nivel","cuatrimestre","programaEducativoId"],
        ["alumnos"]=["_id"], ["direcciones"]=["alumnoId"], ["telefonos"]=["alumnoId"],
        ["padres_familia"]=["alumnoId"], ["datos_bachillerato"]=["alumnoId"]
    };
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string Identidad(BsonDocument doc,IEnumerable<string> campos) =>
        new BsonArray(campos.Select(c=>doc.GetValue(c,BsonNull.Value)).Select(v=>v.IsString?(BsonValue)v.AsString.Trim().ToUpperInvariant():v)).ToJson();

    public async Task<InformeCarga> ProcesarAsync(string archivo,ContextoCarga lote,string? firmaConfirmada,CancellationToken ct)
    {
        var informe=new InformeCarga();
        using(var file=File.OpenRead(archivo))
        {
            var huella=Convert.ToHexString(await SHA256.HashDataAsync(file,ct));
            if(huella!=lote.Huella) throw new InvalidDataException();
        }
        List<Registro> filas;
        try { filas=LectorMatricula.Leer(archivo,config.MaxFilas,informe,ct); }
        catch(Exception e) when(e is not OperationCanceledException and not OutOfMemoryException)
        {
            informe.Incidencias.Add(new(0,"Libro","XLSX","Revisar estructura, contenido permitido, dimensiones y hoja Base de datos."));
            return informe;
        }
        foreach(var fila in filas)
        {
            var padres=fila.Partes["padres_familia"];
            if(padres.TryGetValue("ingresosFamiliares",out var categoria) && config.RangosIngreso.TryGetValue(categoria.AsString,out var rango))
            {
                if(rango.Minimo<0 || rango.Maximo<rango.Minimo) throw new InvalidOperationException("Rango de ingresos mal configurado.");
                padres["ingresoMinimo"]=rango.Minimo;
                padres["ingresoMaximo"]=rango.Maximo.HasValue ? (BsonValue)rango.Maximo.Value : BsonNull.Value;
            }
            var alumno=fila.Partes["alumnos"];
            if(config.Cortes.TryGetValue(lote.Periodo,out var corte) && alumno.TryGetValue("fechaNacimiento",out var fecha) && alumno.TryGetValue("edad",out var edad))
            {
                var nacimiento=fecha.ToUniversalTime().Date;
                int anios=corte.Year-nacimiento.Year;
                if(nacimiento.AddYears(anios)>corte.Date) anios--;
                if(anios!=edad.AsInt32) informe.Incidencias.Add(new(fila.Fila,"Edad","EDAD-CORTE","La edad informada difiere de la edad al corte.",true));
            }
        }
        if(!informe.Apto) return informe;
        if(string.IsNullOrWhiteSpace(config.Conexion) || string.IsNullOrWhiteSpace(config.BaseDatos))
        {
            informe.Incidencias.Add(new(0,"Destino","ATLAS-CONFIG","Estructura validada. Configure la conexión y la base Atlas para comprobar referencias y generar el plan.",true));
            return informe;
        }
        var db=_db.Value;
        string claveLote=Hash(Version+"|"+lote.Periodo+"|"+lote.Huella);
        var control=db.GetCollection<BsonDocument>("control_cargas_matricula");
        using var session=await db.Client.StartSessionAsync(cancellationToken:ct);
        if(firmaConfirmada==null)
        {
            await Planificar(db,session,filas,lote,informe,ct);
            return informe;
        }

        // Provision unique indexes before the data transaction. No academic document is written here.
        foreach(var par in Claves.Where(x=>x.Key!="alumnos"))
        {
            var keys=new BsonDocument(par.Value.Select(x=>new BsonElement(x,1)));
            await db.GetCollection<BsonDocument>(par.Key).Indexes.CreateOneAsync(
                new CreateIndexModel<BsonDocument>(keys,new CreateIndexOptions{Unique=true}),cancellationToken:ct);
        }
        await db.GetCollection<BsonDocument>("alumnos").Indexes.CreateOneAsync(
            new CreateIndexModel<BsonDocument>(new BsonDocument("curp",1),new CreateIndexOptions{Unique=true}),cancellationToken:ct);

        var incidenciasLibro=informe.Incidencias.ToList();
        return await session.WithTransactionAsync(async (ses,token) =>
        {
            var resultado=new InformeCarga{Leidas=informe.Leidas,Vacias=informe.Vacias,Incidencias=[..incidenciasLibro]};
            // Serialize concurrent CU-01 writers, including different files with overlapping catalog keys.
            await control.UpdateOneAsync(ses,new BsonDocument("_id","serial"),new BsonDocument("$inc",new BsonDocument("version",1)),
                new UpdateOptions{IsUpsert=true},token);
            var recibo=await control.Find(ses,new BsonDocument("_id",claveLote)).FirstOrDefaultAsync(token);
            if(recibo!=null)
            {
                resultado.FolioGuardado=recibo["folio"].AsString;
                resultado.Colecciones=recibo["conteos"].AsBsonDocument.Elements.ToDictionary(e=>e.Name,
                    e=>new Conteos(e.Value["altas"].AsInt32,e.Value["coincidencias"].AsInt32));
                return resultado;
            }
            // Mapping changes the per-record reference fields; each retry needs independent documents.
            var copia=filas.Select(r=>new Registro(r.Fila,r.Partes.ToDictionary(p=>p.Key,p=>p.Value.DeepClone().AsBsonDocument))).ToList();
            var pendientes=await Planificar(db,ses,copia,lote,resultado,token);
            if(!resultado.Apto || resultado.Firma!=firmaConfirmada)
            {
                resultado.Incidencias.Add(new(0,"Lote","PLAN-CAMBIO","El destino cambió. Vuelva a validar antes de confirmar."));
                return resultado;
            }
            foreach(var par in pendientes.Where(p=>p.Value.Count>0))
                await db.GetCollection<BsonDocument>(par.Key).InsertManyAsync(ses,par.Value,cancellationToken:token);
            var conteos=new BsonDocument();
            foreach(var par in resultado.Colecciones) conteos[par.Key]=new BsonDocument{{"altas",par.Value.Altas},{"coincidencias",par.Value.Coincidencias}};
            await control.InsertOneAsync(ses,new BsonDocument{{"_id",claveLote},{"folio",lote.Folio},{"operador",lote.Operador},
                {"periodo",lote.Periodo},{"fecha",DateTime.UtcNow},{"conteos",conteos},{"version",Version}},cancellationToken:token);
            resultado.FolioGuardado=lote.Folio;
            return resultado;
        },new TransactionOptions(readConcern:ReadConcern.Snapshot,writeConcern:WriteConcern.WMajority),ct);
    }

    private async Task<Dictionary<string,List<BsonDocument>>> Planificar(IMongoDatabase db,IClientSessionHandle ses,
        List<Registro> filas,ContextoCarga lote,InformeCarga informe,CancellationToken ct)
    {
        var nuevos=new Dictionary<string,List<BsonDocument>>();
        var firma=new StringBuilder(Version);
        foreach(var par in Claves)
        {
            string nombre=par.Key;
            var claves=par.Value;
            var collection=db.GetCollection<BsonDocument>(nombre);
            var propuestas=new List<(int Fila,BsonDocument Doc)>();
            foreach(var registro in filas)
            {
                var doc=registro.Partes[nombre];
                var alumno=registro.Partes["alumnos"];
                var id=alumno["matricula"];
                if(nombre=="programas_educativos" && !doc.Contains("programaEducativo")) continue;
                if(nombre=="alumnos") { doc["_id"]=id; doc["periodoEscolar"]=lote.Periodo; }
                if(claves[0]=="alumnoId")
                {
                    if(doc.ElementCount==0) continue;
                    doc["alumnoId"]=id;
                }
                propuestas.Add((registro.Fila,doc));
            }
            var filtros=Builders<BsonDocument>.Filter;
            var filter=filtros.In(claves[0],propuestas.Select(x=>x.Doc.GetValue(claves[0],BsonNull.Value)).Distinct());
            if(nombre=="alumnos") filter |= filtros.In("curp",propuestas.Select(x=>x.Doc["curp"]));
            var guardados=await collection.Find(ses,filter,new FindOptions{Collation=new Collation("es",strength:CollationStrength.Secondary)}).ToListAsync(ct);
            if(nombre=="grupos")
            {
                var baseGrupo=claves.Take(4).ToArray();
                var opciones=guardados.Concat(propuestas.Select(x=>x.Doc))
                    .Where(d=>!d.GetValue("programaEducativoId",BsonNull.Value).IsBsonNull)
                    .ToLookup(d=>Identidad(d,baseGrupo),d=>d["programaEducativoId"]);
                foreach(var (fila,grupo) in propuestas.Where(x=>x.Doc["programaEducativoId"].IsBsonNull))
                {
                    var ids=opciones[Identidad(grupo,baseGrupo)].Distinct().Take(2).ToArray();
                    if(ids.Length==1) grupo["programaEducativoId"]=ids[0];
                    else if(ids.Length>1) informe.Incidencias.Add(new(fila,"Grupo","GRUPO-AMBIGUO","Hay varios programas posibles para el grupo indicado."));
                }
            }
            var mapa=guardados.ToLookup(d=>Identidad(d,claves));
            var curps=nombre=="alumnos"?guardados.ToLookup(d=>d.GetValue("curp","").AsString,StringComparer.OrdinalIgnoreCase):null;
            var lotePorClave=new Dictionary<string,BsonDocument>();
            var referencias=new Dictionary<int,BsonValue>();
            var altas=new List<BsonDocument>();
            int iguales=0;
            foreach(var (fila,doc) in propuestas)
            {
                string key=Identidad(doc,claves);
                bool repetido=lotePorClave.TryGetValue(key,out var candidato);
                var matches=mapa[key];
                if(!repetido) candidato=matches.FirstOrDefault();
                bool conflicto=matches.Skip(1).Any() || (curps!=null && curps[doc["curp"].AsString].Any(d=>d["_id"]!=doc["_id"]));
                if(candidato!=null)
                {
                    // Compare all mapped fields, including absent values, to avoid silent data loss.
                    var campos=LectorMatricula.Mapa.Single(m=>m.Coleccion==nombre).Campos.Select(c=>c.Destino).Concat(doc.Names).Distinct();
                    conflicto |= campos.Where(c=>c!="_id").Any(c=>!Equivale(doc.GetValue(c,BsonNull.Value),candidato.GetValue(c,BsonNull.Value)));
                }
                if(conflicto)
                {
                    informe.Incidencias.Add(new(fila,nombre,"CONFLICTO","Identidad ambigua o datos distintos. Revisar equivalencias, periodo y registros existentes."));
                    continue;
                }
                if(candidato==null)
                {
                    if(!doc.Contains("_id")) doc["_id"]=new ObjectId(Hash(nombre+"|"+key)[..24]);
                    candidato=doc; altas.Add(doc);
                }
                else if(!repetido) iguales++;
                lotePorClave[key]=candidato;
                referencias[fila]=candidato["_id"];
            }
            nuevos[nombre]=altas;
            informe.Colecciones[nombre]=new(altas.Count,iguales);
            foreach(var item in lotePorClave.OrderBy(x=>x.Key,StringComparer.Ordinal))
                firma.Append(Hash(nombre+item.Key+item.Value.ToJson()));
            firma.Append('/').Append(altas.Count).Append('/');
            foreach(var reg in filas)
            {
                referencias.TryGetValue(reg.Fila,out var id);
                if(nombre=="programas_educativos")
                {
                    reg.Partes["grupos"]["programaEducativoId"]=id??BsonNull.Value;
                    reg.Partes["alumnos"]["programaEducativoId"]=id??BsonNull.Value;
                }
                if(nombre=="grupos" && id!=null) reg.Partes["alumnos"]["grupoId"]=id;
                if(nombre=="especialidades_bachillerato" && id!=null) reg.Partes["datos_bachillerato"]["especialidadBachilleratoId"]=id;
            }
        }
        if(nuevos.Values.Sum(d=>d.Count)>config.MaxDocumentosPorLote ||
            nuevos.Values.SelectMany(d=>d).Sum(d=>(long)d.ToBson().Length)>config.MaxBytesTransaccion)
            informe.Incidencias.Add(new(0,"Lote","LIMITE-ATLAS","El lote supera la capacidad transaccional configurada."));
        informe.Firma=Hash(firma.ToString());
        return nuevos;
    }

    private static bool Equivale(BsonValue a,BsonValue b) =>
        a.IsString && b.IsString ? string.Equals(a.AsString.Trim(),b.AsString.Trim(),StringComparison.OrdinalIgnoreCase) :
        a.IsNumeric && b.IsNumeric ? a.ToDouble().Equals(b.ToDouble()) : a.Equals(b);
}
