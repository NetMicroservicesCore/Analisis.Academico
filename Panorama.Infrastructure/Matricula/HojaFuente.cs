using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ExcelNumberFormat;
using System.Globalization;

namespace Panorama.Infrastructure.Matricula;

internal enum TipoCelda { Texto, Numero, Fecha, Invalida }
internal record Celda(string Texto,TipoCelda Tipo,string Formato="")
{
    public double Numero() => double.Parse(Texto,NumberStyles.Float,CultureInfo.InvariantCulture);
    public DateTime Fecha() => DateTime.Parse(Texto,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind);
}
internal record FilaFuente(int Numero,Dictionary<int,Celda> Celdas);

internal static class HojaFuente
{
    internal static IEnumerable<FilaFuente> Filas(string path,int max,CancellationToken ct)
    {
        using var archivo=SpreadsheetDocument.Open(path,false,new OpenSettings { MaxCharactersInPart=96L*1024*1024 });
        var libro=archivo.WorkbookPart ?? throw new InvalidDataException();
        var hoja=libro.Workbook.Sheets?.Elements<Sheet>().SingleOrDefault(s=>s.Name=="Base de datos") ?? throw new InvalidDataException();
        var parte=(WorksheetPart)libro.GetPartById(hoja.Id!);
        var cadenas=libro.SharedStringTablePart?.SharedStringTable.Elements<SharedStringItem>()
            .Select(s=>s.InnerText).ToArray() ?? [];
        var estilos=libro.WorkbookStylesPart?.Stylesheet;
        var formatos=estilos?.NumberingFormats?.Elements<NumberingFormat>().ToDictionary(x=>x.NumberFormatId!.Value,x=>x.FormatCode!.Value!) ?? [];
        var celdas=estilos?.CellFormats?.Elements<CellFormat>().Select(x=>x.NumberFormatId?.Value??0U).ToArray() ?? [];
        var calendario1904=libro.Workbook.WorkbookProperties?.Date1904?.Value==true;
        using var reader=OpenXmlReader.Create(parte);
        int anterior=0;
        while(reader.Read())
        {
            ct.ThrowIfCancellationRequested();
            if(!reader.IsStartElement || reader.ElementType!=typeof(Row)) continue;
            var row=(Row)reader.LoadCurrentElement()!;
            int n=checked((int)(row.RowIndex?.Value??(uint)(anterior+1)));
            if(n<=anterior || n>max+1) throw new InvalidDataException();
            anterior=n;
            var valores=new Dictionary<int,Celda>();
            int col=0;
            foreach(var cell in row.Elements<Cell>())
            {
                col=cell.CellReference?.Value is {} referencia ? Columna(referencia) : col+1;
                string text=cell.CellValue?.Text??"";
                var tipo=cell.DataType?.Value;
                var style=cell.StyleIndex?.Value??0;
                uint fmt=style<celdas.Length?celdas[style]:0;
                string format=formatos.GetValueOrDefault(fmt,"");
                Celda valor;
                if(cell.CellFormula!=null || tipo==CellValues.Error || tipo==CellValues.Boolean) valor=new("!",TipoCelda.Invalida);
                else if(tipo==CellValues.SharedString) valor=new(cadenas[int.Parse(text,CultureInfo.InvariantCulture)],TipoCelda.Texto);
                else if(tipo==CellValues.InlineString) valor=new(cell.InlineString?.InnerText??"",TipoCelda.Texto);
                else if(tipo==CellValues.Date) valor=new(text,TipoCelda.Fecha);
                else if(text.Length>0 && (tipo is null || tipo==CellValues.Number))
                {
                    bool fecha=fmt is >=14 and <=22 or >=27 and <=36 or >=50 and <=58 ||
                        (format.Length>0 && new NumberFormat(format).IsDateTimeFormat);
                    if(fecha && double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out double serial) && serial>=0 && serial<2957000)
                    {
                        var date=DateTime.FromOADate(serial+(calendario1904?1462:serial<60?1:0));
                        valor=new(date.ToString("O",CultureInfo.InvariantCulture),TipoCelda.Fecha);
                    }
                    else valor=new(text,TipoCelda.Numero,format);
                }
                else valor=new(text,TipoCelda.Texto);
                if(valor.Texto.Trim().Length>0 && !valores.TryAdd(col,valor)) throw new InvalidDataException();
            }
            yield return new(n,valores);
        }
    }
    private static int Columna(string referencia)
    {
        int col=0;
        foreach(char c in referencia)
        {
            if(c is <'A' or >'Z') break;
            col=checked(col*26+c-'A'+1);
        }
        return col is >0 and <=16384 ? col : throw new InvalidDataException();
    }
}
