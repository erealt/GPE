using GPE.Datos;
using GPE.Logica;
using System.Globalization;

namespace GPE.Escritorio;

// Acciones o seguimientos de la ficha de calidad. Los seguimientos no tienen "hecha" y la fecha es obligatoria.
public class TablaAcciones : TableLayoutPanel
{
    private const int ColHecha = 0, ColAccion = 1, ColFecha = 2, ColResponsable = 3, ColPrioridad = 4, ColObservaciones = 5, ColQuitar = 6;
    private static readonly string[] FormatosFecha = { "d/M/yyyy", "d/M/yy", "d-M-yyyy", "d-M-yy" };

    private readonly string clase;
    private bool EsSeguimiento => clase == ClaseAccion.Seguimiento;
    private readonly DataGridView grid = new();
    // Uno o varios (02/12), separados por ", ": se eligen en un panel al pulsar la celda
    private readonly DataGridViewTextBoxColumn colResponsable = new();
    private readonly List<string> personas;
    private readonly DataGridViewComboBoxColumn colPrioridad = new();
    private readonly Label lblVacia = new();
    private readonly Label lblError = CamposFormulario.EtiquetaError();
    private readonly Button btnAnadir;
    private bool cargando;

    // Calendario que se despliega bajo la celda de la fecha
    private readonly MonthCalendar calendario = new() { MaxSelectionCount = 1 };
    private readonly ToolStripDropDown desplegableFecha = new() { Padding = Padding.Empty };
    private int filaCalendario = -1;

    // El usuario ha cambiado algo (para el aviso de cambios sin guardar)
    public event EventHandler? Cambiado;

    public TablaAcciones(string clase, IEnumerable<string> personas, string textoVacia)
    {
        this.clase = clase;
        this.personas = personas.ToList();

        Dock = DockStyle.Fill;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ColumnCount = 1;
        Margin = new Padding(0);
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        ConfigurarGrid();
        ConfigurarCalendario();

        lblVacia.Text = textoVacia;
        lblVacia.AutoSize = true;
        lblVacia.ForeColor = Tema.Suave;
        lblVacia.Margin = new Padding(6, 10, 0, 0);

        btnAnadir = Tema.BotonSecundario(EsSeguimiento ? "+ Añadir seguimiento" : "+ Añadir acción", 210);
        btnAnadir.Margin = new Padding(0, 10, 0, 0);
        btnAnadir.Click += (s, e) => AnadirFila();

        Controls.Add(grid);
        Controls.Add(lblVacia);
        Controls.Add(lblError);
        Controls.Add(btnAnadir);
        AjustarAlto();
    }

    // Solo consulta: no se puede escribir, añadir ni quitar filas
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(
        System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool SoloLectura
    {
        get => grid.ReadOnly;
        set
        {
            grid.ReadOnly = value;
            grid.Columns[ColQuitar].Visible = !value;
            btnAnadir.Visible = !value;
        }
    }

    private void ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid);
        grid.DefaultCellStyle.Padding = new Padding(6, 6, 6, 12);   // sitio para el hueco entre filas
        grid.Dock = DockStyle.Top;
        grid.ScrollBars = ScrollBars.None;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        grid.ShowCellErrors = true;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        // Los textos largos se leen enteros: la fila crece con ellos
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
        grid.RowTemplate.MinimumHeight = 40;

        grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            HeaderText = "HECHA",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 70,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        grid.Columns[ColHecha].Visible = !EsSeguimiento;
        grid.Columns.Add(ColumnaTexto(EsSeguimiento ? "COMPROBACIÓN" : "ACCIÓN", 40, 1000));
        grid.Columns.Add(ColumnaTexto("FECHA", 13, 10));

        colResponsable.HeaderText = "RESPONSABLES";
        colResponsable.FillWeight = 18;
        colResponsable.ReadOnly = true;
        colResponsable.SortMode = DataGridViewColumnSortMode.NotSortable;
        colResponsable.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        colResponsable.ToolTipText = "Pulsa para elegir uno o varios";
        grid.Columns.Add(colResponsable);

        // Solo en inmediatas y correctoras. Fija: no se puede dejar un valor que no sea de la lista.
        colPrioridad.HeaderText = "PRIORIDAD";
        colPrioridad.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
        colPrioridad.Width = Tema.AnchoPrioridad;
        colPrioridad.FlatStyle = FlatStyle.Flat;
        colPrioridad.DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing;
        colPrioridad.SortMode = DataGridViewColumnSortMode.NotSortable;
        colPrioridad.Items.Add("");   // sin prioridad
        colPrioridad.Items.AddRange(PrioridadAccion.Todas);
        colPrioridad.Visible = !EsSeguimiento;
        grid.Columns.Add(colPrioridad);

        grid.Columns.Add(ColumnaTexto("OBSERVACIONES", 29, 1000));
        grid.Columns.Add(new DataGridViewLinkColumn
        {
            HeaderText = "",
            Text = "Quitar",
            UseColumnTextForLinkValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 75,
            LinkColor = Tema.Error,
            ActiveLinkColor = Tema.Error,
            VisitedLinkColor = Tema.Error,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });

        foreach (int col in new[] { ColAccion, ColObservaciones })
            grid.Columns[col].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.Columns[ColFecha].DefaultCellStyle.NullValue = "";

        // Prioridad de un vistazo: la celda, del color de su prioridad
        grid.CellFormatting += (s, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != ColPrioridad || e.CellStyle == null) return;
            if (Tema.ColorPrioridad(e.Value as string) is not { } color)
            {
                e.CellStyle.Font = Tema.Fuente;
                return;
            }
            e.CellStyle.BackColor = e.CellStyle.SelectionBackColor = color.Fondo;
            e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = color.Texto;
            e.CellStyle.Font = Tema.FuenteNegrita;
        };

        // La casilla y la prioridad cuentan en cuanto se eligen, sin tener que salir de la celda
        grid.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell?.ColumnIndex is ColHecha or ColPrioridad)
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValueChanged += (s, e) =>
        {
            if (e.RowIndex < 0 || cargando) return;
            grid.Rows[e.RowIndex].Cells[e.ColumnIndex].ErrorText = "";
            // Al poner la prioridad, la fecha pasa a ser su plazo (PrioridadAccion.Plazo)
            if (e.ColumnIndex == ColPrioridad
                && PrioridadAccion.Plazo(grid.Rows[e.RowIndex].Cells[ColPrioridad].Value as string, DateTime.Today) is DateTime plazo)
                grid.Rows[e.RowIndex].Cells[ColFecha].Value = plazo.ToString("dd/MM/yyyy");
            AvisarCambio();
        };
        grid.CellEndEdit += (s, e) => FormatearFecha(e.RowIndex, e.ColumnIndex);
        grid.CellClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == ColFecha) AbrirCalendario(e.RowIndex);
            if (e.RowIndex >= 0 && e.ColumnIndex == ColResponsable) ElegirResponsables(e.RowIndex);
        };
        // Desde el teclado, como en los desplegables: F4 o Alt+↓
        grid.EditingControlShowing += (s, e) =>
        {
            e.Control.KeyDown -= TeclaCalendario;
            if (grid.CurrentCell?.ColumnIndex == ColFecha) e.Control.KeyDown += TeclaCalendario;
            if (e.Control is ComboBox lista)
            {
                // Sin esto, la lista abierta saldría entera del color de la prioridad que ya tiene
                lista.BackColor = Color.White;
                lista.ForeColor = Tema.Texto;
                lista.DrawMode = DrawMode.OwnerDrawFixed;
                lista.DrawItem -= PintarPrioridad;
                lista.DrawItem += PintarPrioridad;
            }
        };
        // Los responsables no se escriben: Intro, espacio o F4 abren el panel para elegirlos
        grid.KeyDown += (s, e) =>
        {
            if (grid.CurrentCell is not { ColumnIndex: ColResponsable } celda) return;
            if (e.KeyCode is Keys.Enter or Keys.Space or Keys.F4 || (e.Alt && e.KeyCode == Keys.Down))
            {
                e.Handled = true;
                ElegirResponsables(celda.RowIndex);
            }
        };
        grid.CellContentClick += (s, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != ColQuitar) return;
            grid.Rows.RemoveAt(e.RowIndex);
            AjustarAlto();
            AvisarCambio();
        };
        grid.RowHeightChanged += (s, e) => AjustarAlto();
        // Un valor que no esté en la lista (prioridad) no debe sacar el cuadro de error de Windows
        grid.DataError += (s, e) => e.ThrowException = false;
    }

    // Cada opción de la lista, de su color; la que se está señalando lleva un recuadro
    private static void PintarPrioridad(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ComboBox lista) return;
        string texto = e.Index < 0 ? "" : lista.Items[e.Index]?.ToString() ?? "";
        var (fondo, letra) = Tema.ColorPrioridad(texto) ?? (Color.White, Tema.Texto);
        using (var brocha = new SolidBrush(fondo))
            e.Graphics.FillRectangle(brocha, e.Bounds);
        TextRenderer.DrawText(e.Graphics, texto, Tema.FuenteNegrita, e.Bounds, letra,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if ((e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0)
        {
            using var lapiz = new Pen(Tema.Texto, 2);
            e.Graphics.DrawRectangle(lapiz, e.Bounds.X + 1, e.Bounds.Y + 1, e.Bounds.Width - 2, e.Bounds.Height - 2);
        }
    }

    private void ElegirResponsables(int fila)
    {
        if (SoloLectura || fila < 0 || fila >= grid.Rows.Count) return;
        grid.EndEdit();

        var celda = grid.Rows[fila].Cells[ColResponsable];
        var actuales = ResponsablesAccion.Separar(celda.Value as string);
        // Los que ya no están en la lista se quedan, para no perderlos
        var nombres = personas.ToList();
        nombres.InsertRange(0, actuales.Where(a => !nombres.Contains(a, StringComparer.OrdinalIgnoreCase)));

        var panel = new ElegirVarios("Responsables de la acción", nombres, actuales);
        var rect = grid.GetCellDisplayRectangle(ColResponsable, fila, false);
        panel.Abrir(grid, grid.PointToScreen(new Point(rect.Left, rect.Bottom)), () =>
        {
            if (panel.Elegidas == null || fila >= grid.Rows.Count) return;
            string nuevos = ResponsablesAccion.Unir(panel.Elegidas) ?? "";
            if (nuevos != (celda.Value as string ?? "")) celda.Value = nuevos;   // CellValueChanged avisa del cambio
        });
    }

    private static DataGridViewTextBoxColumn ColumnaTexto(string titulo, float peso, int maximo) => new()
    {
        HeaderText = titulo,
        FillWeight = peso,
        MaxInputLength = maximo,
        SortMode = DataGridViewColumnSortMode.NotSortable
    };

    // Calendario de la fecha: se elige con un clic, pero se puede seguir escribiendo o dejar vacía

    private void ConfigurarCalendario()
    {
        desplegableFecha.Items.Add(new ToolStripControlHost(calendario) { Margin = Padding.Empty, Padding = Padding.Empty });
        calendario.DateSelected += (s, e) => PonerFechaElegida(e.Start);
        calendario.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) PonerFechaElegida(calendario.SelectionStart);
        };
    }

    private void TeclaCalendario(object? sender, KeyEventArgs e)
    {
        if (grid.CurrentCell?.ColumnIndex != ColFecha) return;
        if (e.KeyCode == Keys.F4 || (e.Alt && e.KeyCode == Keys.Down))
        {
            e.Handled = true;
            AbrirCalendario(grid.CurrentCell.RowIndex);
        }
    }

    private void AbrirCalendario(int fila)
    {
        if (SoloLectura) return;

        // Empieza en la fecha que ya tenga la celda; si no, en hoy
        string texto = grid.IsCurrentCellInEditMode && grid.CurrentCell?.RowIndex == fila
            ? grid.EditingControl?.Text ?? ""
            : Texto(grid.Rows[fila], ColFecha);
        calendario.SetDate(DateTime.TryParseExact(texto.Trim(), FormatosFecha, Componentes.Es,
            DateTimeStyles.None, out var fecha) ? fecha : DateTime.Today);

        filaCalendario = fila;
        var celda = grid.GetCellDisplayRectangle(ColFecha, fila, false);
        desplegableFecha.Show(grid, new Point(celda.Left, celda.Bottom));
        calendario.Focus();
    }

    private void PonerFechaElegida(DateTime fecha)
    {
        desplegableFecha.Close();
        if (filaCalendario < 0 || filaCalendario >= grid.Rows.Count) return;

        string texto = fecha.ToString("dd/MM/yyyy");
        // Si la celda se está editando, el texto va a la caja; si no, al terminar la edición se perdería
        if (grid.IsCurrentCellInEditMode && grid.CurrentCell?.RowIndex == filaCalendario
            && grid.CurrentCell.ColumnIndex == ColFecha && grid.EditingControl != null)
        {
            grid.EditingControl.Text = texto;
            grid.EndEdit();
        }
        else
            grid.Rows[filaCalendario].Cells[ColFecha].Value = texto;

        filaCalendario = -1;
    }

    // Filas

    public void Cargar(IEnumerable<AccionNc> acciones)
    {
        cargando = true;
        grid.Rows.Clear();
        foreach (var accion in acciones.Where(a => a.Clase == clase))
        {
            int i = grid.Rows.Add(accion.Hecha, accion.Accion, accion.Fecha?.ToString("dd/MM/yyyy") ?? "",
                accion.Responsable ?? "", accion.Prioridad ?? "", accion.Observaciones ?? "");
            grid.Rows[i].Tag = accion.Id;
        }
        cargando = false;
        AjustarAlto();
    }

    private void AnadirFila()
    {
        grid.EndEdit();
        // Un seguimiento casi siempre se apunta el mismo día en que se hace
        string fecha = EsSeguimiento ? DateTime.Today.ToString("dd/MM/yyyy") : "";
        int i = grid.Rows.Add(false, "", fecha, "", "", "");
        grid.Rows[i].Tag = 0;
        AjustarAlto();
        AvisarCambio();

        grid.Focus();
        grid.CurrentCell = grid.Rows[i].Cells[ColAccion];
        grid.BeginEdit(true);
    }

    // Las filas vacías no cuentan. null si alguna está mal (el error queda en su celda).
    public List<AccionNc>? Leer(DateTime fechaDetectado)
    {
        grid.EndEdit();
        lblError.Visible = false;

        var acciones = new List<AccionNc>();
        bool hayErrores = false;

        foreach (DataGridViewRow fila in grid.Rows)
        {
            foreach (DataGridViewCell celda in fila.Cells)
                celda.ErrorText = "";

            if (FilaVacia(fila))
                continue;

            string accion = Texto(fila, ColAccion);
            string fechaTexto = Texto(fila, ColFecha);
            string responsable = Texto(fila, ColResponsable);
            string prioridad = Texto(fila, ColPrioridad);
            string observaciones = Texto(fila, ColObservaciones);
            bool hecha = fila.Cells[ColHecha].Value is true;

            DateTime? fecha = null;
            if (fechaTexto != "")
            {
                if (DateTime.TryParseExact(fechaTexto, FormatosFecha, Componentes.Es, DateTimeStyles.None, out var leida))
                    fecha = leida;
                else
                {
                    fila.Cells[ColFecha].ErrorText = "Escribe la fecha como 20/06/2026.";
                    hayErrores = true;
                }
            }

            var leidaAccion = NoConformidadServicio.NormalizarAccion(new AccionNc(
                (int)(fila.Tag ?? 0), clase, accion, fecha, responsable, observaciones, hecha, prioridad));

            if (NoConformidadServicio.ErrorAccion(leidaAccion, fechaDetectado) is string error)
            {
                int col = leidaAccion.Accion == "" ? ColAccion : ColFecha;
                if (fila.Cells[col].ErrorText == "") fila.Cells[col].ErrorText = error;
                hayErrores = true;
            }

            acciones.Add(leidaAccion);
        }

        if (hayErrores)
        {
            lblError.Text = "Revisa las filas marcadas en rojo (pasa el ratón por encima para ver el error).";
            lblError.Visible = true;
            return null;
        }
        return acciones;
    }

    // Sin comprobar nada, para saber en qué fase va el registro mientras se rellena
    public List<AccionNc> Borrador() =>
        grid.Rows.Cast<DataGridViewRow>()
            .Where(fila => !FilaVacia(fila))
            .Select(fila => new AccionNc(0, clase, Texto(fila, ColAccion), null, null, null,
                fila.Cells[ColHecha].Value is true))
            .ToList();

    private static bool FilaVacia(DataGridViewRow fila) =>
        fila.Cells[ColHecha].Value is not true
        && new[] { ColAccion, ColFecha, ColResponsable, ColPrioridad, ColObservaciones }.All(col => Texto(fila, col) == "");

    private static string Texto(DataGridViewRow fila, int col) =>
        (fila.Cells[col].Value?.ToString() ?? "").Trim();

    // Una fecha bien escrita se deja siempre como 20/06/2026
    private void FormatearFecha(int fila, int col)
    {
        if (fila < 0 || col != ColFecha) return;
        var celda = grid.Rows[fila].Cells[ColFecha];
        if (DateTime.TryParseExact(celda.Value?.ToString()?.Trim(), FormatosFecha, Componentes.Es,
                DateTimeStyles.None, out var fecha))
            celda.Value = fecha.ToString("dd/MM/yyyy");
    }

    // Sin scroll propio: la tabla mide lo que sus filas, dentro de la página que ya lo tiene
    private void AjustarAlto()
    {
        grid.Height = grid.ColumnHeadersHeight + grid.Rows.Cast<DataGridViewRow>().Sum(f => f.Height) + 2;
        lblVacia.Visible = grid.Rows.Count == 0;
    }

    private void AvisarCambio() => Cambiado?.Invoke(this, EventArgs.Empty);
}
