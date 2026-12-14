using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// La pestaña "Registro de roturas" de frágiles: arriba la ficha para apuntar una y debajo las del año.
// Pulsando una fila se cambia o se borra.
public class PanelRoturas : UserControl
{
    private readonly RoturasServicio servicio = new();
    private int anio = DateTime.Today.Year;
    private int id;                      // 0 = nueva
    private bool cargando;

    private readonly DateTimePicker dtpFecha = new() { Format = DateTimePickerFormat.Short, Width = 140 };
    private readonly TextBox txtPlacasB = new() { Width = 90, MaxLength = 4 };
    private readonly TextBox txtPlacasA = new() { Width = 90, MaxLength = 4 };
    private readonly TextBox txtMoldes = new() { Width = 90, MaxLength = 4 };
    private readonly ComboBox cmbTipo = new()
    {
        Width = 260,
        MaxLength = RoturasServicio.LargoTipo,
        AutoCompleteMode = AutoCompleteMode.SuggestAppend,
        AutoCompleteSource = AutoCompleteSource.ListItems
    };
    private readonly Button btnGuardar = Tema.BotonPrincipal("Añadir", 160);
    private readonly Button btnCancelar = Tema.BotonSecundario("Cancelar", 100);
    private readonly Button btnBorrar = Tema.BotonSecundario("Borrar", 100);
    private readonly DataGridView grid = new();

    // Las del año, para la barra de arriba
    public string Resumen { get; private set; } = "";
    public event EventHandler? Cambiado;

    public PanelRoturas()
    {
        var ficha = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0) };
        ficha.Controls.Add(Componentes.CampoFiltro("Fecha", dtpFecha));
        ficha.Controls.Add(Componentes.CampoFiltro("Placas B.", txtPlacasB));
        ficha.Controls.Add(Componentes.CampoFiltro("Placas A.", txtPlacasA));
        ficha.Controls.Add(Componentes.CampoFiltro("Moldes", txtMoldes));
        ficha.Controls.Add(Componentes.CampoFiltro("Tipo", cmbTipo));
        foreach (var boton in new[] { btnGuardar, btnCancelar, btnBorrar })
        {
            boton.Height = 36;
            boton.Margin = new Padding(0, 19, 8, 8);
            ficha.Controls.Add(boton);
        }
        btnGuardar.Click += (s, e) => Guardar();
        btnCancelar.Click += (s, e) => Limpiar();
        btnBorrar.Click += (s, e) => Borrar();

        // Intro en cualquier casilla guarda
        foreach (var casilla in new Control[] { dtpFecha, txtPlacasB, txtPlacasA, txtMoldes, cmbTipo })
            casilla.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.Handled = e.SuppressKeyPress = true;
                Guardar();
            };

        Componentes.EstiloTabla(grid, altoFila: 34);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        foreach (var titulo in new[] { "FECHA", "PLACAS B.", "PLACAS A.", "MOLDES", "TIPO" })
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = titulo,
                FillWeight = titulo == "TIPO" ? 250 : 100,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
        grid.SelectionChanged += (s, e) =>
        {
            if (!cargando && grid.SelectedRows.Count == 1 && grid.SelectedRows[0].Tag is RoturaFragil rotura) Editar(rotura);
        };

        Controls.Add(grid);
        Controls.Add(ficha);
        Limpiar();
    }

    public void Cargar(int anioElegido)
    {
        if (anio != anioElegido)
        {
            anio = anioElegido;
            Limpiar();
        }

        List<RoturaFragil> roturas;
        List<string> tipos;
        try
        {
            roturas = servicio.Listar(new DateTime(anio, 1, 1), new DateTime(anio + 1, 1, 1));
            tipos = servicio.Tipos();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar el registro de roturas.", ex);
            return;
        }

        cargando = true;
        string escrito = cmbTipo.Text;
        cmbTipo.Items.Clear();
        cmbTipo.Items.AddRange(tipos.ToArray<object>());
        cmbTipo.Text = escrito;
        grid.Rows.Clear();
        foreach (var r in roturas)
        {
            int fila = grid.Rows.Add(r.Fecha.ToString("dd/MM/yyyy"), r.PlacasB?.ToString() ?? "", r.PlacasA?.ToString() ?? "", r.Moldes?.ToString() ?? "", r.Tipo ?? "");
            grid.Rows[fila].Tag = r;
        }
        grid.ClearSelection();
        cargando = false;

        Resumen = RoturasServicio.Totales(roturas);
        Cambiado?.Invoke(this, EventArgs.Empty);
    }

    private void Limpiar()
    {
        id = 0;
        // Este año se propone hoy; en uno pasado, su último día
        dtpFecha.Value = anio < DateTime.Today.Year ? new DateTime(anio, 12, 31) : DateTime.Today;
        txtPlacasB.Text = txtPlacasA.Text = txtMoldes.Text = cmbTipo.Text = "";
        btnGuardar.Text = "Añadir";
        btnCancelar.Visible = btnBorrar.Visible = false;
        grid.ClearSelection();
    }

    private void Editar(RoturaFragil r)
    {
        id = r.Id;
        dtpFecha.Value = r.Fecha;
        txtPlacasB.Text = r.PlacasB?.ToString() ?? "";
        txtPlacasA.Text = r.PlacasA?.ToString() ?? "";
        txtMoldes.Text = r.Moldes?.ToString() ?? "";
        cmbTipo.Text = r.Tipo ?? "";
        btnGuardar.Text = "Guardar cambios";
        btnCancelar.Visible = btnBorrar.Visible = true;
    }

    private void Guardar() => Escribir(() => servicio.Guardar(new RoturaFragil(id, dtpFecha.Value.Date,
        RoturasServicio.Cantidad(txtPlacasB.Text), RoturasServicio.Cantidad(txtPlacasA.Text),
        RoturasServicio.Cantidad(txtMoldes.Text), cmbTipo.Text)));

    private void Borrar()
    {
        if (id == 0 || !Mensajes.Confirmar(this, "Borrar rotura",
            $"¿Borrar la rotura del {dtpFecha.Value:dd/MM/yyyy}?", aviso: true)) return;
        Escribir(() => servicio.Borrar(id));
    }

    private void Escribir(Action accion)
    {
        try
        {
            accion();
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "Rotura sin guardar", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar la rotura.", ex);
            return;
        }
        Limpiar();
        Cargar(anio);
    }
}
