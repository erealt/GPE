using System.Runtime.InteropServices;

namespace GPE.Escritorio;

// En una página con scroll (la ficha de una NC, por ejemplo), la rueda del ratón se la quedan los cuadros de texto
// de varias líneas, las tablas, las listas y los desplegables que hay debajo del puntero, aunque no tengan nada
// que mover: la página se queda parada ("se atasca") y un desplegable cerrado hasta cambia de valor. Aquí la rueda
// se pasa a la página salvo que ese control la necesite de verdad (puede seguir moviéndose hacia ese lado o está
// desplegado).
internal sealed class RuedaDePagina : IMessageFilter
{
    private const int WM_MOUSEWHEEL = 0x020A;

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point punto);

    [DllImport("user32.dll")]
    private static extern bool GetScrollInfo(IntPtr ventana, int barra, ref InfoBarra info);

    [StructLayout(LayoutKind.Sequential)]
    private struct InfoBarra
    {
        public int Tamano, Mascara, Minimo, Maximo, Pagina, Posicion, Arrastre;
    }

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

        // FromChildHandle: el puntero puede estar en una parte interna del control (la cabecera de una lista)
        var control = Control.FromChildHandle(WindowFromPoint(Control.MousePosition));
        if (control == null || control == pagina || !pagina.Contains(control)) return false;
        int giro = (short)((long)m.WParam >> 16);
        if (control.FindForm() != Form.ActiveForm || !SoloEstorba(control, giro)) return false;

        pagina.AutoScrollPosition = new Point(-pagina.AutoScrollPosition.X, -pagina.AutoScrollPosition.Y - giro);
        return true;
    }

    // true si el control no necesita la rueda para nada y solo se la quita a la página. giro > 0 es hacia arriba.
    private static bool SoloEstorba(Control control, int giro) => control switch
    {
        ComboBox combo => !combo.DroppedDown,
        TextBox { Multiline: true } or ListView => !PuedeMoverse(control, giro),
        DataGridView tabla => !tabla.Controls.OfType<VScrollBar>().Any(b => b.Visible
            && (giro > 0 ? b.Value > b.Minimum : b.Value + b.LargeChange <= b.Maximum)),
        DateTimePicker or NumericUpDown => true,
        _ => false
    };

    // Si a su barra de desplazamiento le queda recorrido hacia ese lado
    private static bool PuedeMoverse(Control control, int giro)
    {
        var info = new InfoBarra { Tamano = Marshal.SizeOf<InfoBarra>(), Mascara = 0x17 };   // recorrido, página y posición
        if (!GetScrollInfo(control.Handle, 1, ref info)) return false;   // 1 = la barra vertical; false si no la tiene
        return giro > 0
            ? info.Posicion > info.Minimo
            : info.Posicion < info.Maximo - Math.Max(info.Pagina - 1, 0);
    }
}
