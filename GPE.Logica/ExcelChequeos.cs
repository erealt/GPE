using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using GPE.Datos;

namespace GPE.Logica;

// Copia de la rutina del supervisor de calidad en su Excel (CHEQUEOS DIARIOS), para que calidad pueda seguir con el
// Excel si la aplicación falla. En su Excel hay una hoja por día, con el día como nombre (ddmm: "1305" = 13 de mayo),
// de la más nueva a la más antigua. En cada hoja: fila 1 la fecha, fila 2 las horas de las visitas, fila 3 las plantas,
// fila 4 las máquinas (tres casillas cada una, una por visita) y una fila por punto. Casillas: VERDADERO = correcto,
// FALSO = no aplica, NO = no correcto, M = mantenimiento; las grises no se revisan. Debajo, la leyenda y las observaciones.
// Se parte de una copia de su Excel (Plantilla\CHEQUEOS DIARIOS.xlsx) y, por cada día de la aplicación posterior a su
// última hoja, se añade una hoja delante con el formato de esa hoja y lo que hay en la aplicación ese día: también lo que
// no estaba en el Excel (MC 4, VESTUARIOS, Almacenes, Taquillas...), que va como columnas y filas de más. Los comentarios
// de las casillas, la caja de herramientas, los depósitos y las observaciones van abajo, en OBSERVACIONES.
// Las hojas que ya estaban no se tocan.
public static class ExcelChequeos
{
    private const int FilaPlantas = 3;
    private const int FilaMaquinas = 4;
    private const int PrimeraFila = 5;
    private const int VisitasMinimas = 3;       // el Excel tiene siempre tres casillas por máquina
    private const int UltimaColumnaObservacion = 53;    // BA: las observaciones van combinadas de B a BA

    // Devuelve los nombres de las hojas nuevas
    public static List<string> Generar(string plantilla, string destino)
    {
        var repositorio = new RutinaRepositorio();
        var estructura = repositorio.ObtenerPlantilla();

        File.Copy(plantilla, destino, overwrite: true);
        using var libro = SpreadsheetDocument.Open(destino, isEditable: true);
        var partesLibro = libro.WorkbookPart!;
        var textos = partesLibro.SharedStringTablePart?.SharedStringTable.Elements<SharedStringItem>().Select(s => s.InnerText).ToList() ?? new();

        // La primera hoja de un día es la más reciente: es el modelo, y su fecha (B1) dice desde cuándo van las nuevas
        var modelo = partesLibro.Workbook.Sheets!.Elements<Sheet>().FirstOrDefault(h => Regex.IsMatch(h.Name?.Value ?? "", @"^\d{4}$"))
            ?? throw new InvalidOperationException("El Excel de chequeos no tiene ninguna hoja de un día (ddmm).");
        var ultimoDia = FechaDeHoja((WorksheetPart)partesLibro.GetPartById(modelo.Id!), textos)
            ?? throw new InvalidOperationException($"La hoja {modelo.Name} del Excel de chequeos no tiene la fecha en B1.");

        var nuevas = new List<string>();
        foreach (var dia in repositorio.FechasConRonda(ultimoDia.AddDays(1), DateTime.Today))
        {
            var ronda = repositorio.ObtenerRutina(dia);
            if (ronda == null) continue;
            string nombre = NombreLibre(partesLibro, dia.ToString("ddMM"));
            var parte = ExcelFragiles.CopiarHoja(partesLibro, modelo, nombre, delante: true);
            Rellenar(parte, textos, estructura, ronda, repositorio.ObtenerRevisiones(ronda.Id),
                repositorio.ObtenerResultados(ronda.Id), repositorio.ObtenerObservaciones(ronda.Id));
            nuevas.Add(nombre);
            modelo = partesLibro.Workbook.Sheets!.Elements<Sheet>().First(h => h.Name == nombre);
        }

        if (nuevas.Count > 0) ExcelFragiles.SeleccionarHoja(partesLibro, nuevas[^1]);
        partesLibro.Workbook.Save();
        return nuevas;
    }

    private static DateTime? FechaDeHoja(WorksheetPart parte, List<string> textos)
    {
        var celda = parte.Worksheet.Descendants<Cell>().FirstOrDefault(c => c.CellReference == "B1");
        return celda?.DataType == null && double.TryParse(celda?.CellValue?.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
            ? DateTime.FromOADate(n).Date
            : null;
    }

    private static string NombreLibre(WorkbookPart libro, string nombre)
    {
        var usados = libro.Workbook.Sheets!.Elements<Sheet>().Select(h => h.Name?.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string libre = nombre;
        for (int n = 2; usados.Contains(libre); n++) libre = $"{nombre} ({n})";
        return libre;
    }

    // Formatos que se copian de la hoja modelo
    private sealed class Formatos
    {
        public uint? Etiqueta;                  // A1, A2: FECHA:, FIN 1º VISITA:
        public uint? EtiquetaVisita;            // Q2, AU2: FIN 2º VISITA:
        public uint? HoraVisita;                // B2
        public uint? HoraOtraVisita;            // AC2
        public uint? Secciones;                 // A3: SECCIONES:
        public uint? SeccionesAbajo;            // A4
        public uint?[] Planta = new uint?[2];   // B3 y BA3: PLANTA BAJA, PLANTA SUPERIOR (se alternan)
        public uint? PlantaMedio, PlantaFin;
        public readonly Dictionary<string, uint?> Maquina = new(StringComparer.OrdinalIgnoreCase);
        public uint? MaquinaMedio, MaquinaFin;
        public uint? Punto;                     // A5
        public uint? Inicio, Medio, Fin;        // casillas que se revisan (primera, del medio y última de una máquina)
        public uint? GrisInicio, GrisMedio, GrisFin;
        public List<Row> Leyenda = new();
        public Row? Observaciones, Seccion;
        public uint? LineaA, LineaB;
    }

    private static void Rellenar(WorksheetPart parte, List<string> textos, PlantillaRutina estructura, Rutina ronda,
        List<RevisionRutina> revisiones, List<ResultadoRutina> resultados, List<ObservacionRutina> observaciones)
    {
        var hoja = parte.Worksheet;
        var datos = hoja.GetFirstChild<SheetData>()!;
        var f = LeerFormatos(datos, textos);

        var altos = datos.Elements<Row>().Where(r => r.RowIndex! >= FilaPlantas && r.RowIndex! <= PrimeraFila)
            .ToDictionary(r => (int)r.RowIndex!.Value, r => (r.Height, r.CustomHeight));

        // Fuera todo lo de la fila 3 para abajo (se rehace) y sus combinadas
        foreach (var fila in datos.Elements<Row>().Where(r => r.RowIndex! >= FilaPlantas).ToList()) fila.Remove();
        var combinadas = hoja.GetFirstChild<MergeCells>()!;
        foreach (var m in combinadas.Elements<MergeCell>().Where(m => Fila(m.Reference!.Value!) >= FilaPlantas).ToList()) m.Remove();
        void Combinar(int c1, int f1, int c2, int f2)
        {
            if (c1 != c2 || f1 != f2) combinadas.Append(new MergeCell { Reference = $"{ExcelCalidad.Letra(c1)}{f1}:{ExcelCalidad.Letra(c2)}{f2}" });
        }

        var secciones = estructura.Secciones.ToDictionary(s => s.Id);
        var puntos = estructura.Puntos.ToDictionary(p => p.Id);
        var casillas = resultados.Where(r => secciones.ContainsKey(r.SeccionId) && puntos.ContainsKey(r.PuntoId))
            .GroupBy(r => (r.Revision, r.PuntoId, r.SeccionId)).ToDictionary(g => g.Key, g => g.First());
        int visitas = Math.Max(VisitasMinimas, Math.Max(revisiones.Select(r => r.Numero).DefaultIfEmpty(0).Max(),
            resultados.Select(r => r.Revision).DefaultIfEmpty(0).Max()));

        // Fila 1: la fecha; fila 2: la hora de cada visita (en la aplicación, la hora a la que se empezó)
        EscribirCelda(datos, "B1", ronda.Fecha, null);
        var horas = revisiones.Where(r => r.Hora != null).ToDictionary(r => r.Numero, r => r.Hora!.Value.ToString(@"hh\:mm"));
        string Hora(int n) => horas.TryGetValue(n, out var h) ? h : "";
        EscribirCelda(datos, "A2", "INICIO 1ª VISITA:", f.Etiqueta);
        EscribirCelda(datos, "B2", Hora(1), f.HoraVisita);
        EscribirCelda(datos, "Q2", "INICIO 2ª VISITA:", f.EtiquetaVisita);
        EscribirCelda(datos, "AC2", Hora(2), f.HoraOtraVisita);
        EscribirCelda(datos, "AU2", "INICIO 3ª VISITA:", f.EtiquetaVisita);
        EscribirCelda(datos, "BG2", Hora(3), f.HoraOtraVisita);

        // Filas 3 y 4: plantas y máquinas, cada máquina con una casilla por visita
        var filaPlantas = NuevaFila(datos, FilaPlantas);
        var filaMaquinas = NuevaFila(datos, FilaMaquinas);
        foreach (var fila in new[] { filaPlantas, filaMaquinas })
            if (altos.TryGetValue((int)fila.RowIndex!.Value, out var alto)) { fila.Height = alto.Height; fila.CustomHeight = alto.CustomHeight; }
        Poner(filaPlantas, 1, "SECCIONES:", f.Secciones);
        Poner(filaMaquinas, 1, null, f.SeccionesAbajo);
        Combinar(1, FilaPlantas, 1, FilaMaquinas);

        var columnas = new List<(RutinaSeccion Seccion, int Columna)>();
        int columna = 2;
        var plantas = estructura.Secciones.Select(s => s.Planta).Distinct().ToList();
        for (int p = 0; p < plantas.Count; p++)
        {
            int inicioPlanta = columna;
            foreach (var seccion in estructura.Secciones.Where(s => s.Planta == plantas[p]))
            {
                f.Maquina.TryGetValue(seccion.Nombre.Trim(), out var estilo);
                estilo ??= columnas.Count > 0 && f.Maquina.TryGetValue(columnas[^1].Seccion.Nombre.Trim(), out var anterior) ? anterior : f.Maquina.Values.FirstOrDefault();
                for (int v = 0; v < visitas; v++)
                    Poner(filaMaquinas, columna + v, v == 0 ? seccion.Nombre : null,
                        v == 0 ? estilo : v == visitas - 1 ? f.MaquinaFin : f.MaquinaMedio);
                Combinar(columna, FilaMaquinas, columna + visitas - 1, FilaMaquinas);
                columnas.Add((seccion, columna));
                columna += visitas;
            }
            for (int c = inicioPlanta; c < columna; c++)
                Poner(filaPlantas, c, c == inicioPlanta ? Planta.Nombre(plantas[p]).ToUpperInvariant() : null,
                    c == inicioPlanta ? f.Planta[p % 2] : c == columna - 1 ? f.PlantaFin : f.PlantaMedio);
            Combinar(inicioPlanta, FilaPlantas, columna - 1, FilaPlantas);
        }
        int ultimaColumna = columna - 1;

        // Una fila por punto: los que se revisan en alguna máquina, o que tienen algo ese día
        double anchoPuntos = hoja.GetFirstChild<Columns>()?.Elements<Column>().FirstOrDefault(c => c.Min! <= 1 && c.Max! >= 1)?.Width?.Value ?? 26;
        int numero = PrimeraFila;
        foreach (var punto in estructura.Puntos.Where(p => columnas.Any(c => estructura.Aplica.Contains((p.Id, c.Seccion.Id)))
                     || casillas.Keys.Any(k => k.PuntoId == p.Id)))
        {
            var fila = NuevaFila(datos, numero);
            Poner(fila, 1, punto.Nombre, f.Punto);
            double altoPunto = Math.Max(altos.TryGetValue(PrimeraFila, out var a5) ? a5.Height?.Value ?? 15.75 : 15.75,
                15.75 * ExcelCalidad.LineasEnCelda(punto.Nombre, anchoPuntos * 0.9));
            fila.Height = altoPunto;
            fila.CustomHeight = true;

            foreach (var (seccion, inicio) in columnas)
            {
                bool seRevisa = estructura.Aplica.Contains((punto.Id, seccion.Id));
                for (int v = 0; v < visitas; v++)
                {
                    casillas.TryGetValue((v + 1, punto.Id, seccion.Id), out var r);
                    object? valor = r == null ? null
                        : punto.Numerico && r.Valor != null ? r.Valor.Value
                        : r.Estado switch
                        {
                            EstadoCasilla.Correcto => true,
                            EstadoCasilla.NoAplica => false,
                            EstadoCasilla.NoCorrecto => "NO",
                            EstadoCasilla.Mantenimiento => "M",
                            _ => r.Valor
                        };
                    uint? estilo = seRevisa
                        ? (v == 0 ? f.Inicio : v == visitas - 1 ? f.Fin : f.Medio)
                        : (v == 0 ? f.GrisInicio : v == visitas - 1 ? f.GrisFin : f.GrisMedio);
                    Poner(fila, inicio + v, valor, estilo);
                }
            }
            numero++;
        }

        // Debajo, como en el Excel: la leyenda y las observaciones
        numero++;
        if (f.Leyenda.Count > 0)
        {
            int inicioLeyenda = numero;
            foreach (var original in f.Leyenda) CopiarFila(datos, original, numero++);
            Combinar(1, inicioLeyenda, 1, numero - 1);
            for (int n = inicioLeyenda; n < numero; n++) Combinar(3, n, 7, n);
            numero++;
        }
        if (f.Observaciones != null) CopiarFila(datos, f.Observaciones, numero++);
        if (f.Seccion != null) CopiarFila(datos, f.Seccion, numero++);
        foreach (var (titulo, texto) in LineasObservaciones(ronda, revisiones, observaciones, casillas.Values, secciones, puntos))
        {
            var fila = NuevaFila(datos, numero);
            Poner(fila, 1, titulo, f.LineaA);
            Poner(fila, 2, texto, f.LineaB);
            int lineas = ExcelCalidad.LineasEnCelda(texto, (UltimaColumnaObservacion - 1) * 3);
            if (lineas > 1) { fila.Height = 15.75 * lineas; fila.CustomHeight = true; }
            Combinar(2, numero, UltimaColumnaObservacion, numero);
            numero++;
        }
        combinadas.Count = (uint)combinadas.Elements<MergeCell>().Count();

        // Anchos: la columna de los puntos como estaba y todas las casillas estrechas
        var anchos = hoja.GetFirstChild<Columns>();
        if (anchos != null)
        {
            double anchoCasilla = anchos.Elements<Column>().FirstOrDefault(c => c.Min! <= 2 && c.Max! >= 2)?.Width?.Value ?? 3;
            anchos.RemoveAllChildren();
            anchos.Append(new Column { Min = 1, Max = 1, Width = anchoPuntos, CustomWidth = true });
            anchos.Append(new Column { Min = 2, Max = (uint)Math.Max(ultimaColumna, UltimaColumnaObservacion), Width = anchoCasilla, CustomWidth = true });
        }

        var dimension = hoja.GetFirstChild<SheetDimension>();
        if (dimension != null) dimension.Reference = $"A1:{ExcelCalidad.Letra(Math.Max(ultimaColumna, UltimaColumnaObservacion))}{numero - 1}";
        hoja.Save();
    }

    // Lo de abajo: caja de herramientas, depósitos, observaciones de cada sección y comentarios de las casillas
    private static IEnumerable<(string Titulo, string Texto)> LineasObservaciones(Rutina ronda, List<RevisionRutina> revisiones,
        List<ObservacionRutina> observaciones, IEnumerable<ResultadoRutina> casillas, Dictionary<int, RutinaSeccion> secciones, Dictionary<int, RutinaPunto> puntos)
    {
        string caja = string.Join(" - ", new[] { ronda.CajaOperario, ronda.CajaEstado }.Where(t => !string.IsNullOrWhiteSpace(t)));
        if (caja != "") yield return ("CAJA HERRAMIENTAS", caja);
        if (!string.IsNullOrWhiteSpace(ronda.Depositos)) yield return ("DEPOSITOS", ronda.Depositos);
        foreach (var r in revisiones.Where(r => r.Taquillas != null))
            yield return ("TAQUILLAS REVISADAS", $"{r.Numero}ª visita: {r.Taquillas}");
        foreach (var o in observaciones)
            yield return (secciones.TryGetValue(o.SeccionId, out var s) ? s.Nombre : "", o.Texto);

        var orden = secciones.Values.Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var ordenPuntos = puntos.Values.Select((p, i) => (p.Id, i)).ToDictionary(x => x.Id, x => x.i);
        foreach (var r in casillas.Where(r => !string.IsNullOrWhiteSpace(r.Comentario) || r.NumeroIncidencia != null)
                     .OrderBy(r => orden[r.SeccionId]).ThenBy(r => ordenPuntos[r.PuntoId]).ThenBy(r => r.Revision))
        {
            string texto = $"{puntos[r.PuntoId].Nombre} ({r.Revision}ª visita): {r.Comentario}".TrimEnd(' ', ':');
            if (r.NumeroIncidencia != null) texto += $" (incidencia {r.NumeroIncidencia})";
            yield return (secciones[r.SeccionId].Nombre, texto);
        }
    }

    private static Formatos LeerFormatos(SheetData datos, List<string> textos)
    {
        var f = new Formatos();
        var filas = datos.Elements<Row>().ToDictionary(r => (int)r.RowIndex!.Value);
        Cell? Celda(int fila, string columna) =>
            filas.TryGetValue(fila, out var r) ? r.Elements<Cell>().FirstOrDefault(c => c.CellReference == columna + fila) : null;
        uint? Estilo(int fila, string columna) => Celda(fila, columna)?.StyleIndex?.Value;
        string? Texto(Cell c) => ExcelFragiles.Texto(c, textos);

        f.Etiqueta = Estilo(2, "A");
        f.HoraVisita = Estilo(2, "B");
        f.EtiquetaVisita = Estilo(2, "Q");
        f.HoraOtraVisita = Estilo(2, "AC");
        f.Secciones = Estilo(FilaPlantas, "A");
        f.SeccionesAbajo = Estilo(FilaMaquinas, "A");
        f.Planta[0] = Estilo(FilaPlantas, "B");
        f.Planta[1] = Estilo(FilaPlantas, "BA") ?? f.Planta[0];
        f.PlantaMedio = Estilo(FilaPlantas, "C");
        f.PlantaFin = Estilo(FilaPlantas, "AZ") ?? f.PlantaMedio;
        if (filas.TryGetValue(FilaMaquinas, out var maquinas))
            foreach (var c in maquinas.Elements<Cell>())
                if (Texto(c) is string nombre) f.Maquina.TryAdd(nombre.Trim(), c.StyleIndex?.Value);
        f.MaquinaMedio = Estilo(FilaMaquinas, "C");
        f.MaquinaFin = Estilo(FilaMaquinas, "D");
        f.Punto = Estilo(PrimeraFila, "A");

        // Casillas: E5:G5 (L2) se revisa; las grises, de la primera fila de puntos que tenga una máquina gris
        f.Inicio = Estilo(PrimeraFila, "E");
        f.Medio = Estilo(PrimeraFila, "F");
        f.Fin = Estilo(PrimeraFila, "G");
        foreach (var fila in filas.Where(r => r.Key >= PrimeraFila).OrderBy(r => r.Key).Select(r => r.Value))
        {
            var gris = fila.Elements<Cell>().FirstOrDefault(c => ExcelCalidad.Columna(c.CellReference!) > 1 && c.CellValue == null
                && (ExcelCalidad.Columna(c.CellReference!) - 2) % 3 == 0 && c.StyleIndex?.Value != f.Inicio);
            if (gris == null) continue;
            int col = ExcelCalidad.Columna(gris.CellReference!);
            f.GrisInicio = gris.StyleIndex?.Value;
            f.GrisMedio = Estilo((int)fila.RowIndex!.Value, ExcelCalidad.Letra(col + 1));
            f.GrisFin = Estilo((int)fila.RowIndex!.Value, ExcelCalidad.Letra(col + 2));
            break;
        }

        // Leyenda (LEYENDA: y las tres filas de debajo) y la cabecera de las observaciones
        foreach (var (numero, fila) in filas.OrderBy(r => r.Key))
        {
            var a = Celda(numero, "A");
            string? texto = a != null ? Texto(a)?.Trim() : null;
            if (texto == "LEYENDA:")
                f.Leyenda = Enumerable.Range(numero, 4).Where(filas.ContainsKey).Select(n => filas[n]).ToList();
            else if (texto == "OBSERVACIONES:") f.Observaciones = fila;
            else if (texto == "Sección:")
            {
                f.Seccion = fila;
                f.LineaA = Estilo(numero + 1, "A");
                f.LineaB = Estilo(numero + 1, "B");
            }
        }
        return f;
    }

    private static Row NuevaFila(SheetData datos, int numero)
    {
        var fila = new Row { RowIndex = (uint)numero };
        var siguiente = datos.Elements<Row>().FirstOrDefault(r => r.RowIndex! > numero);
        if (siguiente != null) datos.InsertBefore(fila, siguiente); else datos.Append(fila);
        return fila;
    }

    // Copia de una fila de la hoja modelo (la leyenda...) en otra fila, con las celdas que tenía hasta la G
    private static void CopiarFila(SheetData datos, Row original, int numero)
    {
        var fila = NuevaFila(datos, numero);
        fila.Height = original.Height;
        fila.CustomHeight = original.CustomHeight;
        foreach (var celda in original.Elements<Cell>().Where(c => ExcelCalidad.Columna(c.CellReference!) <= 7))
        {
            var copia = (Cell)celda.CloneNode(true);
            copia.CellReference = new string(celda.CellReference!.Value!.TakeWhile(char.IsLetter).ToArray()) + numero;
            fila.Append(copia);
        }
    }

    // Celdas en orden de columna
    private static void Poner(Row fila, int columna, object? valor, uint? estilo)
    {
        var celda = valor switch
        {
            bool b => new Cell { DataType = CellValues.Boolean, CellValue = new CellValue(b ? "1" : "0") },
            _ => ExcelCalidad.Celda(valor)
        };
        celda.CellReference = ExcelCalidad.Letra(columna) + fila.RowIndex!.Value;
        if (estilo != null) celda.StyleIndex = estilo;
        fila.Append(celda);
    }

    // Cambia el valor de una celda de las filas 1 y 2 (que se quedan con su formato)
    private static void EscribirCelda(SheetData datos, string referencia, object? valor, uint? estilo)
    {
        int numero = Fila(referencia);
        var fila = datos.Elements<Row>().FirstOrDefault(r => r.RowIndex! == numero) ?? NuevaFila(datos, numero);
        var celda = fila.Elements<Cell>().FirstOrDefault(c => c.CellReference == referencia);
        var nueva = ExcelCalidad.Celda(valor);
        nueva.CellReference = referencia;
        nueva.StyleIndex = celda?.StyleIndex ?? (estilo != null ? estilo : null);
        if (celda != null) fila.ReplaceChild(nueva, celda);
        else
        {
            var despues = fila.Elements<Cell>().FirstOrDefault(c => ExcelCalidad.Columna(c.CellReference!) > ExcelCalidad.Columna(referencia));
            if (despues != null) fila.InsertBefore(nueva, despues); else fila.Append(nueva);
        }
        fila.Spans = null;
    }

    private static int Fila(string referencia) =>
        int.Parse(new string(referencia.Split(':')[0].SkipWhile(char.IsLetter).ToArray()), CultureInfo.InvariantCulture);
}
