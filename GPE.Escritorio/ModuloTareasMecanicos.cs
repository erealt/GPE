using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Tareas de los mecánicos: ponerlas (les salen en el móvil) y revisar las que marcan hechas. Doble clic abre la tarea.
public class ModuloTareasMecanicos : UserControl
{
    private const int ColumnaTarea = 0;
    private const int ColumnaMaquina = 1;
    private const int ColumnaDescripcion = 2;
    private const int ColumnaPlazo = 3;
    private const int ColumnaHechaPor = 4;
    private const int ColumnaEstado = 5;

    private const string SinTerminar = "Sin terminar";
    private const string PorRevisar = "Por revisar";
    private const string Pendientes = "Pendientes";
    private const string Hechas = "Hechas";
    private const string Todas = "Todas";

    private readonly TareaMecanicoServicio servicio = new();
    private List<TareaMecanico> tareas = new();

    private readonly TextBox txtBuscar = new();
    private readonly ComboBox cmbVer = new();
    private readonly Label lblContador = new();
    private readonly DataGridView grid = new();
    private readonly Label lblVacio = new();

    public ModuloTareasMecanicos()
    {
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => CargarDatos();
        // Al volver a la pantalla, se vuelve a leer: puede que las hayan marcado hechas desde el móvil
        VisibleChanged += (s, e) => { if (Visible && IsHandleCreated) CargarDatos(); };
    }

    private Panel CrearContenido()
    {
        var contenido = new Panel { Dock = DockStyle.Fill, Padding = new Padding(40, 30, 40, 20) };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 95));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(CrearCabecera(), 0, 0);
        layout.Controls.Add(CrearFiltros(), 0, 1);
        layout.Controls.Add(CrearBarra(), 0, 2);
        layout.Controls.Add(CrearZonaTabla(), 0, 3);

        contenido.Controls.Add(layout);
        return contenido;
    }

    private Control CrearCabecera()
    {
        var cabecera = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titulos = new Panel { Dock = DockStyle.Fill };
        var lblSubtitulo = new Label
        {
            Text = "Les salen en el móvil a los mecánicos; cuando marcan una hecha, se revisa aquí.",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Tema.Suave
        };
        var lblTitulo = new Label
        {
            Text = "Tareas de mecánicos",
            Dock = DockStyle.Top,
            Height = 50,
            Font = Tema.FuenteTitulo,
            ForeColor = Tema.Texto
        };
        titulos.Controls.Add(lblSubtitulo);
        titulos.Controls.Add(lblTitulo);

        var btnNueva = Tema.BotonPrincipal("+ Nueva tarea", 160);
        btnNueva.Anchor = AnchorStyles.Right;
        btnNueva.Click += (s, e) => Abrir(null);

        cabecera.Controls.Add(titulos, 0, 0);
        cabecera.Controls.Add(btnNueva, 1, 0);
        return cabecera;
    }

    private Control CrearFiltros()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(15, 8, 15, 0)
        };

        txtBuscar.Width = 260;
        txtBuscar.PlaceholderText = "Tarea, máquina, mecánico...";

        cmbVer.Width = 180;
        cmbVer.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbVer.Items.AddRange(new object[] { SinTerminar, PorRevisar, Pendientes, Hechas, Todas });
        cmbVer.SelectedIndex = 0;

        panel.Controls.Add(Componentes.CampoFiltro("Buscar", txtBuscar));
        panel.Controls.Add(Componentes.CampoFiltro("Ver", cmbVer));

        txtBuscar.TextChanged += (s, e) => AplicarFiltros();
        cmbVer.SelectedIndexChanged += (s, e) => AplicarFiltros();
        return panel;
    }

    private Control CrearBarra()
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
        lblContador.ForeColor = Tema.Suave;
        lblContador.TextAlign = ContentAlignment.MiddleLeft;

        var btnActualizar = Tema.BotonSecundario("Actualizar", 120);
        btnActualizar.Height = 34;
        btnActualizar.Anchor = AnchorStyles.Right;
        btnActualizar.Margin = new Padding(0);
        btnActualizar.Click += (s, e) => CargarDatos();

        barra.Controls.Add(lblContador, 0, 0);
        barra.Controls.Add(btnActualizar, 1, 0);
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

        grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is TareaMecanico t) Abrir(t.Id);
        };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow?.Tag is not TareaMecanico t) return;
            e.Handled = true;
            Abrir(t.Id);
        };
        grid.CellPainting += PintarEstado;
        grid.SortCompare += CompararPlazo;

        grid.ColumnHeadersHeight = 45;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        grid.DefaultCellStyle.Padding = new Padding(10, 0, 0, 0);

        // La tarea y la descripción se reparten el ancho que sobra
        (string Nombre, int Ancho)[] columnas =
        {
            ("TAREA", 0), ("MÁQUINA", 150), ("DESCRIPCIÓN", 0),
            ("FECHA LÍMITE", 120), ("HECHA POR", 160), ("ESTADO", 135)
        };
        foreach (var (nombre, ancho) in columnas)
        {
            int i = grid.Columns.Add(nombre, nombre);
            if (ancho == 0) continue;
            grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            grid.Columns[i].Width = ancho;
        }
        grid.Columns[ColumnaTarea].MinimumWidth = 200;
        grid.Columns[ColumnaTarea].DefaultCellStyle.Font = Tema.FuenteNegrita;
        grid.Columns[ColumnaDescripcion].MinimumWidth = 200;

        return grid;
    }

    private static (string Texto, Color Fondo, Color Color) Estado(TareaMecanico t) =>
        t.PorRevisar ? (PorRevisar, Tema.AvisoFondo, Tema.Aviso)
        : t.Revisada ? ("Hecha", Tema.FaseHecha.Fondo, Tema.FaseHecha.Texto)
        : t.MotivoDevolucion != null ? ("Devuelta", Tema.FondoError, Tema.Error)
        : ("Pendiente", Tema.AcentoSuave, Tema.Acento);

    private void PintarEstado(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != ColumnaEstado || grid.Rows[e.RowIndex].Tag is not TareaMecanico t) return;
        var (texto, fondo, color) = Estado(t);
        Componentes.PintarEtiqueta(e, texto, fondo, color);
    }

    // La fecha límite se ordena por la fecha, no por el texto
    private void CompararPlazo(object? sender, DataGridViewSortCompareEventArgs e)
    {
        if (e.Column.Index != ColumnaPlazo
            || grid.Rows[e.RowIndex1].Tag is not TareaMecanico a || grid.Rows[e.RowIndex2].Tag is not TareaMecanico b)
            return;
        int resultado = (a.FechaLimite ?? DateTime.MaxValue).CompareTo(b.FechaLimite ?? DateTime.MaxValue);
        e.SortResult = resultado != 0 ? resultado : a.Id.CompareTo(b.Id);
        e.Handled = true;
    }

    private void CargarDatos()
    {
        try
        {
            tareas = servicio.ObtenerTodas();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron cargar las tareas de la base de datos.", ex);
            return;
        }
        AplicarFiltros();
    }

    private void AplicarFiltros()
    {
        string texto = txtBuscar.Text.Trim();
        string ver = cmbVer.SelectedItem as string ?? SinTerminar;
        bool Contiene(string? campo) => campo?.Contains(texto, StringComparison.CurrentCultureIgnoreCase) == true;

        var visibles = tareas.Where(t =>
                (texto == "" || Contiene(t.Tarea) || Contiene(t.Descripcion) || Contiene(t.Maquina) || Contiene(t.HechaPor))
                && ver switch
                {
                    SinTerminar => !t.Revisada,
                    PorRevisar => t.PorRevisar,
                    Pendientes => t.Pendiente,
                    Hechas => t.Revisada,
                    _ => true
                })
            .ToList();

        grid.Rows.Clear();
        grid.Rows.AddRange(visibles.Select(CrearFila).ToArray());
        if (grid.SortedColumn != null && grid.SortOrder != SortOrder.None)
            grid.Sort(grid.SortedColumn, grid.SortOrder == SortOrder.Ascending
                ? System.ComponentModel.ListSortDirection.Ascending
                : System.ComponentModel.ListSortDirection.Descending);
        grid.ClearSelection();

        int revisar = tareas.Count(t => t.PorRevisar);
        int fueraDePlazo = visibles.Count(t => t.FueraDePlazo);
        lblContador.Text = $"{visibles.Count} {(visibles.Count == 1 ? "tarea" : "tareas")}"
            + (revisar > 0 ? $"  ·  {revisar} por revisar" : "")
            + (fueraDePlazo > 0 ? $"  ·  {fueraDePlazo} fuera de plazo" : "")
            + "   —   Doble clic para abrirla.";

        lblVacio.Text = tareas.Count == 0
            ? "Todavía no hay ninguna tarea. Pulsa «+ Nueva tarea»."
            : "No hay tareas con estos filtros.";
        lblVacio.Visible = visibles.Count == 0;
        grid.Visible = visibles.Count > 0;
    }

    private DataGridViewRow CrearFila(TareaMecanico t)
    {
        var fila = new DataGridViewRow { Tag = t };
        fila.CreateCells(grid,
            t.Tarea,
            t.Maquina ?? "—",
            t.Descripcion?.Split('\n')[0].Trim() ?? "",
            t.FechaLimite?.ToString("dd/MM/yy") ?? "—",
            t.HechaPor ?? "—",
            Estado(t).Texto);

        fila.Cells[ColumnaDescripcion].ToolTipText = t.Descripcion ?? "";
        if (t.MotivoDevolucion != null && t.Pendiente)
            fila.Cells[ColumnaEstado].ToolTipText = "No estaba hecha: " + t.MotivoDevolucion;
        if (t.FueraDePlazo)
        {
            fila.Cells[ColumnaPlazo].Style.ForeColor = fila.Cells[ColumnaPlazo].Style.SelectionForeColor = Tema.Error;
            fila.Cells[ColumnaPlazo].ToolTipText = "Fuera de plazo";
        }
        return fila;
    }

    // id null: tarea nueva
    public void Abrir(int? id)
    {
        TareaMecanico? tarea = null;
        List<string> maquinas;
        try
        {
            if (id != null && (tarea = servicio.Obtener(id.Value)) == null)
            {
                Mensajes.Informacion(this, "Tarea no encontrada", "Esta tarea ya no existe: puede que otro usuario la haya borrado.");
                CargarDatos();
                return;
            }
            maquinas = servicio.ObtenerMaquinas();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo abrir la tarea.", ex);
            return;
        }

        using (var formulario = new FormTareaMecanico(tarea, maquinas))
            formulario.ShowDialog(this);
        CargarDatos();
    }
}
