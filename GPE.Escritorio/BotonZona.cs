using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace GPE.Escritorio;

// Botón de zona de mantenimiento y frágiles: una píldora redondeada, morada si es la elegida. Con
// Subrayado, el de cambiar de vista (Revisión mensual / Registro de roturas): solo texto y una línea debajo.
public class BotonZona : Control
{
    private bool elegido, encima;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Elegido
    {
        get => elegido;
        set { elegido = value; Invalidate(); }
    }

    private readonly bool subrayado;

    public BotonZona(string texto, bool subrayado = false)
    {
        this.subrayado = subrayado;
        Text = texto;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        var fuente = subrayado ? Tema.FuenteDestacada : Tema.FuenteOpcionElegida;
        int ancho = TextRenderer.MeasureText(texto, fuente).Width;
        Size = subrayado ? new Size(ancho + 16, 40) : new Size(ancho + 28, 34);
        Margin = subrayado ? new Padding(0, 0, 24, 0) : new Padding(0, 0, 8, 8);
    }

    protected override void OnMouseEnter(EventArgs e) { encima = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { encima = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    // Con el teclado, como un botón
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool resaltado = encima || (Focused && ShowFocusCues);
        if (subrayado)
        {
            if (elegido)
            {
                using var linea = new SolidBrush(Tema.Acento);
                g.FillRectangle(linea, 0, Height - 3, Width, 3);
            }
            TextRenderer.DrawText(g, Text, Tema.FuenteDestacada, ClientRectangle,
                elegido || resaltado ? Tema.Acento : Tema.Suave,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var camino = new GraphicsPath();
        camino.AddArc(r.X, r.Y, r.Height, r.Height, 90, 180);
        camino.AddArc(r.Right - r.Height, r.Y, r.Height, r.Height, 270, 180);
        camino.CloseFigure();

        using (var fondo = new SolidBrush(elegido ? Tema.Acento : resaltado ? Tema.AcentoSuave : Color.White))
            g.FillPath(fondo, camino);
        using (var borde = new Pen(elegido || resaltado ? Tema.Acento : Tema.Borde))
            g.DrawPath(borde, camino);
        TextRenderer.DrawText(g, Text, elegido ? Tema.FuenteOpcionElegida : Tema.FuenteOpcion, ClientRectangle,
            elegido ? Color.White : Tema.Texto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}