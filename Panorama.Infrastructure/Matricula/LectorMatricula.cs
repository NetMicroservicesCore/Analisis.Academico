using System.Globalization;
using System.IO.Compression;
using System.Xml;
using Panorama.Application.Matricula;
using MongoDB.Bson;

namespace Panorama.Infrastructure.Matricula;

internal record Campo(string Excel, string Destino, string Tipo = "texto", bool Obligatorio = false);
internal record Seccion(string Coleccion, Campo[] Campos);
internal record Registro(int Fila, Dictionary<string,BsonDocument> Partes);

internal static class LectorMatricula
{
    internal static readonly Seccion[] Mapa = [
        // ProgramaEducativo identifica el catálogo; Descripcion identifica la variante cursada por el alumno.
        new("programas_educativos", [new("ProgramaEducativo","programaEducativo")]),
        new("especialidades_bachillerato", [new("Area","area"),new("Tipo","tipo"),new("Escuela","escuela","texto",true),new("Estado","estado"),new("Pais","pais"),new("Municipio","municipio")]),
        new("grupos",[new("Grupo","nombreGrupo","texto",true),new("Cuatrimestre","cuatrimestre","entero",true),new("NombreLargo","nombreLargo"),new("Abreviatura","abreviatura"),new("Nivel","nivel","texto",true),new("Campus","campus","texto",true)]),
        new("alumnos",[new("Descripcion","descripcionPrograma"),new("Matricula","matricula","clave",true),new("Correo Institucional","correoInstitucional"),new("Status","status","status",true),new("NombreCompleto","nombreCompleto"),new("ApPaterno","apellidoPaterno"),new("ApMaterno","apellidoMaterno"),new("Nombre","nombre","texto",true),new("Sexo","sexo","sexo",true),new("CURP","curp","curp",true),new("Email","email"),new("EstadoCivil","estadoCivil"),new("FechaNacimiento","fechaNacimiento","fecha"),new("Edad","edad","entero"),new("Nacionalidad","nacionalidad"),new("Municipio de Nacimiento","municipio"),new("EstadoNacimiento","estado"),new("PaisNacimiento","pais")]),
        new("direcciones",[new("Calle","calle"),new("Colonia","colonia"),new("Municipio1","municipio"),new("Estado1","estado"),new("Pais1","pais"),new("CodigoPostal","codigoPostal","clave"),new("NoExterno","noExterno","clave"),new("NoInterno","noInterno","clave")]),
        new("telefonos",[new("TelefonoCasa","telefonoCasa","clave"),new("TelefonoMovil","telefonoMovil","clave"),new("TelefonoRecados","telefonoRecados","clave"),new("NombreRecados","nombreRecados")]),
        new("padres_familia",[new("NombreMadre","nombreMadre"),new("NivelEstudiosMadre","nivelEstudiosMadre"),new("NombrePadre","nombrePadre"),new("NivelEstudiosPadre","nivelEstudiosPadre"),new("IngresosFamiliares","ingresosFamiliares")]),
        new("datos_bachillerato",[new("PeriodoIngresoBachillerato","periodoIngreso","fecha"),new("PeriodoEgresoBachillerato","periodoEgreso","fecha"),new("PromedioGeneral","promedioGeneral","promedio"),new("Tutor","tutor")])
    ];

    private static string Referencia(int columna, int fila)
    {
        string letras = "";
        while (columna > 0)
        {
            columna--;
            letras = (char)('A' + columna % 26) + letras;
            columna /= 26;
        }
        return letras + fila;
    }

    internal static List<Registro> Leer(string path, int limite, InformeCarga informe, CancellationToken ct)
    {
        using (var zip = ZipFile.OpenRead(path))
        {
            if (zip.Entries.Count > 1200 || zip.Entries.Sum(e=>e.Length) > 96L*1024*1024 ||
                zip.Entries.Any(e=>e.FullName.Contains("vbaProject",StringComparison.OrdinalIgnoreCase) ||
                    e.FullName.StartsWith("xl/externalLinks/",StringComparison.OrdinalIgnoreCase) ||
                    e.FullName.StartsWith("xl/embeddings/",StringComparison.OrdinalIgnoreCase)) ||
                zip.GetEntry("xl/workbook.xml") is null)
                throw new InvalidDataException();
            foreach (var entry in zip.Entries.Where(e=>e.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
            {
                using var stream = entry.Open();
                using var xml = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, MaxCharactersInDocument=4000000 });
                while(xml.Read()) if (string.Equals(xml.GetAttribute("TargetMode"),"External",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            }
        }

        using var filas=HojaFuente.Filas(path,limite,ct).GetEnumerator();
        if(!filas.MoveNext() || filas.Current.Numero!=1) throw new InvalidDataException();
        var campos = Mapa.SelectMany(x=>x.Campos).ToDictionary(x=>x.Excel,StringComparer.OrdinalIgnoreCase);
        var indices = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (col,cell) in filas.Current.Celdas)
        {
            if (cell.Tipo!=TipoCelda.Texto) throw new InvalidDataException();
            var name = cell.Texto.Trim();
            if (!indices.TryAdd(name,col)) informe.Incidencias.Add(new(1,"Encabezado","CAB-DUP","Encabezado duplicado.", Celda: Referencia(col, 1)));
            else if (!campos.ContainsKey(name)) informe.Incidencias.Add(new(1,"Encabezado","CAB-EXTRA","Se excluyó una columna adicional.",true, Referencia(col, 1)));
        }
        foreach (var name in campos.Keys.Except(indices.Keys,StringComparer.OrdinalIgnoreCase))
            informe.Incidencias.Add(new(1,name,"CAB-FALTA","Falta la columna requerida."));
        var registros = new List<Registro>();
        if (informe.Incidencias.Any(i=>!i.Aviso)) return registros;
        var matriculas = new Dictionary<string,int>();
        var identidades = new Dictionary<string,int>();
        int anterior=1;
        while (filas.MoveNext())
        {
            ct.ThrowIfCancellationRequested();
            var entrada=filas.Current;
            int fila=entrada.Numero;
            informe.Vacias+=fila-anterior-1;
            anterior=fila;
            if(entrada.Celdas.Count==0) { informe.Vacias++; continue; }
            informe.Leidas++;
            int inicio = informe.Incidencias.Count;
            var partes = new Dictionary<string,BsonDocument>();
            foreach (var sec in Mapa)
            {
                var doc = new BsonDocument();
                partes.Add(sec.Coleccion,doc);
                foreach (var campo in sec.Campos)
                {
                    var celda = entrada.Celdas.GetValueOrDefault(indices[campo.Excel]);
                    try
                    {
                        var valor = Convertir(celda, campo);
                        if (!valor.IsBsonNull) doc[campo.Destino] = valor;
                    }
                    catch (FormatException)
                    {
                        string causa = celda switch
                        {
                            null => "Falta un valor obligatorio.",
                            { Tipo: TipoCelda.Invalida } => "La celda contiene una fórmula, un error o un tipo no admitido.",
                            { Tipo: TipoCelda.Fecha } when campo.Tipo == "clave" => "El identificador tiene formato de fecha.",
                            _ => campo.Tipo switch
                            {
                                "promedio" => "El promedio no es un número válido entre 0 y 10.",
                                "clave" => "El identificador no es texto ni un entero no negativo de hasta 15 dígitos.",
                                "entero" => "Se esperaba un entero no negativo.",
                                "fecha" => "Excel no reconoce el valor como fecha.",
                                "curp" => "La CURP debe tener 18 caracteres.",
                                "sexo" or "status" => "El valor no pertenece al catálogo de la columna.",
                                _ => "El dato no cumple el formato requerido."
                            }
                        };
                        informe.Incidencias.Add(new(fila, campo.Excel, "VAL-CELDA", causa,
                            Celda: Referencia(indices[campo.Excel], fila)));
                    }
                }
            }
            var alumno=partes["alumnos"];
            void Unico(string campo,string col,Dictionary<string,int> vistos)
            {
                if(!alumno.TryGetValue(campo,out var v)) return;
                if(!vistos.TryAdd(v.AsString,fila))
                {
                    foreach(int n in new[]{vistos[v.AsString],fila})
                        informe.Incidencias.Add(new(n,col,"IDENTIDAD-DUP","Identidad repetida dentro del libro.", Celda: Referencia(indices[col], n)));
                }
            }
            Unico("matricula","Matricula",matriculas);
            Unico("curp","CURP",identidades);
            var origen=new BsonDocument();
            foreach(var k in new[]{"municipio","estado","pais"})
                if(alumno.TryGetValue(k,out var v)){origen[k]=v;alumno.Remove(k);}
            if(origen.ElementCount>0) alumno["lugarNacimiento"]=origen;
            var bach=partes["datos_bachillerato"];
            foreach(var k in new[]{"Ingreso","Egreso"})
                if(bach.TryGetValue("periodo"+k,out var fecha)) bach["anio"+k]=fecha.ToUniversalTime().Year;
            if(bach.Contains("periodoIngreso") && bach.Contains("periodoEgreso") && bach["periodoIngreso"]>bach["periodoEgreso"])
                informe.Incidencias.Add(new(fila,"PeriodoEgresoBachillerato","FECHA-ORDEN","El egreso es anterior al ingreso.", Celda: Referencia(indices["PeriodoEgresoBachillerato"], fila)));
            if(!partes["programas_educativos"].Contains("programaEducativo"))
                informe.Incidencias.Add(new(fila,"ProgramaEducativo","SIN-PROGRAMA","Sin programa informado.",true, Referencia(indices["ProgramaEducativo"], fila)));
            if(!informe.Incidencias.Skip(inicio).Any(i=>!i.Aviso)) registros.Add(new(fila,partes));
        }
        if(informe.Leidas==0) informe.Incidencias.Add(new(0,"Libro","VACIO","La hoja no contiene matrículas."));
        return registros;
    }

    private static BsonValue Convertir(Celda? cell, Campo campo)
    {
        if(cell?.Tipo==TipoCelda.Invalida) throw new FormatException();
        string text=cell?.Texto.Trim()??"";
        if(cell==null || text.Length==0) return campo.Obligatorio ? throw new FormatException() : BsonNull.Value;
        switch(campo.Tipo)
        {
            case "clave":
                if(cell.Tipo==TipoCelda.Texto) return text;
                if(cell.Tipo!=TipoCelda.Numero) throw new FormatException();
                double key=cell.Numero();
                if(key<0 || key>=1e15 || key!=Math.Truncate(key)) throw new FormatException();
                var fmt=cell.Formato;
                return key.ToString(!string.IsNullOrEmpty(fmt) && fmt.All(c=>c=='0') ? fmt : "0",CultureInfo.InvariantCulture);
            case "entero":
                return int.TryParse(text,out var num) && num>=0 ? num : throw new FormatException();
            case "fecha":
                if(cell.Tipo!=TipoCelda.Fecha) throw new FormatException();
                return new BsonDateTime(DateTime.SpecifyKind(cell.Fecha().Date,DateTimeKind.Utc));
            case "promedio":
                double nota;
                if(cell.Tipo==TipoCelda.Numero) nota=cell.Numero();
                else if(!double.TryParse(text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out nota)) throw new FormatException();
                return nota is >=0 and <=10 ? nota : throw new FormatException();
            case "sexo":
            case "status":
                string[] opciones=campo.Tipo=="sexo"?["Hombre","Mujer","Otro"]:["Alta","Baja"];
                return opciones.FirstOrDefault(x=>x.Equals(text,StringComparison.OrdinalIgnoreCase)) ?? throw new FormatException();
            case "curp": return text.Length==18 ? text.ToUpperInvariant() : throw new FormatException();
            default: return text;
        }
    }
}
