using GPE.Datos;

namespace GPE.Escritorio;

// Un recuadro con lo elegido (uno debajo de otro) que al pulsarlo abre una lista con buscador para marcar
// varias opciones. Valor es la lista unida con VariasOpciones, como en SelectorOpciones.
public class SelectorLista : Button
{
    private const int Ancho = 640;
    private const int AltoUnaLinea = 36;

    private readonly string titulo;
    private List<string> opciones = new();

    // Solo cuando la persona cambia lo marcado, no al llenarlo
    public event EventHandler? Cambiado;

    public string? Valor { get; private set; }

    public SelectorLista(string titulo)
    {
        this.titulo = titulo;
        Size = new Size(Ancho, AltoUnaLinea);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderColor = Tema.Borde;
        BackColor = Color.White;
        Font = Tema.Fuente;
        TextAlign = ContentAlignment.MiddleLeft;
        Padding = new Padding(6, 0, 0, 0);
        Margin = new Padding(0);
        UseMnemonic = false;   // que un "&" del texto se vea
        Cursor = Cursors.Hand;
    }

    // Una elegida que ya no está en las opciones se sigue viendo, para no perderla
    public void Mostrar(IEnumerable<string> posibles, string? elegidas)
    {
        var marcadas = VariasOpciones.Separar(elegidas);
        opciones = posibles.ToList();
        opciones.AddRange(marcadas.Where(m => !opciones.Contains(m, StringComparer.OrdinalIgnoreCase)));
        Valor = VariasOpciones.Unir(marcadas);
        Pintar();
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        var panel = new ElegirVarios(titulo, opciones, VariasOpciones.Separar(Valor), enLista: true, anchoLinea: 620);
        panel.Abrir(this, PointToScreen(new Point(0, Height)), () =>
        {
            if (panel.Elegidas == null) return;
            string? nuevo = VariasOpciones.Unir(panel.Elegidas);
            if (nuevo == Valor) return;
            Valor = nuevo;
            Pintar();
            Cambiado?.Invoke(this, EventArgs.Empty);
        });
    }

    private void Pintar()
    {
        var elegidas = VariasOpciones.Separar(Valor);
        Text = elegidas.Count == 0 ? "Elige uno o varios…" : string.Join("\n", elegidas);
        ForeColor = elegidas.Count == 0 ? Tema.Suave : Tema.Texto;
        int linea = TextRenderer.MeasureText("A", Font).Height;
        Height = AltoUnaLinea + linea * Math.Max(0, elegidas.Count - 1);
    }
}
