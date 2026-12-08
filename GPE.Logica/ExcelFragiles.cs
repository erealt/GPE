using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using GPE.Datos;

namespace GPE.Logica;

// Copia del control de frágiles en su Excel (CONTROL FRAGILES CP-RG02), para que calidad pueda seguir con el
// Excel si la aplicación falla. En su Excel hay una hoja por mes, con la fecha de la revisión como nombre (ddmmaa:
// "301126" = 30/11/2026). Se parte de una copia de su Excel (Plantilla\CP-RG02.xlsx) y, por cada mes de la aplicación
// posterior a su última hoja, se añade una hoja igual que la última, con el nombre de la fecha de la revisión de ese
// mes. Las hojas que ya estaban no se tocan.
public static class ExcelFragiles
{
    private const int PrimeraFila = 3;          // fila 1 = título, fila 2 = cabeceras
    private const int UltimaColumna = 6;        // A..F: ZONA, ELEMENTO, DESCRIPCIÓN, ESTADO C/I, OBSERVACIONES, FECHA DE LA REPARACIÓN
    private const int ColumnaLista = 13;        // M2:M3 = CORRECTO / INCORRECTO, la lista de ESTADO C/I: se queda

    // Formato de una fila normal de la última hoja, para las filas que no estaban en ella
    private static readonly uint?[] EstilosPorDefecto = { null, 886, 877, 567, 557, 556, 555 };

    // Devuelve los nombres de las hojas nuevas
    public static List<string> Generar(string plantilla, string destino)
    {
        var repositorio = new MantenimientoRepositorio(ControlMensual.Fragiles.Prefijo);
        var estructura = repositorio.ObtenerPlantilla();

        File.Copy(plantilla, destino, overwrite: true);
        using var libro = SpreadsheetDocument.Open(destino, isEditable: true);
        var partesLibro = libro.WorkbookPart!;
        var hojas = partesLibro.Workbook.Sheets!.Elements<Sheet>().ToList();

        // La última hoja de un mes es el modelo, y desde el mes siguiente van las hojas nuevas
        var conFecha = hojas.Select(h => (Hoja: h, Fecha: FechaDeHoja(h.Name?.Value))).Where(h => h.Fecha != null).ToList();
        if (conFecha.Count == 0) throw new InvalidOperationException("El Excel de frágiles no tiene ninguna hoja con fecha (ddmmaa).");
        var modelo = conFecha.MaxBy(h => h.Fecha!.Value).Hoja;
        var ultimoMes = PrimerDia(conFecha.Max(h => h.Fecha!.Value));

        var nuevas = new List<string>();
        var anios = new Dictionary<int, MantenimientoAnio>();
        for (var mes = ultimoMes.AddMonths(1); mes <= PrimerDia(DateTime.Today); mes = mes.AddMonths(1))
        {
            if (!anios.TryGetValue(mes.Year, out var anio))
                anios[mes.Year] = anio = repositorio.ObtenerAnio(mes.Year);
            var resultados = anio.Resultados.Where(r => r.Mes == mes).ToDictionary(r => r.RequisitoId);
            var inspeccion = anio.Inspecciones.FirstOrDefault(i => i.Mes == mes);
            if (resultados.Count == 0 && inspeccion == null) continue;     // mes sin empezar

            // Sin fecha de revisión (mes a medias): la de hoy
            var fecha = inspeccion?.Fecha ?? DateTime.Today;
            string nombre = NombreLibre(partesLibro, fecha.ToString("ddMMyy"));
            var parte = CopiarHoja(partesLibro, modelo, nombre);
            Rellenar(parte, partesLibro, estructura, resultados);
            nuevas.Add(nombre);
            modelo = partesLibro.Workbook.Sheets!.Elements<Sheet>().First(h => h.Name == nombre);
        }

        if (nuevas.Count > 0) SeleccionarHoja(partesLibro, nuevas[^1]);
        partesLibro.Workbook.Save();
        return nuevas;
    }

    // "301126" → 30/11/2026; null si el nombre no es una fecha (REVISIONES)
    private static DateTime? FechaDeHoja(string? nombre) =>
        nombre != null && Regex.IsMatch(nombre, @"^\d{6}$") &&
        DateTime.TryParseExact(nombre, "ddMMyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? f : null;

    private static DateTime PrimerDia(DateTime fecha) => new(fecha.Year, fecha.Month, 1);

    private static string NombreLibre(WorkbookPart libro, string nombre)
    {
        var usados = libro.Workbook.Sheets!.Elements<Sheet>().Select(h => h.Name?.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string libre = nombre;
        for (int n = 2; usados.Contains(libre); n++) libre = $"{nombre} ({n})";
        return libre;
    }

    // Copia de la hoja modelo (con su logo), justo detrás de ella (o delante, si las hojas van de la más nueva a la más antigua)
    internal static WorksheetPart CopiarHoja(WorkbookPart libro, Sheet modelo, string nombre, bool delante = false)
    {
        var origen = (WorksheetPart)libro.GetPartById(modelo.Id!);
        var copia = libro.AddNewPart<WorksheetPart>();
        using (var datos = origen.GetStream()) copia.FeedData(datos);

        foreach (var par in origen.Parts)
        {
            if (par.OpenXmlPart is DrawingsPart dibujo)
            {
                // El dibujo es de cada hoja; las imágenes se comparten
                var nuevoDibujo = copia.AddNewPart<DrawingsPart>(par.RelationshipId);
                using (var datos = dibujo.GetStream()) nuevoDibujo.FeedData(datos);
                foreach (var imagen in dibujo.Parts) nuevoDibujo.AddPart(imagen.OpenXmlPart, imagen.RelationshipId);
            }
            else if (par.OpenXmlPart is TableDefinitionPart tabla)
            {
                // Las tablas también son de cada hoja, con su número y nombre propios en todo el libro
                var nuevaTabla = copia.AddNewPart<TableDefinitionPart>(par.RelationshipId);
                using (var datos = tabla.GetStream()) nuevaTabla.FeedData(datos);
                var t = nuevaTabla.Table;
                var usadas = libro.WorksheetParts.SelectMany(w => w.TableDefinitionParts).Where(p => p != nuevaTabla).Select(p => p.Table).ToList();
                t.Id = usadas.Max(u => u.Id!.Value) + 1;
                string nombreTabla = $"{t.Name}_{Regex.Replace(nombre, @"\W", "_")}";
                for (int n = 2; usadas.Any(u => string.Equals(u.Name, nombreTabla, StringComparison.OrdinalIgnoreCase)); n++)
                    nombreTabla = $"{t.Name}_{Regex.Replace(nombre, @"\W", "_")}_{n}";
                t.Name = t.DisplayName = nombreTabla;
                t.Save();
            }
            else copia.AddPart(par.OpenXmlPart, par.RelationshipId);
        }
        foreach (var enlace in origen.HyperlinkRelationships)
            copia.AddHyperlinkRelationship(enlace.Uri, enlace.IsExternal, enlace.Id);

        var hojas = libro.Workbook.Sheets!;
        uint id = hojas.Elements<Sheet>().Max(h => h.SheetId!.Value) + 1;
        var hoja = new Sheet { Name = nombre, SheetId = id, Id = libro.GetIdOfPart(copia) };
        int posicion = hojas.Elements<Sheet>().ToList().IndexOf(modelo) + (delante ? 0 : 1);
        if (delante) hojas.InsertBefore(hoja, modelo); else hojas.InsertAfter(hoja, modelo);

        // Los nombres definidos de una hoja van por su posición: las de detrás se mueven una
        foreach (var definido in libro.Workbook.DefinedNames?.Elements<DefinedName>() ?? Enumerable.Empty<DefinedName>())
            if (definido.LocalSheetId != null && definido.LocalSheetId.Value >= posicion)
                definido.LocalSheetId = definido.LocalSheetId.Value + 1;
        var vista = libro.Workbook.BookViews?.GetFirstChild<WorkbookView>();
        if (vista?.ActiveTab != null && vista.ActiveTab.Value >= posicion) vista.ActiveTab = vista.ActiveTab.Value + 1;

        return copia;
    }

    // Las filas de la hoja con los datos de la aplicación: zonas y filas en su orden, ESTADO C/I y OBSERVACIONES
    private static void Rellenar(WorksheetPart parte, WorkbookPart libro, PlantillaMantenimiento estructura,
        Dictionary<int, MantResultado> resultados)
    {
        var hoja = parte.Worksheet;
        var datos = hoja.GetFirstChild<SheetData>()!;
        var textos = libro.SharedStringTablePart?.SharedStringTable.Elements<SharedStringItem>().Select(s => s.InnerText).ToList() ?? new();
        var formatos = FormatosDeFilas(datos, textos);
        double anchoDescripcion = hoja.GetFirstChild<Columns>()?.Elements<Column>()
            .FirstOrDefault(c => c.Min! <= 3 && c.Max! >= 3)?.Width?.Value ?? 90;

        // Fuera las filas de datos; en la fila 3 sigue la M3 (INCORRECTO) de la lista
        foreach (var fila in datos.Elements<Row>().Where(f => f.RowIndex! >= PrimeraFila).ToList())
        {
            foreach (var celda in fila.Elements<Cell>().Where(c => ExcelCalidad.Columna(c.CellReference!) < ColumnaLista).ToList())
                celda.Remove();
            fila.Spans = null;
            if (!fila.Elements<Cell>().Any()) fila.Remove();
        }
        var quedan = datos.Elements<Row>().Where(f => f.RowIndex! >= PrimeraFila).ToDictionary(f => f.RowIndex!.Value);

        var combinadas = new List<string>();
        uint numero = PrimeraFila;
        foreach (var zona in estructura.Zonas)
        {
            var filas = estructura.Requisitos.Where(r => r.ZonaId == zona.Id).ToList();
            if (filas.Count == 0) continue;
            uint inicioZona = numero;

            for (int i = 0; i < filas.Count; i++, numero++)
            {
                var requisito = filas[i];
                bool empiezaGrupo = i == 0 || !MismoGrupo(filas[i - 1], requisito);
                int largoGrupo = 1;
                while (requisito.Grupo != null && i + largoGrupo < filas.Count && MismoGrupo(filas[i + largoGrupo], requisito)) largoGrupo++;
                if (empiezaGrupo && largoGrupo > 1) combinadas.Add($"B{numero}:B{numero + largoGrupo - 1}");

                resultados.TryGetValue(requisito.Id, out var resultado);
                var valores = new object?[]
                {
                    null,
                    i == 0 ? zona.Nombre : null,
                    empiezaGrupo ? requisito.Grupo : null,
                    requisito.Nombre,
                    resultado?.Estado switch { "OK" => "CORRECTO", "NO" => "INCORRECTO", _ => null },
                    resultado?.Observacion,
                    null
                };

                // El mismo formato que tenía esa fila en la hoja modelo; si es nueva, el de una fila normal
                formatos.TryGetValue(Clave(zona.Nombre, requisito.Grupo, requisito.Nombre), out var formato);
                var fila = new Row { RowIndex = numero };
                for (int c = UltimaColumna; c >= 1; c--)
                {
                    var celda = ExcelCalidad.Celda(valores[c]);
                    celda.CellReference = ExcelCalidad.Letra(c) + numero;
                    uint? estilo = formato.Estilos != null ? formato.Estilos[c] : EstilosPorDefecto[c];
                    if (estilo != null) celda.StyleIndex = estilo;
                    fila.PrependChild(celda);
                }
                double alto = formato.Alto ?? Math.Max(15.75, 15.75 * ExcelCalidad.LineasEnCelda(requisito.Nombre, anchoDescripcion));
                fila.Height = Math.Min(409, alto);
                fila.CustomHeight = true;

                // En su sitio, delante de una fila que haya quedado (la de la lista, en M3)
                if (quedan.TryGetValue(numero, out var queda))
                {
                    foreach (var celda in fila.Elements<Cell>().Reverse().ToList()) { celda.Remove(); queda.PrependChild(celda); }
                    queda.Height = fila.Height;
                    queda.CustomHeight = true;
                }
                else
                {
                    var siguiente = quedan.Where(q => q.Key > numero).OrderBy(q => q.Key).Select(q => q.Value).FirstOrDefault();
                    if (siguiente != null) datos.InsertBefore(fila, siguiente); else datos.Append(fila);
                }
            }
            if (numero - 1 > inicioZona) combinadas.Add($"A{inicioZona}:A{numero - 1}");
        }
        uint ultima = Math.Max(PrimeraFila, numero - 1);

        // Combinadas: las de arriba (título) se quedan, las de las filas se rehacen
        var celdasCombinadas = hoja.GetFirstChild<MergeCells>();
        if (celdasCombinadas != null)
        {
            foreach (var m in celdasCombinadas.Elements<MergeCell>().Where(m => FilaDe(m.Reference!.Value!) >= PrimeraFila).ToList())
                m.Remove();
            foreach (var rango in combinadas) celdasCombinadas.Append(new MergeCell { Reference = rango });
            celdasCombinadas.Count = (uint)celdasCombinadas.Elements<MergeCell>().Count();
        }

        // Colores de CORRECTO / INCORRECTO y la lista, para las filas que hay ahora
        foreach (var cf in hoja.Elements<ConditionalFormatting>())
            cf.SequenceOfReferences = new ListValue<StringValue>(new[] { new StringValue($"D{PrimeraFila}:D{ultima}") });
        foreach (var lista in hoja.Descendants<DataValidation>())
            lista.SequenceOfReferences = new ListValue<StringValue>(new[] { new StringValue($"D{PrimeraFila}:D{ultima}") });

        var dimension = hoja.GetFirstChild<SheetDimension>();
        if (dimension != null) dimension.Reference = $"A1:{ExcelCalidad.Letra(ColumnaLista)}{ultima}";
        hoja.Save();
    }

    private static bool MismoGrupo(MantRequisito a, MantRequisito b) =>
        a.Grupo != null && string.Equals(Normal(a.Grupo), Normal(b.Grupo), StringComparison.OrdinalIgnoreCase);

    // Formato (estilo de A..F y alto) de cada fila de la hoja modelo, por zona, elemento y descripción.
    // ZONA y ELEMENTO solo están escritos en la primera fila de sus celdas combinadas: se arrastran.
    private static Dictionary<string, (uint?[]? Estilos, double? Alto)> FormatosDeFilas(SheetData datos, List<string> textos)
    {
        var formatos = new Dictionary<string, (uint?[]? Estilos, double? Alto)>();
        string? zona = null, grupo = null;
        foreach (var fila in datos.Elements<Row>().Where(f => f.RowIndex! >= PrimeraFila))
        {
            var estilos = new uint?[UltimaColumna + 1];
            var valores = new string?[UltimaColumna + 1];
            foreach (var celda in fila.Elements<Cell>())
            {
                int c = ExcelCalidad.Columna(celda.CellReference!);
                if (c > UltimaColumna) continue;
                estilos[c] = celda.StyleIndex?.Value;
                valores[c] = Texto(celda, textos);
            }
            if (valores[1] != null) { zona = valores[1]; grupo = null; }
            if (valores[2] != null) grupo = valores[2];
            if (valores[3] == null || zona == null) continue;
            formatos.TryAdd(Clave(zona, grupo, valores[3]!), (estilos, fila.Height?.Value));
        }
        return formatos;
    }

    internal static string? Texto(Cell celda, List<string> textos)
    {
        string? valor = celda.DataType?.Value == CellValues.SharedString
            ? textos.ElementAtOrDefault(int.Parse(celda.CellValue?.Text ?? "-1", CultureInfo.InvariantCulture))
            : celda.DataType?.Value == CellValues.InlineString ? celda.InlineString?.InnerText : celda.CellValue?.Text;
        return string.IsNullOrWhiteSpace(valor) ? null : valor;
    }

    private static string Clave(string zona, string? grupo, string nombre) =>
        $"{Normal(zona)}|{Normal(grupo)}|{Normal(nombre)}".ToUpperInvariant();

    internal static string Normal(string? texto) => Regex.Replace(texto ?? "", @"\s+", " ").Trim();

    private static int FilaDe(string rango) =>
        int.Parse(new string(rango.Split(':')[0].SkipWhile(char.IsLetter).ToArray()), CultureInfo.InvariantCulture);

    // Al abrirlo se ve la última hoja nueva (y solo esa seleccionada)
    internal static void SeleccionarHoja(WorkbookPart libro, string nombre)
    {
        var hojas = libro.Workbook.Sheets!.Elements<Sheet>().ToList();
        foreach (var h in hojas)
        {
            var parte = (WorksheetPart)libro.GetPartById(h.Id!);
            var vista = parte.Worksheet.GetFirstChild<SheetViews>()?.GetFirstChild<SheetView>();
            if (vista == null) continue;
            bool esta = h.Name == nombre;
            if ((vista.TabSelected?.Value ?? false) != esta)
            {
                vista.TabSelected = esta ? true : null;
                parte.Worksheet.Save();
            }
        }
        var vistaLibro = libro.Workbook.BookViews?.GetFirstChild<WorkbookView>();
        if (vistaLibro != null)
        {
            vistaLibro.ActiveTab = (uint)hojas.FindIndex(h => h.Name == nombre);
            if (vistaLibro.FirstSheet != null && vistaLibro.FirstSheet.Value > vistaLibro.ActiveTab.Value) vistaLibro.FirstSheet = 0;
        }
    }
}
