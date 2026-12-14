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
    private readonly Label lblAviso = new();
    private readonly DataGridView gridAlergenos = new();
    private readonly DataGridView gridMaterias = new();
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
            "Elige un producto y la línea donde se fabrica. Es una orientación: la etiqueta la valida calidad.");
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
        lstProductos.HorizontalScrollbar = true;
        lstProductos.BorderStyle = BorderStyle.None;
        lstProductos.SelectedIndexChanged += (s, e) => ElegirProducto();
        panel.Controls.Add(txtBuscar, 0, 0);
        panel.Controls.Add(lstProductos, 0, 1);
        return panel;
    }

    private Control CrearResultado()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(20, 15, 20, 15), Margin = new Padding(0), RowCount = 7 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++)
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        var barra = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
        cmbLinea.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbLinea.Width = 230;
        cmbLinea.SelectedIndexChanged += (s, e) => Simular();
        btnLineas.Height = 34;
        btnLineas.Margin = new Padding(0, 20, 0, 0);
        btnLineas.Click += (s, e) => EditarLineas();
        barra.Controls.Add(Componentes.CampoFiltro("Fabricado en", cmbLinea));
        barra.Controls.Add(btnLineas);

        foreach (var (etiqueta, fuente) in new[] { (lblProducto, Tema.FuenteApartado), (lblContiene, Tema.FuenteAviso), (lblPuede, Tema.FuenteAviso), (lblAviso, Tema.Fuente) })
        {
            etiqueta.AutoSize = true;
            etiqueta.Font = fuente;
            etiqueta.Margin = new Padding(0, 0, 0, 8);
        }
        lblContiene.ForeColor = Tema.Error;
        lblPuede.ForeColor = Tema.Aviso;
        lblAviso.ForeColor = Tema.Aviso;
        lblAviso.BackColor = Tema.AvisoFondo;
        lblAviso.Padding = new Padding(8);
        lblAviso.Visible = false;

        Tabla(gridAlergenos, ("ALÉRGENO", 220), ("", 150), ("POR QUÉ", 500));
        Tabla(gridMaterias, ("CÓDIGO", 110), ("MATERIA PRIMA", 280), ("CONTIENE (SEGÚN SU FICHA)", 250), ("PUEDE CONTENER", 250));

        panel.Controls.Add(barra, 0, 0);
        panel.Controls.Add(lblProducto, 0, 1);
        panel.Controls.Add(lblContiene, 0, 2);
        panel.Controls.Add(lblPuede, 0, 3);
        panel.Controls.Add(gridAlergenos, 0, 4);
        panel.Controls.Add(lblAviso, 0, 5);
        panel.Controls.Add(gridMaterias, 0, 6);

        // Los textos largos bajan de línea en vez de salirse por la derecha
        panel.SizeChanged += (s, e) =>
        {
            foreach (var etiqueta in new[] { lblProducto, lblContiene, lblPuede, lblAviso })
                etiqueta.MaximumSize = new Size(panel.ClientSize.Width - panel.Padding.Horizontal, 0);
        };
        return panel;
    }

    private static void Tabla(DataGridView grid, params (string Nombre, int Ancho)[] columnas)
    {
        Componentes.EstiloTabla(grid, altoFila: 32);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ShowCellToolTips = true;
        foreach (var (nombre, ancho) in columnas)
        {
            int i = grid.Columns.Add(nombre, nombre);
            grid.Columns[i].FillWeight = ancho;
        }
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

        gridAlergenos.Rows.Clear();
        gridMaterias.Rows.Clear();
        lblAviso.Visible = false;
        if (lstProductos.SelectedItem is not RecetaTenDB producto)
        {
            lblProducto.Text = "Elige un producto de la lista.";
            lblContiene.Text = lblPuede.Text = "";
            return;
        }

        var linea = cmbLinea.SelectedItem is LineaTenDB l && l != SinLinea ? l : null;
        var resultado = simulador.Simular(producto, linea, linea == null ? Array.Empty<string>() : deLineas[linea.Numero]);

        lblProducto.Text = producto.Descripcion;
        string Nombres(bool contiene)
        {
            var nombres = resultado.Alergenos.Where(a => a.Contiene == contiene).Select(a => a.Nombre).ToList();
            return nombres.Count == 0 ? "—" : string.Join(", ", nombres);
        }
        lblContiene.Text = "CONTIENE:  " + Nombres(true);
        lblPuede.Text = "PUEDE CONTENER:  " + Nombres(false);

        // Lo que falta se avisa: sin esto un producto a medias parecería que no lleva alérgenos
        var avisos = new List<string>();
        int sinDatos = resultado.Materias.Count(m => m.SinDatos);
        if (sinDatos > 0)
            avisos.Add($"⚠ Resultado incompleto: {sinDatos} de {resultado.Materias.Count} materias primas no tienen los alérgenos rellenos en la ficha del proveedor.");
        if (linea == null)
            avisos.Add("⚠ Sin línea elegida: no se cuentan los alérgenos de ninguna línea.");
        else if (!deLineas[linea.Numero].Any())
            avisos.Add($"⚠ {linea.Nombre} no tiene alérgenos marcados todavía.");
        lblAviso.Text = string.Join(Environment.NewLine, avisos);
        lblAviso.Visible = avisos.Count > 0;

        foreach (var a in resultado.Alergenos)
        {
            string motivos = string.Join(";  ", a.Motivos);
            int i = gridAlergenos.Rows.Add(a.Nombre, a.Contiene ? "Contiene" : "Puede contener", motivos);
            gridAlergenos.Rows[i].Cells[1].Style.ForeColor = a.Contiene ? Tema.Error : Tema.Aviso;
            gridAlergenos.Rows[i].Cells[2].ToolTipText = string.Join(Environment.NewLine, a.Motivos);
        }

        foreach (var m in resultado.Materias)
        {
            int i = gridMaterias.Rows.Add(m.Codigo, m.Descripcion,
                m.SinDatos ? "⚠ Sin rellenar" : m.TextoContiene ?? "", m.TextoPuede ?? "");
            if (m.SinDatos)
                gridMaterias.Rows[i].DefaultCellStyle.BackColor = Tema.AvisoFondo;
        }

        gridAlergenos.ClearSelection();
        gridMaterias.ClearSelection();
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
