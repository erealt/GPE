using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Todos los productos en una sola lista: los de la pestaña Productos de cada proveedor y, de TenDB, los bombones,
// tabletas, bollería y gominolas que no están en ningún proveedor.
// Doble clic o Enter: ficha del producto.
public class ModuloProductos : UserControl
{
    private const int ColumnaProveedor = 2;
    private const int ColumnaEstado = 4;
    private const int ColumnaMuestreo = 5;
    private const int ColumnaRiesgo = 6;

    private const string Todos = "Todos";
    private const string SinAlergenos = "Sin alérgenos";
    private const string ContieneOPuede = "Contiene o puede contener";
    private const string SoloContiene = "Contiene";
    private const string SoloPuede = "Puede contener";

    // Alérgenos del filtro y las palabras con que se escriben en los textos libres de la ficha
    // ("LACTEOS", "leche", "F.SECOS", "FRUTOS DE CÁSCARA"...), comparadas sin tildes ni mayúsculas
    private static readonly (string Nombre, string[] Palabras)[] Alergenos =
    {
        ("Cacahuete", new[] { "cacahuete" }),
        ("Frutos de cáscara", new[] { "cascara", "f.secos", "frutos secos", "avellana", "almendra", "pistacho", "nuez", "nueces" }),
        ("Gluten", new[] { "gluten", "trigo", "cereales" }),
        ("Huevo", new[] { "huevo" }),
        ("Lácteos", new[] { "lacteo", "leche" }),
        ("Mostaza", new[] { "mostaza" }),
        ("Sésamo", new[] { "sesamo" }),
        ("Soja", new[] { "soja" }),
        ("Sulfitos", new[] { "sulfito" })
    };

    // De un proveedor (Proveedor y Producto) o solo de TenDB (TenDB)
    private record Fila(Proveedor? Proveedor, ProductoProveedor? Producto, ProductoTerminadoTenDB? TenDB = null)
    {
        public string? Codigo => TenDB?.Codigo ?? Producto?.Codigo;
        public string? Descripcion => TenDB?.Descripcion ?? Producto?.Descripcion;
        public string Origen => Proveedor?.Nombre ?? TenDB!.Origen;
        public string? Tipo => TenDB?.Familia ?? Producto?.TipoProducto;
        public bool Baja => Producto?.Baja ?? false;   // los bloqueados en TenDB no se leen
    }

    private readonly ProveedorServicio servicio = new();
    private List<ProveedorConProductos> registros = new();
    private List<ProductoTerminadoTenDB> terminados = new();   // se leen de TenDB una vez
    private string? errorTenDB;
    private List<Fila> todas = new();
    private bool limpiando;

    private readonly TextBox txtBuscar = new();
    private readonly ComboBox cmbTipo = new();
    private readonly ComboBox cmbProveedor = new();
    private readonly ComboBox cmbEstado = new();
    private readonly ComboBox cmbAlergeno = new();
    private readonly ComboBox cmbDondeAlergeno = new();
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
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // en pantallas estrechas los filtros ocupan dos filas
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
            Text = "Los productos de los proveedores y los de fabricación propia. Doble clic en uno para abrir su ficha.",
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
            AutoSize = true,
            Padding = new Padding(15, 8, 15, 8)
        };

        txtBuscar.Width = 240;
        txtBuscar.PlaceholderText = "Código, producto o proveedor...";
        cmbTipo.DropDownWidth = 240;

        foreach (var combo in new[] { cmbProveedor, cmbTipo, cmbEstado, cmbAlergeno, cmbDondeAlergeno })
            combo.DropDownStyle = ComboBoxStyle.DropDownList;

        cmbProveedor.Width = 220;
        cmbProveedor.DropDownWidth = 380;
        cmbProveedor.MaxDropDownItems = 20;
        cmbProveedor.Items.Add(Todos);
        cmbProveedor.SelectedIndex = 0;

        cmbTipo.Width = 200;
        cmbTipo.Items.Add(Todos);
        cmbTipo.SelectedIndex = 0;

        cmbEstado.Width = 130;
        cmbEstado.Items.AddRange(new object[] { CamposProveedor.FiltroActivos, CamposProveedor.FiltroBaja, CamposProveedor.FiltroTodos });
        cmbEstado.SelectedItem = CamposProveedor.FiltroActivos;

        panel.Controls.Add(Componentes.CampoFiltro("Buscar", txtBuscar));
        panel.Controls.Add(Componentes.CampoFiltro("Proveedor", cmbProveedor));
        panel.Controls.Add(Componentes.CampoFiltro("Tipo de producto", cmbTipo));
        cmbAlergeno.Width = 170;
        cmbAlergeno.Items.Add(Todos);
        cmbAlergeno.Items.AddRange(Alergenos.Select(a => (object)a.Nombre).ToArray());
        cmbAlergeno.Items.Add(SinAlergenos);
        cmbAlergeno.SelectedIndex = 0;

        cmbDondeAlergeno.Width = 190;
        cmbDondeAlergeno.Items.AddRange(new object[] { ContieneOPuede, SoloContiene, SoloPuede });
        cmbDondeAlergeno.SelectedIndex = 0;

        panel.Controls.Add(Componentes.CampoFiltro("Estado", cmbEstado));
        panel.Controls.Add(Componentes.CampoFiltro("Alérgeno", cmbAlergeno));
        panel.Controls.Add(Componentes.CampoFiltro("Alérgeno: dónde", cmbDondeAlergeno));

        txtBuscar.TextChanged += (s, e) => AplicarFiltros();
        foreach (var combo in new[] { cmbProveedor, cmbTipo, cmbEstado, cmbAlergeno, cmbDondeAlergeno })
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
        var proveedor = f.Proveedor;
        var producto = f.Producto;

        string? texto = e.ColumnIndex switch
        {
            ColumnaEstado => f.Baja ? CamposProveedor.Baja : CamposProveedor.Activo,
            ColumnaMuestreo when producto != null => ProveedorServicio.FrecuenciaMuestreo(proveedor!, producto),
            ColumnaRiesgo when producto != null => ProveedorServicio.RiesgoFraude(producto),
            _ => null
        };
        if (texto == null) return;

        var (fondo, color) = e.ColumnIndex == ColumnaEstado
            ? Tema.ColorNotaProveedor(f.Baja ? "" : "A")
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

        LeerTenDB();
        todas = Juntar();
        PonerProveedores();
        foreach (string tipo in todas.Select(f => f.Tipo).OfType<string>().Distinct().Order())
            if (!cmbTipo.Items.Contains(tipo))
                cmbTipo.Items.Add(tipo);

        AplicarFiltros();
    }

    // Si TenDB no responde, la lista sale solo con los de proveedores y se vuelve a intentar al entrar otra vez
    private void LeerTenDB()
    {
        if (terminados.Count > 0) return;
        Cursor = Cursors.WaitCursor;
        try
        {
            terminados = servicio.ProductosTerminadosTenDB();
            errorTenDB = null;
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException)
        {
            errorTenDB = ex.Message;
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private List<Fila> Juntar()
    {
        var deProveedor = registros
            .SelectMany(r => r.Productos.Select(x => new Fila(r.Proveedor, x)))
            .ToList();
        // Uno que ya está en un proveedor (mismo código) sale solo como del proveedor
        var codigos = deProveedor.Select(f => f.Codigo?.Trim()).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        return deProveedor
            .Concat(terminados.Where(t => !codigos.Contains(t.Codigo)).Select(t => new Fila(null, null, t)))
            .ToList();
    }

    // Primero lo que no es de un proveedor y luego los proveedores por orden alfabético; se conserva el elegido
    private void PonerProveedores()
    {
        string elegido = cmbProveedor.Text;
        var nombres = todas.OrderBy(f => f.Proveedor != null)
            .ThenBy(f => f.Origen, StringComparer.CurrentCultureIgnoreCase)
            .Select(f => f.Origen).Distinct().ToArray();

        limpiando = true;   // sin filtrar mientras se rellena
        cmbProveedor.Items.Clear();
        cmbProveedor.Items.Add(Todos);
        cmbProveedor.Items.AddRange(nombres);
        cmbProveedor.SelectedIndex = Math.Max(0, cmbProveedor.Items.IndexOf(elegido));
        limpiando = false;
    }

    private DataGridViewRow CrearFila(Fila f)
    {
        var fila = new DataGridViewRow { Tag = f };
        fila.CreateCells(grid,
            f.Codigo ?? CamposProveedor.SinNota,
            f.Descripcion ?? CamposProveedor.SinNota,
            f.Origen,
            f.Tipo ?? CamposProveedor.SinNota,
            f.Baja ? CamposProveedor.Baja : CamposProveedor.Activo,
            "", "");

        if (f.Baja)
            fila.DefaultCellStyle.ForeColor = Tema.Suave;

        if (f.Producto is not { } x) return fila;
        string? muestreo = ProveedorServicio.FrecuenciaMuestreo(f.Proveedor!, x);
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
        if (errorTenDB != null)
            lblContador.Text += "  ·  No se pudo leer TenDB: faltan los de fabricación propia";
        // Los de TenDB no tienen alérgenos apuntados: no pueden salir como "sin alérgenos"
        else if (cmbAlergeno.SelectedIndex > 0)
            lblContador.Text += "  ·  Con el filtro de alérgeno salen solo los de proveedores";
        lblContador.ForeColor = errorTenDB != null ? Tema.Aviso : Tema.Texto;
        lblVacio.Text = todas.Count == 0
            ? "Todavía no hay productos. Se añaden desde la ficha de cada proveedor."
            : "No hay productos que coincidan con los filtros.";
        lblVacio.Visible = visibles.Count == 0;
        grid.Visible = visibles.Count > 0;
    }

    private List<Fila> Filtrados()
    {
        string texto = txtBuscar.Text.Trim();
        string? tipo = cmbTipo.SelectedIndex > 0 ? cmbTipo.Text : null;
        string? proveedor = cmbProveedor.SelectedIndex > 0 ? cmbProveedor.Text : null;
        string estado = cmbEstado.Text;
        string? alergeno = cmbAlergeno.SelectedIndex > 0 ? cmbAlergeno.Text : null;
        string donde = cmbDondeAlergeno.Text;

        // Sin mirar mayúsculas ni tildes
        var comparar = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
        var opciones = System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace;
        bool Contiene(string? campo) => campo != null && comparar.IndexOf(campo, texto, opciones) >= 0;

        return todas
            .Where(f => (texto == "" || Contiene(f.Codigo) || Contiene(f.Descripcion) || Contiene(f.Origen))
                && (tipo == null || f.Tipo == tipo)
                && (proveedor == null || f.Origen == proveedor)
                && (alergeno == null || f.Producto != null && CumpleAlergeno(f.Producto, alergeno, donde))
                && estado switch
                {
                    CamposProveedor.FiltroActivos => !f.Baja,
                    CamposProveedor.FiltroBaja => f.Baja,
                    _ => true
                })
            .OrderBy(f => f.Descripcion, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // "Sin alérgenos": ni contiene ni puede contener (vacío o "NO"). Un alérgeno: está en lo que contiene,
    // en lo que puede contener o en cualquiera de los dos, según "dónde".
    private static bool CumpleAlergeno(ProductoProveedor x, string alergeno, string donde)
    {
        if (alergeno == SinAlergenos) return SinTexto(x.Alergenos) && SinTexto(x.PosiblesAlergenos);

        var palabras = Alergenos.First(a => a.Nombre == alergeno).Palabras;
        bool En(string? texto) => texto != null && palabras.Any(Normalizar(texto).Contains);
        return donde switch
        {
            SoloContiene => En(x.Alergenos),
            SoloPuede => En(x.PosiblesAlergenos),
            _ => En(x.Alergenos) || En(x.PosiblesAlergenos)
        };
    }

    private static bool SinTexto(string? texto) =>
        string.IsNullOrWhiteSpace(texto) || Normalizar(texto).Trim('.', ' ') is "no" or "ninguno";

    // Minúsculas y sin tildes
    private static string Normalizar(string texto) =>
        new string(texto.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray()).ToLowerInvariant();

    // Ficha del producto; si se guarda, se vuelve a leer la lista
    private void AbrirFicha(Fila f)
    {
        if (f.TenDB != null)
        {
            using var consulta = new FormProductoTenDB(f.TenDB, f.Origen);
            consulta.ShowDialog(FindForm());
            return;
        }

        using var ficha = new FormProductoProveedor(f.Proveedor!, f.Producto);
        if (ficha.ShowDialog(FindForm()) == DialogResult.OK)
            CargarDatos();
    }

    private void LimpiarFiltros()
    {
        limpiando = true;
        txtBuscar.Clear();
        cmbProveedor.SelectedIndex = 0;
        cmbTipo.SelectedIndex = 0;
        cmbEstado.SelectedItem = CamposProveedor.FiltroActivos;
        cmbAlergeno.SelectedIndex = 0;
        cmbDondeAlergeno.SelectedIndex = 0;
        limpiando = false;
        AplicarFiltros();
    }
}
