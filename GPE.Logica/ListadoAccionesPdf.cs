using GPE.Datos;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using System.Globalization;

namespace GPE.Logica;

// Listado en PDF (A4 apaisado) de acciones pendientes, para imprimirlo y dárselo a quien las tiene que hacer
public static class ListadoAccionesPdf
{
    private static readonly CultureInfo Es = new("es-ES");

    private const double Margen = 30;
    private const double Relleno = 5;
    private const double AltoCabeceraTabla = 18;

    private static readonly XColor ColorTexto = XColor.FromArgb(20, 35, 30);
    private static readonly XColor ColorSuave = XColor.FromArgb(110, 120, 115);
    private static readonly XColor ColorLinea = XColor.FromArgb(200, 205, 200);
    private static readonly XColor ColorCabecera = XColor.FromArgb(243, 244, 241);
    private static readonly XColor ColorFueraDePlazo = XColor.FromArgb(180, 35, 35);

    private static readonly XFont Titulo;
    private static readonly XFont Etiqueta;
    private static readonly XFont Normal;
    private static readonly XFont Negrita;
    private static readonly XFont Pie;

    static ListadoAccionesPdf()
    {
        // PDFsharp no busca las fuentes del sistema si no se le dice
        GlobalFontSettings.UseWindowsFontsUnderWindows = true;

        Titulo = new XFont("Arial", 16, XFontStyleEx.Bold);
        Etiqueta = new XFont("Arial", 7.5, XFontStyleEx.Bold);
        Normal = new XFont("Arial", 9, XFontStyleEx.Regular);
        Negrita = new XFont("Arial", 9, XFontStyleEx.Bold);
        Pie = new XFont("Arial", 7.5, XFontStyleEx.Regular);
    }

    private record Columna(string Cabecera, double Ancho, Func<AccionPendiente, string> Valor);

    // Las acciones salen en el orden en que llegan. responsables: cómo enseñar los de cada acción; si es
    // null (el listado es de una sola persona), no se pone esa columna.
    public static byte[] Crear(string titulo, string? filtros, IReadOnlyList<AccionPendiente> acciones,
        Func<AccionPendiente, string>? responsables)
    {
        using var documento = new PdfDocument();
        documento.Info.Title = titulo;

        var paginas = new List<XGraphics>();
        double ancho = 0, limite = 0, y = 0;
        XGraphics g = null!;

        void PaginaNueva()
        {
            var pagina = documento.AddPage();
            pagina.Size = PdfSharp.PageSize.A4;
            pagina.Orientation = PdfSharp.PageOrientation.Landscape;
            g = XGraphics.FromPdfPage(pagina);
            paginas.Add(g);
            ancho = pagina.Width.Point - 2 * Margen;
            limite = pagina.Height.Point - Margen - 20;
            y = Margen;
        }

        PaginaNueva();

        g.DrawString(titulo, Titulo, new XSolidBrush(ColorTexto), Margen, y + 16);
        int fueraDePlazo = acciones.Count(FueraDePlazo);
        string resumen = $"A {DateTime.Today.ToString("dd/MM/yyyy", Es)}  ·  {acciones.Count} {(acciones.Count == 1 ? "acción" : "acciones")}"
            + (fueraDePlazo > 0 ? $"  ·  {fueraDePlazo} fuera de plazo" : "")
            + (filtros == null ? "" : $"  ·  {filtros}");
        g.DrawString(resumen, Normal, new XSolidBrush(ColorSuave), Margen, y + 32);
        y += 44;

        // El problema y la acción se reparten lo que dejan las demás columnas
        double fijas = 55 + 68 + 68 + 82 + (responsables == null ? 0 : 110);
        double libre = ancho - fijas;
        var columnas = new List<Columna>
        {
            new("Nº", 55, a => a.NumeroNc ?? "—"),
            new("CLASE", 68, a => a.Clase == ClaseAccion.Inmediata ? "Inmediata" : "Correctora"),
            new("PROBLEMA", libre * 0.45, a => a.Problema),
            new("ACCIÓN", libre * 0.55, a => a.Accion)
        };
        if (responsables != null) columnas.Add(new("RESPONSABLE", 110, responsables));
        columnas.Add(new("PRIORIDAD", 68, a => a.Prioridad ?? "—"));
        columnas.Add(new("PLAZO", 82, a => (a.Fecha?.ToString("dd/MM/yyyy", Es) ?? "—")
            + (FueraDePlazo(a) ? "\nFuera de plazo" : "")));

        void Cabecera()
        {
            g.DrawRectangle(new XSolidBrush(ColorCabecera), Margen, y, ancho, AltoCabeceraTabla);
            double x = Margen;
            foreach (var columna in columnas)
            {
                g.DrawString(columna.Cabecera, Etiqueta, new XSolidBrush(ColorSuave),
                    new XRect(x + Relleno, y, columna.Ancho - 2 * Relleno, AltoCabeceraTabla), XStringFormats.CenterLeft);
                x += columna.Ancho;
            }
            y += AltoCabeceraTabla;
        }

        Cabecera();
        double altoLinea = Normal.GetHeight();

        foreach (var accion in acciones)
        {
            var celdas = columnas.Select(c => Lineas(g, c.Valor(accion).Trim(), c.Ancho - 2 * Relleno, Normal)).ToList();
            int lineas = celdas.Max(c => c.Count);
            double alto = lineas * altoLinea + 2 * Relleno;

            // Una fila no se parte entre dos hojas, salvo que ella sola no quepa en una
            bool cabeEnUnaHoja = alto <= limite - Margen - AltoCabeceraTabla;
            if (y + (cabeEnUnaHoja ? alto : 3 * altoLinea) > limite)
            {
                PaginaNueva();
                Cabecera();
            }

            y += Relleno;
            for (int linea = 0; linea < lineas; linea++)
            {
                if (y + altoLinea > limite)
                {
                    PaginaNueva();
                    Cabecera();
                    y += Relleno;
                }
                double x = Margen;
                for (int i = 0; i < columnas.Count; i++)
                {
                    if (linea < celdas[i].Count)
                    {
                        bool enRojo = columnas[i].Cabecera == "PLAZO" && FueraDePlazo(accion);
                        g.DrawString(celdas[i][linea], enRojo ? Negrita : Normal,
                            new XSolidBrush(enRojo ? ColorFueraDePlazo : ColorTexto),
                            new XRect(x + Relleno, y, columnas[i].Ancho - 2 * Relleno, altoLinea), XStringFormats.TopLeft);
                    }
                    x += columnas[i].Ancho;
                }
                y += altoLinea;
            }
            y += Relleno;
            g.DrawLine(new XPen(ColorLinea, 0.5), Margen, y, Margen + ancho, y);
        }

        // El pie va al final, cuando ya se sabe cuántas hojas son
        for (int i = 0; i < paginas.Count; i++)
        {
            double yPie = limite + 20;
            paginas[i].DrawString($"Página {i + 1} de {paginas.Count}", Pie, new XSolidBrush(ColorSuave),
                new XRect(Margen, yPie - 4, ancho, 12), XStringFormats.CenterRight);
            paginas[i].Dispose();
        }

        using var salida = new MemoryStream();
        documento.Save(salida, false);
        return salida.ToArray();
    }

    private static bool FueraDePlazo(AccionPendiente a) => a.Fecha < DateTime.Today;

    // Las líneas del texto tal como caben en el ancho (las palabras muy largas se cortan)
    private static List<string> Lineas(XGraphics g, string texto, double ancho, XFont fuente)
    {
        var lineas = new List<string>();
        foreach (string parrafo in texto.Replace("\r", "").Split('\n'))
        {
            string actual = "";
            foreach (string palabra in parrafo.Split(' '))
            {
                string prueba = actual.Length == 0 ? palabra : actual + " " + palabra;
                if (g.MeasureString(prueba, fuente).Width <= ancho) { actual = prueba; continue; }
                if (actual.Length > 0) lineas.Add(actual);
                actual = palabra;
                while (actual.Length > 1 && g.MeasureString(actual, fuente).Width > ancho)
                {
                    int corte = actual.Length - 1;
                    while (corte > 1 && g.MeasureString(actual[..corte], fuente).Width > ancho) corte--;
                    lineas.Add(actual[..corte]);
                    actual = actual[corte..];
                }
            }
            lineas.Add(actual);
        }
        return lineas;
    }
}
