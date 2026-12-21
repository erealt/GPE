using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Acciones inmediatas y correctoras sin hacer de todos los responsables: lo que cada trabajador ve en
// el móvil, pero de todos. Se filtra por responsable y prioridad; para cambiarlos, doble clic abre la ficha.
public class ModuloAccionesPendientes : UserControl
{
    private const int ColumnaNumero = 0;
    private const int ColumnaTipo = 1;
    private const int ColumnaClase = 2;
    private const int ColumnaAccion = 3;
    private const int ColumnaResponsable = 4;
    private const int ColumnaPrioridad = 5;
    private const int ColumnaPlazo = 6;
    private const int ColumnaCreadaPor = 7;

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
    private readonly Button btnImprimir = Tema.BotonSecundario("Imprimir listado", 160);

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
            ColumnCount = 3,
            BackColor = Color.White,
            Margin = new Padding(0, 10, 0, 0),
            Padding = new Padding(15, 0, 10, 0)
        };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        lblContador.Dock = DockStyle.Fill;
        lblContador.ForeColor = Tema.Suave;
        lblContador.TextAlign = ContentAlignment.MiddleLeft;

        var btnActualizar = Tema.BotonSecundario("Actualizar", 120);
        btnActualizar.Height = 34;
        btnActualizar.Anchor = AnchorStyles.Right;
        btnActualizar.Margin = new Padding(0);
        btnActualizar.Click += (s, e) => CargarDatos();

        // Que crezca con el texto: con la pantalla ampliada en Windows un ancho fijo lo corta
        btnImprimir.MinimumSize = new Size(160, 34);
        btnImprimir.Padding = new Padding(12, 0, 12, 0);
        btnImprimir.AutoSize = true;
        btnImprimir.Height = 34;
        btnImprimir.Anchor = AnchorStyles.Right;
        btnImprimir.Margin = new Padding(0, 0, 10, 0);
        btnImprimir.Click += (s, e) => ImprimirListado();

        barra.Controls.Add(lblContador, 0, 0);
        barra.Controls.Add(btnImprimir, 1, 0);
        barra.Controls.Add(btnActualizar, 2, 0);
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
            ("RESPONSABLE", 200), ("PRIORIDAD", Tema.AnchoPrioridad), ("PLAZO", 100),
            ("CREADA POR", 160)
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
        // Una acción de varios responsables cuenta para cada uno
        foreach (var grupo in acciones
                     .SelectMany(a => Responsables(a) is { Count: > 0 } lista
                         ? lista.Cast<string?>() : new string?[] { null })
                     .GroupBy(nombre => nombre, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(g => g.Key == null).ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase))
            cmbResponsable.Items.Add(new OpcionResponsable(grupo.Key, grupo.Count()));

        var mismo = habiaElegido
            ? cmbResponsable.Items.Cast<OpcionResponsable>().FirstOrDefault(o => !o.EsTodos && o.Nombre == elegido)
            : null;
        cmbResponsable.SelectedItem = mismo ?? cmbResponsable.Items[0];
        cmbResponsable.EndUpdate();
        llenandoResponsables = false;
    }

    // Tal como se enseñan: admin y Antonio Raúl ven el nombre completo, y las formas de escribir a la misma
    // persona se juntan en una
    private static List<string> Responsables(AccionPendiente a) =>
        ResponsablesAccion.Separar(a.Responsable).Select(NombresOperario.Responsable)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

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
            + "   —   Doble clic para abrir la ficha y cambiar ahí el responsable o la prioridad.";

        lblVacio.Text = acciones.Count == 0
            ? "No hay ninguna acción pendiente."
            : "No hay acciones que coincidan con los filtros.";
        lblVacio.Visible = visibles.Count == 0;
        grid.Visible = visibles.Count > 0;
        btnImprimir.Enabled = visibles.Count > 0;
    }

    private List<AccionPendiente> Filtradas()
    {
        string texto = txtBuscar.Text.Trim();
        var responsable = cmbResponsable.SelectedItem as OpcionResponsable;
        string prioridad = cmbPrioridad.SelectedItem as string ?? Todas;

        bool Contiene(string? campo) => campo?.Contains(texto, StringComparison.CurrentCultureIgnoreCase) == true;

        return acciones.Where(a =>
                (texto == "" || Contiene(a.NumeroNc) || Contiene(a.Accion) || Contiene(a.Problema) || Contiene(a.CreadaPor))
                && (responsable == null || responsable.EsTodos
                    || (responsable.Nombre == null ? a.Responsable == null : Responsables(a).Contains(responsable.Nombre, StringComparer.OrdinalIgnoreCase)))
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
            a.Responsable == null ? SinResponsable : string.Join(ResponsablesAccion.Separador, Responsables(a)),
            a.Prioridad ?? "—",
            a.Fecha?.ToString("dd/MM/yy") ?? "—",
            a.CreadaPor);

        fila.Cells[ColumnaAccion].ToolTipText = Recortar(a.Accion) + "\n\nProblema: " + Recortar(a.Problema);
        if (a.Responsable == null)
            fila.Cells[ColumnaResponsable].Style.ForeColor = Tema.Suave;
        if (a.Fecha < DateTime.Today)
        {
            fila.Cells[ColumnaPlazo].Style.ForeColor = Tema.Error;
            fila.Cells[ColumnaPlazo].ToolTipText = "Fuera de plazo";
        }
        if (Tema.ColorPrioridad(a.Prioridad) is { } color)
        {
            var estilo = fila.Cells[ColumnaPrioridad].Style;
            estilo.BackColor = estilo.SelectionBackColor = color.Fondo;
            estilo.ForeColor = estilo.SelectionForeColor = color.Texto;
        }
        return fila;
    }

    private static string Recortar(string texto) => texto.Length > 600 ? texto[..600] + "…" : texto;

    private List<AccionPendiente> Elegidas() =>
        grid.SelectedRows.Cast<DataGridViewRow>().Select(f => f.Tag).OfType<AccionPendiente>().ToList();

    // PDF con las que se ven en la tabla (mismos filtros y mismo orden), para guardarlo e imprimirlo
    private void ImprimirListado()
    {
        var visibles = grid.Rows.Cast<DataGridViewRow>().Select(f => f.Tag).OfType<AccionPendiente>().ToList();
        if (visibles.Count == 0) return;

        var responsable = cmbResponsable.SelectedItem as OpcionResponsable;
        bool deTodos = responsable == null || responsable.EsTodos;
        string titulo = "Acciones pendientes"
            + (deTodos ? "" : responsable!.Nombre == null ? " sin responsable" : " de " + responsable.Nombre);

        var filtros = new List<string>();
        if (cmbPrioridad.SelectedIndex > 0) filtros.Add("Prioridad: " + cmbPrioridad.SelectedItem);
        if (txtBuscar.Text.Trim() != "") filtros.Add($"Búsqueda: «{txtBuscar.Text.Trim()}»");

        byte[] pdf = ListadoAccionesPdf.Crear(titulo,
            filtros.Count == 0 ? null : string.Join("  ·  ", filtros),
            visibles,
            deTodos ? a => a.Responsable == null ? SinResponsable : string.Join(ResponsablesAccion.Separador, Responsables(a)) : null);

        string nombre = $"{titulo} {DateTime.Today:dd-MM-yyyy}.pdf";
        using var dialogo = new SaveFileDialog
        {
            Title = "Guardar el listado en PDF",
            Filter = "PDF (*.pdf)|*.pdf",
            FileName = string.Join("-", nombre.Split(Path.GetInvalidFileNameChars())),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is string perfil
                && Directory.Exists(Path.Combine(perfil, "Downloads")) ? Path.Combine(perfil, "Downloads") : "",
            OverwritePrompt = true
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            File.WriteAllBytes(dialogo.FileName, pdf);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Mensajes.Informacion(this, "No se ha guardado",
                "No se pudo guardar el PDF. Si ya está abierto con ese nombre, ciérralo y vuelve a probar.\n\n" + ex.Message);
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialogo.FileName) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Sin programa para abrir PDF: ya está guardado, no pasa nada
        }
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
