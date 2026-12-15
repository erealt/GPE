using System.Runtime.InteropServices;

namespace GPE.Escritorio;

// En una página con scroll (la ficha de una NC, por ejemplo), la rueda del ratón se la quedan los cuadros de texto
// de varias líneas, las tablas y los desplegables que hay debajo del puntero, aunque no tengan nada que mover:
// la página se queda parada ("se atasca") y un desplegable cerrado hasta cambia de valor. Aquí la rueda se
// pasa a la página salvo que ese control la necesite de verdad (tiene más contenido que ver o está desplegado).
internal sealed class RuedaDePagina : IMessageFilter
{
    private const int WM_MOUSEWHEEL = 0x020A;

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point punto);

    private readonly Panel pagina;

    private RuedaDePagina(Panel pagina) => this.pagina = pagina;

    public static void Activar(Panel pagina)
    {
        var filtro = new RuedaDePagina(pagina);
        pagina.HandleCreated += (s, e) => Application.AddMessageFilter(filtro);
        pagina.HandleDestroyed += (s, e) => Application.RemoveMessageFilter(filtro);
    }

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WM_MOUSEWHEEL || !pagina.Visible || !pagina.IsHandleCreated) return false;

        var control = Control.FromHandle(WindowFromPoint(Control.MousePosition));
        if (control == null || control == pagina || !pagina.Contains(control)) return false;
        if (control.FindForm() != Form.ActiveForm || !SoloEstorba(control)) return false;

        int giro = (short)((long)m.WParam >> 16);
        pagina.AutoScrollPosition = new Point(-pagina.AutoScrollPosition.X, -pagina.AutoScrollPosition.Y - giro);
        return true;
    }

    // true si el control no necesita la rueda para nada y solo se la quita a la página
    private static bool SoloEstorba(Control control) => control switch
    {
        ComboBox combo => !combo.DroppedDown,
        TextBox { Multiline: true } texto => !TieneMasLineas(texto),
        DataGridView tabla => !tabla.Controls.OfType<VScrollBar>().Any(b => b.Visible),
        DateTimePicker or NumericUpDown => true,
        _ => false
    };

    private static bool TieneMasLineas(TextBox texto)
    {
        int lineas = texto.GetLineFromCharIndex(texto.TextLength) + 1;
        int visibles = Math.Max(1, texto.ClientSize.Height / Math.Max(1, texto.Font.Height));
        return lineas > visibles;
    }
}
