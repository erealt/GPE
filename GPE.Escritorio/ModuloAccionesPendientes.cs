using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Acciones inmediatas y correctoras sin hacer de todos los responsables: lo que cada trabajador ve en
// el móvil, pero de todos. Se filtra por responsable y se les puede cambiar el responsable.
public class ModuloAccionesPendientes : UserControl
{
    private const int ColumnaNumero = 0;
    private const int ColumnaTipo = 1;
    private const int ColumnaClase = 2;
    private const int ColumnaAccion = 3;
    private const int ColumnaResponsable = 4;
    private const int ColumnaPrioridad = 5;
    private const int ColumnaPlazo = 6;

    private const string Todos = "Todos";
    private const string SinResponsable = "(sin responsable)";
    private const string Todas = "Todas";
    private const string SinPrioridad = "(sin prioridad)";

    private readonly AccionPendienteServicio servicio = new();
    private readonly NoConformidadServicio servicioNc = new();
    private List<AccionPendiente> acciones = new();
    private bool llenandoResponsables;

    private readonly TextBox txtBuscar = new();
    private readonly ComboBox cmbResponsable = new();
    private readonly ComboBox cmbPrioridad = new();
    private readonly Label lblContador = new();
    private readonly DataGridView grid = new();
    private readonly Label lblVacio = new();
    private readonly Button btnCambiar = Tema.BotonPrincipal("Cambiar responsable", 210);

    public ModuloAccionesPendientes()
    {
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => CargarDatos();
        // Al volver a la pantalla, se vuelve a leer: puede que las hayan marcado hechas desde el móvil
        VisibleChanged += (s, e) => { if (Visible && IsHandleCreated) CargarDatos(); };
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

        layout.Controls.Add(CrearCabecera(), 0, 0);
        layout.Controls.Add(CrearFiltros(), 0, 1);
        layout.Controls.Add(CrearBarra(), 0, 2);
        layout.Controls.Add(CrearZonaTabla(), 0, 3);

        contenido.Controls.Add(layout);
        return contenido;
    }

    private Control CrearCabecera()
    {
        var cabecera = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));

        var titulos = new Panel { Dock = DockStyle.Fill };
        var lblSubtitulo = new Label
        {
            Text = "Acciones inmediatas y correctoras sin hacer, de todos los responsables (las que les salen en el móvil).",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Tema.Suave
        };
        var lblTitulo = new Label
        {
            Text = "Acciones pendientes",
            Dock = DockStyle.Top,
            Height = 50,
            Font = Tema.FuenteTitulo,
            ForeColor = Tema.Texto
        };
        titulos.Controls.Add(lblSubtitulo);
        titulos.Controls.Add(lblTitulo);

        btnCambiar.Height = 46;
        btnCambiar.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnCambiar.Margin = new Padding(0, 10, 0, 0);
        btnCambiar.Enabled = false;
        btnCambiar.Click += (s, e) => CambiarResponsable();

        cabecera.Controls.Add(titulos, 0, 0);
        cabecera.Controls.Add(btnCambiar, 1, 0);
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
        txtBuscar.PlaceholderText = "Nº, acción, problema...";

        cmbResponsable.Width = 280;
        cmbResponsable.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbResponsable.MaxDropDownItems = 20;

        panel.Controls.Add(Componentes.CampoFiltro("Buscar", txtBuscar));
        panel.Controls.Add(Componentes.CampoFiltro("Responsable", cmbResponsable));

        cmbPrioridad.Width = 160;
        cmbPrioridad.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbPrioridad.Items.Add(Todas);
        cmbPrioridad.Items.AddRange(PrioridadAccion.Todas);
        cmbPrioridad.Items.Add(SinPrioridad);
        cmbPrioridad.SelectedIndex = 0;
        panel.Controls.Add(Componentes.CampoFiltro("Prioridad", cmbPrioridad));

        txtBuscar.TextChanged += (s, e) => AplicarFiltros();
        cmbPrioridad.SelectedIndexChanged += (s, e) => AplicarFiltros();
        cmbResponsable.SelectedIndexChanged += (s, e) => { if (!llenandoResponsables) AplicarFiltros(); };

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
        // Se pueden elegir varias (Ctrl o Mayús) para cambiarles el responsable de una vez
        grid.MultiSelect = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ShowCellToolTips = true;

        grid.SelectionChanged += (s, e) => btnCambiar.Enabled = Elegidas().Count > 0;
        grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is AccionPendiente a)
                AbrirFicha(a.NoConformidadId);
        };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow?.Tag is not AccionPendiente a) return;
            e.Handled = true;
            AbrirFicha(a.NoConformidadId);
        };
        grid.CellPainting += PintarEtiquetas;
        grid.SortCompare += CompararParaOrdenar;

        grid.ColumnHeadersHeight = 45;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        grid.DefaultCellStyle.Padding = new Padding(10, 0, 0, 0);

        // La acción se queda con el ancho que sobra
        (string Nombre, int Ancho)[] columnas =
        {
            ("Nº", 80), ("TIPO", 115), ("CLASE", 110), ("ACCIÓN", 0),
            ("RESPONSABLE", 200), ("PRIORIDAD", 105), ("PLAZO", 100)
        };
        foreach (var (nombre, ancho) in columnas)
        {
            int i = grid.Columns.Add(nombre, nombre);
            if (ancho == 0) continue;
            grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            grid.Columns[i].Width = ancho;
        }

        grid.Columns[ColumnaNumero].DefaultCellStyle.ForeColor = Tema.Acento;
        grid.Columns[ColumnaNumero].DefaultCellStyle.Font = Tema.FuenteNegrita;
        grid.Columns[ColumnaAccion].MinimumWidth = 200;
        grid.Columns[ColumnaAccion].DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.Columns[ColumnaResponsable].DefaultCellStyle.Font = Tema.FuenteNegrita;

        return grid;
    }

    private void PintarEtiquetas(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.Graphics == null) return;
        if (grid.Rows[e.RowIndex].Tag is not AccionPendiente a) return;

        if (e.ColumnIndex == ColumnaTipo)
        {
            var (fondo, texto) = Tema.ColorTipoRegistro(a.TipoRegistro);
            Componentes.PintarEtiqueta(e, a.TipoRegistro, fondo, texto);
        }
    }

    // Plazo y prioridad se ordenan por el dato de verdad, no por cómo se ven
    private void CompararParaOrdenar(object? sender, DataGridViewSortCompareEventArgs e)
    {
        if (grid.Rows[e.RowIndex1].Tag is not AccionPendiente a || grid.Rows[e.RowIndex2].Tag is not AccionPendiente b)
            return;

        int? resultado = e.Column.Index switch
        {
            ColumnaPlazo => (a.Fecha ?? DateTime.MaxValue).CompareTo(b.Fecha ?? DateTime.MaxValue),
            ColumnaPrioridad => PrioridadAccion.Orden(a.Prioridad).CompareTo(PrioridadAccion.Orden(b.Prioridad)),
            _ => null
        };
        if (resultado == null) return;

        e.SortResult = resultado.Value != 0 ? resultado.Value : a.Id.CompareTo(b.Id);
        e.Handled = true;
    }

    // Datos y filtros

    private void CargarDatos()
    {
        try
        {
            acciones = servicio.ObtenerTodas();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron cargar las acciones pendientes de la base de datos.", ex);
            return;
        }

        LlenarResponsables();
        AplicarFiltros();
    }

    // Los responsables que tienen alguna pendiente, con cuántas; se mantiene el elegido si sigue saliendo
    private void LlenarResponsables()
    {
        string? elegido = (cmbResponsable.SelectedItem as OpcionResponsable)?.Nombre;
        bool habiaElegido = cmbResponsable.SelectedIndex > 0;

        llenandoResponsables = true;
        cmbResponsable.BeginUpdate();
        cmbResponsable.Items.Clear();
        cmbResponsable.Items.Add(new OpcionResponsable(Todos, acciones.Count, EsTodos: true));
        foreach (var grupo in acciones.GroupBy(a => a.Responsable)
                     .OrderBy(g => g.Key == null).ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase))
            cmbResponsable.Items.Add(new OpcionResponsable(grupo.Key, grupo.Count()));

        var mismo = habiaElegido
            ? cmbResponsable.Items.Cast<OpcionResponsable>().FirstOrDefault(o => !o.EsTodos && o.Nombre == elegido)
            : null;
        cmbResponsable.SelectedItem = mismo ?? cmbResponsable.Items[0];
        cmbResponsable.EndUpdate();
        llenandoResponsables = false;
    }

    // Nombre null: las que no tienen responsable
    private record OpcionResponsable(string? Nombre, int Cuantas, bool EsTodos = false)
    {
        public override string ToString() => $"{(EsTodos ? Todos : Nombre ?? SinResponsable)} ({Cuantas})";
    }

    private void AplicarFiltros()
    {
        var elegidas = Elegidas().Select(a => a.Id).ToHashSet();
        var visibles = Filtradas();

        grid.Rows.Clear();
        grid.Rows.AddRange(visibles.Select(CrearFila).ToArray());
        if (grid.SortedColumn != null && grid.SortOrder != SortOrder.None)
            grid.Sort(grid.SortedColumn, grid.SortOrder == SortOrder.Ascending
                ? System.ComponentModel.ListSortDirection.Ascending
                : System.ComponentModel.ListSortDirection.Descending);
        grid.ClearSelection();
        // Las que estaban elegidas lo siguen estando
        foreach (DataGridViewRow fila in grid.Rows)
            if (fila.Tag is AccionPendiente a && elegidas.Contains(a.Id)) fila.Selected = true;

        int fueraDePlazo = visibles.Count(a => a.Fecha < DateTime.Today);
        lblContador.Text = $"{visibles.Count} {(visibles.Count == 1 ? "acción pendiente" : "acciones pendientes")}"
            + (fueraDePlazo > 0 ? $"  ·  {fueraDePlazo} fuera de plazo" : "")
            + "   —   Doble clic para abrir la ficha. Para cambiar varias a la vez, elígelas con Ctrl o Mayús.";

        lblVacio.Text = acciones.Count == 0
            ? "No hay ninguna acción pendiente."
            : "No hay acciones que coincidan con los filtros.";
        lblVacio.Visible = visibles.Count == 0;
        grid.Visible = visibles.Count > 0;
        btnCambiar.Enabled = Elegidas().Count > 0;
    }

    private List<AccionPendiente> Filtradas()
    {
        string texto = txtBuscar.Text.Trim();
        var responsable = cmbResponsable.SelectedItem as OpcionResponsable;
        string prioridad = cmbPrioridad.SelectedItem as string ?? Todas;

        bool Contiene(string? campo) => campo?.Contains(texto, StringComparison.CurrentCultureIgnoreCase) == true;

        return acciones.Where(a =>
                (texto == "" || Contiene(a.NumeroNc) || Contiene(a.Accion) || Contiene(a.Problema))
                && (responsable == null || responsable.EsTodos || a.Responsable == responsable.Nombre)
                && (prioridad == Todas || a.Prioridad == (prioridad == SinPrioridad ? null : prioridad)))
            .ToList();
    }

    private DataGridViewRow CrearFila(AccionPendiente a)
    {
        var fila = new DataGridViewRow { Tag = a };
        fila.CreateCells(grid,
            a.NumeroNc ?? "—",
            a.TipoRegistro,
            a.Clase == ClaseAccion.Inmediata ? "Inmediata" : "Correctora",
            a.Accion.Split('\n')[0].Trim(),
            a.Responsable ?? SinResponsable,
            a.Prioridad ?? "—",
            a.Fecha?.ToString("dd/MM/yy") ?? "—");

        fila.Cells[ColumnaAccion].ToolTipText = Recortar(a.Accion) + "\n\nProblema: " + Recortar(a.Problema);
        if (a.Responsable == null)
            fila.Cells[ColumnaResponsable].Style.ForeColor = Tema.Suave;
        if (a.Fecha < DateTime.Today)
        {
            fila.Cells[ColumnaPlazo].Style.ForeColor = Tema.Error;
            fila.Cells[ColumnaPlazo].ToolTipText = "Fuera de plazo";
        }
        if (a.Prioridad == PrioridadAccion.Alta)
            fila.Cells[ColumnaPrioridad].Style.ForeColor = Tema.Error;
        return fila;
    }

    private static string Recortar(string texto) => texto.Length > 600 ? texto[..600] + "…" : texto;

    private List<AccionPendiente> Elegidas() =>
        grid.SelectedRows.Cast<DataGridViewRow>().Select(f => f.Tag).OfType<AccionPendiente>().ToList();

    // Cambiar responsable

    private void CambiarResponsable()
    {
        var elegidas = Elegidas();
        if (elegidas.Count == 0) return;

        List<string> personas;
        try
        {
            personas = (servicioNc.ObtenerListas().GetValueOrDefault(ListaCalidad.Persona) ?? new())
                .Select(o => o.Valor).ToList();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar la lista de responsables.", ex);
            return;
        }
        if (personas.Count == 0)
        {
            Mensajes.Informacion(this, "Sin responsables", "La lista de responsables (PERSONA) está vacía.");
            return;
        }

        // Si todas son del mismo, se marca en la lista
        string? actual = elegidas.Select(a => a.Responsable).Distinct().Count() == 1 ? elegidas[0].Responsable : null;
        string titulo = elegidas.Count == 1
            ? "Nuevo responsable de la acción"
            : $"Nuevo responsable de las {elegidas.Count} acciones elegidas";

        var panel = new ElegirOpcion(titulo, personas.Select(p => (p, p, true)).ToList(), actual);
        var donde = btnCambiar.PointToScreen(new Point(0, btnCambiar.Height + 4));
        panel.Abrir(this, donde, () =>
        {
            if (panel.Elegida is not { } nuevo || nuevo == actual) return;
            BeginInvoke(() => Guardar(elegidas, nuevo));
        });
    }

    private void Guardar(List<AccionPendiente> elegidas, string nuevo)
    {
        int cambiadas;
        try
        {
            cambiadas = servicio.CambiarResponsable(elegidas.Select(a => a.Id).ToList(), nuevo);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cambiar el responsable.", ex);
            return;
        }

        int yaEran = elegidas.Count(a => a.Responsable == nuevo);
        int perdidas = elegidas.Count - yaEran - cambiadas;
        if (perdidas > 0)
            Mensajes.Informacion(this, "Algunas no se han cambiado",
                $"{perdidas} {(perdidas == 1 ? "acción ya no estaba pendiente" : "acciones ya no estaban pendientes")}: "
                + "puede que las hayan hecho o cerrado mientras tanto. Se ha actualizado la lista.");

        CargarDatos();
    }

    // Abre la ficha completa (la misma que en "No conformidades"); al volver, se recarga la lista
    private void AbrirFicha(int noConformidadId)
    {
        NoConformidad? nc;
        try
        {
            nc = servicioNc.ObtenerRegistro(noConformidadId);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar el registro.", ex);
            return;
        }
        if (nc == null)
        {
            Mensajes.Informacion(this, "Registro no encontrado", "Este registro ya no existe: puede que otro usuario lo haya borrado.");
            CargarDatos();
            return;
        }

        using (var formulario = new FormNoConformidad(nc))
            formulario.ShowDialog(this);
        CargarDatos();
    }
}
