using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace GPE.Escritorio;

// Dibujos del simulador de alérgenos: la etiqueta de cada alérgeno y su icono.
internal static class DibujoAlergenos
{
    private static readonly Dictionary<string, (string Icono, Color Color)> Estilos = new()
    {
        ["Gluten"] = ("🌾", Color.FromArgb(196, 138, 20)),
        ["Crustáceos"] = ("🦐", Color.FromArgb(214, 88, 66)),
        ["Huevo"] = ("🥚", Color.FromArgb(232, 158, 0)),
        ["Pescado"] = ("🐟", Color.FromArgb(40, 118, 190)),
        ["Cacahuete"] = ("🥜", Color.FromArgb(166, 108, 60)),
        ["Soja"] = ("🌱", Color.FromArgb(94, 140, 46)),
        ["Leche"] = ("🥛", Color.FromArgb(56, 132, 214)),
        ["Almendra"] = ("🌰", Color.FromArgb(158, 90, 50)),
        ["Avellana"] = ("🌰", Color.FromArgb(128, 70, 34)),
        ["Nuez"] = ("🌰", Color.FromArgb(120, 88, 60)),
        ["Anacardo"] = ("🌰", Color.FromArgb(184, 128, 72)),
        ["Pacana"] = ("🌰", Color.FromArgb(138, 62, 46)),
        ["Nuez de Brasil"] = ("🌰", Color.FromArgb(104, 78, 62)),
        ["Pistacho"] = ("🌰", Color.FromArgb(104, 146, 60)),
        ["Macadamia"] = ("🌰", Color.FromArgb(170, 140, 96)),
        ["Apio"] = ("🌿", Color.FromArgb(48, 140, 90)),
        ["Mostaza"] = ("🌭", Color.FromArgb(190, 150, 0)),
        ["Sésamo"] = ("🥯", Color.FromArgb(150, 128, 90)),
        ["Sulfitos"] = ("🍷", Color.FromArgb(130, 48, 110)),
        ["Altramuces"] = ("🌼", Color.FromArgb(150, 110, 190)),
        ["Moluscos"] = ("🐚", Color.FromArgb(0, 130, 140))
    };

    // Lo que no está en la lista (frutos de cáscara sin concretar)
    public static (string Icono, Color Color) Estilo(string alergeno) =>
        Estilos.TryGetValue(alergeno, out var estilo) ? estilo : ("🌰", Color.FromArgb(120, 110, 100));

    public static GraphicsPath Redondeado(Rectangle r, int radio)
    {
        var camino = new GraphicsPath();
        int d = radio * 2;
        camino.AddArc(r.X, r.Y, d, d, 180, 90);
        camino.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        camino.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        camino.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        camino.CloseFigure();
        return camino;
    }

    public static void Suavizar(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }
}

// Un alérgeno: etiqueta con su icono en un círculo de su color y el nombre al lado. "Contiene" va relleno;
// "puede contener", con el borde discontinuo. Al dejar el ratón encima se lee el porqué.
internal class TarjetaAlergeno : Control
{
    private static readonly Font FuenteIcono = new("Segoe UI Emoji", 11);

    private readonly bool contiene;

    public TarjetaAlergeno(string nombre, bool contiene)
    {
        this.contiene = contiene;
        Text = nombre;
        DoubleBuffered = true;
        int texto = TextRenderer.MeasureText(nombre, Tema.FuentePequenaNegrita).Width;
        Size = new Size(LogicalToDeviceUnits(52) + texto, LogicalToDeviceUnits(40));
        Margin = new Padding(0, 0, LogicalToDeviceUnits(8), LogicalToDeviceUnits(8));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        DibujoAlergenos.Suavizar(g);
        var (icono, color) = DibujoAlergenos.Estilo(Text);

        var marco = new Rectangle(1, 1, Width - 3, Height - 3);
        using (var camino = DibujoAlergenos.Redondeado(marco, marco.Height / 2))
        using (var fondo = new SolidBrush(contiene ? Color.FromArgb(28, color) : Color.White))
        using (var borde = new Pen(color, contiene ? 2f : 1.5f))
        {
            if (!contiene) borde.DashStyle = DashStyle.Dash;
            g.FillPath(fondo, camino);
            g.DrawPath(borde, camino);
        }

        int lado = LogicalToDeviceUnits(30);
        var circulo = new Rectangle(LogicalToDeviceUnits(5), (Height - lado) / 2, lado, lado);
        using (var relleno = new SolidBrush(contiene ? color : Color.FromArgb(45, color)))
            g.FillEllipse(relleno, circulo);

        using var centrado = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using (var pincel = new SolidBrush(contiene ? Color.White : color))
            g.DrawString(icono, FuenteIcono, pincel, circulo, centrado);

        var zonaNombre = new Rectangle(circulo.Right, 0, Width - circulo.Right - LogicalToDeviceUnits(6), Height);
        using (var pincel = new SolidBrush(Tema.Texto))
            g.DrawString(Text, Tema.FuentePequenaNegrita, pincel, zonaNombre, centrado);
    }
}
