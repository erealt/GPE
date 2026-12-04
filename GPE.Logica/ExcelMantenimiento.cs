using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using GPE.Datos;

namespace GPE.Logica;

// Copia del mantenimiento de instalaciones en su Excel (MT-RG21), para que calidad pueda seguir con el Excel si la
// aplicación falla. En su Excel hay una hoja por año ("2025", "2026"): una fila por requisito (ZONA, REQUISITOS) y una
// columna por mes (C = enero ... N = diciembre) con CORRECTO / INCORRECTO, y en la fila 3 la fecha de la inspección.
// Debajo, la tabla de incidencias del año (FECHA DETECCIÓN, INCIDENCIA, FECHA CIERRE), que se escribe a mano.
// Se parte de una copia de su Excel (Plantilla\MT-RG21.xlsx):
// - la hoja del último año se rellena con lo de la aplicación (las filas, los meses y las fechas);
// - por cada año posterior con datos en la aplicación se añade una hoja igual, con su tabla de incidencias vacía.
// Las hojas de años anteriores no se tocan.
public static class ExcelMantenimiento
{
    private const int FilaFechas = 3;
    private const int FilaCabecera = 4;
    private const int PrimeraFila = 5;
    private const int PrimerMes = 3;            // C = enero
    private const int UltimaColumna = PrimerMes + 11;   // N = diciembre

    // Devuelve los años (hojas) que se han escrito
    public static List<string> Generar(string plantilla, string destino)
    {
        var repositorio = new MantenimientoRepositorio(ControlMensual.Mantenimiento.Prefijo);
        var estructura = repositorio.ObtenerPlantilla();

        File.Copy(plantilla, destino, overwrite: true);
        using var libro = SpreadsheetDocument.Open(destino, isEditable: true);
        var partesLibro = libro.WorkbookPart!;

        var anios = partesLibro.Workbook.Sheets!.Elements<Sheet>()
            .Where(h => Regex.IsMatch(h.Name?.Value ?? "", @"^\d{4}$")).ToList();
        if (anios.Count == 0) throw new InvalidOperationException("El Excel de mantenimiento no tiene ninguna hoja de año (2026...).");
        var modelo = anios.MaxBy(h => int.Parse(h.Name!.Value!, CultureInfo.InvariantCulture))!;
        int ultimoAnio = int.Parse(modelo.Name!.Value!, CultureInfo.InvariantCulture);

        var escritas = new List<string>();
        for (int anio = ultimoAnio; anio <= DateTime.Today.Year; anio++)
        {
            var datos = repositorio.ObtenerAnio(anio);
            if (datos.Resultados.Count == 0 && datos.Inspecciones.Count == 0) continue;   // año sin empezar

            WorksheetPart parte;
            if (anio == ultimoAnio) parte = (WorksheetPart)partesLibro.GetPartById(modelo.Id!);
            else
            {
                string nombre = anio.ToString(CultureInfo.InvariantCulture);
                parte = ExcelFragiles.CopiarHoja(partesLibro, modelo, nombre);
                VaciarIncidencias(parte);
                modelo = partesLibro.Workbook.Sheets!.Elements<Sheet>().First(h => h.Name == nombre);
            }
            Rellenar(parte, partesLibro, estructura, datos);
            escritas.Add(modelo.Name!.Value!);
        }

        if (escritas.Count > 0) ExcelFragiles.SeleccionarHoja(partesLibro, escritas[^1]);
        partesLibro.Workbook.Save();
        return escritas;
    }

    // Las filas de requisitos con los datos de la aplicación, y las fechas de inspección de la fila 3
    private static void Rellenar(WorksheetPart parte, WorkbookPart libro, PlantillaMantenimiento estructura, MantenimientoAnio anio)
    {
        var hoja = parte.Worksheet;
        var datos = hoja.GetFirstChild<SheetData>()!;
        var textos = libro.SharedStringTablePart?.SharedStringTable.Elements<SharedStringItem>().Select(s => s.InnerText).ToList() ?? new();

        // La tabla de requisitos empieza en la fila de cabecera (ZONA, REQUISITOS, ENERO...)
        var tabla = parte.TableDefinitionParts.Select(p => p.Table)
            .FirstOrDefault(t => Fila(t.Reference!.Value!.Split(':')[0]) == FilaCabecera)
            ?? throw new InvalidOperationException("No se encuentra la tabla de requisitos (desde la fila 4).");
        int ultimaAntes = Fila(tabla.Reference!.Value!.Split(':')[1]);

        // Lo que había en cada fila: el nombre de su zona en el Excel, su formato y su alto
        var formatos = new Dictionary<string, (uint?[] Estilos, Row Fila)>();
        var nombresZona = new List<string>();
        uint?[]? estilosNormales = null;
        foreach (var fila in datos.Elements<Row>().Where(f => f.RowIndex! >= PrimeraFila && f.RowIndex! <= ultimaAntes).ToList())
        {
            var estilos = new uint?[UltimaColumna + 1];
            var valores = new string?[3];
            foreach (var celda in fila.Elements<Cell>())
            {
                int c = ExcelCalidad.Columna(celda.CellReference!);
                if (c > UltimaColumna) continue;
                estilos[c] = celda.StyleIndex?.Value;
                if (c <= 2) valores[c] = ExcelFragiles.Texto(celda, textos);
            }
            if (valores[1] != null && !nombresZona.Contains(valores[1]!)) nombresZona.Add(valores[1]!);
            if (valores[1] != null && valores[2] != null) formatos.TryAdd(Clave(valores[1]!, valores[2]!), (estilos, fila));
            estilosNormales ??= estilos;
            fila.Remove();
        }
        estilosNormales ??= new uint?[UltimaColumna + 1];
        uint? estiloMes = estilosNormales.Skip(PrimerMes).FirstOrDefault(e => e != null)
            ?? formatos.Values.SelectMany(f => f.Estilos.Skip(PrimerMes)).FirstOrDefault(e => e != null);

        var filas = estructura.Zonas.SelectMany(z => estructura.Requisitos.Where(r => r.ZonaId == z.Id).Select(r => (Zona: z, Requisito: r))).ToList();
        int ultima = PrimeraFila + Math.Max(filas.Count, 1) - 1;
        if (ultima != ultimaAntes) MoverDebajo(parte, ultimaAntes, ultima);

        var resultados = anio.Resultados.ToDictionary(r => (r.RequisitoId, r.Mes.Month));
        var siguiente = datos.Elements<Row>().FirstOrDefault(f => f.RowIndex! > ultima);
        uint numero = PrimeraFila;
        foreach (var (zona, requisito) in filas)
        {
            // La zona con el nombre que tiene en el Excel (ZONA DE EXTERIORES para Exteriores)
            string nombreZona = nombresZona.FirstOrDefault(n => SinAcentos(n).Contains(SinAcentos(zona.Nombre))) ?? zona.Nombre.ToUpperInvariant();
            var hay = formatos.TryGetValue(Clave(nombreZona, requisito.Nombre), out var formato);
            var estilos = hay ? formato.Estilos : estilosNormales;

            var fila = new Row { RowIndex = numero };
            if (hay && formato.Fila.Height != null)
            {
                fila.Height = formato.Fila.Height;
                fila.CustomHeight = formato.Fila.CustomHeight;
            }
            for (int c = 1; c <= UltimaColumna; c++)
            {
                object? valor = c switch
                {
                    1 => nombreZona,
                    2 => requisito.Nombre,
                    _ => resultados.TryGetValue((requisito.Id, c - PrimerMes + 1), out var r)
                        ? r.Estado switch { "OK" => "CORRECTO", "NO" => "INCORRECTO", _ => null }
                        : null
                };
                var celda = ExcelCalidad.Celda(valor);
                celda.CellReference = ExcelCalidad.Letra(c) + numero;
                uint? estilo = c >= PrimerMes ? estilos[c] ?? estiloMes : estilos[c] ?? estilosNormales[c];
                if (estilo != null) celda.StyleIndex = estilo;
                fila.Append(celda);
            }
            if (siguiente != null) datos.InsertBefore(fila, siguiente); else datos.Append(fila);
            numero++;
        }

        EscribirFechas(datos, anio);

        tabla.Reference = $"A{FilaCabecera}:{ExcelCalidad.Letra(UltimaColumna)}{ultima}";
        var filtro = tabla.GetFirstChild<AutoFilter>();
        if (filtro != null) filtro.Reference = tabla.Reference;
        tabla.GetFirstChild<SortState>()?.Remove();
        tabla.Save();
        hoja.Save();
    }

    // Fila 3: el día de la inspección de cada mes (vacío si ese mes no la tiene)
    private static void EscribirFechas(SheetData datos, MantenimientoAnio anio)
    {
        var fila = datos.Elements<Row>().FirstOrDefault(f => f.RowIndex! == FilaFechas);
        if (fila == null) return;
        for (int mes = 1; mes <= 12; mes++)
        {
            string referencia = ExcelCalidad.Letra(PrimerMes + mes - 1) + FilaFechas;
            var celda = fila.Elements<Cell>().FirstOrDefault(c => c.CellReference == referencia);
            if (celda == null)
            {
                celda = new Cell { CellReference = referencia };
                var despues = fila.Elements<Cell>().FirstOrDefault(c => ExcelCalidad.Columna(c.CellReference!) > PrimerMes + mes - 1);
                if (despues != null) fila.InsertBefore(celda, despues); else fila.Append(celda);
            }
            var inspeccion = anio.Inspecciones.FirstOrDefault(i => i.Mes.Month == mes);
            celda.DataType = null;
            celda.InlineString = null;
            celda.CellFormula = null;
            celda.CellValue = inspeccion == null ? null : new CellValue(inspeccion.Fecha.ToOADate().ToString(CultureInfo.InvariantCulture));
        }
        fila.Spans = null;
    }

    // Si ahora hay más o menos requisitos, lo de debajo de la tabla (la tabla de incidencias) se mueve con ella
    private static void MoverDebajo(WorksheetPart parte, int ultimaAntes, int ultima)
    {
        var hoja = parte.Worksheet;
        int desplazamiento = ultima - ultimaAntes;

        string? Mover(string rango)
        {
            var partes = rango.Split(':');
            int inicio = Fila(partes[0]), fin = Fila(partes[^1]);
            if (inicio > ultimaAntes) { inicio += desplazamiento; if (fin < 1048576) fin += desplazamiento; }
            else if (fin >= PrimeraFila)
            {
                // Rangos de las filas de requisitos: hasta la nueva última fila
                if (fin >= ultimaAntes && fin < 1048576) fin = Math.Max(fin + desplazamiento, ultima);
                else if (fin > ultima) fin = ultima;
                if (inicio > fin) return null;
            }
            string a = CambiarFila(partes[0], inicio);
            return partes.Length == 1 ? a : $"{a}:{CambiarFila(partes[1], fin)}";
        }

        foreach (var fila in hoja.GetFirstChild<SheetData>()!.Elements<Row>().Where(f => f.RowIndex! > ultimaAntes))
        {
            fila.RowIndex = (uint)(fila.RowIndex!.Value + desplazamiento);
            foreach (var celda in fila.Elements<Cell>())
                celda.CellReference = CambiarFila(celda.CellReference!.Value!, (int)fila.RowIndex.Value);
        }
        foreach (var m in hoja.Descendants<MergeCell>().ToList())
        {
            string? nuevo = Mover(m.Reference!.Value!);
            if (nuevo == null) m.Remove(); else m.Reference = nuevo;
        }
        foreach (var h in hoja.Descendants<Hyperlink>()) h.Reference = Mover(h.Reference!.Value!) ?? h.Reference;
        foreach (var cf in hoja.Elements<ConditionalFormatting>().ToList())
        {
            var rangos = cf.SequenceOfReferences!.Items.Select(r => Mover(r.Value!)).Where(r => r != null).ToList();
            if (rangos.Count == 0) cf.Remove();
            else cf.SequenceOfReferences = new ListValue<StringValue>(rangos.Select(r => new StringValue(r)));
        }
        foreach (var dv in hoja.Descendants<DataValidation>().ToList())
        {
            var rangos = dv.SequenceOfReferences!.Items.Select(r => Mover(r.Value!)).Where(r => r != null).ToList();
            if (rangos.Count == 0) dv.Remove();
            else dv.SequenceOfReferences = new ListValue<StringValue>(rangos.Select(r => new StringValue(r)));
        }
        foreach (var t in parte.TableDefinitionParts.Select(p => p.Table).Where(t => Fila(t.Reference!.Value!) > ultimaAntes))
        {
            t.Reference = Mover(t.Reference!.Value!);
            var filtro = t.GetFirstChild<AutoFilter>();
            if (filtro != null) filtro.Reference = t.Reference;
            t.GetFirstChild<SortState>()?.Remove();
            t.Save();
        }
        var dimension = hoja.GetFirstChild<SheetDimension>();
        if (dimension?.Reference != null) dimension.Reference = Mover(dimension.Reference.Value!) ?? dimension.Reference;
    }

    // Hoja de un año nuevo: la tabla de incidencias de debajo, sin las del año anterior (se queda el formato)
    private static void VaciarIncidencias(WorksheetPart parte)
    {
        var datos = parte.Worksheet.GetFirstChild<SheetData>()!;
        foreach (var t in parte.TableDefinitionParts.Select(p => p.Table).Where(t => Fila(t.Reference!.Value!) > FilaCabecera))
        {
            var partes = t.Reference!.Value!.Split(':');
            int desde = Fila(partes[0]) + 1, hasta = Fila(partes[1]);
            int c1 = ExcelCalidad.Columna(partes[0]), c2 = ExcelCalidad.Columna(partes[1]);
            foreach (var celda in datos.Elements<Row>().Where(f => f.RowIndex! >= desde && f.RowIndex! <= hasta).SelectMany(f => f.Elements<Cell>()))
            {
                int c = ExcelCalidad.Columna(celda.CellReference!);
                if (c < c1 || c > c2) continue;
                celda.DataType = null;
                celda.InlineString = null;
                celda.CellFormula = null;
                celda.CellValue = null;
            }
        }
        parte.Worksheet.Save();
    }

    private static string Clave(string zona, string requisito) =>
        $"{SinAcentos(zona)}|{SinAcentos(requisito)}";

    // Mayúsculas, sin acentos y sin espacios de más: "Cuarto de máquinas" = "CUARTO DE MAQUINAS"
    private static string SinAcentos(string texto)
    {
        var letras = ExcelFragiles.Normal(texto).ToUpperInvariant().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(letras.ToArray()).Normalize(NormalizationForm.FormC);
    }

    private static int Fila(string t) =>
        int.Parse(new string(t.Split(':')[0].Replace("$", "").SkipWhile(char.IsLetter).ToArray()), CultureInfo.InvariantCulture);

    private static string CambiarFila(string referencia, int fila) =>
        new string(referencia.TakeWhile(char.IsLetter).ToArray()) + fila;
}
