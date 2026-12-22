using GPE.Datos;
using GPE.Logica;

namespace GPE.Escritorio;

// La ventana de un análisis nuevo: a la izquierda los productos, cada uno en su tarjeta con su proveedor y tipo;
// a la derecha lo que es igual para todos. Se guarda un análisis por producto.
public partial class FormAnalisis
{
    private const int AnchoTarjetas = 440;

    // Filas: las del producto en cada proveedor; null si se escribe a mano
    private sealed class Tarjeta
    {
        public required Control Panel { get; init; }
        public required Label Error { get; init; }
        public List<ProductoAnalizable>? Filas { get; init; }
        public ComboBox? Proveedor { get; init; }
        public TextBox? Descripcion { get; init; }
        public ComboBox? Tipo { get; set; }
        public string? TipoFijo { get; init; }
    }

    private readonly List<Tarjeta> tarjetas = new();
    private readonly FlowLayoutPanel listaTarjetas = new();
    private readonly Label lblProductos = new();
    private readonly Label lblAviso = CamposFormulario.EtiquetaError();
    private Button btnGuardarVarios = null!;

    private void MontarVarios(string? errorProductos)
    {
        var columnas = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0) };
        columnas.Controls.Add(ColumnaProductos(errorProductos), 0, 0);
        columnas.Controls.Add(ColumnaComun(), 1, 0);

        btnGuardarVarios = Tema.BotonPrincipal("Guardar", 190);
        btnGuardarVarios.Click += (s, e) => GuardarVarios();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;
        var acciones = Componentes.Acciones(btnGuardarVarios, btnCancelar);
        acciones.Margin = new Padding(0, 8, 0, 0);

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(24, 20, 24, 16) };
        layout.Controls.Add(columnas);
        layout.Controls.Add(acciones);
        Controls.Add(layout);

        ContarProductos();
        Shown += (s, e) => cmbProducto.Focus();
    }

    private Control ColumnaProductos(string? errorProductos)
    {
        lblProductos.AutoSize = true;
        lblProductos.Font = Tema.FuenteNegrita;
        lblProductos.Margin = new Padding(0, 0, 0, 6);

        var ayuda = new Label
        {
            Text = "Busca por código o nombre y pulsa Intro",
            AutoSize = true,
            Font = Tema.FuenteNota,
            ForeColor = Tema.Suave,
            Margin = new Padding(0, 3, 0, 0)
        };
        cmbProducto.Width = AnchoTarjetas;
        cmbProducto.DropDownWidth = 560;
        cmbProducto.Margin = new Padding(0);
        // Elegido en la lista o escrito entero (el código): entra solo
        cmbProducto.DropDownClosed += (s, e) => BeginInvoke(() => AnadirElegido(conIntro: false));
        cmbProducto.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            BeginInvoke(() => AnadirElegido(conIntro: true));
        };

        lblAviso.MaximumSize = new Size(AnchoTarjetas, 0);
        if (errorProductos != null) Avisar(errorProductos);

        listaTarjetas.Size = new Size(AnchoTarjetas, 330);
        listaTarjetas.FlowDirection = FlowDirection.TopDown;
        listaTarjetas.WrapContents = false;
        listaTarjetas.AutoScroll = true;
        listaTarjetas.Margin = new Padding(0, 8, 0, 6);

        var aMano = new LinkLabel
        {
            Text = "Escribir a mano uno que no está en la lista",
            AutoSize = true,
            LinkColor = Tema.Acento,
            Margin = new Padding(0)
        };
        aMano.LinkClicked += (s, e) => AnadirAMano();

        var columna = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.FromArgb(236, 238, 236),
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 20, 0)
        };
        columna.Controls.AddRange(new Control[] { lblProductos, cmbProducto, ayuda, lblAviso, listaTarjetas, aMano });
        return columna;
    }

    private Control ColumnaComun()
    {
        dtpFecha.Width = 160;
        dtpCaducidad.Width = 160;
        txtLote.Width = 335;
        cmbParametro.Width = 335;
        cmbDetalle.Width = 335;
        txtResultado.Width = 335;

        var columna = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0)
        };
        columna.Controls.Add(new Label
        {
            Text = "Igual para todos",
            AutoSize = true,
            Font = Tema.FuenteNegrita,
            Margin = new Padding(0, 0, 0, 12)
        });
        columna.Controls.Add(Fila(campos.Campo("Fecha análisis", dtpFecha), campos.Campo("Caducidad", dtpCaducidad)));
        columna.Controls.Add(campos.Campo("Lote", txtLote));
        columna.Controls.Add(campos.Campo("Parámetro", cmbParametro));
        columna.Controls.Add(campos.Campo("Parámetro - detalle", cmbDetalle));
        columna.Controls.Add(campos.Campo("Resultado", txtResultado));
        return columna;
    }

    private void Avisar(string? texto)
    {
        lblAviso.Text = texto ?? "";
        lblAviso.Visible = texto != null;
    }

    private void AnadirElegido(bool conIntro)
    {
        if (cmbProducto.Text.Trim() == "") return;
        var filas = ProductoElegido();
        // Con Intro vale también si lo escrito solo deja uno en la lista
        if (filas == null && conIntro && cmbProducto.Items.Count == 1)
            filas = productos[(string)cmbProducto.Items[0]!];
        if (filas == null)
        {
            if (conIntro) Avisar("Elige un producto de la lista.");
            return;
        }

        Avisar(null);
        // El que solo lo sirve un proveedor no se repite; con varios puede haber una tarjeta por proveedor
        if (filas.Count == 1 && tarjetas.Any(t => t.Filas == filas))
            Avisar("Ese producto ya está en la lista.");
        else
            AnadirTarjeta(filas);

        cmbProducto.DroppedDown = false;
        cmbProducto.Items.Clear();
        cmbProducto.Items.AddRange(textosProducto.ToArray());
        cmbProducto.Text = "";
    }

    private void AnadirTarjeta(List<ProductoAnalizable> filas)
    {
        var primera = filas[0];
        string codigo = string.IsNullOrWhiteSpace(primera.Codigo) ? "" : primera.Codigo.Trim();

        Control segundaLinea;
        ComboBox? proveedor = null;
        if (filas.Count == 1)
        {
            segundaLinea = TextoSuave(codigo == "" ? primera.Proveedor : $"{codigo}  ·  {primera.Proveedor}");
        }
        else
        {
            proveedor = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, DropDownWidth = 380, Margin = new Padding(0, 4, 0, 0) };
            foreach (var x in filas)
            {
                // El mismo proveedor puede tener el código en dos líneas: se distinguen por la descripción
                bool repetido = filas.Count(o => o.Proveedor == x.Proveedor) > 1;
                proveedor.Items.Add(new OpcionProveedor(x.Id, repetido ? $"{x.Proveedor} ({x.Descripcion})" : x.Proveedor));
            }
            var pila = Pila();
            pila.Controls.Add(TextoSuave(codigo == "" ? "Elige el proveedor" : $"{codigo}  ·  elige el proveedor"));
            pila.Controls.Add(proveedor);
            segundaLinea = pila;
        }

        // Si todos los proveedores dan el mismo tipo, se enseña; si no se sabe, se elige en la tarjeta
        var tipos = filas.Select(x => x.TipoAnalisis).Distinct().ToList();
        string? tipoFijo = tipos.Count == 1 ? tipos[0] : null;

        var info = Pila();
        info.Controls.Add(new Label
        {
            Text = primera.Descripcion,
            AutoSize = true,
            MaximumSize = new Size(250, 0),
            Font = Tema.FuenteNegrita,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 2)
        });
        info.Controls.Add(segundaLinea);

        PonerTarjeta(info, tipoFijo, filas, proveedor, null);
    }

    private void AnadirAMano()
    {
        var descripcion = new TextBox
        {
            Width = 250,
            MaxLength = AnalisisServicio.LargoDescripcion,
            PlaceholderText = "Descripción",
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.CustomSource,
            Margin = new Padding(0)
        };
        descripcion.AutoCompleteCustomSource.AddRange(descripciones);
        var info = Pila();
        info.Controls.Add(descripcion);
        PonerTarjeta(info, null, null, null, descripcion);
        descripcion.Focus();
    }

    private void PonerTarjeta(Control info, string? tipoFijo, List<ProductoAnalizable>? filas, ComboBox? proveedor, TextBox? descripcion)
    {
        Control tipo;
        ComboBox? cmbTipoTarjeta = null;
        if (tipoFijo != null)
        {
            tipo = new Label
            {
                Text = tipoFijo,
                AutoSize = true,
                Font = Tema.FuenteEtiqueta,
                BackColor = Tema.AcentoSuave,
                ForeColor = Tema.Acento,
                Padding = new Padding(6, 3, 6, 3),
                Margin = new Padding(0),
                Anchor = AnchorStyles.Right
            };
        }
        else
        {
            cmbTipoTarjeta = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Margin = new Padding(0), Anchor = AnchorStyles.Right };
            cmbTipoTarjeta.Items.AddRange(ListasAnalisis.Tipos);
            tipo = cmbTipoTarjeta;
        }

        var quitar = new Button
        {
            Text = "✕",
            Size = new Size(30, 30),
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            ForeColor = Tema.Suave,
            Cursor = Cursors.Hand,
            Margin = new Padding(6, 0, 0, 0),
            Anchor = AnchorStyles.Right
        };

        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 3,
            BackColor = Color.White,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.None,
            Padding = new Padding(10, 8, 6, 8),
            // Deja sitio a la barra de desplazamiento
            MinimumSize = new Size(AnchoTarjetas - SystemInformation.VerticalScrollBarWidth - 2, 0),
            Margin = new Padding(0, 0, 0, 8)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.Controls.Add(info, 0, 0);
        panel.Controls.Add(tipo, 1, 0);
        panel.Controls.Add(quitar, 2, 0);
        var error = CamposFormulario.EtiquetaError();
        panel.Controls.Add(error, 0, 1);
        panel.SetColumnSpan(error, 3);

        var tarjeta = new Tarjeta
        {
            Panel = panel,
            Error = error,
            Filas = filas,
            Proveedor = proveedor,
            Descripcion = descripcion,
            Tipo = cmbTipoTarjeta,
            TipoFijo = tipoFijo
        };
        if (cmbTipoTarjeta != null) cmbTipoTarjeta.SelectedIndexChanged += (s, e) => error.Visible = false;
        if (descripcion != null) descripcion.TextChanged += (s, e) => error.Visible = false;
        if (proveedor != null)
            proveedor.SelectedIndexChanged += (s, e) =>
            {
                error.Visible = false;
                // El tipo del proveedor elegido, si se sabe
                if (cmbTipoTarjeta != null && FilaElegida(tarjeta)?.TipoAnalisis is string sabido)
                    cmbTipoTarjeta.SelectedItem = sabido;
            };
        quitar.Click += (s, e) => QuitarTarjeta(tarjeta);

        tarjetas.Add(tarjeta);
        listaTarjetas.Controls.Add(panel);
        listaTarjetas.ScrollControlIntoView(panel);
        ContarProductos();
    }

    private void QuitarTarjeta(Tarjeta tarjeta)
    {
        tarjetas.Remove(tarjeta);
        listaTarjetas.Controls.Remove(tarjeta.Panel);
        tarjeta.Panel.Dispose();
        ContarProductos();
    }

    private void ContarProductos()
    {
        int n = tarjetas.Count;
        lblProductos.Text = n == 0 ? "Productos" : $"Productos · {n}";
        if (btnGuardarVarios != null) btnGuardarVarios.Text = n > 1 ? $"Guardar {n} análisis" : "Guardar";
    }

    private static ProductoAnalizable? FilaElegida(Tarjeta t) =>
        t.Filas == null ? null
        : t.Proveedor == null ? t.Filas[0]
        : t.Proveedor.SelectedItem is OpcionProveedor o ? t.Filas.First(x => x.Id == o.Id)
        : null;

    private static string? Falta(Tarjeta t)
    {
        if (t.Proveedor != null && t.Proveedor.SelectedItem == null) return "Elige el proveedor.";
        if (t.Descripcion != null && t.Descripcion.Text.Trim() == "") return "Escribe la descripción.";
        if (t.Tipo != null && t.Tipo.SelectedItem == null) return "Elige el tipo.";
        return null;
    }

    // Un análisis por tarjeta. Las ya guardadas salen de la lista: si algo falla, no se repiten.
    private void GuardarVarios()
    {
        // El que esté escrito en el buscador y sin añadir también cuenta
        if (cmbProducto.Text.Trim() != "")
        {
            AnadirElegido(conIntro: true);
            if (cmbProducto.Text.Trim() != "") return;
        }
        if (tarjetas.Count == 0)
        {
            Avisar("Añade algún producto.");
            cmbProducto.Focus();
            return;
        }

        Tarjeta? incompleta = null;
        foreach (var t in tarjetas)
        {
            string? falta = Falta(t);
            t.Error.Text = falta ?? "";
            t.Error.Visible = falta != null;
            if (falta != null) incompleta ??= t;
        }
        if (incompleta != null)
        {
            listaTarjetas.ScrollControlIntoView(incompleta.Panel);
            return;
        }

        foreach (var t in tarjetas.ToList())
        {
            var fila = FilaElegida(t);
            string tipo = t.TipoFijo ?? (string)t.Tipo!.SelectedItem!;
            string descripcion = fila?.Descripcion ?? t.Descripcion!.Text;
            // Id 0: de TenDB, se guarda solo el código
            if (!GuardarUno(tipo, descripcion, fila is { Id: > 0 } ? fila.Id : null, fila is { Id: 0 } ? fila.Codigo : null))
                return;
            QuitarTarjeta(t);
        }
        DialogResult = DialogResult.OK;
    }

    private static FlowLayoutPanel Pila() =>
        new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };

    private static Label TextoSuave(string texto) => new()
    {
        Text = texto,
        AutoSize = true,
        MaximumSize = new Size(250, 0),
        Font = Tema.FuentePequena,
        ForeColor = Tema.Suave,
        UseMnemonic = false,
        Margin = new Padding(0)
    };
}
