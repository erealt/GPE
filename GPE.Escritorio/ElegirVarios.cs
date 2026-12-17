namespace GPE.Escritorio;

// Como ElegirOpcion, pero se pueden marcar varias: cada botón se marca o desmarca al pulsarlo.
// Lo marcado vale al pulsar "Listo" o fuera del panel; con Esc no cambia nada.
// enLista: en vez de botones en rejilla, una lista de arriba abajo con su casilla en cada línea.
public class ElegirVarios : PanelEmergente
{
    private const int AltoOpcion = 52;
    private const int AltoLinea = 34;

    private readonly bool enLista;

    private readonly List<string> marcadas;

    // En el orden de las opciones; null si se cerró con Esc
    public List<string>? Elegidas => Cancelado ? null : marcadas;

    // etiqueta: lo que se lee en cada botón, si no es el propio valor (lo elegido sigue siendo el valor)
    public ElegirVarios(string titulo, IReadOnlyList<string> opciones, IEnumerable<string> actuales,
        Func<string, string>? etiqueta = null, bool enLista = false, int anchoLinea = 380)
    {
        this.enLista = enLista;
        marcadas = opciones.Where(o => actuales.Contains(o, StringComparer.OrdinalIgnoreCase)).ToList();
        int columnas = enLista ? 1 : opciones.Count > 12 ? 4 : 2;
        int anchoLista = enLista ? anchoLinea + 8 : columnas * (AnchoBoton + 8);
        int altoFila = enLista ? AltoLinea + 1 : AltoOpcion + 8;

        var pila = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0)
        };
        var lblTitulo = Titulo(titulo);
        lblTitulo.MaximumSize = new Size(anchoLista, 0);
        pila.Controls.Add(lblTitulo);
        var nota = Nota("Pulsa cada uno para marcarlo o desmarcarlo.");
        nota.MaximumSize = new Size(anchoLista, 0);
        pila.Controls.Add(nota);

        // Con muchas opciones (los operarios, unos 60), un cuadro para escribir y que solo queden las que coinciden
        TextBox? txtBuscar = null;
        if (opciones.Count > 8)
        {
            txtBuscar = new TextBox
            {
                Width = anchoLista - 8,
                PlaceholderText = "Escribe para buscar...",
                Margin = new Padding(0, 0, 0, 10)
            };
            pila.Controls.Add(txtBuscar);
        }
        var botones = new List<(Button Boton, string Texto)>();

        var lista = new FlowLayoutPanel { Width = anchoLista, Margin = new Padding(0), Padding = new Padding(0) };
        foreach (var opcion in opciones)
        {
            var boton = BotonGrande(etiqueta?.Invoke(opcion) ?? opcion, Tema.CabeceraTabla, Tema.Texto);
            boton.Height = AltoOpcion;
            boton.Font = Tema.FuentePequenaNegrita;   // hay nombres largos: caben en dos líneas
            if (enLista)
            {
                boton.Size = new Size(anchoLinea, AltoLinea);
                boton.Margin = new Padding(0, 0, 8, 1);
                boton.Font = Tema.Fuente;
            }
            Pintar(boton, marcadas.Contains(opcion));
            string nombre = opcion;
            boton.Click += (s, e) =>
            {
                bool marcar = !marcadas.Remove(nombre);
                if (marcar)
                {
                    marcadas.Add(nombre);
                    marcadas.Sort((a, b) => IndiceDe(opciones, a).CompareTo(IndiceDe(opciones, b)));
                }
                Pintar(boton, marcar);
            };
            lista.Controls.Add(boton);
            botones.Add((boton, opcion + " " + boton.Text));
        }

        // Como mucho el 60 % del alto de la pantalla; lo que no quepa, con scroll
        int filas = (opciones.Count + columnas - 1) / columnas;
        int alto = filas * altoFila;
        int maximo = (int)(Screen.PrimaryScreen!.WorkingArea.Height * 0.6);
        lista.Height = alto;
        Panel? desplazable = null;
        if (alto > maximo)
        {
            desplazable = new Panel
            {
                Size = new Size(anchoLista + SystemInformation.VerticalScrollBarWidth, maximo),
                AutoScroll = true,
                Margin = new Padding(0)
            };
            desplazable.Controls.Add(lista);
            pila.Controls.Add(desplazable);
        }
        else
            pila.Controls.Add(lista);

        if (txtBuscar != null)
        {
            // Sin tildes ni mayúsculas: "ibanez" encuentra IBAÑEZ
            bool Coincide(string texto, string buscado) =>
                System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(texto, buscado,
                    System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;

            txtBuscar.TextChanged += (s, e) =>
            {
                string buscado = txtBuscar.Text.Trim();
                lista.SuspendLayout();
                foreach (var (boton, texto) in botones)
                    boton.Visible = buscado == "" || Coincide(texto, buscado);
                lista.ResumeLayout();

                int visibles = botones.Count(b => b.Boton.Visible);
                lista.Height = Math.Max(1, (visibles + columnas - 1) / columnas) * altoFila;
                if (desplazable != null)
                    desplazable.Height = Math.Min(maximo, lista.Height);
            };
            // Intro con una sola coincidencia: la marca y deja el cuadro limpio para buscar otra
            txtBuscar.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.Handled = e.SuppressKeyPress = true;
                var unica = botones.Where(b => b.Boton.Visible).Select(b => b.Boton).Take(2).ToList();
                if (unica.Count != 1) return;
                unica[0].PerformClick();
                txtBuscar.Clear();
            };
            Shown += (s, e) => txtBuscar.Focus();
        }

        var listo = Tema.BotonPrincipal("Listo", enLista ? anchoLinea : AnchoDoble);
        listo.Height = 44;
        listo.Margin = new Padding(0, 6, 0, 0);
        listo.Click += (s, e) => Close();
        pila.Controls.Add(listo);

        Controls.Add(pila);
    }

    private static int IndiceDe(IReadOnlyList<string> opciones, string opcion)
    {
        for (int i = 0; i < opciones.Count; i++)
            if (opciones[i] == opcion) return i;
        return -1;
    }

    // Marcado: con el color de acento y un ✓ delante (en la lista, su casilla marcada)
    private void Pintar(Button boton, bool marcado)
    {
        string si = enLista ? "☑  " : "✓ ", no = enLista ? "☐  " : "";
        string nombre = boton.Text.StartsWith(si) ? boton.Text[si.Length..]
            : no != "" && boton.Text.StartsWith(no) ? boton.Text[no.Length..]
            : boton.Text;
        boton.Text = (marcado ? si : no) + nombre;
        boton.BackColor = marcado ? Tema.AcentoSuave : enLista ? Color.White : Tema.CabeceraTabla;
        boton.ForeColor = marcado ? Tema.Acento : Tema.Texto;
        boton.FlatAppearance.BorderSize = marcado && !enLista ? 2 : 0;
        boton.FlatAppearance.BorderColor = boton.ForeColor;
        boton.FlatAppearance.MouseOverBackColor = ControlPaint.Dark(boton.BackColor, 0.05f);
    }
}
