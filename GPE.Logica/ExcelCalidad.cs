using System.Globalization;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using GPE.Datos;
using X14 = DocumentFormat.OpenXml.Office2010.Excel;

namespace GPE.Logica;

// Copia de las incidencias, NC y acciones de mejora (hoja INCIDENCIAS) y de los controles de agua (hoja AGUA)
// en el Excel de calidad (MT-RG09), para que puedan volver a trabajar con el Excel si la aplicación falla.
// Se parte de una copia de su Excel (Plantilla\MT-RG09.xlsx) y solo se cambian las filas de esas dos hojas:
// las demás hojas, las listas, las tablas y las tablas dinámicas se quedan como en su Excel.
// No hace falta tener Excel instalado (el servidor no lo tiene).
// INCIDENCIAS tiene las columnas que lee BaseDatos\importar_no_conformidades.ps1: se puede volver a cargar.
public static class ExcelCalidad
{
    private const string NombreHoja = "INCIDENCIAS";
    private const string NombreTabla = "Tabla2";
    private const int PrimeraFila = 4;          // fila 3 = cabeceras
    private const int NumeroColumnas = 30;      // A..AD
    private const int MaximoCelda = 32767;      // lo más que admite una celda de Excel

    // Las mismas fórmulas que tiene la tabla en el Excel de calidad
    private static string FormulaEstado(int fila) =>
        $"IF(NOT(Q{fila}=\"\"),\"CERRADA\",IF($AA$2<{NombreTabla}[[#This Row],[F. PREVISTA]],\"EN PLAZO\",\"FUERA PLAZO\"))";
    private static readonly Dictionary<int, string> FormulasFecha = new()
    {
        [27] = $"YEAR({NombreTabla}[[#This Row],[FECHA]])",
        [28] = $"MONTH({NombreTabla}[[#This Row],[FECHA]])",
        [29] = $"WEEKNUM({NombreTabla}[[#This Row],[FECHA]],1)",
        [30] = $"DAY({NombreTabla}[[#This Row],[FECHA]])"
    };

    // Hoja AGUA: fila 2 = cabeceras; columnas A..G = FECHA, TOMA, CLORO, SABOR, OLOR, COLOR, TURBIDEZ.
    // En la columna I hay otra tabla (los puntos de agua de la rotación semanal) que no se toca.
    private const string HojaAgua = "AGUA";
    private const string TablaAgua = "Tabla12";
    private const int PrimeraFilaAgua = 3;
    private const int ColumnasAgua = 7;

    // Deja en destino el Excel con todos los registros y controles de agua de la base de datos.
    public static (int Registros, int ControlesAgua) Generar(string plantilla, string destino)
    {
        var repositorio = new NoConformidadRepositorio();
        var registros = repositorio.ObtenerRegistros()
            .OrderBy(r => r.FechaDetectado).ThenBy(r => r.Id).ToList();
        var acciones = repositorio.ObtenerAccionesDeTodos();
        var filas = registros.Select(r => Fila(r, acciones.GetValueOrDefault(r.Id) ?? new())).ToList();

        // Ya vienen por fecha, hora y orden de apuntado
        var agua = new AguaRepositorio().ObtenerControles(new DateTime(2000, 1, 1), DateTime.Today.AddYears(1));

        File.Copy(plantilla, destino, overwrite: true);
        using (var libro = SpreadsheetDocument.Open(destino, isEditable: true))
        {
            Escribir(libro, filas);
            EscribirAgua(libro, agua.Select(FilaAgua).ToList());
        }

        return (registros.Count, agua.Count);
    }

    // Igual que en el Excel: "Ok" si está bien. El comentario y la hora no tienen columna en el Excel.
    private static Dictionary<int, object?> FilaAgua(ControlAguaConToma c)
    {
        static string Valor(bool ok) => ok ? "Ok" : "No correcto";
        return new Dictionary<int, object?>
        {
            [1] = c.Control.Fecha,
            [2] = c.Toma.Nombre,
            [3] = c.Control.Cloro,
            [4] = Valor(c.Control.SaborOk),
            [5] = Valor(c.Control.OlorOk),
            [6] = Valor(c.Control.ColorOk),
            [7] = Valor(c.Control.TurbidezOk)
        };
    }

    // Columnas de la hoja INCIDENCIAS

    // Lo que va en cada columna (1 = A). Fechas como DateTime, números como decimal, lo demás texto.
    private static Dictionary<int, object?> Fila(NoConformidad r, List<AccionNc> acciones)
    {
        List<AccionNc> DeClase(string clase) => acciones.Where(a => a.Clase == clase).ToList();
        var inmediatas = DeClase(ClaseAccion.Inmediata);
        var correctoras = DeClase(ClaseAccion.Correctora);

        // El lote va en el problema, como lo escribían en el Excel ("... Lote: 20422401")
        string problema = r.Problema;
        if (!string.IsNullOrWhiteSpace(r.Lote) && !problema.Contains(r.Lote, StringComparison.OrdinalIgnoreCase))
            problema += "\nLote: " + r.Lote;

        return new Dictionary<int, object?>
        {
            [1] = r.FechaDetectado,
            [2] = r.Numero,
            [3] = r.TipoRegistro switch
            {
                TipoRegistro.Mejora => "ACCIÓN DE MEJORA",
                _ => r.TipoRegistro             // NC o INCIDENCIA, igual que en el Excel
            },
            [4] = r.Origen,
            [5] = r.Seccion,
            [6] = r.Tipo,
            [7] = problema,
            [8] = r.DescripcionCausa,
            [9] = Lineas(inmediatas.Select(TextoAccion)),
            [10] = Lineas(inmediatas.Select(a => a.Responsable).Distinct()),
            [11] = Analisis(r),
            [12] = CausaRaiz(r),
            [13] = Lineas(correctoras.Select(TextoAccion)),
            [14] = Lineas(correctoras.Select(a => a.Responsable).Distinct()),
            [15] = Lineas(DeClase(ClaseAccion.Seguimiento).Select(TextoAccion)),
            [16] = r.FechaPrevista,
            [17] = r.FechaFin,
            [19] = r.Cliente,
            [20] = r.Proveedor,
            [21] = r.McPccBpm,
            [22] = r.Parametro,
            [23] = r.Operario,
            [24] = r.CapituloNorma,
            [25] = r.CosteEconomico,
            [26] = r.HorasManoObra
        };
    }

    // "20/06/2024 Todos los palets envasados están correctos (observaciones)", como en la columna SEGUIMIENTO
    private static string TextoAccion(AccionNc a)
    {
        var texto = new StringBuilder();
        if (a.Fecha != null) texto.Append(a.Fecha.Value.ToString("dd/MM/yyyy")).Append(' ');
        texto.Append(a.Accion.Trim());
        if (!string.IsNullOrWhiteSpace(a.Observaciones)) texto.Append(" (").Append(a.Observaciones.Trim()).Append(')');
        return texto.ToString();
    }

    // Los 5 porqués como "¿Por qué...? Porque..." (el importador los vuelve a repartir) y el texto antiguo si lo hay
    private static string? Analisis(NoConformidad r)
    {
        var partes = new List<string?>();
        if (r.PorQues != null)
            foreach (var p in r.PorQues.Where(p => !p.Vacio))
                partes.Add(Lineas(new[] { p.Pregunta, p.Respuesta }));
        partes.Add(r.AnalisisCausaRaiz);
        return Lineas(partes);
    }

    // "Grupo - subgrupo", uno por línea, como lo escribe calidad en el Excel
    private static string? CausaRaiz(NoConformidad r)
    {
        if (string.IsNullOrWhiteSpace(r.CausaRaiz)) return null;
        var subgrupos = VariasOpciones.Separar(r.CausaRaizSubgrupo);
        return subgrupos.Count == 0 ? r.CausaRaiz : Lineas(subgrupos.Select(s => $"{r.CausaRaiz} - {s}"));
    }

    private static string? Lineas(IEnumerable<string?> textos)
    {
        var lista = textos.Select(t => t?.Trim()).Where(t => !string.IsNullOrEmpty(t)).ToList();
        return lista.Count == 0 ? null : string.Join("\n", lista);
    }

    // Escritura en el libro

    private static void Escribir(SpreadsheetDocument libro, List<Dictionary<int, object?>> filas)
    {
        var partesLibro = libro.WorkbookPart!;
        var hoja = partesLibro.Workbook.Sheets!.Elements<Sheet>().First(s => s.Name == NombreHoja);
        var parteHoja = (WorksheetPart)partesLibro.GetPartById(hoja.Id!);
        var hojaXml = parteHoja.Worksheet;
        var datos = hojaXml.GetFirstChild<SheetData>()!;

        // La tabla necesita al menos una fila de datos
        int ultima = Math.Max(PrimeraFila, PrimeraFila + filas.Count - 1);

        uint?[] estilos = EstilosDeColumna(hojaXml, datos, PrimeraFila, NumeroColumnas);
        double[] anchos = AnchosDeColumna(hojaXml);

        foreach (var fila in datos.Elements<Row>().Where(f => f.RowIndex! >= PrimeraFila).ToList())
            fila.Remove();

        for (int i = 0; i < Math.Max(1, filas.Count); i++)
        {
            int numero = PrimeraFila + i;
            var valores = i < filas.Count ? filas[i] : new Dictionary<int, object?>();
            var fila = new Row { RowIndex = (uint)numero };
            int lineas = 1;

            for (int c = 1; c <= NumeroColumnas; c++)
            {
                string referencia = Letra(c) + numero;
                Cell celda;
                if (c == 18)
                    celda = new Cell { CellFormula = new CellFormula(FormulaEstado(numero)) };
                else if (FormulasFecha.TryGetValue(c, out var formula))
                    celda = new Cell { CellFormula = new CellFormula(formula) };
                else
                {
                    object? valor = valores.GetValueOrDefault(c);
                    celda = Celda(valor);
                    if (valor is string texto) lineas = Math.Max(lineas, LineasEnCelda(texto, anchos[c]));
                }
                celda.CellReference = referencia;
                if (estilos[c] != null) celda.StyleIndex = estilos[c];
                fila.Append(celda);
            }

            // Excel no ajusta el alto al abrir: se calcula aproximado para que se lea el texto largo
            fila.Height = Math.Min(409, Math.Max(15, lineas * 15));
            fila.CustomHeight = true;
            datos.Append(fila);
        }

        string rango = $"A3:{Letra(NumeroColumnas)}{ultima}";
        hojaXml.GetFirstChild<SheetDimension>()!.Reference = $"A1:{Letra(NumeroColumnas)}{ultima}";
        AjustarVista(hojaXml, PrimeraFila, ultima);
        AjustarTabla(parteHoja, NombreTabla, rango);
        AjustarFormatoCondicional(hojaXml);
        AjustarListas(hojaXml);

        // Los enlaces de la columna PROBLEMA eran de filas antiguas
        hojaXml.GetFirstChild<Hyperlinks>()?.Remove();
        foreach (var enlace in parteHoja.HyperlinkRelationships.ToList())
            parteHoja.DeleteReferenceRelationship(enlace);

        // Al abrirlo, Excel calcula las fórmulas (ESTADO, Año...) y actualiza las tablas dinámicas
        if (partesLibro.CalculationChainPart != null)
            partesLibro.DeletePart(partesLibro.CalculationChainPart);
        var calculo = partesLibro.Workbook.CalculationProperties
            ?? partesLibro.Workbook.AppendChild(new CalculationProperties());
        calculo.FullCalculationOnLoad = true;
        foreach (var cache in partesLibro.PivotTableCacheDefinitionParts)
            cache.PivotCacheDefinition.RefreshOnLoad = true;

        hojaXml.Save();
        partesLibro.Workbook.Save();
    }

    // Hoja AGUA: se cambian solo las celdas A..G; la lista de puntos de la columna I sigue en sus filas
    private static void EscribirAgua(SpreadsheetDocument libro, List<Dictionary<int, object?>> filas)
    {
        var partesLibro = libro.WorkbookPart!;
        var hoja = partesLibro.Workbook.Sheets!.Elements<Sheet>().First(s => s.Name == HojaAgua);
        var parteHoja = (WorksheetPart)partesLibro.GetPartById(hoja.Id!);
        var hojaXml = parteHoja.Worksheet;
        var datos = hojaXml.GetFirstChild<SheetData>()!;

        int ultima = Math.Max(PrimeraFilaAgua, PrimeraFilaAgua + filas.Count - 1);
        uint?[] estilos = EstilosDeColumna(hojaXml, datos, PrimeraFilaAgua, ColumnasAgua);

        var quedan = new SortedDictionary<uint, Row>();
        foreach (var fila in datos.Elements<Row>().Where(f => f.RowIndex! >= PrimeraFilaAgua).ToList())
        {
            foreach (var celda in fila.Elements<Cell>().Where(c => Columna(c.CellReference!) <= ColumnasAgua).ToList())
                celda.Remove();
            fila.Spans = null;
            if (fila.Elements<Cell>().Any()) quedan[fila.RowIndex!.Value] = fila;
            else fila.Remove();
        }

        for (int i = 0; i < Math.Max(1, filas.Count); i++)
        {
            uint numero = (uint)(PrimeraFilaAgua + i);
            var valores = i < filas.Count ? filas[i] : new Dictionary<int, object?>();

            if (!quedan.TryGetValue(numero, out var fila))
            {
                // En su sitio: antes de la primera fila que queda con un número mayor
                fila = new Row { RowIndex = numero };
                var siguiente = quedan.Where(q => q.Key > numero).Select(q => q.Value).FirstOrDefault();
                if (siguiente != null) datos.InsertBefore(fila, siguiente);
                else datos.Append(fila);
                quedan[numero] = fila;
            }

            // Delante de las celdas que quedan (columna I): en cada fila las celdas van por orden de columna
            for (int c = ColumnasAgua; c >= 1; c--)
            {
                var celda = Celda(valores.GetValueOrDefault(c));
                celda.CellReference = Letra(c) + numero;
                if (estilos[c] != null) celda.StyleIndex = estilos[c];
                fila.PrependChild(celda);
            }
        }

        uint ultimaConDatos = Math.Max((uint)ultima, quedan.Keys.DefaultIfEmpty(0u).Max());
        var dimension = hojaXml.GetFirstChild<SheetDimension>();
        if (dimension != null) dimension.Reference = $"A1:I{ultimaConDatos}";
        AjustarVista(hojaXml, PrimeraFilaAgua, ultima);
        AjustarTabla(parteHoja, TablaAgua, $"A{PrimeraFilaAgua - 1}:{Letra(ColumnasAgua)}{ultima}");
        hojaXml.Save();
    }

    internal static Cell Celda(object? valor) => valor switch
    {
        null => new Cell(),
        DateTime fecha => new Cell { CellValue = new CellValue(fecha.ToOADate().ToString(CultureInfo.InvariantCulture)) },
        decimal numero => new Cell { CellValue = new CellValue(numero.ToString(CultureInfo.InvariantCulture)) },
        // El Nº: número si lo es (312), texto si lleva letras (AC-2026-1)
        string texto when int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n.ToString() == texto
            => new Cell { CellValue = new CellValue(n.ToString(CultureInfo.InvariantCulture)) },
        string texto => new Cell
        {
            DataType = CellValues.InlineString,
            InlineString = new InlineString(new Text(Limpio(texto)) { Space = SpaceProcessingModeValues.Preserve })
        },
        _ => throw new ArgumentException($"Valor no previsto: {valor.GetType().Name}")
    };

    // Sin caracteres de control (no caben en el XML del Excel) y sin pasar del máximo de una celda
    private static string Limpio(string texto)
    {
        var limpio = new string(texto.Replace("\r\n", "\n").Where(c => c >= ' ' || c == '\n' || c == '\t').ToArray());
        return limpio.Length <= MaximoCelda ? limpio : limpio[..(MaximoCelda - 3)] + "...";
    }

    // Líneas que ocupa un texto en una columna de ese ancho (en caracteres)
    internal static int LineasEnCelda(string texto, double ancho)
    {
        int porLinea = Math.Max(1, (int)(ancho * 1.1));
        return texto.Split('\n').Sum(l => Math.Max(1, (int)Math.Ceiling(l.Length / (double)porLinea)));
    }

    // El formato de cada columna: el de la primera fila de datos del Excel de calidad que lo tenga,
    // o si no, el de la columna
    private static uint?[] EstilosDeColumna(Worksheet hoja, SheetData datos, int primeraFila, int numeroColumnas)
    {
        var estilos = new uint?[numeroColumnas + 1];
        foreach (var fila in datos.Elements<Row>().Where(f => f.RowIndex! >= primeraFila))
        {
            foreach (var celda in fila.Elements<Cell>())
            {
                int c = Columna(celda.CellReference!);
                if (c <= numeroColumnas && estilos[c] == null && celda.StyleIndex != null)
                    estilos[c] = celda.StyleIndex.Value;
            }
            if (estilos.Skip(1).All(e => e != null)) break;
        }

        var columnas = hoja.GetFirstChild<Columns>()?.Elements<Column>().ToList() ?? new();
        for (int c = 1; c <= numeroColumnas; c++)
            estilos[c] ??= columnas.FirstOrDefault(col => col.Min! <= c && col.Max! >= c)?.Style?.Value;
        return estilos;
    }

    private static double[] AnchosDeColumna(Worksheet hoja)
    {
        var anchos = Enumerable.Repeat(11.0, NumeroColumnas + 1).ToArray();
        foreach (var col in hoja.GetFirstChild<Columns>()?.Elements<Column>() ?? Enumerable.Empty<Column>())
            for (uint c = col.Min!; c <= col.Max! && c <= NumeroColumnas; c++)
                if (col.Width != null) anchos[c] = col.Width.Value;
        return anchos;
    }

    // Se abre por las últimas filas, que son las más recientes
    private static void AjustarVista(Worksheet hoja, int primeraFila, int ultima)
    {
        var vista = hoja.GetFirstChild<SheetViews>()?.GetFirstChild<SheetView>();
        if (vista == null) return;
        var panel = vista.GetFirstChild<Pane>();
        if (panel != null) panel.TopLeftCell = $"A{Math.Max(primeraFila, ultima - 10)}";
        foreach (var seleccion in vista.Elements<Selection>())
        {
            seleccion.ActiveCell = $"A{ultima}";
            seleccion.SequenceOfReferences = new ListValue<StringValue>(new[] { new StringValue($"A{ultima}") });
        }
    }

    // La tabla abarca las filas nuevas y sin filtros: en el Excel de calidad estaba filtrada por año y NC
    private static void AjustarTabla(WorksheetPart parteHoja, string nombre, string rango)
    {
        var tabla = parteHoja.TableDefinitionParts.Select(p => p.Table).First(t => t.Name == nombre);
        tabla.Reference = rango;
        tabla.GetFirstChild<SortState>()?.Remove();
        var filtro = tabla.GetFirstChild<AutoFilter>();
        if (filtro != null)
        {
            filtro.RemoveAllChildren();
            filtro.Reference = rango;
        }
        tabla.Save();
    }

    // En el Excel de calidad los colores estaban repartidos en trozos de filas sueltas. Se quedan solo los dos
    // que se usan, para toda la columna: NC/I (NC y ACCIÓN DE MEJORA) y ESTADO (EN PLAZO, FUERA PLAZO, CERRADA)
    private static void AjustarFormatoCondicional(Worksheet hoja)
    {
        var todos = hoja.Elements<ConditionalFormatting>().ToList();
        ConditionalFormatting? Primero(string valor) => todos.FirstOrDefault(cf =>
            cf.Elements<ConditionalFormattingRule>().Any(r => r.Elements<Formula>().Any(f => f.Text == $"\"{valor}\"")));

        var tipo = Primero("NC");
        var estado = Primero("CERRADA");
        foreach (var cf in todos.Where(cf => cf != tipo && cf != estado))
            cf.Remove();

        if (tipo != null) tipo.SequenceOfReferences = Referencias($"C{PrimeraFila}:C1048576");
        if (estado != null) estado.SequenceOfReferences = Referencias($"AA2 R{PrimeraFila}:R1048576");

        int prioridad = 1;
        foreach (var regla in hoja.Elements<ConditionalFormatting>().SelectMany(cf => cf.Elements<ConditionalFormattingRule>()))
            regla.Priority = prioridad++;
    }

    // Desplegables: se quedan los que tenía la primera fila de datos, para toda la columna.
    // Los demás eran de filas sueltas (algunos en columnas que ya no tocaban).
    private static void AjustarListas(Worksheet hoja)
    {
        var listas = hoja.GetFirstChild<DataValidations>();
        if (listas != null)
        {
            foreach (var lista in listas.Elements<DataValidation>().ToList())
            {
                string? nuevas = ColumnasConPrimeraFila(lista.SequenceOfReferences?.InnerText);
                if (nuevas == null) lista.Remove();
                else lista.SequenceOfReferences = Referencias(nuevas);
            }
            listas.Count = (uint)listas.Elements<DataValidation>().Count();
            if (listas.Count == 0) listas.Remove();
        }

        // Las que apuntan a la hoja LISTAS están en la parte de Excel 2010 (x14)
        foreach (var grupo in hoja.Descendants<X14.DataValidations>().ToList())
        {
            foreach (var lista in grupo.Elements<X14.DataValidation>().ToList())
            {
                var sqref = lista.GetFirstChild<DocumentFormat.OpenXml.Office.Excel.ReferenceSequence>();
                string? nuevas = ColumnasConPrimeraFila(sqref?.Text);
                if (nuevas == null || sqref == null) lista.Remove();
                else sqref.Text = nuevas;
            }
            grupo.Count = (uint)grupo.Elements<X14.DataValidation>().Count();
        }
    }

    // "U4:U275 U371:U526 P1397:P1398" → "U4:U1048576" (las columnas en las que el rango incluye la primera fila)
    private static string? ColumnasConPrimeraFila(string? sqref)
    {
        if (string.IsNullOrWhiteSpace(sqref)) return null;
        var columnas = new SortedSet<int>();
        foreach (string parte in sqref.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] extremos = parte.Split(':');
            var (c1, f1) = Posicion(extremos[0]);
            var (c2, f2) = extremos.Length > 1 ? Posicion(extremos[1]) : (c1, f1);
            if (f1 <= PrimeraFila && f2 >= PrimeraFila)
                for (int c = c1; c <= c2; c++) columnas.Add(c);
        }
        return columnas.Count == 0 ? null
            : string.Join(" ", columnas.Select(c => $"{Letra(c)}{PrimeraFila}:{Letra(c)}1048576"));
    }

    private static ListValue<StringValue> Referencias(string texto) =>
        new(texto.Split(' ').Select(t => new StringValue(t)));

    // "AB12" → (28, 12)
    private static (int Columna, int Fila) Posicion(string referencia)
    {
        string limpia = referencia.Replace("$", "");
        int i = 0;
        while (i < limpia.Length && char.IsLetter(limpia[i])) i++;
        return (Columna(limpia[..i]), int.Parse(limpia[i..], CultureInfo.InvariantCulture));
    }

    internal static int Columna(string referencia)
    {
        int c = 0;
        foreach (char letra in referencia.TakeWhile(char.IsLetter))
            c = c * 26 + (char.ToUpperInvariant(letra) - 'A' + 1);
        return c;
    }

    internal static string Letra(int columna)
    {
        string letras = "";
        for (; columna > 0; columna = (columna - 1) / 26)
            letras = (char)('A' + (columna - 1) % 26) + letras;
        return letras;
    }
}
