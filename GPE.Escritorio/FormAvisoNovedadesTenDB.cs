using GPE.Logica;

namespace GPE.Escritorio;

// Lista de lo nuevo de TenDB que falta en GPE. Se abre con "Ver" desde el aviso pequeño de la esquina.
// Un producto se abre en la ficha de su proveedor; un proveedor nuevo se da de alta desde la pantalla Proveedores.
public class FormAvisoNovedadesTenDB : Form
{
    private readonly ListView lista = new();
    private readonly Button btnAbrir = Tema.BotonPrincipal("Abrir", 180);

    // El proveedor de GPE cuya ficha hay que abrir (si se ha elegido un producto)
    public int? ProveedorElegido { get; private set; }

    public FormAvisoNovedadesTenDB(NovedadesTenDB novedades)
    {
        Text = "Novedades en TenDB";
        ClientSize = new Size(900, 480);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var lblTitulo = new Label
        {
            Text = "⚠  " + novedades.Resumen() + " en TenDB",
            Dock = DockStyle.Top,
            Height = 50,
            Padding = new Padding(20, 15, 20, 0),
            BackColor = Tema.AvisoFondo,
            ForeColor = Tema.Aviso,
            Font = Tema.FuenteAviso
        };
        var lblExplicacion = new Label
        {
            Text = $"Dados de alta en los últimos {ProveedorServicio.DiasNovedadesTenDB} días y todavía no en GPE. " +
                   "Un producto es nuevo cuando se pide por primera vez a un proveedor. " +
                   "Dejan de salir cuando los añades a GPE. Para añadir un proveedor, usa «+ Nuevo proveedor» en Proveedores.",
            Dock = DockStyle.Top,
            Height = 60,
            Padding = new Padding(20, 10, 20, 0),
            ForeColor = Tema.Texto
        };

        lista.Dock = DockStyle.Fill;
        lista.View = View.Details;
        lista.FullRowSelect = true;
        lista.MultiSelect = false;
        lista.HideSelection = false;
        lista.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        lista.Columns.Add("", 110);
        lista.Columns.Add("Nº", 60);
        lista.Columns.Add("Proveedor", 300);
        lista.Columns.Add("Código", 110);
        lista.Columns.Add("Producto", 290);

        foreach (var p in novedades.Proveedores)
            lista.Items.Add(new ListViewItem(new[]
            {
                "Proveedor", p.Codigo.ToString(), p.Nombre, "", ""
            }) { Tag = null });
        foreach (var x in novedades.Productos)
            lista.Items.Add(new ListViewItem(new[]
            {
                "Producto", x.NumeroProveedor.ToString(), x.NombreProveedor, x.Codigo, x.Descripcion
            }) { Tag = x });

        lista.SelectedIndexChanged += (s, e) => btnAbrir.Enabled = lista.SelectedItems.Count > 0;
        lista.DoubleClick += (s, e) => Abrir();

        var marcoLista = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 0, 20, 0) };
        marcoLista.Controls.Add(lista);

        var btnCerrar = Tema.BotonSecundario("Cerrar", 140);
        btnCerrar.DialogResult = DialogResult.Cancel;
        btnAbrir.Click += (s, e) => Abrir();

        var botones = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 70,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(20, 15, 20, 0)
        };
        foreach (var boton in new[] { btnAbrir, btnCerrar })
        {
            boton.Height = 40;
            boton.Margin = new Padding(10, 0, 0, 0);
            botones.Controls.Add(boton);
        }

        Controls.Add(marcoLista);
        Controls.Add(botones);
        Controls.Add(lblExplicacion);
        Controls.Add(lblTitulo);

        AcceptButton = btnAbrir;
        CancelButton = btnCerrar;

        if (lista.Items.Count > 0) lista.Items[0].Selected = true;
        btnAbrir.Enabled = lista.SelectedItems.Count > 0;
    }

    // Abre la lista; si se elige un producto, devuelve el proveedor de GPE cuya ficha abrir
    public static int? Elegir(IWin32Window padre, NovedadesTenDB novedades)
    {
        using var ventana = new FormAvisoNovedadesTenDB(novedades);
        ventana.ShowDialog(padre);
        return ventana.ProveedorElegido;
    }

    private void Abrir()
    {
        if (lista.SelectedItems.Count == 0) return;
        // Un proveedor nuevo no tiene ficha todavía: solo se cierra para ir a Proveedores
        ProveedorElegido = (lista.SelectedItems[0].Tag as ProductoNuevo)?.ProveedorId;
        DialogResult = DialogResult.OK;
    }
}
