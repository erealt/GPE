using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Pestaña "Hechos": los autocontroles rellenados, de un día, como la rutina de calidad. Doble clic para verlo entero.
public class PanelAutocontrolesHechos : UserControl
{
    private readonly AutocontrolServicio servicio = new();
    private readonly DateTimePicker dtpDia = new() { Format = DateTimePickerFormat.Short, Width = 135 };
    private readonly ComboBox cmbMaquina = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly DataGridView grid = new();
    private readonly Label lblVacio = new() { AutoSize = true, ForeColor = Tema.Suave, Margin = new Padding(3, 0, 0, 8) };
    private List<AutoMaquina> maquinas = [];
    private bool cargando;

    private record Opcion(int Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    public PanelAutocontrolesHechos()
    {
        Dock = DockStyle.Fill;
        dtpDia.MaxDate = DateTime.Today;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // El día, con las mismas flechas y "Hoy" que la rutina de calidad
        var filtros = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
        Button Boton(string texto, int ancho, Func<DateTime> dia)
        {
            var boton = Tema.BotonSecundario(texto, ancho);
            boton.Height = 40;
            boton.Margin = new Padding(0, 18, 6, 0);
            boton.Click += (s, e) => { if (dia() is var nuevo && nuevo <= dtpDia.MaxDate) dtpDia.Value = nuevo; };
            return boton;
        }
        filtros.Controls.Add(Componentes.CampoFiltro("Día", dtpDia));
        filtros.Controls.Add(Boton("◀", 48, () => dtpDia.Value.Date.AddDays(-1)));
        filtros.Controls.Add(Boton("▶", 48, () => dtpDia.Value.Date.AddDays(1)));
        var btnHoy = Boton("Hoy", 70, () => DateTime.Today);
        btnHoy.Margin = new Padding(0, 18, 20, 0);
        filtros.Controls.Add(btnHoy);
        filtros.Controls.Add(Componentes.CampoFiltro("Autocontrol", cmbMaquina));
        layout.Controls.Add(filtros, 0, 0);
        layout.Controls.Add(lblVacio, 0, 1);

        Componentes.EstiloTabla(grid, altoFila: 44);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        string[] titulos = ["TURNO", "AUTOCONTROL", "QUIÉN", "PRODUCTO", "NOK", "INCIDENCIAS"];
        int[] pesos = [55, 120, 130, 230, 40, 160];
        for (int i = 0; i < titulos.Length; i++)
        {
            grid.Columns.Add($"c{i}", titulos[i]);
            grid.Columns[i].FillWeight = pesos[i];
        }
        // Con varios productos en el turno, cada uno en su línea y la fila crece: nada se corta con «…»
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.Padding = new Padding(6, 6, 6, 6);
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Abrir((AutoHecho)grid.Rows[e.RowIndex].Tag!); };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow?.Tag is not AutoHecho hecho) return;
            e.Handled = true;
            Abrir(hecho);
        };
        layout.Controls.Add(grid, 0, 2);
        Controls.Add(layout);

        dtpDia.ValueChanged += (s, e) => Cargar();
        cmbMaquina.SelectedIndexChanged += (s, e) => Cargar();
        Load += (s, e) => Cargar();
        VisibleChanged += (s, e) => { if (Visible && Created) Cargar(); };
    }

    private void Cargar()
    {
        if (cargando) return;
        cargando = true;
        try
        {
            int elegida = (cmbMaquina.SelectedItem as Opcion)?.Id ?? 0;
            maquinas = servicio.MaquinasConQuitadas();
            cmbMaquina.Items.Clear();
            cmbMaquina.Items.Add(new Opcion(0, "Todos"));
            foreach (var m in maquinas)
                cmbMaquina.Items.Add(new Opcion(m.Id, m.Nombre));
            cmbMaquina.SelectedItem = cmbMaquina.Items.Cast<Opcion>().FirstOrDefault(o => o.Id == elegida) ?? cmbMaquina.Items[0];

            var hechos = servicio.Hechos(dtpDia.Value, dtpDia.Value, elegida);
            grid.Rows.Clear();
            foreach (var h in hechos)
            {
                var fila = grid.Rows[grid.Rows.Add(h.Turno, h.Maquina, h.Quien,
                    h.Producto.Replace(", ", "\n"), h.Nok == 0 ? "" : h.Nok.ToString(), h.Incidencias)];
                fila.Tag = h;
                if (h.Nok > 0) fila.Cells[4].Style.BackColor = Tema.FondoError;
            }
            lblVacio.Text = hechos.Count == 0
                ? "No hay autocontroles rellenados ese día."
                : "Doble clic en uno para verlo entero.";
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se han podido leer los autocontroles.", ex);
        }
        finally
        {
            cargando = false;
        }
    }

    private void Abrir(AutoHecho hecho)
    {
        try
        {
            var maquina = maquinas.First(m => m.Id == hecho.MaquinaId);
            if (servicio.Parte(maquina.Id, hecho.Fecha, hecho.Turno) is not { } parte) return;
            using var ventana = new FormAutocontrolHecho(maquina, hecho, parte);
            ventana.ShowDialog(FindForm());
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se ha podido abrir el autocontrol.", ex);
        }
    }
}
