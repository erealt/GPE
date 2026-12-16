namespace GPE.Escritorio;

// Una lista corta que se escribe: cada elemento en su casilla, con ✕ para quitarlo, y un botón para añadir otro.
public class ListaEditable : TableLayoutPanel
{
    private readonly FlowLayoutPanel filas = new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
        Dock = DockStyle.Top, Height = 112, Margin = new Padding(0, 4, 0, 4),
        BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle
    };
    private readonly Button btnAnadir;
    private readonly Label lblVacia = new() { AutoSize = true, ForeColor = Tema.Suave, Margin = new Padding(8, 8, 0, 0) };

    // Se ha añadido, quitado o terminado de escribir un elemento
    public event Action? Cambiada;

    public ListaEditable(string titulo, string textoAnadir, string textoVacia)
    {
        Dock = DockStyle.Top;
        AutoSize = true;
        ColumnCount = 1;
        Margin = new Padding(0, 0, 15, 8);
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(new Label { Text = titulo, AutoSize = true, ForeColor = Tema.Suave, Font = Tema.FuentePequena });
        lblVacia.Text = textoVacia;
        filas.Controls.Add(lblVacia);
        filas.SizeChanged += (s, e) => AjustarAnchos();
        Controls.Add(filas);

        btnAnadir = Tema.BotonSecundario(textoAnadir, 180);
        btnAnadir.AutoSize = true;
        btnAnadir.Margin = new Padding(0);
        btnAnadir.Click += (s, e) =>
        {
            // Si ya hay una en blanco, se escribe en ella
            var vacia = Cajas.FirstOrDefault(c => c.Text.Trim() == "") ?? Poner("");
            filas.ScrollControlIntoView(vacia);
            vacia.Focus();
        };
        Controls.Add(btnAnadir);
    }

    private IEnumerable<TextBox> Cajas => filas.Controls.OfType<Panel>().Select(p => p.Controls.OfType<TextBox>().First());

    // Las casillas con algo escrito, en orden. Cada una es siempre el mismo objeto, aunque se le cambie el texto.
    public List<TextBox> Elementos => Cajas.Where(c => c.Text.Trim() != "").ToList();

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string[] Valores
    {
        get => Elementos.Select(c => c.Text.Trim()).ToArray();
        set
        {
            foreach (var fila in filas.Controls.OfType<Panel>().ToList())
                Quitar(fila);
            foreach (string valor in value)
                Poner(valor);
        }
    }

    private TextBox Poner(string valor)
    {
        var fila = new Panel { Height = 32, Margin = new Padding(4, 3, 0, 0) };
        var caja = new TextBox { Text = valor, Dock = DockStyle.Fill };
        var quitar = new Button
        {
            Text = "✕", Dock = DockStyle.Right, Width = 34, FlatStyle = FlatStyle.Flat,
            ForeColor = Tema.Error, Cursor = Cursors.Hand, TabStop = false, AccessibleName = "Quitar"
        };
        quitar.FlatAppearance.BorderSize = 0;
        quitar.Click += (s, e) =>
        {
            Quitar(fila);
            Cambiada?.Invoke();
        };
        caja.Leave += (s, e) => Cambiada?.Invoke();
        caja.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            btnAnadir.PerformClick();
        };
        fila.Controls.Add(caja);
        fila.Controls.Add(quitar);
        lblVacia.Visible = false;
        filas.Controls.Add(fila);
        AjustarAnchos();
        return caja;
    }

    private void Quitar(Panel fila)
    {
        filas.Controls.Remove(fila);
        fila.Dispose();
        lblVacia.Visible = !filas.Controls.OfType<Panel>().Any();
    }

    private void AjustarAnchos()
    {
        int ancho = filas.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8;
        foreach (var fila in filas.Controls.OfType<Panel>())
            fila.Width = Math.Max(100, ancho);
    }
}
