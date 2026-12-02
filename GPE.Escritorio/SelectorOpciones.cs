using GPE.Datos;

namespace GPE.Escritorio;

// Opciones a la vista como botones (como el tipo de registro de la ficha NC): se elige una con un clic.
// La primera es "Sin indicar" (valor null). Si no caben en una fila, pasan a la siguiente.
// Con Varios (30/11) se pueden marcar varias: cada clic marca o desmarca, "Sin indicar" las quita todas,
// y Valor es la lista unida con VariasOpciones.
public class SelectorOpciones : FlowLayoutPanel
{
    // Solo cuando la persona elige otra opción, no al llenarlo
    public event EventHandler? Cambiado;

    public string? Valor { get; private set; }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Varios { get; init; }

    // Mientras se marcan o desmarcan botones desde el código
    private bool ajustando;

    public SelectorOpciones()
    {
        WrapContents = true;
        Margin = new Padding(0);
    }

    // El alto, con el ancho que tiene de verdad (con AutoSize se calcula como si fuera estrecho
    // y deja un hueco debajo)
    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int alto = Controls.Count == 0 ? 0 : Controls.Cast<Control>().Max(c => c.Bottom + c.Margin.Bottom);
        if (Height != alto) Height = alto;
    }

    // Con Varios, elegida son las opciones unidas con VariasOpciones
    public void Mostrar(IEnumerable<string> opciones, string? elegida)
    {
        Valor = Varios ? VariasOpciones.Unir(VariasOpciones.Separar(elegida)) : elegida;
        var marcadas = Varios ? VariasOpciones.Separar(elegida) : new List<string>();
        SuspendLayout();
        foreach (Control boton in Controls.Cast<Control>().ToList())
            boton.Dispose();
        foreach (string? opcion in opciones.Prepend(null))
            Controls.Add(Varios
                ? NuevaCasilla(opcion, opcion == null ? marcadas.Count == 0 : marcadas.Contains(opcion, StringComparer.OrdinalIgnoreCase))
                : NuevoBoton(opcion));
        ResumeLayout();
    }

    private RadioButton NuevoBoton(string? opcion)
    {
        var boton = new RadioButton { Checked = opcion == Valor };
        Preparar(boton, opcion);
        boton.CheckedChanged += (s, e) =>
        {
            Pintar(boton, boton.Checked);
            if (!boton.Checked || boton.Tag as string == Valor) return;
            Valor = boton.Tag as string;
            Cambiado?.Invoke(this, EventArgs.Empty);
        };
        return boton;
    }

    private CheckBox NuevaCasilla(string? opcion, bool marcada)
    {
        var casilla = new CheckBox { Checked = marcada };
        Preparar(casilla, opcion);
        casilla.CheckedChanged += (s, e) =>
        {
            Pintar(casilla, casilla.Checked);
            if (ajustando) return;
            ajustando = true;
            var casillas = Controls.OfType<CheckBox>().ToList();
            if (opcion == null)
                // "Sin indicar" quita las demás; si ya estaba sola, sigue marcada
                foreach (var c in casillas) c.Checked = c.Tag == null;
            else
                casillas[0].Checked = !casillas.Skip(1).Any(c => c.Checked);
            ajustando = false;

            string? nuevo = VariasOpciones.Unir(casillas.Where(c => c.Checked).Select(c => c.Tag as string));
            if (nuevo == Valor) return;
            Valor = nuevo;
            Cambiado?.Invoke(this, EventArgs.Empty);
        };
        return casilla;
    }

    private static void Preparar(ButtonBase boton, string? opcion)
    {
        boton.Text = opcion ?? "Sin indicar";
        boton.Tag = opcion;
        boton.FlatStyle = FlatStyle.Flat;
        boton.FlatAppearance.BorderColor = Tema.Borde;
        boton.FlatAppearance.CheckedBackColor = Tema.Acento;
        boton.TextAlign = ContentAlignment.MiddleCenter;
        // Ancho medido a mano con la letra en negrita (la de marcado, la más ancha): con AutoSize
        // no cuenta bien el relleno y la última palabra pasa a una línea que no se ve
        int ancho = TextRenderer.MeasureText(boton.Text, Tema.FuenteDeOpcion(true)).Width + 28;
        boton.AutoSize = false;
        boton.Size = new Size(Math.Max(110, ancho), 34);
        boton.Margin = new Padding(0, 0, 6, 6);
        boton.Cursor = Cursors.Hand;
        if (boton is RadioButton radio) radio.Appearance = Appearance.Button;
        if (boton is CheckBox casilla) casilla.Appearance = Appearance.Button;
        Pintar(boton, boton is RadioButton r ? r.Checked : ((CheckBox)boton).Checked);
    }

    private static void Pintar(ButtonBase boton, bool marcado)
    {
        boton.BackColor = marcado ? Tema.Acento : Color.White;
        boton.ForeColor = marcado ? Color.White : Tema.Texto;
        boton.Font = Tema.FuenteDeOpcion(marcado);
        boton.FlatAppearance.BorderColor = marcado ? Tema.Acento : Tema.Borde;
        boton.FlatAppearance.MouseOverBackColor = marcado ? Tema.Acento : Tema.AcentoSuave;
    }
}
