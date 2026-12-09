namespace GPE.Escritorio;

// Una notificación: lo que dice y qué pasa al pulsarla. La clave la identifica entre una lectura y la siguiente,
// para saber cuáles son nuevas.
public record Notificacion(string Clave, string Titulo, string Detalle, Action Abrir);

// Notificaciones de un mismo apartado (certificados, acciones hechas...). MarcarTodas: enlace para darlas por
// vistas de una vez, solo en los apartados donde "vista" es un dato que se guarda. EnEsquina: si cuenta para el
// recuadro que sale al abrir GPE (devoluciones ya tiene su propia ventana).
public record SeccionNotificaciones(string Nombre, string Icono, List<Notificacion> Items,
    Action? MarcarTodas = null, bool EnEsquina = true);

// Notificaciones que cada usuario ha dado por leídas desde "Marcar como leídas" (las acciones hechas desde la web
// llevan su propio "visto" en la base de datos). Se guardan en este ordenador, en %APPDATA%\GPE; una notificación
// con otra clave (un certificado con otra fecha, otro producto) vuelve a salir. Se olvidan a los 90 días.
public static class NotificacionesVistas
{
    private const int DiasGuardadas = 90;

    private static readonly string Ruta =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GPE", "notificaciones_vistas.txt");
    private static readonly object Cerrojo = new();

    // Línea: usuario \t fecha \t clave
    private static List<(int Usuario, DateTime Fecha, string Clave)> Leer()
    {
        var lista = new List<(int, DateTime, string)>();
        if (!File.Exists(Ruta)) return lista;
        var limite = DateTime.Today.AddDays(-DiasGuardadas);
        foreach (string linea in File.ReadAllLines(Ruta))
        {
            var partes = linea.Split('\t', 3);
            if (partes.Length == 3 && int.TryParse(partes[0], out int usuario)
                && DateTime.TryParse(partes[1], System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var fecha) && fecha >= limite)
                lista.Add((usuario, fecha, partes[2]));
        }
        return lista;
    }

    public static HashSet<string> De(int usuario)
    {
        lock (Cerrojo)
        {
            try
            {
                return Leer().Where(v => v.Usuario == usuario).Select(v => v.Clave).ToHashSet();
            }
            catch (IOException)
            {
                return new();
            }
        }
    }

    public static void Marcar(int usuario, IEnumerable<string> claves)
    {
        lock (Cerrojo)
        {
            try
            {
                var todas = Leer();
                var existentes = todas.Where(v => v.Usuario == usuario).Select(v => v.Clave).ToHashSet();
                todas.AddRange(claves.Where(c => !existentes.Contains(c)).Distinct().Select(c => (usuario, DateTime.Today, c)));
                Directory.CreateDirectory(Path.GetDirectoryName(Ruta)!);
                File.WriteAllLines(Ruta, todas.Select(v =>
                    $"{v.Usuario}\t{v.Fecha:yyyy-MM-dd}\t{v.Clave.Replace('\t', ' ').Replace('\n', ' ')}"));
            }
            catch (IOException)
            {
                // Si no se ha podido apuntar, volverá a salir
            }
        }
    }
}

// Botón de la barra superior: una campana con el número de notificaciones sin resolver
public class BotonCampana : Button
{
    private int cantidad;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Cantidad
    {
        get => cantidad;
        set { cantidad = value; Invalidate(); }
    }

    public BotonCampana()
    {
        Text = "🔔";
        Dock = DockStyle.Right;
        Width = 60;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        FlatAppearance.MouseOverBackColor = Tema.CabeceraTabla;
        Font = new Font("Segoe UI Symbol", 15);
        ForeColor = Tema.Texto;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (cantidad <= 0) return;

        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        string texto = cantidad > 99 ? "99+" : cantidad.ToString();
        var fuente = new Font("Segoe UI", 8, FontStyle.Bold);
        var tamano = TextRenderer.MeasureText(texto, fuente);
        int ancho = Math.Max(18, tamano.Width + 4);
        var circulo = new Rectangle(Width - ancho - 8, 8, ancho, 18);
        using var relleno = new SolidBrush(Tema.Error);
        e.Graphics.FillEllipse(relleno, circulo);
        TextRenderer.DrawText(e.Graphics, texto, fuente, circulo, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        fuente.Dispose();
    }
}

// Lista que se despliega bajo la campana: las notificaciones repartidas por apartados. Se cierra al pulsar fuera.
public class FormNotificaciones : Form
{
    private const int Ancho = 440;
    private static DateTime cerradaEn = DateTime.MinValue;

    // Si se acaba de cerrar (al pulsar la campana con la lista abierta), no hay que volver a abrirla
    public static bool AcabaDeCerrarse => (DateTime.Now - cerradaEn).TotalMilliseconds < 300;

    protected override bool ShowWithoutActivation => false;

    public FormNotificaciones(List<SeccionNotificaciones> secciones)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.White;
        Font = Tema.Fuente;
        Width = Ancho;

        var contenido = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };

        var cabecera = new Label
        {
            Text = "Notificaciones",
            Dock = DockStyle.Top,
            Height = 44,
            Font = Tema.FuenteNegrita,
            ForeColor = Tema.Texto,
            Padding = new Padding(16, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Tema.CabeceraTabla
        };

        var conItems = secciones.Where(s => s.Items.Count > 0).ToList();
        if (conItems.Count == 0)
        {
            contenido.Controls.Add(new Label
            {
                Text = "No tienes notificaciones pendientes.",
                Width = Ancho - 4,
                Height = 80,
                ForeColor = Tema.Suave,
                TextAlign = ContentAlignment.MiddleCenter
            });
        }
        foreach (var seccion in conItems)
        {
            contenido.Controls.Add(CrearTitulo(seccion));
            foreach (var n in seccion.Items)
                contenido.Controls.Add(CrearFila(n));
        }

        Controls.Add(contenido);
        Controls.Add(cabecera);

        // Alto según lo que haya, con tope
        int alto = 44 + contenido.Controls.Cast<Control>().Sum(c => c.Height + c.Margin.Vertical) + 4;
        Height = Math.Min(alto, 560);

        Deactivate += (s, e) => Close();
        FormClosed += (s, e) => cerradaEn = DateTime.Now;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var borde = new Pen(Color.FromArgb(200, 205, 202));
        e.Graphics.DrawRectangle(borde, 0, 0, Width - 1, Height - 1);
    }

    private Control CrearTitulo(SeccionNotificaciones seccion)
    {
        var panel = new Panel
        {
            Width = Ancho - 4,
            Height = 34,
            Margin = new Padding(0, 6, 0, 0),
            BackColor = Tema.Fondo
        };
        var lbl = new Label
        {
            Text = $"{seccion.Icono}  {seccion.Nombre}  ({seccion.Items.Count})",
            Dock = DockStyle.Fill,
            Font = Tema.FuenteNegrita,
            ForeColor = Tema.Acento,
            Padding = new Padding(16, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        panel.Controls.Add(lbl);

        if (seccion.MarcarTodas != null)
        {
            var enlace = new LinkLabel
            {
                Text = "Marcar como leídas",
                Dock = DockStyle.Right,
                Width = 140,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 12, 0),
                LinkColor = Tema.Acento
            };
            enlace.LinkClicked += (s, e) =>
            {
                Close();
                seccion.MarcarTodas();
            };
            panel.Controls.Add(enlace);
        }
        return panel;
    }

    private Control CrearFila(Notificacion n)
    {
        var fila = new Panel
        {
            Width = Ancho - 4,
            Height = 58,
            Margin = Padding.Empty,
            Cursor = Cursors.Hand,
            BackColor = Color.White
        };
        var lblTitulo = new Label
        {
            Text = n.Titulo,
            AutoEllipsis = true,
            Font = Tema.FuenteNegrita,
            ForeColor = Tema.Texto,
            Location = new Point(16, 8),
            Size = new Size(Ancho - 40, 20)
        };
        var lblDetalle = new Label
        {
            Text = n.Detalle,
            AutoEllipsis = true,
            ForeColor = Tema.Suave,
            Location = new Point(16, 30),
            Size = new Size(Ancho - 40, 20)
        };
        fila.Controls.Add(lblTitulo);
        fila.Controls.Add(lblDetalle);

        // El clic y el color al pasar el ratón valen para toda la fila, no solo para su fondo
        foreach (var c in new Control[] { fila, lblTitulo, lblDetalle })
        {
            c.Click += (s, e) =>
            {
                Close();
                n.Abrir();
            };
            c.MouseEnter += (s, e) => fila.BackColor = Tema.CabeceraTabla;
            c.MouseLeave += (s, e) =>
            {
                if (!fila.ClientRectangle.Contains(fila.PointToClient(Cursor.Position)))
                    fila.BackColor = Color.White;
            };
        }
        return fila;
    }

    // Debajo del botón, con el borde derecho alineado con el suyo
    public void MostrarBajo(Control boton)
    {
        var abajo = boton.PointToScreen(new Point(boton.Width, boton.Height));
        Location = new Point(abajo.X - Width, abajo.Y);
        Show(boton.FindForm());
    }
}
