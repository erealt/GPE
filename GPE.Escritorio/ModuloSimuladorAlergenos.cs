using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Simulador de alérgenos: se elige un producto y la línea donde se fabrica y salen sus alérgenos y el porqué.
public class ModuloSimuladorAlergenos : UserControl
{
    private const int MaximoEnLista = 200;
    private static readonly LineaTenDB SinLinea = new(0, "(sin línea)");

    private readonly AlergenosRepositorio repositorio = new();
    private SimuladorAlergenos? simulador;
    private ILookup<int, string> deLineas = Array.Empty<(int, string)>().ToLookup(x => x.Item1, x => x.Item2);
    private bool cargando;

    private readonly ComboBox cmbFabrica = new();
    private readonly TextBox txtBuscar = new();
    private readonly ListBox lstProductos = new();
    private readonly ComboBox cmbLinea = new();
    private readonly Button btnLineas = Tema.BotonSecundario("Alérgenos de cada línea", 210);
    private readonly Label lblProducto = new();
    private readonly Label lblContiene = new();
    private readonly Label lblPuede = new();
    private readonly FlowLayoutPanel pnlContiene = new();
    private readonly FlowLayoutPanel pnlPuede = new();
    private readonly DataGridView gridMaterias = new();
    private readonly ToolTip ayuda = new() { AutoPopDelay = 30000, InitialDelay = 200 };
    public ModuloSimuladorAlergenos()
    {
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => CargarDatos();
        // El módulo no se cierra al cambiar de pantalla: al volver se lee otra vez
        VisibleChanged += (s, e) => { if (Visible && Created) CargarDatos(); };
    }

    private Control CrearContenido()
    {
        var contenido = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(40, 30, 40, 20), ColumnCount = 2, RowCount = 2 };
        contenido.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LogicalToDeviceUnits(340)));
        contenido.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        contenido.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        contenido.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var cabecera = Componentes.Cabecera("CALIDAD", "Simulador de alérgenos",
            "Elige un producto y la línea donde se fabrica. Deja el ratón sobre un alérgeno para ver por qué sale. Es una orientación: la etiqueta la valida calidad.");
        contenido.Controls.Add(cabecera, 0, 0);
        contenido.SetColumnSpan(cabecera, 2);
        contenido.Controls.Add(CrearProductos(), 0, 1);
        contenido.Controls.Add(CrearResultado(), 1, 1);
        return contenido;
    }

    private Control CrearProductos()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(15), Margin = new Padding(0, 0, 20, 0), RowCount = 3 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        cmbFabrica.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbFabrica.Dock = DockStyle.Top;
        cmbFabrica.Items.AddRange(SimuladorAlergenos.Fabricas.ToArray<object>());
        cmbFabrica.SelectedIndex = 0;
        cmbFabrica.SelectedIndexChanged += (s, e) => { FiltrarProductos(); Simular(); };

        txtBuscar.Dock = DockStyle.Top;
        txtBuscar.PlaceholderText = "Buscar producto o código...";
        txtBuscar.TextChanged += (s, e) => FiltrarProductos();

        lstProductos.Dock = DockStyle.Fill;
        lstProductos.IntegralHeight = false;
        lstProductos.BorderStyle = BorderStyle.None;
        lstProductos.DrawMode = DrawMode.OwnerDrawFixed;
        lstProductos.ItemHeight = LogicalToDeviceUnits(48);
        lstProductos.DrawItem += PintarProducto;
        lstProductos.SelectedIndexChanged += (s, e) => ElegirProducto();
        panel.Controls.Add(cmbFabrica, 0, 0);
        panel.Controls.Add(txtBuscar, 0, 1);
        panel.Controls.Add(lstProductos, 0, 2);
        return panel;
    }

    // Cada producto en dos líneas: el nombre y debajo el código
    private void PintarProducto(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || lstProductos.Items[e.Index] is not RecetaTenDB producto) return;
        bool elegido = (e.State & DrawItemState.Selected) != 0;

        using (var fondo = new SolidBrush(elegido ? Tema.AcentoSuave : Color.White))
            e.Graphics.FillRectangle(fondo, e.Bounds);
        if (elegido)
            using (var raya = new SolidBrush(Tema.Acento))
                e.Graphics.FillRectangle(raya, e.Bounds.X, e.Bounds.Y, LogicalToDeviceUnits(4), e.Bounds.Height);

        var texto = new Rectangle(e.Bounds.X + LogicalToDeviceUnits(12), e.Bounds.Y + LogicalToDeviceUnits(5),
            e.Bounds.Width - LogicalToDeviceUnits(16), LogicalToDeviceUnits(20));
        const TextFormatFlags opciones = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(e.Graphics, producto.Descripcion, elegido ? Tema.FuenteNegrita : Tema.Fuente, texto,
            elegido ? Tema.Acento : Tema.Texto, opciones);
        texto.Y += texto.Height;
        TextRenderer.DrawText(e.Graphics, producto.Codigo, Tema.FuenteNota, texto, Tema.Suave, opciones);

        using var linea = new Pen(Tema.Linea);
        e.Graphics.DrawLine(linea, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private Control CrearResultado()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(25, 18, 25, 15), Margin = new Padding(0), RowCount = 7 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 6; i++)
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var barra = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 6) };
        cmbLinea.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbLinea.Width = 230;
        cmbLinea.SelectedIndexChanged += (s, e) => Simular();
        btnLineas.Height = 34;
        btnLineas.Margin = new Padding(0, 20, 0, 0);
        btnLineas.Click += (s, e) => EditarLineas();
        barra.Controls.Add(Componentes.CampoFiltro("Fabricado en", cmbLinea));
        barra.Controls.Add(btnLineas);

        lblProducto.Font = Tema.FuenteTituloVentana;
        lblProducto.ForeColor = Tema.Texto;
        lblContiene.Text = "CONTIENE";
        lblContiene.ForeColor = Tema.Error;
        lblPuede.Text = "PUEDE CONTENER";
        lblPuede.ForeColor = Tema.Aviso;
        foreach (var etiqueta in new[] { lblProducto, lblContiene, lblPuede })
        {
            etiqueta.AutoSize = true;
            etiqueta.Margin = new Padding(0, 6, 0, 8);
        }
        lblContiene.Font = lblPuede.Font = Tema.FuenteAviso;

        foreach (var zona in new[] { pnlContiene, pnlPuede })
        {
            zona.AutoSize = true;
            zona.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            zona.Margin = new Padding(0);
        }
        Componentes.EstiloTabla(gridMaterias, altoFila: 32);
        gridMaterias.Dock = DockStyle.Fill;
        gridMaterias.ReadOnly = true;
        gridMaterias.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        // El texto largo baja de línea y la fila crece, en vez de cortarse con puntos
        gridMaterias.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        gridMaterias.DefaultCellStyle.Padding = new Padding(6, 4, 6, 10);   // sitio para el hueco entre filas
        gridMaterias.RowTemplate.MinimumHeight = LogicalToDeviceUnits(32);
        gridMaterias.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        foreach (var (nombre, ancho) in new[] { ("CÓDIGO", 110), ("MATERIA PRIMA", 280), ("CONTIENE (SEGÚN SU FICHA)", 250), ("PUEDE CONTENER", 250) })
            gridMaterias.Columns[gridMaterias.Columns.Add(nombre, nombre)].FillWeight = ancho;

        panel.Controls.Add(barra, 0, 0);
        panel.Controls.Add(lblProducto, 0, 1);
        panel.Controls.Add(lblContiene, 0, 2);
        panel.Controls.Add(pnlContiene, 0, 3);
        panel.Controls.Add(lblPuede, 0, 4);
        panel.Controls.Add(pnlPuede, 0, 5);
        panel.Controls.Add(gridMaterias, 0, 6);

        // Con muchas tarjetas en una pantalla pequeña, se baja con la rueda en vez de aplastar la tabla
        panel.AutoScroll = true;
        gridMaterias.MinimumSize = new Size(0, LogicalToDeviceUnits(180));

        // Textos y tarjetas bajan de línea en vez de salirse por la derecha
        panel.SizeChanged += (s, e) =>
        {
            int ancho = panel.ClientSize.Width - panel.Padding.Horizontal;
            foreach (Control c in new Control[] { lblProducto, pnlContiene, pnlPuede })
                c.MaximumSize = new Size(ancho, 0);
        };
        return panel;
    }
    private void CargarDatos()
    {
        var elegido = (lstProductos.SelectedItem as RecetaTenDB)?.Producto;
        var linea = cmbLinea.SelectedItem as LineaTenDB;
        UseWaitCursor = true;
        try
        {
            simulador = new SimuladorAlergenos();
            deLineas = repositorio.DeLineas();
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron cargar las recetas y los alérgenos.", ex);
            return;
        }
        finally
        {
            UseWaitCursor = false;
        }

        cargando = true;
        cmbLinea.Items.Clear();
        cmbLinea.Items.Add(SinLinea);
        cmbLinea.Items.AddRange(simulador.Lineas.ToArray());
        cmbLinea.SelectedItem = linea != null && cmbLinea.Items.Contains(linea) ? linea : SinLinea;
        cargando = false;

        FiltrarProductos();
        if (elegido != null)
        {
            cargando = true;   // para no cambiar la línea que se estaba probando
            lstProductos.SelectedItem = lstProductos.Items.Cast<RecetaTenDB>().FirstOrDefault(r => r.Producto == elegido);
            cargando = false;
        }
        Simular();
    }

    private void FiltrarProductos()
    {
        if (simulador == null) return;

        // Sin mirar mayúsculas ni tildes
        var comparar = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
        var opciones = System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace;
        var palabras = txtBuscar.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        int almacen = ((Fabrica)cmbFabrica.SelectedItem!).Almacen;
        var visibles = simulador.Productos
            .Where(r => r.Almacen == almacen && palabras.All(p => comparar.IndexOf(r.ToString(), p, opciones) >= 0))
            .Take(MaximoEnLista)
            .ToArray();

        lstProductos.BeginUpdate();
        lstProductos.Items.Clear();
        lstProductos.Items.AddRange(visibles);
        lstProductos.EndUpdate();
    }

    // Al elegir un producto sale marcada la línea que tiene en TenDB; luego se puede cambiar para probar
    private void ElegirProducto()
    {
        if (cargando || lstProductos.SelectedItem is not RecetaTenDB producto) return;
        cargando = true;
        cmbLinea.SelectedItem = simulador!.Lineas.FirstOrDefault(l => l.Numero == producto.Linea) ?? SinLinea;
        cargando = false;
        Simular();
    }

    private void Simular()
    {
        if (cargando || simulador == null) return;

        Vaciar(pnlContiene);
        Vaciar(pnlPuede);
        ayuda.RemoveAll();
        gridMaterias.Rows.Clear();

        var producto = lstProductos.SelectedItem as RecetaTenDB;
        foreach (Control c in new Control[] { lblContiene, lblPuede, pnlContiene, pnlPuede, gridMaterias })
            c.Visible = producto != null;
        if (producto == null)
        {
            lblProducto.Text = "🔍  Elige un producto de la lista";
            return;
        }

        var linea = cmbLinea.SelectedItem is LineaTenDB l && l != SinLinea ? l : null;
        var resultado = simulador.Simular(producto, linea, linea == null ? Array.Empty<string>() : deLineas[linea.Numero]);
        lblProducto.Text = producto.Descripcion;

        Llenar(pnlContiene, resultado.Alergenos.Where(a => a.Contiene));
        Llenar(pnlPuede, resultado.Alergenos.Where(a => !a.Contiene));

        // La que no tiene alérgenos puestos en su ficha es que no lleva
        foreach (var m in resultado.Materias)
            gridMaterias.Rows.Add(m.Codigo, m.Descripcion, m.SinDatos ? "No lleva" : m.TextoContiene ?? "", m.TextoPuede ?? "");
        gridMaterias.ClearSelection();
    }

    private static void Vaciar(Control zona)
    {
        foreach (var control in zona.Controls.Cast<Control>().ToArray())
            control.Dispose();
    }

    // Una tarjeta por alérgeno; si no hay ninguno se dice
    private void Llenar(FlowLayoutPanel zona, IEnumerable<AlergenoSimulado> alergenos)
    {
        foreach (var a in alergenos)
        {
            var tarjeta = new TarjetaAlergeno(a.Nombre, a.Contiene);
            ayuda.SetToolTip(tarjeta, a.Nombre + " por:" + Environment.NewLine + "• " + string.Join(Environment.NewLine + "• ", a.Motivos));
            zona.Controls.Add(tarjeta);
        }
        if (zona.Controls.Count == 0)
            zona.Controls.Add(new Label
            {
                Text = "Ninguno",
                AutoSize = true,
                ForeColor = Tema.Suave,
                Margin = new Padding(0, 0, 0, 12)
            });
    }
    private void EditarLineas()
    {
        if (simulador == null) return;
        using var ventana = new FormAlergenosLinea(simulador.Lineas, deLineas, cmbLinea.SelectedItem as LineaTenDB);
        if (ventana.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            deLineas = repositorio.DeLineas();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron leer los alérgenos de las líneas.", ex);
            return;
        }
        Simular();
    }
}
