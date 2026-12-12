using ClosedXML.Excel;
using Panorama.Application.Bachilleratos;
using Panorama.Domain.Bachilleratos;

namespace Panorama.Infrastructure.Bachilleratos;

/// <summary>Libro de análisis con valores literales y numéricos, independiente de la paginación HTML.</summary>
public sealed class ExportadorAnalitica : IExportadorAnalitica
{
    /// <summary>Inicializa una hoja con encabezado fijo y anchos en caracteres.</summary>
    private static IXLWorksheet Hoja(XLWorkbook libro, string nombre, string[] titulos, int[] anchos)
    {
        var hoja = libro.Worksheets.Add(nombre);
        for (int i = 0; i < titulos.Length; i++)
        {
            hoja.Cell(1, i + 1).Value = titulos[i];
            hoja.Column(i + 1).Width = anchos[i];
        }
        var estilo = hoja.Range(1, 1, 1, titulos.Length).Style;
        estilo.Fill.BackgroundColor = XLColor.FromHtml("#354596");
        estilo.Font.FontColor = XLColor.White;
        estilo.Font.Bold = true;
        estilo.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        hoja.Row(1).Height = 24;
        hoja.SheetView.FreezeRows(1);
        return hoja;
    }

    /// <summary>Escribe una media numérica a un decimal, dejando explícita la ausencia de notas.</summary>
    private static void Media(IXLCell celda, decimal? valor)
    {
        if (valor.HasValue)
        {
            celda.Value = valor.Value;
            celda.Style.NumberFormat.Format = "0.0";
        }
        else celda.Value = "Sin promedio";
    }

    /// <inheritdoc/>
    public byte[] GenerarTabla(InformeAnalitica informe, CancellationToken ct)
    {
        var r = informe.Resultado;
        using var libro = new XLWorkbook();
        var planteles = Hoja(libro, "Bachilleratos",
            ["Nombre corto", "Nombre completo", "Ubicación", "Alumnos", "Válidos", "Sin promedio válido", "Promedio", "Muestra", "Aviso", "Pos. volumen", "Pos. mayor", "Pos. menor"],
            [38, 60, 40, 13, 12, 22, 14, 24, 20, 17, 15, 15]);
        int i = 1;
        foreach (var p in r.Planteles)
        {
            ct.ThrowIfCancellationRequested();
            var fila = planteles.Row(++i);
            fila.Cell(1).Value = p.Corto;
            fila.Cell(2).Value = p.Nombre;
            fila.Cell(3).Value = p.Ubicacion;
            fila.Cell(4).Value = p.Total;
            fila.Cell(5).Value = p.Validos;
            fila.Cell(6).Value = p.Faltantes;
            Media(fila.Cell(7), p.Visible);
            fila.Cell(8).Value = p.Validos < r.Minimo ? "Muestra insuficiente" : r.Referencial ? "Referencial" : "Suficiente";
            fila.Cell(9).Value = p.Validos >= r.Minimo && p.Validos < 15 ? "Pocos alumnos" : "";
            fila.Cell(10).Value = p.Volumen!.Value;
            if (p.Superior.HasValue) fila.Cell(11).Value = p.Superior.Value;
            if (p.Inferior.HasValue) fila.Cell(12).Value = p.Inferior.Value;
            if (i % 2 == 0) planteles.Range(i, 1, i, 12).Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF3FC");
        }
        if (i > 1) planteles.Range(1, 1, i, 12).SetAutoFilter();
        var otras = Hoja(libro, "Otras modalidades", ["Procedencia", "Alumnos", "Válidos", "Sin promedio válido", "Promedio"], [40, 14, 14, 24, 16]);
        i = 1;
        foreach (var grupo in r.Modalidades.Append(r.Desconocida))
        {
            var fila = otras.Row(++i);
            fila.Cell(1).Value = grupo.Nombre;
            fila.Cell(2).Value = grupo.Total;
            fila.Cell(3).Value = grupo.Validos;
            fila.Cell(4).Value = grupo.Faltantes;
            Media(fila.Cell(5), grupo.Visible);
        }
        var ficha = Hoja(libro, "Ficha de cálculo", ["Indicador", "Valor"], [48, 84]);
        (string Campo, XLCellValue Valor)[] datos = [
            ("Periodo",informe.Periodo??""),("Carrera",informe.Carrera??"Todas"),
            ("Cobertura del catálogo",informe.Carreras.Length+" de 4"),("Tipo",r.Referencial?"Referencial":"Conjunto"),
            ("Mínimo de notas válidas",r.Minimo),("Versión de equivalencias",informe.Version),("Variantes pendientes",r.Pendientes),
            ("Generación UTC",DateTime.UtcNow.ToString("u")),("Alumnos seleccionados",r.Total),
            ("Con promedio válido",r.Validos),("Sin promedio válido",r.Total-r.Validos),("Planteles elegibles",r.Elegibles),
            ("Alumnos de los primeros diez",r.Lideres.Sum(x=>x.Total)),("Otros bachilleratos",r.Otros?.Total??0),
            ("Otras modalidades",r.Modalidades.Sum(x=>x.Total)),("Procedencia sin identificar",r.Desconocida.Total),
            ("Sin matrícula · periodo",informe.SinClave),("Documentos en conflicto · periodo",informe.Conflictos),
            ("Duplicados consolidados · periodo",informe.Duplicados),("Referencia de las cuatro carreras","")];
        i = 1;
        foreach (var (campo, valor) in datos)
        {
            ficha.Cell(++i, 1).Value = campo;
            ficha.Cell(i, 2).Value = valor;
        }
        Media(ficha.Cell(i, 2), r.General);
        ct.ThrowIfCancellationRequested();
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }
}
