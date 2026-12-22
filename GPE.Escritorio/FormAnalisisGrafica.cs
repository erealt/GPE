using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Gráfica del plan de análisis: cuántos hay de cada parámetro, detalle, tipo o producto en un mes o un año.
// Igual que la de no conformidades (FormAnalisisNc): al pulsar una barra salen debajo los de ese grupo
// y con doble clic se abre el análisis.
public class FormAnalisisGrafica : Form
{
    private readonly AnalisisServicio servicio = new();
    private List<Analisis> registros;
    private DateTime periodo;

    private readonly ComboBox cmbVer = new();
    private readonly Label lblPeriodo = new();
    private readonly Button btnSiguiente;
    private readonly ComboBox cmbAgrupar = new();
    private readonly ComboBox cmbTipo = new();
    private readonly ComboBox cmbParametro = new();
    private readonly ComboBox cmbDetalle = new();
    private bool llenandoDetalles;
    private readonly Label lblResumen = new();
    private readonly GraficaBarras grafica = new();
    private readonly Panel zonaGrafica = new();
    private readonly Label lblLista = new();
    private readonly DataGridView grid = new();

    private const string VerMes = "Mes", VerAno = "Año";
    private const string SinIndicar = "(sin indicar)";
    private const string Todos = "Todos";

    // En el Excel hay nombres iguales escritos en mayúsculas y en minúsculas: van a la misma barra
    private static readonly StringComparer SinMayusculas = StringComparer.OrdinalIgnoreCase;

    private record OpcionAgrupar(string Nombre, Func<Analisis, string?> Valor)
    {
        public override string ToString() => Nombre;
    }
    private static readonly OpcionAgrupar[] OpcionesAgrupar =
    {
        new("Parámetro", a => a.Parametro),
        new("Parámetro - detalle", a => a.ParametroDetalle),
        new("Tipo", a => a.Tipo),
        new("Descripción", a => a.Descripcion)
    };

    public FormAnalisisGrafica(List<Analisis> registros)
    {
        this.registros = registros;
        // Empieza en el año del último análisis (o el actual si no hay ninguno con fecha)
        periodo = new DateTime((registros.Max(a => a.FechaAnalisis) ?? DateTime.Today).Year, 1, 1);

        Text = "Gráfica de análisis";
        Size = new Size(1250, 820);
        MinimumSize = new Size(950, 600);
        StartPosition = FormStartPosition.CenterParent;
        Componentes.AjustarAPantalla(this);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        btnSiguiente = Flecha("▶", 1);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(24, 14, 24, 14)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label
        {
            Text = "Cuántos análisis hay de cada grupo, de más a menos. Pulsa una barra para ver cuáles son; " +
                   "con doble clic en uno se abre.",
            AutoSize = true,
            ForeColor = Tema.Suave,
            Margin = new Padding(0, 0, 0, 8)
        }, 0, 0);
        layout.Controls.Add(CrearBarra(), 0, 1);
        layout.Controls.Add(CrearZonaGrafica(), 0, 2);

        lblLista.AutoSize = true;
        lblLista.Font = Tema.FuenteNegrita;
        lblLista.ForeColor = Tema.Texto;
        lblLista.UseMnemonic = false;   // hay descripciones con "&"
        lblLista.Margin = new Padding(0, 12, 0, 6);
        layout.Controls.Add(lblLista, 0, 3);
        layout.Controls.Add(ConfigurarGrid(), 0, 4);

        var btnCerrar = Tema.BotonSecundario("Cerrar", 130);
        btnCerrar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCerrar;
        var acciones = Componentes.Acciones(btnCerrar);
        acciones.Margin = new Padding(0, 10, 0, 0);
        layout.Controls.Add(acciones, 0, 5);

        Controls.Add(layout);
        Load += (s, e) => Mostrar();
    }

    private Control CrearBarra()
    {
        // Si no cabe todo en una fila (ventana estrecha), sigue en la de abajo
        var barra = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            BackColor = Color.White,
            Padding = new Padding(15, 8, 15, 8),
            Margin = new Padding(0, 0, 0, 10)
        };

        Desplegable(cmbVer, 90, VerAno, VerMes);
        Desplegable(cmbAgrupar, 190, OpcionesAgrupar);
        Desplegable(cmbTipo, 130, [Todos, .. ListasAnalisis.Tipos]);
        Desplegable(cmbParametro, 180, [Todos, .. ListasAnalisis.Parametros]);

        cmbVer.SelectedIndexChanged += (s, e) =>
        {
            // De año a mes: el último mes de ese año con análisis (o enero si no hay ninguno)
            periodo = cmbVer.Text == VerMes && UltimoDelAno() is DateTime ultimo
                ? new DateTime(ultimo.Year, ultimo.Month, 1)
                : new DateTime(periodo.Year, 1, 1);
            Mostrar();
        };
        cmbAgrupar.SelectedIndexChanged += (s, e) => Mostrar();
        Desplegable(cmbDetalle, 230, Todos);
        cmbDetalle.DropDownWidth = 360;
        cmbDetalle.MaxDropDownItems = 20;
        LlenarDetalles();
        foreach (var combo in new[] { cmbTipo, cmbParametro })
            combo.SelectedIndexChanged += (s, e) => { LlenarDetalles(); Mostrar(); };
        cmbDetalle.SelectedIndexChanged += (s, e) => { if (!llenandoDetalles) Mostrar(); };

        lblPeriodo.AutoSize = false;
        lblPeriodo.Size = new Size(170, 40);
        lblPeriodo.TextAlign = ContentAlignment.MiddleCenter;
        lblPeriodo.Font = Tema.FuenteNegrita;
        lblPeriodo.Margin = new Padding(0, 18, 6, 0);

        lblResumen.AutoSize = true;
        lblResumen.ForeColor = Tema.Suave;
        lblResumen.Margin = new Padding(20, 28, 0, 0);

        var campoVer = Componentes.CampoFiltro("Ver por", cmbVer);
        campoVer.Margin = new Padding(0, 0, 12, 0);
        barra.Controls.Add(campoVer);
        barra.Controls.Add(Flecha("◀", -1));
        barra.Controls.Add(lblPeriodo);
        barra.Controls.Add(btnSiguiente);
        var campoAgrupar = Componentes.CampoFiltro("Agrupar por", cmbAgrupar);
        campoAgrupar.Margin = new Padding(24, 0, 12, 0);
        barra.Controls.Add(campoAgrupar);
        barra.Controls.Add(Componentes.CampoFiltro("Tipo", cmbTipo));
        barra.Controls.Add(Componentes.CampoFiltro("Parámetro", cmbParametro));
        barra.Controls.Add(Componentes.CampoFiltro("Parámetro - detalle", cmbDetalle));
        barra.Controls.Add(lblResumen);
        return barra;
    }

    // Los detalles apuntados con el tipo y el parámetro elegidos; el elegido se mantiene si sigue estando
    private void LlenarDetalles()
    {
        string elegido = cmbDetalle.Text;
        var detalles = registros
            .Where(a => cmbTipo.SelectedIndex == 0 || a.Tipo == cmbTipo.Text)
            .Where(a => cmbParametro.SelectedIndex == 0 || a.Parametro == cmbParametro.Text)
            .Select(a => a.ParametroDetalle?.Trim())
            .OfType<string>()
            .Where(d => d != "")
            .Distinct(SinMayusculas)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        llenandoDetalles = true;
        cmbDetalle.Items.Clear();
        cmbDetalle.Items.Add(Todos);
        cmbDetalle.Items.AddRange(detalles.ToArray<object>());
        cmbDetalle.SelectedIndex = Math.Max(0, detalles.FindIndex(d => SinMayusculas.Equals(d, elegido)) + 1);
        llenandoDetalles = false;
    }

    private static void Desplegable(ComboBox combo, int ancho, params object[] opciones)
    {
        combo.Width = ancho;
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Items.AddRange(opciones);
        combo.SelectedIndex = 0;
    }

    private DateTime? UltimoDelAno() =>
        registros.Where(a => a.FechaAnalisis?.Year == periodo.Year).Max(a => a.FechaAnalisis);

    private DateTime Mover(int pasos) => cmbVer.Text == VerAno ? periodo.AddYears(pasos) : periodo.AddMonths(pasos);

    private Button Flecha(string texto, int pasos)
    {
        var boton = Tema.BotonSecundario(texto, 48);
        boton.Height = 40;
        boton.Margin = new Padding(0, 18, 6, 0);
        boton.Click += (s, e) =>
        {
            if (Mover(pasos) > DateTime.Today) return;
            periodo = Mover(pasos);
            Mostrar();
        };
        return boton;
    }

    // La gráfica se desplaza si hay muchos grupos (por ejemplo, descripciones)
    private Control CrearZonaGrafica()
    {
        zonaGrafica.Dock = DockStyle.Fill;
        zonaGrafica.Margin = new Padding(0);
        zonaGrafica.AutoScroll = true;
        zonaGrafica.BackColor = Color.White;
        zonaGrafica.Resize += (s, e) => AjustarGrafica();
        grafica.Location = new Point(0, 0);
        grafica.GrupoPulsado += grupo => MostrarLista();
        zonaGrafica.Controls.Add(grafica);
        return zonaGrafica;
    }

    private void AjustarGrafica()
    {
        // El alto y el ancho sin contar las barras de desplazamiento que haya ahora
        int ancho = zonaGrafica.Width;
        int alto = Math.Max(grafica.AltoNecesario, zonaGrafica.Height);
        if (grafica.AltoNecesario > zonaGrafica.Height) ancho -= SystemInformation.VerticalScrollBarWidth;
        grafica.Size = new Size(Math.Max(ancho, 300), alto);
    }

    private Control ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid, altoFila: 40);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        grid.DefaultCellStyle.SelectionForeColor = Tema.Texto;

        (string Nombre, int Ancho)[] columnas =
        {
            ("FECHA", 120), ("TIPO", 125), ("DESCRIPCIÓN", 0), ("LOTE", 150),
            ("PARÁMETRO", 180), ("DETALLE", 215), ("RESULTADO", 220)
        };
        foreach (var (nombre, ancho) in columnas)
        {
            int i = grid.Columns.Add(nombre, nombre);
            grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            if (ancho == 0) continue;
            grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            grid.Columns[i].Width = ancho;
        }
        grid.Columns[2].DefaultCellStyle.Font = Tema.FuenteNegrita;

        grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is Analisis a) Abrir(a);
        };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow?.Tag is not Analisis a) return;
            e.Handled = true;
            Abrir(a);
        };
        return grid;
    }

    // Datos

    // Los que no tienen fecha de análisis no son de ningún mes ni año: no se cuentan
    private List<Analisis> DelPeriodo()
    {
        DateTime hasta = Mover(1);
        return registros
            .Where(a => a.FechaAnalisis >= periodo && a.FechaAnalisis < hasta)
            .Where(a => cmbTipo.SelectedIndex == 0 || a.Tipo == cmbTipo.Text)
            .Where(a => cmbParametro.SelectedIndex == 0 || a.Parametro == cmbParametro.Text)
            .Where(a => cmbDetalle.SelectedIndex == 0 || SinMayusculas.Equals(a.ParametroDetalle?.Trim(), cmbDetalle.Text))
            .ToList();
    }

    private string Grupo(Analisis a)
    {
        string? valor = ((OpcionAgrupar)cmbAgrupar.SelectedItem!).Valor(a);
        return string.IsNullOrWhiteSpace(valor) ? SinIndicar : valor.Trim();
    }

    private void Mostrar()
    {
        string nombre = cmbVer.Text == VerAno ? periodo.Year.ToString() : periodo.ToString("MMMM yyyy", Componentes.Es);
        lblPeriodo.Text = char.ToUpper(nombre[0], Componentes.Es) + nombre[1..];
        btnSiguiente.Enabled = Mover(1) <= DateTime.Today;

        var lista = DelPeriodo();
        // De más a menos; "(sin indicar)" siempre al final, en gris
        var grupos = lista
            .GroupBy(Grupo, SinMayusculas)
            .Select(g => new GraficaBarras.Barra(g.Key, g.Count(), g.Key == SinIndicar))
            .OrderBy(b => b.Apagada).ThenByDescending(b => b.Valor).ThenBy(b => b.Nombre)
            .ToList();
        zonaGrafica.AutoScrollPosition = new Point(0, 0);
        grafica.Mostrar(grupos, cmbTipo.SelectedIndex > 0 || cmbParametro.SelectedIndex > 0 || cmbDetalle.SelectedIndex > 0
            ? "No hay análisis con esos filtros en este periodo."
            : "No hay análisis en este periodo.");
        AjustarGrafica();

        lblResumen.Text = lista.Count == 0 ? "" : $"{lista.Count} análisis";
        MostrarLista();
    }

    // Los del grupo pulsado, o todos los del periodo si no hay ninguno pulsado
    private void MostrarLista()
    {
        string? grupo = grafica.Elegido;
        var visibles = DelPeriodo()
            .Where(a => grupo == null || SinMayusculas.Equals(Grupo(a), grupo))
            .OrderByDescending(a => a.FechaAnalisis).ThenByDescending(a => a.Id)
            .ToList();

        lblLista.Text = grupo == null
            ? $"Todos los análisis del periodo ({visibles.Count})  ·  pulsa una barra para ver solo ese grupo"
            : $"{grupo} ({visibles.Count})  ·  pulsa otra vez la barra para ver todos";

        grid.Rows.Clear();
        foreach (var a in visibles)
        {
            int i = grid.Rows.Add(
                Componentes.Fecha(a.FechaAnalisis),
                a.Tipo,
                a.Descripcion,
                a.Lote ?? "",
                a.Parametro ?? "",
                a.ParametroDetalle ?? "",
                a.Resultado ?? "");
            grid.Rows[i].Tag = a;
        }
        grid.ClearSelection();
    }

    private void Abrir(Analisis analisis)
    {
        using (var formulario = new FormAnalisis(analisis, registros.Select(a => a.Descripcion)))
            formulario.ShowDialog(this);

        // Aunque se cancele: puede que otro lo haya cambiado mientras tanto
        try
        {
            registros = servicio.ObtenerTodos();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron volver a cargar los análisis.", ex);
            return;
        }
        LlenarDetalles();
        Mostrar();
    }
}
