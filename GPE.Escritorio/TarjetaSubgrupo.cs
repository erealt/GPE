namespace GPE.Escritorio;

// La tarjeta de un subgrupo en el editor de autocontroles. Se dibuja entera en un solo control: con un control de
// Windows por cada texto y botón, una plantilla grande tardaba muchos segundos en aparecer.
public class TarjetaSubgrupo : Control
{
    public record Casilla(string Nombre, string Detalle, string[] Opciones, Action Editar, Action Eliminar);

    private const TextFormatFlags Partido = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
    private const TextFormatFlags Seguido = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
    private const TextFormatFlags Centrado =
        Seguido | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;

    private readonly string titulo;
    private readonly List<Casilla> casillas;
    private readonly Action renombrar, anadir;

    // Lo que hay que pintar y dónde se puede pulsar; se calcula al saber el ancho
    private readonly List<Action<Graphics>> dibujo = [];
    private readonly List<(Rectangle Zona, Action Accion)> zonas = [];

    public TarjetaSubgrupo(string titulo, List<Casilla> casillas, Action renombrar, Action anadir)
    {
        this.titulo = titulo;
        this.casillas = casillas;
        this.renombrar = renombrar;
        this.anadir = anadir;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.White;
        Margin = new Padding(0, 0, 0, 12);
    }

    private int Px(int v) => v * DeviceDpi / 96;

    public void Colocar(int ancho)
    {
        dibujo.Clear();
        zonas.Clear();
        int margen = Px(16), derecha = ancho - margen, y = Px(12);

        // Un texto que se pulsa, pegado por la derecha a x; devuelve dónde empieza
        int Enlace(string texto, Color color, int x, int arriba, int alto, Action accion)
        {
            int w = TextRenderer.MeasureText(texto, Tema.Fuente, Size.Empty, Seguido).Width + Px(16);
            var zona = new Rectangle(x - w, arriba, w, alto);
            dibujo.Add(g => TextRenderer.DrawText(g, texto, Tema.Fuente, zona, color, Centrado));
            zonas.Add((zona, accion));
            return zona.Left;
        }

        // Un texto que baja de línea si no cabe; devuelve lo que ocupa de alto
        int Texto(string texto, Font fuente, Color color, int x, int arriba, int w)
        {
            int alto = TextRenderer.MeasureText(texto, fuente, new Size(w, int.MaxValue), Partido).Height;
            var zona = new Rectangle(x, arriba, w, alto);
            dibujo.Add(g => TextRenderer.DrawText(g, texto, fuente, zona, color, Partido));
            return alto;
        }

        int altoTitulo = Px(30);
        int finTitulo = Enlace("✎ Cambiar nombre", Tema.Acento, derecha, y, altoTitulo, renombrar);
        y += Math.Max(altoTitulo, Texto(titulo, Tema.FuenteDestacada, Tema.Texto, margen, y + Px(3), finTitulo - margen - Px(8))) + Px(6);

        foreach (var c in casillas)
        {
            int raya = y;
            dibujo.Add(g =>
            {
                using var lapiz = new Pen(Tema.Linea);
                g.DrawLine(lapiz, margen, raya, derecha, raya);
            });
            y += Px(8);

            int alto = Px(28);
            int x = Enlace("🗑", Tema.Error, derecha, y, alto, c.Eliminar);
            x = Enlace("✎ Editar", Tema.Acento, x - Px(8), y, alto, c.Editar);
            x -= Px(16);
            // Las respuestas, como en la tablet: de derecha a izquierda para que acaben alineadas
            foreach (string opcion in c.Opciones.Reverse())
            {
                int w = Math.Max(Px(54), TextRenderer.MeasureText(opcion, Tema.FuentePequena, Size.Empty, Seguido).Width + Px(18));
                var caja = new Rectangle(x - w, y + Px(1), w, Px(26));
                dibujo.Add(g =>
                {
                    using var borde = new Pen(Tema.Borde);
                    g.DrawRectangle(borde, caja);
                    TextRenderer.DrawText(g, opcion, Tema.FuentePequena, caja, Tema.Suave, Centrado);
                });
                x = caja.Left - Px(6);
            }

            int sitio = x - margen - Px(8);
            int ocupado = Texto(c.Nombre, Tema.Fuente, Tema.Texto, margen, y + Px(4), sitio) + Px(4);
            if (c.Detalle != "")
                ocupado += Texto(c.Detalle, Tema.FuentePequena, Tema.Suave, margen, y + ocupado, sitio);
            y += Math.Max(alto, ocupado) + Px(8);
        }

        int ultima = y;
        dibujo.Add(g =>
        {
            using var lapiz = new Pen(Tema.Linea);
            g.DrawLine(lapiz, margen, ultima, derecha, ultima);
        });
        y += Px(6);
        const string textoAnadir = "+ Añadir casilla";
        int anchoAnadir = TextRenderer.MeasureText(textoAnadir, Tema.Fuente, Size.Empty, Seguido).Width + Px(16);
        Enlace(textoAnadir, Tema.Acento, margen + anchoAnadir - Px(8), y, Px(30), anadir);

        Size = new Size(ancho, y + Px(40));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        foreach (var pintar in dibujo)
            pintar(e.Graphics);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = zonas.Any(z => z.Zona.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
    }

    // Al pulsar coge el foco, para que la rueda del ratón siga moviendo la lista
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        zonas.FirstOrDefault(z => z.Zona.Contains(e.Location)).Accion?.Invoke();
    }
}
