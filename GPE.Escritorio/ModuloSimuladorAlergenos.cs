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

    private readonly TextBox txtBuscar = new();
    private readonly ListBox lstProductos = new();
    private readonly ComboBox cmbLinea = new();
    private readonly Button btnLineas = Tema.BotonSecundario("Alérgenos de cada línea", 210);
    private readonly Label lblProducto = new();
    private readonly Label lblContiene = new();
    private readonly Label lblPuede = new();
    private readonly FlowLayoutPanel pnlContiene = new();
    private readonly FlowLayoutPanel pnlPuede = new();
    private readonly FranjaAviso franjaAviso = new();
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
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(15), Margin = new Padding(0, 0, 20, 0), RowCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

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
        panel.Controls.Add(txtBuscar, 0, 0);
        panel.Controls.Add(lstProductos, 0, 1);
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
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(25, 18, 25, 15), Margin = new Padding(0), RowCount = 8 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 7; i++)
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
        franjaAviso.Margin = new Padding(0, 4, 0, 12);

        Componentes.EstiloTabla(gridMaterias, altoFila: 32);
        gridMaterias.Dock = DockStyle.Fill;
        gridMaterias.ReadOnly = true;
        gridMaterias.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        foreach (var (nombre, ancho) in new[] { ("CÓDIGO", 110), ("MATERIA PRIMA", 280), ("CONTIENE (SEGÚN SU FICHA)", 250), ("PUEDE CONTENER", 250) })
            gridMaterias.Columns[gridMaterias.Columns.Add(nombre, nombre)].FillWeight = ancho;

        panel.Controls.Add(barra, 0, 0);
        panel.Controls.Add(lblProducto, 0, 1);
        panel.Controls.Add(lblContiene, 0, 2);
        panel.Controls.Add(pnlContiene, 0, 3);
        panel.Controls.Add(lblPuede, 0, 4);
        panel.Controls.Add(pnlPuede, 0, 5);
        panel.Controls.Add(franjaAviso, 0, 6);
        panel.Controls.Add(gridMaterias, 0, 7);

        // Con muchas tarjetas en una pantalla pequeña, se baja con la rueda en vez de aplastar la tabla
        panel.AutoScroll = true;
        gridMaterias.MinimumSize = new Size(0, LogicalToDeviceUnits(180));

        // Textos y tarjetas bajan de línea en vez de salirse por la derecha
        panel.SizeChanged += (s, e) =>
        {
            int ancho = panel.ClientSize.Width - panel.Padding.Horizontal;
            foreach (Control c in new Control[] { lblProducto, pnlContiene, pnlPuede, franjaAviso })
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

        var visibles = simulador.Productos
            .Where(r => palabras.All(p => comparar.IndexOf(r.ToString(), p, opciones) >= 0))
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
            franjaAviso.Poner("", Color.White, Tema.Texto);
            return;
        }

        var linea = cmbLinea.SelectedItem is LineaTenDB l && l != SinLinea ? l : null;
        var resultado = simulador.Simular(producto, linea, linea == null ? Array.Empty<string>() : deLineas[linea.Numero]);
        lblProducto.Text = producto.Descripcion;

        // Lo que falta se avisa: sin esto un producto a medias parecería que no lleva alérgenos
        var avisos = new List<string>();
        int sinDatos = resultado.Materias.Count(m => m.SinDatos);
        if (sinDatos > 0)
            avisos.Add($"⚠  Resultado incompleto: solo hay datos de {resultado.Materias.Count - sinDatos} de {resultado.Materias.Count} materias primas.");
        if (linea == null)
            avisos.Add("⚠  Sin línea elegida: no se cuentan los alérgenos de ninguna línea.");
        else if (!deLineas[linea.Numero].Any())
            avisos.Add($"⚠  {linea.Nombre} no tiene alérgenos marcados todavía.");
        franjaAviso.Poner(string.Join(Environment.NewLine, avisos), Tema.AvisoFondo, Tema.Aviso);

        Llenar(pnlContiene, resultado.Alergenos.Where(a => a.Contiene), sinDatos > 0);
        Llenar(pnlPuede, resultado.Alergenos.Where(a => !a.Contiene), sinDatos > 0);

        foreach (var m in resultado.Materias)
        {
            int i = gridMaterias.Rows.Add(m.Codigo, m.Descripcion,
                m.SinDatos ? "⚠ Sin rellenar" : m.TextoContiene ?? "", m.TextoPuede ?? "");
            if (m.SinDatos)
                gridMaterias.Rows[i].DefaultCellStyle.BackColor = Tema.AvisoFondo;
        }
        gridMaterias.ClearSelection();
    }

    private static void Vaciar(Control zona)
    {
        foreach (var control in zona.Controls.Cast<Control>().ToArray())
            control.Dispose();
    }

    // Una tarjeta por alérgeno; si no hay ninguno se dice, sin darlo por seguro cuando faltan datos
    private void Llenar(FlowLayoutPanel zona, IEnumerable<AlergenoSimulado> alergenos, bool incompleto)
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
                Text = incompleto ? "Ninguno entre los datos que hay" : "Ninguno",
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
