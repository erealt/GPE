using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Módulo "Detector de metales": las verificaciones apuntadas en las tablets, de un día
public class PanelDetectorMetales : UserControl
{
    private readonly AutocontrolServicio servicio = new();
    private readonly DateTimePicker dtpDia = new() { Format = DateTimePickerFormat.Short, Width = 135 };
    private readonly ComboBox cmbDetector = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly DataGridView grid = new();
    private readonly Label lblVacio = new() { AutoSize = true, ForeColor = Tema.Suave, Margin = new Padding(3, 0, 0, 8) };
    private bool cargando;
    private int detectorInicial;   // 0 = todos
    private readonly int lote;     // solo las apuntadas desde ese producto de un autocontrol; 0 = todas

    private record Opcion(int Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    // Desde el autocontrol de la máquina se abre con su día, su detector y el producto, sin filtros
    public PanelDetectorMetales(DateTime? dia = null, int detectorId = 0, int loteId = 0)
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(40, 30, 40, 20);
        dtpDia.MaxDate = DateTime.Today;
        if (dia != null && dia.Value.Date <= DateTime.Today) dtpDia.Value = dia.Value.Date;
        detectorInicial = detectorId;
        lote = loteId;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.RowStyles.Insert(0, new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label
        {
            Text = "Detector de metales", AutoSize = true, Font = Tema.FuenteTitulo, ForeColor = Tema.Texto,
            Margin = new Padding(3, 0, 0, 12)
        }, 0, 0);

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
        filtros.Controls.Add(Componentes.CampoFiltro("Detector", cmbDetector));
        filtros.Visible = lote == 0;
        layout.Controls.Add(filtros, 0, 1);
        layout.Controls.Add(lblVacio, 0, 2);

        Componentes.EstiloTabla(grid, altoFila: 44);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        string[] titulos = ["HORA", "DETECTOR", "MOTIVO", "FÉRRICO", "NO FÉRRICO", "INOX", "OBSERVACIONES", "PROGRAMA", "NOMBRE"];
        int[] pesos = [50, 120, 150, 75, 85, 75, 180, 75, 100];
        for (int i = 0; i < titulos.Length; i++)
        {
            grid.Columns.Add($"c{i}", titulos[i]);
            grid.Columns[i].FillWeight = pesos[i];
        }
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.Padding = new Padding(6, 6, 6, 6);
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        layout.Controls.Add(grid, 0, 3);
        Controls.Add(layout);

        dtpDia.ValueChanged += (s, e) => Cargar();
        cmbDetector.SelectedIndexChanged += (s, e) => Cargar();
        Load += (s, e) => Cargar();
        VisibleChanged += (s, e) => { if (Visible && Created) Cargar(); };
    }

    // Lo que ocupa con las filas que tiene, para la ventana que se abre desde un autocontrol
    public int AltoNecesario => Padding.Vertical + grid.Top + grid.ColumnHeadersHeight
        + grid.Rows.GetRowsHeight(DataGridViewElementStates.Visible) + 12;

    private void Cargar()
    {
        if (cargando) return;
        cargando = true;
        try
        {
            int elegido = (cmbDetector.SelectedItem as Opcion)?.Id ?? detectorInicial;
            var detectores = servicio.Detectores();
            cmbDetector.Items.Clear();
            cmbDetector.Items.Add(new Opcion(0, "Todos"));
            foreach (var d in detectores)
                cmbDetector.Items.Add(new Opcion(d.Id, d.Nombre));
            cmbDetector.SelectedItem = cmbDetector.Items.Cast<Opcion>().FirstOrDefault(o => o.Id == elegido) ?? cmbDetector.Items[0];

            var hechas = servicio.Verificaciones(dtpDia.Value, elegido);
            // Las apuntadas desde la pantalla del detector no son de ningún autocontrol: si no hay ninguna de este,
            // se enseñan las del día para no dejarlo en blanco
            var suyas = hechas.Where(v => v.LoteId == lote).ToList();
            bool sinSuyas = lote != 0 && suyas.Count == 0 && hechas.Count > 0;
            if (suyas.Count > 0) hechas = suyas;
            grid.Rows.Clear();
            foreach (var v in hechas)
            {
                var d = detectores.FirstOrDefault(d => d.Id == v.DetectorId);
                string Testigo(bool bien, decimal? mm) => $"{(bien ? "OK" : "NOK")} ({mm:0.0} mm)";
                var fila = grid.Rows[grid.Rows.Add(v.Hora.ToString(@"hh\:mm"), d?.Nombre, string.Join("\n", v.Motivos),
                    Testigo(v.Ferrico, d?.Ferrico), Testigo(v.NoFerrico, d?.NoFerrico), Testigo(v.Inox, d?.Inox),
                    v.Observaciones, v.Programa, v.Nombre)];
                bool[] resultados = [v.Ferrico, v.NoFerrico, v.Inox];
                for (int i = 0; i < resultados.Length; i++)
                    if (!resultados[i]) fila.Cells[3 + i].Style.BackColor = Tema.FondoError;
            }
            lblVacio.Text = hechas.Count == 0 ? "No hay verificaciones del detector ese día."
                : sinSuyas ? "Desde este autocontrol no se apuntó ninguna. Estas son las del detector ese día." : "";
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se han podido leer las verificaciones del detector.", ex);
        }
        finally
        {
            cargando = false;
        }
    }
}
