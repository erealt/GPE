using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Lo de un día (al abrir, hoy): lo que calidad ha puesto en NO en la rutina y las incidencias y no conformidades
// apuntadas a mano, con máquina y operario causante. Doble clic abre la ficha. Es lo que ve Antonio Raúl en vez
// de la propia rutina.
public class ModuloIncidenciasRutina : UserControl
{
    private const int ColumnaNumero = 0;
    private const int ColumnaIncidencia = 2;
    private const int ColumnaMaquina = 3;
    private const int ColumnaOperario = 4;
    private const int ColumnaEstado = 6;

    private const string Todas = "Todas";

    private readonly IncidenciaRutinaServicio servicio = new();
    private readonly NoConformidadServicio servicioNc = new();
    private List<IncidenciaRutina> incidencias = new();
    private bool llenandoMaquinas;

    // Se abre en el día de hoy; con las flechas o el calendario se cambia de día
    private readonly DateTimePicker dtpDia = new();
    private readonly TextBox txtBuscar = new();
    private readonly ComboBox cmbMaquina = new();
    private readonly CheckBox chkCerradas = new();
    private readonly Label lblContador = new();
    private readonly DataGridView grid = new();
    private readonly Label lblVacio = new();

    public ModuloIncidenciasRutina()
    {
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => CargarDatos();
        // Al volver a la pantalla se vuelve a leer: calidad puede haber seguido con la rutina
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
            Text = "Lo puesto en NO en la rutina y las incidencias y no conformidades de un día (por defecto, hoy).",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Tema.Suave
        };
        var lblTitulo = new Label
        {
            Text = "Incidencias del día",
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
        txtBuscar.PlaceholderText = "Nº, problema, máquina, persona...";

        cmbMaquina.Width = 220;
        cmbMaquina.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbMaquina.MaxDropDownItems = 20;

        chkCerradas.Text = "Ver también las cerradas";
        chkCerradas.AutoSize = true;
        chkCerradas.Margin = new Padding(10, 28, 0, 0);

        panel.Controls.Add(Componentes.CampoFiltro("Día", CrearSelectorDia()));
        panel.Controls.Add(Componentes.CampoFiltro("Buscar", txtBuscar));
        panel.Controls.Add(Componentes.CampoFiltro("Máquina o sección", cmbMaquina));
        panel.Controls.Add(chkCerradas);

        txtBuscar.TextChanged += (s, e) => AplicarFiltros();
        cmbMaquina.SelectedIndexChanged += (s, e) => { if (!llenandoMaquinas) AplicarFiltros(); };
        // Las cerradas hay que pedirlas a la base de datos: por defecto no vienen
        chkCerradas.CheckedChanged += (s, e) => CargarDatos();

        return panel;
    }

    // ◀ día anterior · calendario · día siguiente ▶ · Hoy
    private Control CrearSelectorDia()
    {
        var selector = new FlowLayoutPanel { Width = 480, Height = 34, Margin = new Padding(0), Padding = new Padding(0) };

        Button Flecha(string texto, int dias)
        {
            var boton = Tema.BotonSecundario(texto, 44);
            boton.Height = 34;
            boton.Margin = new Padding(0, 0, 6, 0);
            boton.Click += (s, e) => dtpDia.Value = dtpDia.Value.AddDays(dias);
            return boton;
        }

        dtpDia.Format = DateTimePickerFormat.Long;
        dtpDia.Width = 250;
        dtpDia.Margin = new Padding(0, 4, 6, 0);
        dtpDia.ValueChanged += (s, e) =>
        {
            LlenarMaquinas();
            AplicarFiltros();
        };

        var btnHoy = Tema.BotonSecundario("Hoy", 70);
        btnHoy.Height = 34;
        btnHoy.Margin = new Padding(0);
        btnHoy.Click += (s, e) => dtpDia.Value = DateTime.Today;

        selector.Controls.Add(Flecha("◀", -1));
        selector.Controls.Add(dtpDia);
        selector.Controls.Add(Flecha("▶", 1));
        selector.Controls.Add(btnHoy);
        return selector;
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

        grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Abrir(grid.Rows[e.RowIndex]); };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow == null) return;
            e.Handled = true;
            Abrir(grid.CurrentRow);
        };

        grid.ColumnHeadersHeight = 45;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        grid.DefaultCellStyle.Padding = new Padding(10, 0, 0, 0);

        // La incidencia se queda con el ancho que sobra
        (string Nombre, int Ancho)[] columnas =
        {
            ("Nº", 90), ("DE DÓNDE", 150), ("INCIDENCIA", 0), ("MÁQUINA / SECCIÓN", 190), ("OPERARIO CAUSANTE", 240),
            ("CREADA POR", 140),
            ("ESTADO", 130)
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
        grid.Columns[ColumnaIncidencia].MinimumWidth = 200;
        grid.Columns[ColumnaIncidencia].DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.Columns[ColumnaMaquina].DefaultCellStyle.Font = Tema.FuenteNegrita;

        return grid;
    }

    // Datos y filtros

    private void CargarDatos()
    {
        try
        {
            incidencias = servicio.Obtener(soloAbiertas: !chkCerradas.Checked);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron cargar las incidencias de la base de datos.", ex);
            return;
        }

        LlenarMaquinas();
        AplicarFiltros();
    }

    // Las máquinas que salen en la lista; se mantiene la elegida si sigue saliendo
    private void LlenarMaquinas()
    {
        string? elegida = cmbMaquina.SelectedIndex > 0 ? cmbMaquina.Text : null;

        llenandoMaquinas = true;
        cmbMaquina.BeginUpdate();
        cmbMaquina.Items.Clear();
        cmbMaquina.Items.Add(Todas);
        cmbMaquina.Items.AddRange(incidencias.Where(i => i.Fecha.Date == dtpDia.Value.Date).Select(i => i.Maquina)
            .Where(m => m != "")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(m => m, StringComparer.CurrentCultureIgnoreCase)
            .Cast<object>().ToArray());
        int posicion = elegida == null ? -1 : cmbMaquina.FindStringExact(elegida);
        cmbMaquina.SelectedIndex = posicion > 0 ? posicion : 0;
        cmbMaquina.EndUpdate();
        llenandoMaquinas = false;
    }

    private void AplicarFiltros()
    {
        var visibles = Filtradas();

        grid.Rows.Clear();
        grid.Rows.AddRange(visibles.Select(CrearFila).ToArray());
        grid.ClearSelection();

        var elegido = dtpDia.Value.Date;
        string dia = elegido == DateTime.Today ? "hoy" : "este día";
        lblContador.Text = $"{visibles.Count} {(visibles.Count == 1 ? "apunte" : "apuntes")} {dia}"
            + "   —   Doble clic para abrir la ficha.";
        lblVacio.Text = incidencias.Any(i => i.Fecha.Date == elegido)
            ? "No hay incidencias que coincidan con los filtros."
            : $"No hay nada apuntado {dia}."
              + (incidencias.Count > 0 ? "\nCambia de día con las flechas de arriba para ver otros." : "");
        lblVacio.Visible = visibles.Count == 0;
        grid.Visible = visibles.Count > 0;
    }

    private List<IncidenciaRutina> Filtradas()
    {
        string texto = txtBuscar.Text.Trim();
        string maquina = cmbMaquina.SelectedIndex > 0 ? cmbMaquina.Text : Todas;

        bool Contiene(string? campo) => campo?.Contains(texto, StringComparison.CurrentCultureIgnoreCase) == true;

        return incidencias.Where(i =>
                i.Fecha.Date == dtpDia.Value.Date
                && (texto == "" || Contiene(i.Numero) || Contiene(i.Problema) || Contiene(i.Maquina) || Contiene(i.Punto)
                    || Contiene(i.CreadaPor) || Contiene(i.Operario) ||Contiene(NombresOperario.Varios(i.Operario)))
                && (maquina == Todas || i.Maquina.Equals(maquina, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private DataGridViewRow CrearFila(IncidenciaRutina i)
    {
        var fila = new DataGridViewRow { Tag = i };
        string estado = i.NoConformidadId == null ? "Sin incidencia" : i.Cerrada ? "Cerrada" : "Abierta";
        string texto = i.Problema != null
            ? i.Problema.Split('\n')[0].Trim()
            : $"{i.Punto}" + (string.IsNullOrWhiteSpace(i.Comentario) ? "" : $": {i.Comentario.Trim()}");

        fila.CreateCells(grid,
            i.Numero ?? "—",
            i.Tipo == null ? "Rutina" : TipoRegistro.Nombre(i.Tipo),
            texto,
            i.Maquina == "" ? "—" : i.Maquina,
            NombresOperario.Varios(i.Operario) ?? "—",
            i.CreadaPor ?? "—",
            estado);

        fila.Cells[ColumnaIncidencia].ToolTipText = i.Tipo != null
            ? Recortar(i.Problema ?? "")
            : $"Casilla: {i.Punto}"
                + (string.IsNullOrWhiteSpace(i.Comentario) ? "" : $"\nComentario: {i.Comentario.Trim()}")
                + (i.Problema == null ? "" : "\n\n" + Recortar(i.Problema));

        if (i.NoConformidadId == null)
        {
            fila.Cells[ColumnaIncidencia].Style.ForeColor = Tema.Suave;
            fila.Cells[ColumnaEstado].Style.ForeColor = Tema.Suave;
        }
        else if (i.Cerrada)
            fila.Cells[ColumnaEstado].Style.ForeColor = Tema.Suave;
        if (i.Operario == null)
            fila.Cells[ColumnaOperario].Style.ForeColor = Tema.Suave;
        return fila;
    }

    private static string Recortar(string texto) => texto.Length > 600 ? texto[..600] + "…" : texto;

    // Abre la ficha completa (la misma que en "No conformidades"); al volver, se recarga la lista
    private void Abrir(DataGridViewRow fila)
    {
        if (fila.Tag is not IncidenciaRutina i) return;
        if (i.NoConformidadId is not int id)
        {
            Mensajes.Informacion(this, "Sin incidencia", "En esta casilla de la rutina no se ha abierto ninguna incidencia.");
            return;
        }

        NoConformidad? nc;
        try
        {
            nc = servicioNc.ObtenerRegistro(id);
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
