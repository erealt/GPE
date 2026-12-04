using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using GPE.Datos;

namespace GPE.Logica;

// Copia del plan de análisis en su Excel (PLAN DE ANALISIS), uno por año, para que calidad pueda seguir con el Excel
// si la aplicación falla. Se parte de una copia de su Excel (Plantilla\PLAN DE ANALISIS.xlsx) y en la hoja MICRO & FYQ
// se ponen los análisis de la aplicación de ese año (por la fecha del análisis; los que aún no tienen fecha, en el año
// en curso), del más antiguo al más reciente. Las hojas LISTAS y ORGANOLEPTICO se quedan como en su Excel.
public static class ExcelAnalisis
{
    private const string Hoja = "MICRO & FYQ";
    private const string Tabla = "Tabla1";
    private const int PrimeraFila = 2;
    private const int NumeroColumnas = 9;   // TIPO ... RESULTADO

    // Devuelve cuántos análisis lleva
    public static int Generar(string plantilla, string destino, int anio)
    {
        var analisis = new AnalisisRepositorio().ObtenerTodos()
            .Where(a => (a.FechaAnalisis?.Year ?? DateTime.Today.Year) == anio)
            .OrderBy(a => a.FechaAnalisis ?? DateTime.MaxValue).ThenBy(a => a.Id)
            .ToList();

        File.Copy(plantilla, destino, overwrite: true);
        using var libro = SpreadsheetDocument.Open(destino, isEditable: true);
        var partesLibro = libro.WorkbookPart!;
        var hojaLibro = partesLibro.Workbook.Sheets!.Elements<Sheet>().FirstOrDefault(h => h.Name == Hoja)
            ?? throw new InvalidOperationException($"El Excel del plan de análisis no tiene la hoja {Hoja}.");
        var parte = (WorksheetPart)partesLibro.GetPartById(hojaLibro.Id!);
        var hoja = parte.Worksheet;
        var datos = hoja.GetFirstChild<SheetData>()!;

        // El formato de cada columna, el de la primera fila de su Excel
        var estilos = new uint?[NumeroColumnas + 1];
        var primera = datos.Elements<Row>().FirstOrDefault(r => r.RowIndex! == PrimeraFila);
        foreach (var celda in primera?.Elements<Cell>() ?? Enumerable.Empty<Cell>())
        {
            int c = ExcelCalidad.Columna(celda.CellReference!);
            if (c <= NumeroColumnas) estilos[c] = celda.StyleIndex?.Value;
        }

        foreach (var fila in datos.Elements<Row>().Where(r => r.RowIndex! >= PrimeraFila).ToList()) fila.Remove();

        uint numero = PrimeraFila;
        foreach (var a in analisis)
        {
            var valores = new object?[]
            {
                null, a.Tipo, a.Descripcion, a.Lote, a.Caducidad, a.AnalisisTotales,
                a.Parametro, a.ParametroDetalle, a.FechaAnalisis, a.Resultado
            };
            var fila = new Row { RowIndex = numero };
            for (int c = 1; c <= NumeroColumnas; c++)
            {
                // El lote siempre como texto (hay lotes que son solo números)
                var celda = c == 3 && valores[c] is string lote
                    ? new Cell { DataType = CellValues.InlineString, InlineString = new InlineString(new Text(lote) { Space = SpaceProcessingModeValues.Preserve }) }
                    : ExcelCalidad.Celda(valores[c]);
                celda.CellReference = ExcelCalidad.Letra(c) + numero;
                if (estilos[c] != null) celda.StyleIndex = estilos[c];
                fila.Append(celda);
            }
            datos.Append(fila);
            numero++;
        }
        uint ultima = Math.Max(PrimeraFila, numero - 1);

        // La tabla, el filtro y la lista de PARAMETRO - DETALLE, hasta la última fila
        string rango = $"A1:{ExcelCalidad.Letra(NumeroColumnas)}{ultima}";
        var tabla = parte.TableDefinitionParts.Select(p => p.Table).FirstOrDefault(t => t.Name == Tabla);
        if (tabla != null)
        {
            tabla.Reference = rango;
            tabla.GetFirstChild<SortState>()?.Remove();
            var filtro = tabla.GetFirstChild<AutoFilter>();
            if (filtro != null) { filtro.RemoveAllChildren(); filtro.Reference = rango; }
            tabla.Save();
        }
        foreach (var lista in hoja.Descendants<DataValidation>())
        {
            string columna = new(lista.SequenceOfReferences!.Items.First().Value!.TakeWhile(char.IsLetter).ToArray());
            lista.SequenceOfReferences = new ListValue<StringValue>(new[] { new StringValue($"{columna}{PrimeraFila}:{columna}1048576") });
        }
        var dimension = hoja.GetFirstChild<SheetDimension>();
        if (dimension != null) dimension.Reference = rango;

        // Se abre arriba del todo, en la primera fila
        foreach (var seleccion in hoja.Descendants<Selection>())
        {
            seleccion.ActiveCell = "A2";
            seleccion.SequenceOfReferences = new ListValue<StringValue>(new[] { new StringValue("A2") });
        }
        hoja.Save();
        partesLibro.Workbook.Save();
        return analisis.Count;
    }
}
