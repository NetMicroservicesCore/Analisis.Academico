using System.Globalization;
using System.Text;
using Panorama.Application.Matricula;

namespace Analisis.Academico.Models;

public record FilaIncidencia(string Fila, string Columna, string Tipo, string Causa, string Correccion)
{
    public static FilaIncidencia Desde(Incidencia i)
    {
        string correccion = i.Codigo switch
        {
            "CAB-DUP" => "Deje una sola columna por encabezado y verifique sus datos.",
            "CAB-EXTRA" => "Puede omitir esa columna. Si corresponde a un campo oficial, use su encabezado exacto.",
            "CAB-FALTA" => "Agregue el encabezado indicado en la primera fila de Base de datos.",
            "IDENTIDAD-DUP" => "Compare las filas señaladas con el expediente y corrija la identidad o elimine la fila duplicada.",
            "FECHA-ORDEN" => "Contraste las fechas de ingreso y egreso con el certificado y corrija la fecha equivocada en Excel.",
            "SIN-PROGRAMA" or "GRUPO-AMBIGUO" => "Compruebe el grupo y complete el programa educativo según el catálogo institucional.",
            "VACIO" => "Incluya los registros de matrícula debajo de los encabezados.",
            "XLSX" => "Use la plantilla XLSX con la hoja Base de datos y revise sus dimensiones, vínculos y objetos incrustados.",
            "EDAD-CORTE" => "Verifique la fecha de nacimiento y la edad a la fecha del corte.",
            "ATLAS-CONFIG" => "Solicite configurar la conexión y la base de destino. Después repita la validación.",
            "PLAN-CAMBIO" => "Vuelva a cargar y validar el archivo para revisar el plan actualizado.",
            "CONFLICTO" => "Compare el registro con el catálogo del destino y confirme la identidad y el periodo antes de reintentar.",
            "LIMITE-ATLAS" => "Consulte con administración la capacidad transaccional del destino antes de repetir la carga.",
            _ => i.Columna switch
            {
                "PromedioGeneral" => "Capture el promedio del certificado en escala de 0 a 10, con un único separador decimal.",
                "Status" => "Seleccione Alta o Baja conforme al expediente.",
                "Sexo" => "Capture Hombre, Mujer u Otro conforme al expediente.",
                "CURP" => "Verifique la constancia y capture la CURP completa de 18 caracteres.",
                "Edad" or "Cuatrimestre" => "Capture un número entero igual o mayor que cero.",
                "FechaNacimiento" or "PeriodoIngresoBachillerato" or "PeriodoEgresoBachillerato" => "Capture la fecha documentada en una celda de tipo fecha de Excel.",
                "Matricula" or "CodigoPostal" or "NoExterno" or "NoInterno" or "TelefonoCasa" or "TelefonoMovil" or "TelefonoRecados" => "Consulte el expediente, aplique formato Texto y vuelva a escribir el identificador conservando los ceros iniciales.",
                _ => "Capture el valor documentado como dato literal en la columna indicada."
            }
        };
        return new(i.Fila > 0 ? i.Fila.ToString(CultureInfo.InvariantCulture) : "General",
            i.Celda is null ? i.Columna : $"{i.Columna} ({i.Celda})", i.Aviso ? "Aviso" : "Error", i.Mensaje, correccion);
    }

    public static byte[] Exportar(IEnumerable<Incidencia> incidencias)
    {
        var csv = new StringBuilder("Fila,Columna,Tipo,Causa,Cómo corregirla\r\n");
        foreach (var incidencia in incidencias)
        {
            var f = Desde(incidencia);
            string[] campos = [f.Fila, f.Columna, f.Tipo, f.Causa, f.Correccion];
            csv.AppendJoin(',', campos.Select(c => '"' + c.Replace("\"", "\"\"") + '"')).Append("\r\n");
        }
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }
}
