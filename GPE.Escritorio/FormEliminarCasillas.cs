namespace GPE.Escritorio;

// Pantalla para quitar casillas de un autocontrol: se marcan las que sobran, se revisa lo que queda y se guarda.
// No toca la base de datos: devuelve cuáles se han marcado y la pantalla anterior las quita de su tabla.
public class FormEliminarCasillas : Form
{
    private readonly DataGridView grid = new();
    private readonly Label lblCuenta = new() { AutoSize = true, Font = Tema.FuenteNegrita, Margin = new Padding(0, 10, 0, 0) };
    private readonly int total;

    // Posiciones (en la tabla de la pantalla anterior) de las casillas marcadas
    public List<int> Marcadas { get; } = [];

    public FormEliminarCasillas(List<(string Apartado, string Grupo, string Casilla, string Tipo)> casillas)
    {
        total = casillas.Count;
        Text = "Eliminar casillas";
        Size = new Size(1100, 760);
        MinimumSize = new Size(850, 550);
        StartPosition = FormStartPosition.CenterParent;
        Componentes.AjustarAPantalla(this);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(25, 20, 25, 20) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var cabecera = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
        cabecera.Controls.Add(new Label { Text = "Eliminar casillas", AutoSize = true, Font = Tema.FuenteApartado, ForeColor = Tema.Texto });
        cabecera.Controls.Add(new Label
        {
            Text = "Marca las casillas que sobran (pulsa en la fila). Se tachan en rojo; revisa lo que se queda y pulsa «Guardar».",
            AutoSize = true, ForeColor = Tema.Suave, Font = Tema.FuentePequena, Margin = new Padding(0, 4, 0, 0)
        });
        layout.Controls.Add(cabecera, 0, 0);

        layout.Controls.Add(ConfigurarGrid(casillas), 0, 1);
        layout.Controls.Add(lblCuenta, 0, 2);

        var btnGuardar = Tema.BotonPrincipal("Guardar", 160, Tema.Acento);
        btnGuardar.Click += (s, e) =>
        {
            grid.EndEdit();
            for (int i = 0; i < grid.Rows.Count; i++)
                if (grid.Rows[i].Cells[0].Value is true) Marcadas.Add(i);
            DialogResult = DialogResult.OK;
        };
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;
        var acciones = Componentes.Acciones(btnGuardar, btnCancelar);
        acciones.Margin = new Padding(0, 10, 0, 0);
        layout.Controls.Add(acciones, 0, 3);
        Controls.Add(layout);
        ActualizarCuenta();
    }

    private Control ConfigurarGrid(List<(string Apartado, string Grupo, string Casilla, string Tipo)> casillas)
    {
        Componentes.EstiloTabla(grid, altoFila: 32);
        Componentes.CabeceraGris(grid);
        grid.Dock = DockStyle.Fill;
        grid.MultiSelect = false;
        grid.DefaultCellStyle.SelectionBackColor = Color.White;
        grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "ELIMINAR", FillWeight = 55 });
        grid.Columns.Add("apartado", "APARTADO");
        grid.Columns.Add("grupo", "SUBGRUPO");
        grid.Columns.Add("casilla", "CASILLA");
        grid.Columns.Add("tipo", "TIPO");
        int[] pesos = { 55, 110, 170, 300, 90 };
        for (int i = 0; i < grid.Columns.Count; i++)
        {
            grid.Columns[i].FillWeight = pesos[i];
            grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            if (i > 0) grid.Columns[i].ReadOnly = true;
        }
        grid.Columns[1].Visible = casillas.Any(c => c.Apartado != "");

        foreach (var c in casillas)
            grid.Rows.Add(false, c.Apartado, c.Grupo, c.Casilla, c.Tipo);

        // Pulsar en cualquier sitio de la fila marca o desmarca
        grid.CellClick += (s, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex == 0) return;
            var celda = grid.Rows[e.RowIndex].Cells[0];
            celda.Value = celda.Value is not true;
        };
        grid.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValueChanged += (s, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
            bool marcada = grid.Rows[e.RowIndex].Cells[0].Value is true;
            var estilo = grid.Rows[e.RowIndex].DefaultCellStyle;
            estilo.BackColor = marcada ? Tema.FondoError : Color.White;
            estilo.ForeColor = marcada ? Tema.Error : Tema.Texto;
            estilo.Font = marcada ? new Font(Tema.Fuente, FontStyle.Strikeout) : null;
            ActualizarCuenta();
        };
        return grid;
    }

    private void ActualizarCuenta()
    {
        int n = grid.Rows.Cast<DataGridViewRow>().Count(f => f.Cells[0].Value is true);
        lblCuenta.ForeColor = n > 0 ? Tema.Error : Tema.Suave;
        lblCuenta.Text = n == 0
            ? $"Ninguna marcada · se quedan las {total}"
            : $"Se eliminarán {n} · se quedan {total - n} de {total}";
    }
}
