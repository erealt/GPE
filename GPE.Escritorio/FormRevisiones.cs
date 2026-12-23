using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Hoja REVISIONES del Excel CP-RG05: los cambios hechos en la evaluación de proveedores, el último arriba.
// "+ Nueva revisión" añade, doble clic o Enter cambia.
public class FormRevisiones : Form
{
    private readonly ServiciosServicio servicio = new();
    private List<RevisionProveedores> revisiones = new();
    private readonly DataGridView grid = new();

    public FormRevisiones()
    {
        Text = "Revisiones (CP-RG05)";
        Icon = Tema.Icono;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        BackColor = Color.White;
        Font = Tema.Fuente;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1000, 620);
        Componentes.AjustarAPantalla(this);

        var btnNueva = Tema.BotonPrincipal("+  Nueva revisión", 200);
        btnNueva.Height = 40;
        btnNueva.Click += (s, e) => Abrir(null);

        var barra = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 64,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 12, 12, 0)
        };
        barra.Controls.Add(btnNueva);

        Componentes.EstiloTabla(grid, altoFila: 40);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ColumnHeadersHeight = 40;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        grid.DefaultCellStyle.Padding = new Padding(10, 6, 10, 12);
        // Las modificaciones largas se leen enteras
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        EstiloProveedores.TablaMarcada(grid);
        foreach (var (nombre, ancho) in new[] { ("REVISIÓN", 110), ("FECHA", 120), ("MODIFICACIÓN", 700) })
        {
            int i = grid.Columns.Add(nombre, nombre);
            grid.Columns[i].MinimumWidth = Math.Min(ancho, 120);
            grid.Columns[i].FillWeight = ancho;
        }
        grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is RevisionProveedores x) Abrir(x);
        };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow?.Tag is not RevisionProveedores x) return;
            e.Handled = true;
            Abrir(x);
        };

        Controls.Add(grid);
        Controls.Add(barra);
        Load += (s, e) => CargarDatos();
    }

    private void CargarDatos()
    {
        try
        {
            revisiones = servicio.Revisiones();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron cargar las revisiones.", ex);
            return;
        }
        grid.Rows.Clear();
        foreach (var x in revisiones)
            grid.Rows[grid.Rows.Add(x.Numero, x.Fecha.ToString("dd/MM/yyyy"), x.Modificacion)].Tag = x;
        grid.ClearSelection();
    }

    private void Abrir(RevisionProveedores? x)
    {
        // Una nueva lleva el número siguiente y la fecha de hoy
        x ??= new RevisionProveedores(0, revisiones.Count == 0 ? 1 : revisiones.Max(r => r.Numero) + 1, DateTime.Today, "", null);
        var numero = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = x.Numero };
        var fecha = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = x.Fecha };
        var modificacion = CamposProveedor.Multilinea();
        modificacion.Text = x.Modificacion;
        modificacion.MaxLength = 1000;
        modificacion.Height = 110;

        using var ficha = new FormFichaSencilla(x.Id == 0 ? "Nueva revisión" : $"Revisión {x.Numero}", () =>
            {
                if (string.IsNullOrWhiteSpace(modificacion.Text)) return "Escribe la modificación.";
                return servicio.Guardar(x with
                {
                    Numero = (int)numero.Value, Fecha = fecha.Value.Date, Modificacion = modificacion.Text.Trim()
                }) ? null : "Otra persona la ha cambiado mientras la tenías abierta. Apunta lo que hayas escrito y vuelve a abrirla.";
            },
            ("Revisión", numero), ("Fecha", fecha), ("Modificación", modificacion));
        if (ficha.ShowDialog(this) == DialogResult.OK) CargarDatos();
    }
}
