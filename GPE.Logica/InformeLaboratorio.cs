using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace GPE.Logica;

// Una línea de la tabla de ensayos del informe. Detalle es el "Parámetro - detalle" de Análisis
public record EnsayoInforme(string Ensayo, string Detalle, string Resultado, bool NoCumple);

public record InformeAnalisis(
    string NumeroEnsayo,            
    DateTime? FechaRecogida,
    DateTime? FechaRecepcion,
    string Muestra,
    DateTime? Caducidad,
    string Lote,                    // varios, separados por comas
    IReadOnlyList<EnsayoInforme> Ensayos)
{
    // El código de producto que llevan los lotes: todo menos el año y las dos cifras del final
    // (52042601 → 5204, DF0402602 → DF040). Los lotes que no tienen esa forma no dan ninguno.
    public IReadOnlyList<string> CodigosDeLote => Lote
        .Split(new[] { ',', '/', ' ', ';', '-' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(l => Regex.Match(l, @"^([A-Z]{0,3}\d{3,5})2\d(0[1-9]|[1-4]\d)$"))
        .Where(m => m.Success && !Regex.IsMatch(m.Value, @"^\d{4}20[2-4]\d$"))   // 15062027 es una fecha
        .Select(m => m.Groups[1].Value)
        .Distinct()
        .ToList();
}

// Lee los informes de ensayo microbiológicos de ALS (PDF). La tabla se reconoce por la posición de las columnas,
// así que otro laboratorio u otra plantilla no se leen: se avisa y se apunta a mano.
public static class LectorInformeAls
{
    private sealed record Palabra(string Texto, double X);

    // Margen izquierdo de cada columna de la tabla de ensayos y de la columna derecha de la cabecera
    private const double ColumnaMetodo = 185, ColumnaResultado = 248, ColumnaUnidad = 313,
        ColumnaReferencia = 387, ColumnaApreciacion = 520, ColumnaDerecha = 305;

    public static InformeAnalisis Leer(byte[] pdf)
    {
        List<(double Y, List<Palabra> Palabras)> lineas;
        try
        {
            using var documento = PdfDocument.Open(pdf);
            lineas = Lineas(documento.GetPage(1));
        }
        catch (Exception ex)
        {
            throw new ReglaNegocioException("No se puede leer el PDF: " + ex.Message);
        }

        string Texto(List<Palabra> palabras) => string.Join(" ", palabras.Select(p => p.Texto));
        string Dato(string etiqueta)
        {
            foreach (var (_, palabras) in lineas)
            {
                var m = Regex.Match(Texto(palabras), "^" + etiqueta + @":\s*(.*)");
                if (!m.Success) continue;
                // Detrás puede venir el recuadro con la dirección
                return m.Groups[1].Value.Split(" Exmo")[0].Trim();
            }
            return "";
        }

        var numero = Regex.Match(Dato(@"No\. de Ensayo"), @"^([A-Z]+)\s*/\s*(\d+)\s*/\s*(\d+)");
        if (!numero.Success || !lineas.Any(l => Texto(l.Palabras).StartsWith("ALS Life Sciences")))
            throw new ReglaNegocioException("No es un informe de ensayo de ALS.");
        if (numero.Groups[1].Value != "M")
            throw new ReglaNegocioException("No es un informe microbiológico: de momento solo se importan esos.");

        var cabecera = Cabecera(lineas);
        var ensayos = Ensayos(lineas);
        if (ensayos.Count == 0)
            throw new ReglaNegocioException("No se han encontrado los ensayos en el informe.");

        string lote = cabecera.GetValueOrDefault("Lote", "");
        if (lote == "") lote = LotesDe(cabecera.GetValueOrDefault("Observaciones", ""));

        return new InformeAnalisis(
            $"{numero.Groups[1].Value} / {numero.Groups[2].Value} / {numero.Groups[3].Value}",
            Fecha(Dato("Fecha Recogida")),
            Fecha(Dato("Fecha Recepción")),
            cabecera.GetValueOrDefault("Muestra", ""),
            Fecha(cabecera.GetValueOrDefault("Fecha de Caducidad", "")),
            lote,
            ensayos);
    }

    // Los lotes apuntados en observaciones: "VARIOS LOTES: a, b" o solo los números
    private static string LotesDe(string observaciones)
    {
        var tras = Regex.Match(observaciones, @"LOTES?\s*:?\s*(.+)", RegexOptions.IgnoreCase);
        var trozos = (tras.Success ? tras.Groups[1].Value : observaciones)
            .Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return tras.Success || trozos.All(t => t.Count(char.IsDigit) >= 5) ? string.Join(", ", trozos) : "";
    }

    private static DateTime? Fecha(string texto) =>
        DateTime.TryParseExact(texto.Trim(), new[] { "dd-MM-yyyy", "dd/MM/yyyy" }, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var fecha) ? fecha : null;

    // Las palabras de la página agrupadas en líneas, de arriba abajo
    private static List<(double Y, List<Palabra> Palabras)> Lineas(Page pagina)
    {
        var lineas = new List<(double Y, List<Palabra> Palabras)>();
        foreach (var w in pagina.GetWords().OrderByDescending(w => w.Letters[0].StartBaseLine.Y))
        {
            double y = w.Letters[0].StartBaseLine.Y;
            if (lineas.Count == 0 || lineas[^1].Y - y > 2)
                lineas.Add((y, new List<Palabra>()));
            lineas[^1].Palabras.Add(new Palabra(w.Text, w.BoundingBox.Left));
        }
        foreach (var linea in lineas)
            linea.Palabras.Sort((a, b) => a.X.CompareTo(b.X));
        return lineas;
    }

    // El recuadro "Identificación de la Muestra": dos columnas de "Etiqueta: valor", que pueden seguir en otra línea
    private static Dictionary<string, string> Cabecera(List<(double Y, List<Palabra> Palabras)> lineas)
    {
        const string etiquetas = @"^(Muestra|Desc\. Muestra Lab\.|Fecha de Caducidad|Proveedor|Lote|Observaciones):\s*(.*)$";
        var datos = new Dictionary<string, string>();
        string? izquierda = null, derecha = null;
        bool dentro = false;

        void Poner(ref string? etiqueta, List<Palabra> palabras)
        {
            if (palabras.Count == 0) return;
            string texto = string.Join(" ", palabras.Select(p => p.Texto));
            var m = Regex.Match(texto, etiquetas);
            if (m.Success)
            {
                etiqueta = m.Groups[1].Value;
                datos[etiqueta] = m.Groups[2].Value.Trim();
            }
            else if (etiqueta != null)
                datos[etiqueta] = (datos[etiqueta] + " " + texto).Trim();
        }

        foreach (var (_, palabras) in lineas)
        {
            string primera = palabras[0].Texto;
            if (primera == "Muestra:") dentro = true;
            if (!dentro) continue;
            // "La toma de muestra..." o "La recogida de muestra...": se acabó el recuadro
            if (primera == "La" || primera == "Ensayo") break;

            // Las observaciones ocupan todo el ancho
            if (primera == "Observaciones:" || izquierda == "Observaciones")
            {
                Poner(ref izquierda, palabras);
                continue;
            }
            Poner(ref izquierda, palabras.Where(p => p.X < ColumnaDerecha).ToList());
            Poner(ref derecha, palabras.Where(p => p.X >= ColumnaDerecha).ToList());
        }
        return datos;
    }

    // La tabla: cada ensayo empieza en la línea que tiene resultado y sigue hasta el siguiente
    private static List<EnsayoInforme> Ensayos(List<(double Y, List<Palabra> Palabras)> lineas)
    {
        int titulos = lineas.FindIndex(l => l.Palabras[0].Texto == "Ensayo" && l.Palabras.Any(p => p.Texto == "Resultado"));
        if (titulos < 0) return new();

        // Hasta la norma, el pie o un hueco grande
        var tabla = new List<(double Y, List<Palabra> Palabras)>();
        double anterior = lineas[titulos].Y;
        foreach (var linea in lineas.Skip(titulos + 1))
        {
            string primera = linea.Palabras[0].Texto;
            if (primera.StartsWith("(1)") || primera == "NE" || anterior - linea.Y > 40) break;
            tabla.Add(linea);
            anterior = linea.Y;
        }

        var inicios = tabla
            .Where(l => l.Palabras.Any(p => p.X >= ColumnaResultado && p.X < ColumnaUnidad))
            .Select(l => l.Y).ToList();

        var ensayos = new List<EnsayoInforme>();
        for (int i = 0; i < inicios.Count; i++)
        {
            // El nombre del ensayo puede quedar un poco por encima de la línea del resultado
            double desde = inicios[i] + 6;
            double hasta = i + 1 < inicios.Count ? inicios[i + 1] + 6 : double.MinValue;
            var palabras = tabla.Where(l => l.Y <= desde && l.Y > hasta).SelectMany(l => l.Palabras).ToList();
            string Columna(double izquierda, double derecha) =>
                string.Join(" ", palabras.Where(p => p.X >= izquierda && p.X < derecha).Select(p => p.Texto));

            string nombre = Columna(0, ColumnaMetodo).Replace("B- glucuronidasa", "B-glucuronidasa");
            string resultado = Columna(ColumnaResultado, ColumnaUnidad);
            string unidad = Columna(ColumnaUnidad, ColumnaReferencia);
            if (nombre == "") continue;
            ensayos.Add(new EnsayoInforme(nombre, Detalle(nombre), $"{resultado} {unidad}".Trim(),
                Columna(ColumnaApreciacion, double.MaxValue) == "NC"));
        }
        return ensayos;
    }

    // El nombre largo del laboratorio → el de la lista de "Parámetro - detalle"; si no está, se deja el suyo
    private static string Detalle(string ensayo)
    {
        (string Contiene, string Detalle)[] conocidos =
        {
            ("aerobios", "AEROBIOS MESOFILOS"), ("Escherichia coli", "ESCHERICHIA COLI"), ("Salmonella", "SALMONELLA"),
            ("monocytogenes", "LISTERIA"), ("mohos", "MOHOS Y LEVADURAS"), ("Enterobacter", "ENTEROBACTERIAS"),
            ("Shigella", "SHIGELLA"), ("aureus", "S. AUREUS"), ("Coliformes", "COLIFORMES"), ("Bacillus", "BACILUS"),
            ("Estafilococo", "ESTAFILOCOCO")
        };
        foreach (var (contiene, detalle) in conocidos)
            if (ensayo.Contains(contiene, StringComparison.OrdinalIgnoreCase)) return detalle;
        return ensayo.ToUpper(CultureInfo.CurrentCulture);
    }
}
