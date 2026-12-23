using GPE.Datos;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace GPE.Escritorio;

// Piezas de interfaz comunes a las pantallas de cada fase (recogida, almacén...)
public static class Componentes
{
    public static readonly CultureInfo Es = new("es-ES");

    // Fecha como se enseña en resúmenes y tablas: "20 oct 2026", o "—" si no hay
    public static string Fecha(DateTime? fecha) => fecha?.ToString("dd MMM yyyy", Es) ?? "—";

    // Ventanas aparte: ocupan casi toda la pantalla de la principal, sin bajar del tamaño mínimo
    // ni pasarse de la pantalla.
    public static void AjustarAPantalla(Form ventana, double proporcion = 0.9)
    {
        ventana.Load += (s, e) =>
        {
            var area = Screen.FromControl(ventana.Owner ?? ventana).WorkingArea;
            int ancho = Math.Min(area.Width, Math.Max(ventana.Width, (int)(area.Width * proporcion)));
            int alto = Math.Min(area.Height, Math.Max(ventana.Height, (int)(area.Height * proporcion)));
            ventana.Bounds = new Rectangle(
                area.X + (area.Width - ancho) / 2, area.Y + (area.Height - alto) / 2, ancho, alto);
        };
    }

    // Dibuja fuera de pantalla y pinta de una vez: sin esto, las páginas con scroll van a trompicones. En las tablas
    // no se pone: dejaba rayas oscuras entre las celdas.
    // La propiedad DoubleBuffered es protegida, de ahí la reflexión.
    public static void DobleBuffer(Control control)
    {
        if (SystemInformation.TerminalServerSession) return;
        typeof(Control).GetProperty("DoubleBuffered",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(control, true);
    }

    // Panel con scroll y una columna donde se van apilando las secciones
    public static (Panel Scroll, TableLayoutPanel Pila) Pagina()
    {
        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(40, 25, 40, 25)
        };
        DobleBuffer(scroll);
        RuedaDePagina.Activar(scroll);

        var pila = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1
        };
        pila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        scroll.Controls.Add(pila);
        return (scroll, pila);
    }

    // Sin subtítulo, la cabecera es más baja para no dejar hueco
    public static Control Cabecera(string ruta, string titulo, string? subtitulo = null)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Height = subtitulo == null ? 87 : 115, Margin = new Padding(0, 0, 0, 10) };

        var lblSubtitulo = new Label
        {
            Text = subtitulo,
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Tema.Suave
        };
        var lblTitulo = new Label
        {
            Text = titulo,
            Dock = DockStyle.Top,
            Height = 50,
            Font = Tema.FuenteTitulo,
            ForeColor = Tema.Texto
        };
        var lblRuta = new Label
        {
            Text = ruta,
            Dock = DockStyle.Top,
            Height = 25,
            ForeColor = Tema.Suave,
            Font = Tema.FuenteEtiqueta
        };

        // El último añadido queda arriba
        if (subtitulo != null) panel.Controls.Add(lblSubtitulo);
        panel.Controls.Add(lblTitulo);
        panel.Controls.Add(lblRuta);
        return panel;
    }

    // Fases completadas hasta la actual; la siguiente aparece como "en curso"
    public static Control Progreso(int fase) => new BarraProgresoDevolucion
    {
        FasesCompletadas = fase,
        FaseActual = Fase.PasoEnCurso(fase),
        Dock = DockStyle.Fill,
        Margin = new Padding(0, 0, 0, 20)
    };

    // Fila de datos de referencia: ETIQUETA arriba, valor debajo
    public static Control Resumen(params (string Etiqueta, string Valor)[] datos)
    {
        var resumen = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = datos.Length,
            BackColor = Color.White,
            Padding = new Padding(25, 15, 25, 15),
            Margin = new Padding(0, 0, 0, 20)
        };

        foreach (var (etiqueta, valor) in datos)
        {
            resumen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / datos.Length));

            var dato = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, 15, 0)
            };
            dato.Controls.Add(new Label
            {
                Text = etiqueta,
                AutoSize = true,
                ForeColor = Tema.Suave,
                Font = Tema.FuenteEtiqueta
            });
            dato.Controls.Add(new Label
            {
                Text = valor,
                AutoSize = true,
                ForeColor = Tema.Texto,
                Margin = new Padding(0, 4, 0, 0)
            });
            resumen.Controls.Add(dato);
        }

        return resumen;
    }

    // Tarjeta blanca con título, subtítulo (si se pasa) y, si se pasa, un botón a la derecha del título.
    public static TableLayoutPanel Tarjeta(string titulo, string? subtitulo = null,
        Control? accion = null, Label? etiquetaSubtitulo = null)
    {
        var tarjeta = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Color.White,
            Padding = new Padding(25),
            Margin = new Padding(0, 0, 0, 20)
        };
        tarjeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var lblTitulo = new Label
        {
            Text = titulo,
            AutoSize = true,
            Font = Tema.FuenteApartado,
            ForeColor = Tema.Texto
        };
        var lblSubtitulo = etiquetaSubtitulo ?? new Label();
        lblSubtitulo.Text = subtitulo ?? "";
        lblSubtitulo.AutoSize = true;
        lblSubtitulo.ForeColor = Tema.Suave;
        lblSubtitulo.Font = Tema.FuentePequena;
        lblSubtitulo.Margin = new Padding(0, 2, 0, 15);

        if (accion == null)
        {
            tarjeta.Controls.Add(lblTitulo);
            // Sin subtítulo, el título se separa del contenido con su propio margen
            if (subtitulo == null && etiquetaSubtitulo == null)
                lblTitulo.Margin = new Padding(0, 0, 0, 15);
            else
                tarjeta.Controls.Add(lblSubtitulo);
            return tarjeta;
        }

        // Con botón: los títulos a la izquierda y el botón a la derecha
        var cabecera = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0)
        };
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        cabecera.Controls.Add(lblTitulo, 0, 0);
        cabecera.Controls.Add(lblSubtitulo, 0, 1);
        accion.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        cabecera.Controls.Add(accion, 1, 0);
        cabecera.SetRowSpan(accion, 2);

        tarjeta.Controls.Add(cabecera);
        return tarjeta;
    }

    // Rejilla de columnas del mismo ancho para colocar campos de formulario
    public static TableLayoutPanel Rejilla(int columnas)
    {
        var rejilla = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = columnas };
        for (int i = 0; i < columnas; i++)
            rejilla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columnas));
        return rejilla;
    }

    // Aspecto común de las tablas: cabecera lila suave y cada fila separada como una tarjeta. Con tarjetas: false
    // (rutina y mantenimiento, que son cuadrículas) queda la cabecera lila y una línea entre filas.
    public static void EstiloTabla(DataGridView grid, int altoFila = 40, bool tarjetas = true)
    {
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Tema.Linea;

        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.RowTemplate.Height = altoFila;

        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 40;
        var cabecera = grid.ColumnHeadersDefaultCellStyle;
        cabecera.BackColor = Tema.Lila;
        cabecera.SelectionBackColor = Tema.Lila;
        cabecera.ForeColor = Color.White;
        cabecera.SelectionForeColor = Color.White;
        cabecera.Font = Tema.FuenteEtiqueta;

        grid.DefaultCellStyle.ForeColor = Tema.Texto;
        grid.DefaultCellStyle.SelectionBackColor = Color.White;
        grid.DefaultCellStyle.SelectionForeColor = Tema.Texto;
        grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

        if (tarjetas) TablaTarjetas(grid);
    }

    private static void TablaTarjetas(DataGridView grid)
    {
        const int Alto = 46, Separacion = 6;

        var cabecera = grid.ColumnHeadersDefaultCellStyle;
        cabecera.BackColor = cabecera.SelectionBackColor = Tema.AcentoSuave;
        cabecera.ForeColor = cabecera.SelectionForeColor = Tema.Acento;
        grid.ColumnHeadersHeight = 52;
        grid.RowTemplate.Height = Alto;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.White;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.None;

        grid.RowsAdded += (s, e) =>
        {
            for (int i = e.RowIndex; i < e.RowIndex + e.RowCount; i++)
                grid.Rows[i].Height = Alto;
        };
        grid.RowPostPaint += (s, e) =>
        {
            using var hueco = new SolidBrush(Tema.Fondo);
            e.Graphics.FillRectangle(hueco, e.RowBounds.Left, e.RowBounds.Bottom - Separacion, e.RowBounds.Width, Separacion);
        };
    }

    // Cabecera gris, para las tablas de la rutina de calidad
    public static void CabeceraGris(DataGridView grid)
    {
        var cabecera = grid.ColumnHeadersDefaultCellStyle;
        cabecera.BackColor = cabecera.SelectionBackColor = Tema.CabeceraTabla;
        cabecera.ForeColor = cabecera.SelectionForeColor = Tema.Suave;
    }

    // Tabla sin scroll propio dentro de una página que ya lo tiene: mide lo que sus filas
    public static void AjustarAltoTabla(DataGridView grid)
    {
        grid.ScrollBars = ScrollBars.None;
        grid.Height = grid.ColumnHeadersHeight + grid.Rows.Count * grid.RowTemplate.Height + 2;
    }

    // Filtro de las listas: etiqueta gris encima del control (el control trae su ancho)
    public static Control CampoFiltro(string etiqueta, Control control)
    {
        var campo = new Panel { Size = new Size(control.Width, 58), Margin = new Padding(0, 0, 12, 0) };
        var lbl = new Label
        {
            Text = etiqueta,
            Dock = DockStyle.Top,
            Height = 22,
            ForeColor = Tema.Suave,
            Font = Tema.FuentePequena
        };
        control.Dock = DockStyle.Top;
        campo.Controls.Add(control);
        campo.Controls.Add(lbl);
        return campo;
    }

    // Pinta la celda como una etiqueta redondeada de color. Se llama desde CellPainting.
    public static void PintarEtiqueta(DataGridViewCellPaintingEventArgs e, string texto, Color fondo, Color colorTexto)
    {
        if (e.Graphics == null) return;

        e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);

        var fuente = Tema.FuenteEtiqueta;
        var medida = TextRenderer.MeasureText(texto, fuente);
        var etiqueta = new Rectangle(
            e.CellBounds.X + 10,
            e.CellBounds.Y + (e.CellBounds.Height - 26) / 2,
            Math.Min(medida.Width + 20, e.CellBounds.Width - 15),
            26);

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var ruta = Redondeado(etiqueta, 13))
        using (var relleno = new SolidBrush(fondo))
            e.Graphics.FillPath(relleno, ruta);

        TextRenderer.DrawText(e.Graphics, texto, fuente, etiqueta, colorTexto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        e.Handled = true;
    }

    private static GraphicsPath Redondeado(Rectangle r, int radio)
    {
        var ruta = new GraphicsPath();
        int d = radio * 2;
        ruta.AddArc(r.X, r.Y, d, d, 180, 90);
        ruta.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        ruta.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        ruta.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        ruta.CloseFigure();
        return ruta;
    }

    // Botones de pie de página alineados a la derecha (el primero queda más a la derecha)
    public static FlowLayoutPanel Acciones(params Button[] botones)
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 20)
        };

        foreach (var boton in botones)
        {
            boton.Height = 45;
            boton.Margin = new Padding(10, 0, 0, 0);
            panel.Controls.Add(boton);
        }
        return panel;
    }
}
