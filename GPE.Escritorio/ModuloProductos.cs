using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Todos los productos de todos los proveedores en una sola lista (los mismos de la pestaña Productos de cada ficha).
// Doble clic o Enter: ficha del proveedor del producto, en su pestaña Productos.
public class ModuloProductos : UserControl
{
    private const int ColumnaProveedor = 2;
    private const int ColumnaEstado = 4;
    private const int ColumnaMuestreo = 5;
    private const int ColumnaRiesgo = 6;

    private const string Todos = "Todos";

    private record Fila(Proveedor Proveedor, ProductoProveedor Producto);

    private readonly ProveedorServicio servicio = new();
    private List<ProveedorConProductos> registros = new();
    private bool limpiando;

    private readonly TextBox txtBuscar = new();
    private readonly ComboBox cmbTipo = new();
    private readonly ComboBox cmbEstado = new();
    private readonly Button btnLimpiar = Tema.BotonSecundario("Limpiar filtros", 140);
    private readonly Label lblContador = new();
    private readonly DataGridView grid = new();
    private readonly Label lblVacio = new();

    public ModuloProductos()
    {
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => CargarDatos();
        // El módulo no se cierra al cambiar de pantalla: al volver se lee otra vez
        VisibleChanged += (s, e) => { if (Visible && Created) CargarDatos(); };
    }

    private Panel CrearContenido()
    {
        var contenido = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(40, 30, 40, 20)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 95));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(CrearTitulos(), 0, 0);
        layout.Controls.Add(CrearFiltros(), 0, 1);
        layout.Controls.Add(CrearBarraAcciones(), 0, 2);
        layout.Controls.Add(CrearZonaTabla(), 0, 3);

        contenido.Controls.Add(layout);
        return contenido;
    }

    private static Control CrearTitulos()
    {
        var titulos = new Panel { Dock = DockStyle.Fill };
        var lblSubtitulo = new Label
        {
            Text = "Los productos de todos los proveedores. Doble clic en uno para abrir la ficha de su proveedor.",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Tema.Suave
        };
        var lblTitulo = new Label
        {
            Text = "Productos",
            Dock = DockStyle.Top,
            Height = 50,
            Font = Tema.FuenteTitulo,
            ForeColor = Tema.Texto
        };
        titulos.Controls.Add(lblSubtitulo);
        titulos.Controls.Add(lblTitulo);
        return titulos;
    }

    private Control CrearFiltros()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(15, 8, 15, 0)
        };

        txtBuscar.Width = 240;
        txtBuscar.PlaceholderText = "Código, producto o proveedor...";

        foreach (var combo in new[] { cmbTipo, cmbEstado })
            combo.DropDownStyle = ComboBoxStyle.DropDownList;

        cmbTipo.Width = 200;
        cmbTipo.Items.Add(Todos);
        cmbTipo.SelectedIndex = 0;

        cmbEstado.Width = 130;
        cmbEstado.Items.AddRange(new object[] { CamposProveedor.FiltroActivos, CamposProveedor.FiltroBaja, CamposProveedor.FiltroTodos });
        cmbEstado.SelectedItem = CamposProveedor.FiltroActivos;

        panel.Controls.Add(Componentes.CampoFiltro("Buscar", txtBuscar));
        panel.Controls.Add(Componentes.CampoFiltro("Tipo de producto", cmbTipo));
        panel.Controls.Add(Componentes.CampoFiltro("Estado", cmbEstado));

        txtBuscar.TextChanged += (s, e) => AplicarFiltros();
        foreach (var combo in new[] { cmbTipo, cmbEstado })
            combo.SelectedIndexChanged += (s, e) => AplicarFiltros();

        return panel;
    }

    private Control CrearBarraAcciones()
    {
        var barra = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = Color.White,
            Margin = new Padding(0, 10, 0, 0),
            Padding = new Padding(15, 0, 10, 0)
        };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        lblContador.Dock = DockStyle.Fill;
        lblContador.ForeColor = Tema.Texto;
        lblContador.Font = Tema.FuenteNegrita;
        lblContador.TextAlign = ContentAlignment.MiddleLeft;

        btnLimpiar.Height = 34;
        btnLimpiar.Anchor = AnchorStyles.Right;
        btnLimpiar.Margin = new Padding(0);
        btnLimpiar.Click += (s, e) => LimpiarFiltros();

        barra.Controls.Add(lblContador, 0, 0);
        barra.Controls.Add(btnLimpiar, 1, 0);
        return barra;
    }

    private Control CrearZonaTabla()
    {
        var zona = new Panel { Dock = DockStyle.Fill };

        lblVacio.Dock = DockStyle.Fill;
        lblVacio.BackColor = Color.White;
        lblVacio.ForeColor = Tema.Suave;
        lblVacio.TextAlign = ContentAlignment.MiddleCenter;
        lblVacio.Visible = false;

        zona.Controls.Add(lblVacio);
        zona.Controls.Add(ConfigurarGrid());
        return zona;
    }

    private Control ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid, altoFila: 50);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ShowCellToolTips = true;
        grid.CellPainting += PintarEtiquetas;

        grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is Fila f)
                AbrirFicha(f);
        };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow?.Tag is not Fila f) return;
            e.Handled = true;   // si no, Enter baja a la fila siguiente
            AbrirFicha(f);
        };

        grid.ColumnHeadersHeight = 45;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        grid.DefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        EstiloProveedores.TablaMarcada(grid);

        (string Nombre, int Ancho)[] columnas =
        {
            ("CÓDIGO", 130), ("DESCRIPCIÓN", 320), ("PROVEEDOR", 300), ("TIPO PRODUCTO", 160),
            ("ESTADO", 105), ("MUESTREO", 110), ("RIESGO FRAUDE", 140)
        };
        foreach (var (nombre, ancho) in columnas)
        {
            int i = grid.Columns.Add(nombre, nombre);
            grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns[i].MinimumWidth = ancho;
            grid.Columns[i].FillWeight = ancho;
        }
        grid.Columns[0].DefaultCellStyle.ForeColor = Tema.Acento;
        grid.Columns[0].DefaultCellStyle.Font = Tema.FuenteNegrita;
        return grid;
    }

    // Estado, muestreo y riesgo de fraude se dibujan como etiquetas de color, igual que en la ficha del proveedor
    private void PintarEtiquetas(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.Graphics == null) return;
        if (grid.Rows[e.RowIndex].Tag is not Fila f) return;

        string? texto = e.ColumnIndex switch
        {
            ColumnaEstado => f.Producto.Baja ? CamposProveedor.Baja : CamposProveedor.Activo,
            ColumnaMuestreo => ProveedorServicio.FrecuenciaMuestreo(f.Proveedor, f.Producto),
            ColumnaRiesgo => ProveedorServicio.RiesgoFraude(f.Producto),
            _ => null
        };
        if (texto == null) return;

        var (fondo, color) = e.ColumnIndex == ColumnaEstado
            ? Tema.ColorNotaProveedor(f.Producto.Baja ? "" : "A")
            : Tema.ColorNotaProveedor(texto);
        Componentes.PintarEtiqueta(e, texto, fondo, color);
    }

    private void CargarDatos()
    {
        try
        {
            registros = servicio.ObtenerProveedores();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron cargar los productos de la base de datos.", ex);
            return;
        }

        foreach (string tipo in registros.SelectMany(r => r.Productos).Select(x => x.TipoProducto).OfType<string>().Distinct().Order())
            if (!cmbTipo.Items.Contains(tipo))
                cmbTipo.Items.Add(tipo);

        AplicarFiltros();
    }

    private DataGridViewRow CrearFila(Fila f)
    {
        var x = f.Producto;
        var fila = new DataGridViewRow { Tag = f };
        fila.CreateCells(grid,
            x.Codigo ?? CamposProveedor.SinNota,
            x.Descripcion ?? CamposProveedor.SinNota,
            f.Proveedor.Nombre,
            x.TipoProducto ?? CamposProveedor.SinNota,
            x.Baja ? CamposProveedor.Baja : CamposProveedor.Activo,
            "", "");

        if (x.Baja)
            fila.DefaultCellStyle.ForeColor = Tema.Suave;

        string? muestreo = ProveedorServicio.FrecuenciaMuestreo(f.Proveedor, x);
        fila.Cells[ColumnaMuestreo].ToolTipText = muestreo == null
            ? "Falta el impacto, el estatus o el control en recepción"
            : ProveedorServicio.AlcanceMuestreo(muestreo);
        return fila;
    }

    private void AplicarFiltros()
    {
        if (limpiando) return;
        var visibles = Filtrados();

        grid.Rows.Clear();
        grid.Rows.AddRange(visibles.Select(CrearFila).ToArray());
        grid.ClearSelection();

        lblContador.Text = $"{visibles.Count} {(visibles.Count == 1 ? "producto" : "productos")}";
        lblVacio.Text = registros.Sum(r => r.Productos.Count) == 0
            ? "Todavía no hay productos. Se añaden desde la ficha de cada proveedor."
            : "No hay productos que coincidan con los filtros.";
        lblVacio.Visible = visibles.Count == 0;
        grid.Visible = visibles.Count > 0;
    }

    private List<Fila> Filtrados()
    {
        string texto = txtBuscar.Text.Trim();
        string? tipo = cmbTipo.SelectedIndex > 0 ? cmbTipo.Text : null;
        string estado = cmbEstado.Text;

        // Sin mirar mayúsculas ni tildes
        var comparar = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
        var opciones = System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace;
        bool Contiene(string? campo) => campo != null && comparar.IndexOf(campo, texto, opciones) >= 0;

        return registros
            .SelectMany(r => r.Productos.Select(x => new Fila(r.Proveedor, x)))
            .Where(f => (texto == "" || Contiene(f.Producto.Codigo) || Contiene(f.Producto.Descripcion) || Contiene(f.Proveedor.Nombre))
                && (tipo == null || f.Producto.TipoProducto == tipo)
                && estado switch
                {
                    CamposProveedor.FiltroActivos => !f.Producto.Baja,
                    CamposProveedor.FiltroBaja => f.Producto.Baja,
                    _ => true
                })
            .OrderBy(f => f.Producto.Descripcion, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // Ficha del proveedor en su pestaña Productos; al cerrar se vuelve a leer
    private void AbrirFicha(Fila f)
    {
        var proveedor = registros.FirstOrDefault(r => r.Proveedor.Id == f.Proveedor.Id);
        if (proveedor == null) return;
        using (var ficha = new FormProveedor(proveedor, true))
            ficha.ShowDialog(this);
        CargarDatos();
    }

    private void LimpiarFiltros()
    {
        limpiando = true;
        txtBuscar.Clear();
        cmbTipo.SelectedIndex = 0;
        cmbEstado.SelectedItem = CamposProveedor.FiltroActivos;
        limpiando = false;
        AplicarFiltros();
    }
}
