using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Limpieza de zonas comunes (Excel RG-LP-01): una pestaña por hoja y, dentro, sus zonas con los
// elementos en filas y los días del mes (de lunes a viernes) en columnas. Cada casilla lleva X (limpieza),
// P (parada) o R (revisado), como la hoja. Se puede ver solo una zona. Se guarda al marcar.
public class ModuloLimpieza : UserControl
{
    private const int AnchoFrecuencia = 112, AnchoDia = 34, AnchoIncidencias = 260;
    private const int AnchoElementoMinimo = 220, AnchoElementoMaximo = 380;
    private const int ColFrecuencia = 0, ColElemento = 1;

    private readonly LimpiezaServicio servicio = new();
    private PlantillaLimpieza plantilla = new(new(), new());
    private DateTime mes = LimpiezaServicio.PrimerDia(DateTime.Today);
    private string hoja = HojaLimpieza.General;
    private Dictionary<(int ElementoId, DateTime Fecha), LimpiezaHecha> hechas = new();
    private Dictionary<int, string> incidencias = new();

    private readonly Label lblMes = new();
    private readonly Label lblResumen = new();
    private readonly DataGridView grid = new();
    private readonly ToolTip ayuda = new();
    private int colIncidencias;
    private readonly Label lblZona = new();
    private readonly ComboBox cmbZona = new();
    private int zonaId;             // 0 = todas las zonas de la hoja
    private bool cargandoZonas;

    private static readonly Color FondoHoy = Color.FromArgb(250, 248, 255);
    private static readonly Color LineaSemana = Color.FromArgb(120, 128, 122);
    // Casilla sin marca de un semanal, mensual... que ya se limpió otro día de su periodo
    private static readonly Color FondoCubierta = Color.FromArgb(240, 250, 243);
    private static readonly Color TextoCubierta = Color.FromArgb(120, 185, 145);
    private ILookup<int, LimpiezaHecha> porElemento = Enumerable.Empty<LimpiezaHecha>().ToLookup(h => h.ElementoId);

    public ModuloLimpieza()
    {
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) =>
        {
            Cargar(recargarPlantilla: true);
            if (FindForm() is Form ventana) ventana.FormClosing += (s2, e2) => grid.EndEdit();
        };
    }

    private Control CrearContenido()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(40, 30, 40, 20)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 95));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(CrearCabecera(), 0, 0);
        layout.Controls.Add(CrearBarra(), 0, 1);
        layout.Controls.Add(CrearLeyenda(), 0, 2);
        layout.Controls.Add(CrearPestanas(), 0, 3);
        layout.Controls.Add(ConfigurarGrid(), 0, 4);
        return layout;
    }

    private static Control CrearCabecera()
    {
        var titulos = new Panel { Dock = DockStyle.Fill };
        titulos.Controls.Add(new Label
        {
            Text = "Registro de limpieza de zonas comunes, obradores y líneas (RG-LP-01) y de máquinas (RG-LP-ENV).",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Tema.Suave
        });
        titulos.Controls.Add(new Label
        {
            Text = "Limpieza zonas comunes",
            Dock = DockStyle.Top,
            Height = 50,
            Font = Tema.FuenteTitulo,
            ForeColor = Tema.Texto
        });
        return titulos;
    }

    // El mes con flechas y el resumen; a la derecha, recargar
    private Control CrearBarra()
    {
        var barra = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = Color.White,
            Padding = new Padding(15, 8, 15, 0)
        };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        lblMes.AutoSize = false;
        lblMes.Size = new Size(170, 40);
        lblMes.TextAlign = ContentAlignment.MiddleCenter;
        lblMes.Font = Tema.FuenteNegrita;
        lblMes.Margin = new Padding(0, 10, 6, 0);

        Button Flecha(string texto, int meses)
        {
            var boton = Tema.BotonSecundario(texto, 48);
            boton.Height = 40;
            boton.Margin = new Padding(0, 10, 6, 0);
            boton.Click += (s, e) => CambiarMes(mes.AddMonths(meses));
            return boton;
        }
        var btnEsteMes = Tema.BotonSecundario("Este mes", 100);
        btnEsteMes.Height = 40;
        btnEsteMes.Margin = new Padding(0, 10, 20, 0);
        btnEsteMes.Click += (s, e) => CambiarMes(LimpiezaServicio.PrimerDia(DateTime.Today));

        lblResumen.AutoSize = true;
        lblResumen.ForeColor = Tema.Suave;
        lblResumen.Margin = new Padding(10, 21, 0, 0);

        var filtros = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        filtros.Controls.Add(Flecha("◀", -1));
        filtros.Controls.Add(lblMes);
        filtros.Controls.Add(Flecha("▶", 1));
        filtros.Controls.Add(btnEsteMes);
        filtros.Controls.Add(lblResumen);

        var btnRecargar = Tema.BotonSecundario("Recargar", 110);
        btnRecargar.Height = 40;
        btnRecargar.Margin = new Padding(0, 10, 0, 0);
        btnRecargar.Click += (s, e) => { grid.EndEdit(); Cargar(recargarPlantilla: true); };
        ayuda.SetToolTip(btnRecargar, "Ver lo que hayan marcado otras personas");

        // Calidad cambia aquí las zonas, máquinas y tareas (lo que sale en la hoja y en el móvil)
        var btnPlantilla = Tema.BotonSecundario("Zonas y tareas", 150);
        btnPlantilla.Height = 40;
        btnPlantilla.Margin = new Padding(0, 10, 8, 0);
        btnPlantilla.Visible = Sesion.VeCalidad;
        btnPlantilla.Click += (s, e) => AbrirPlantilla();
        ayuda.SetToolTip(btnPlantilla, "Añadir, cambiar o quitar zonas, máquinas y tareas de limpieza");

        var derecha = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        derecha.Controls.Add(btnPlantilla);
        derecha.Controls.Add(btnRecargar);

        barra.Controls.Add(filtros, 0, 0);
        barra.Controls.Add(derecha, 1, 0);
        return barra;
    }

    // Colores de cada marca: X como "correcto" de la rutina, P como "mantenimiento" y R en azul
    public static (Color Fondo, Color Texto) ColorEstado(string estado) => estado switch
    {
        EstadoLimpieza.Limpieza => Tema.ColorEstadoCasilla(EstadoCasilla.Correcto),
        EstadoLimpieza.Parada => Tema.ColorEstadoCasilla(EstadoCasilla.Mantenimiento),
        _ => (Color.FromArgb(226, 236, 252), Color.FromArgb(30, 80, 170))
    };

    private static Control CrearLeyenda()
    {
        var leyenda = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
        foreach (string estado in EstadoLimpieza.Todos)
        {
            var (fondo, texto) = ColorEstado(estado);
            leyenda.Controls.Add(new Label
            {
                Text = $"{estado}  {EstadoLimpieza.Nombre(estado)}",
                AutoSize = true,
                BackColor = fondo,
                ForeColor = texto,
                Font = Tema.FuenteEtiqueta,
                Padding = new Padding(6, 3, 6, 3),
                Margin = new Padding(0, 0, 8, 0)
            });
        }
        leyenda.Controls.Add(new Label
        {
            Text = "✓  Ya hecho (X) esa semana / mes",
            AutoSize = true,
            BackColor = FondoCubierta,
            ForeColor = TextoCubierta,
            Font = Tema.FuenteEtiqueta,
            Padding = new Padding(6, 3, 6, 3),
            Margin = new Padding(0, 0, 8, 0)
        });
        leyenda.Controls.Add(new Label
        {
            Text = "Pulsa una casilla y elige; se guarda en el momento. " +
                   "En INCIDENCIAS, pulsa y escribe.",
            AutoSize = true,
            ForeColor = Tema.Suave,
            Font = Tema.FuentePequena,
            Margin = new Padding(4, 3, 0, 0)
        });
        return leyenda;
    }

    // Una pestaña por hoja del Excel, con el aspecto de las de planta de la rutina
    private Control CrearPestanas()
    {
        var pestanas = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        foreach (string h in HojaLimpieza.Todas)
        {
            var boton = new RadioButton
            {
                Text = HojaLimpieza.Nombre(h),
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(200, 44),
                Margin = new Padding(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                Checked = h == hoja
            };
            boton.CheckedChanged += (s, e) =>
            {
                PintarPestana(boton);
                if (!boton.Checked) return;
                grid.EndEdit();
                hoja = h;
                zonaId = 0;
                Construir();
            };
            PintarPestana(boton);
            pestanas.Controls.Add(boton);
        }

        // Como en la web: para ver solo una zona (solo sale si la hoja tiene más de una)
        lblZona.Text = "Zona";
        lblZona.AutoSize = true;
        lblZona.ForeColor = Tema.Suave;
        lblZona.Margin = new Padding(24, 12, 8, 0);
        cmbZona.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbZona.Width = 320;
        cmbZona.Font = Tema.FuenteOpcion;
        cmbZona.MaxDropDownItems = 15;
        cmbZona.Margin = new Padding(0, 8, 0, 0);
        cmbZona.SelectedIndexChanged += (s, e) =>
        {
            if (cargandoZonas || cmbZona.SelectedItem is not OpcionZona opcion || opcion.Id == zonaId) return;
            grid.EndEdit();
            zonaId = opcion.Id;
            Construir();
        };
        pestanas.Controls.Add(lblZona);
        pestanas.Controls.Add(cmbZona);
        return pestanas;
    }

    // Opción del desplegable de zona: Id 0 = todas
    private record OpcionZona(int Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    private void LlenarZonas(List<LimpiezaZona> zonas)
    {
        cargandoZonas = true;
        cmbZona.Items.Clear();
        bool maquinas = hoja == HojaLimpieza.Maquinas;
        lblZona.Text = maquinas ? "Máquina" : "Zona";
        cmbZona.Items.Add(new OpcionZona(0, maquinas ? "Todas las máquinas" : "Todas las zonas"));
        foreach (var z in zonas) cmbZona.Items.Add(new OpcionZona(z.Id, z.Nombre));
        cmbZona.SelectedItem = cmbZona.Items.Cast<OpcionZona>().FirstOrDefault(o => o.Id == zonaId) ?? cmbZona.Items[0];
        lblZona.Visible = cmbZona.Visible = zonas.Count > 1;
        cargandoZonas = false;
    }

    private static void PintarPestana(RadioButton boton)
    {
        boton.BackColor = boton.Checked ? Tema.Acento : Color.White;
        boton.ForeColor = boton.Checked ? Color.White : Tema.Texto;
        boton.Font = Tema.FuenteDeOpcion(boton.Checked);
        boton.FlatAppearance.BorderColor = boton.Checked ? Tema.Acento : Tema.Borde;
        boton.FlatAppearance.MouseOverBackColor = boton.Checked ? Tema.Acento : Tema.AcentoSuave;
    }

    // Tabla

    private Control ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid, altoFila: 30);
        grid.Dock = DockStyle.Fill;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        grid.GridColor = Tema.LineaTabla;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.AllowUserToResizeColumns = false;
        grid.AllowUserToOrderColumns = false;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.MultiSelect = true;
        grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        grid.ShowCellToolTips = true;
        grid.ColumnHeadersHeight = 48;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        grid.DefaultCellStyle.SelectionForeColor = Tema.Texto;

        grid.CellPainting += PintarCasilla;
        grid.RowPostPaint += PintarZona;
        grid.KeyDown += TeclaPulsada;
        grid.CellMouseClick += (s, e) =>
        {
            if (e.Button != MouseButtons.Left || ModifierKeys != Keys.None || grid.SelectedCells.Count != 1) return;
            if (e.ColumnIndex == colIncidencias && Elemento(e.RowIndex) != null)
                grid.BeginEdit(true);
            else if (Casilla(e.RowIndex, e.ColumnIndex) is var (elemento, dia))
                ElegirMarca(elemento, dia, e.RowIndex, e.ColumnIndex);
        };
        grid.CellToolTipTextNeeded += (s, e) => e.ToolTipText = TextoAyuda(e.RowIndex, e.ColumnIndex);
        grid.CellEndEdit += GuardarIncidencia;
        return grid;
    }

    // Rehace la tabla con las zonas de la pestaña elegida y los días del mes
    private void Construir()
    {
        grid.SuspendLayout();
        grid.Rows.Clear();
        grid.Columns.Clear();

        var deHoja = plantilla.Zonas.Where(z => z.Hoja == hoja).ToList();
        if (!deHoja.Any(z => z.Id == zonaId)) zonaId = 0;
        LlenarZonas(deHoja);
        var zonas = deHoja.Where(z => zonaId == 0 || z.Id == zonaId).ToList();
        var elementos = plantilla.Elementos.Where(e => zonas.Any(z => z.Id == e.ZonaId)).ToList();

        var frecuencia = Columna("FRECUENCIA", AnchoFrecuencia);
        frecuencia.Frozen = true;
        frecuencia.DefaultCellStyle.Font = Tema.FuentePequena;
        frecuencia.DefaultCellStyle.ForeColor = Tema.Suave;
        grid.Columns.Add(frecuencia);

        int anchoElemento = Math.Clamp(elementos
            .Select(e => TextRenderer.MeasureText(e.Nombre, Tema.FuentePequenaNegrita).Width + 24)
            .DefaultIfEmpty(AnchoElementoMinimo).Max(), AnchoElementoMinimo, AnchoElementoMaximo);
        var elemento = Columna("ELEMENTOS / DÍA", anchoElemento);
        elemento.Frozen = true;
        elemento.DefaultCellStyle.Font = Tema.FuentePequenaNegrita;
        elemento.DefaultCellStyle.BackColor = Tema.CabeceraTabla;
        elemento.DefaultCellStyle.SelectionBackColor = Tema.CabeceraTabla;
        grid.Columns.Add(elemento);

        foreach (var dia in LimpiezaServicio.DiasDelMes(mes))
        {
            var columna = Columna(dia.Day.ToString(), AnchoDia);   // la cabecera la pinta PintarCabeceraDia
            columna.Tag = dia;
            columna.HeaderCell.ToolTipText = dia.ToString("dddd d 'de' MMMM", Componentes.Es);
            grid.Columns.Add(columna);
        }

        var incidencia = Columna("INCIDENCIAS", AnchoIncidencias);
        incidencia.ReadOnly = false;
        incidencia.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        incidencia.MinimumWidth = AnchoIncidencias;
        incidencia.MaxInputLength = LimpiezaServicio.LargoIncidencia;
        incidencia.DefaultCellStyle.Font = Tema.FuentePequena;
        colIncidencias = grid.Columns.Add(incidencia);

        foreach (var zona in zonas)
        {
            var cabecera = new DataGridViewRow { Tag = zona, ReadOnly = true };
            cabecera.CreateCells(grid);
            grid.Rows.Add(cabecera);

            foreach (var e in elementos.Where(e => e.ZonaId == zona.Id))
            {
                var fila = new DataGridViewRow { Tag = e };
                fila.CreateCells(grid);
                fila.Cells[ColFrecuencia].Value = e.Frecuencia;
                fila.Cells[ColElemento].Value = e.Nombre;
                fila.Cells[colIncidencias].Value = incidencias.GetValueOrDefault(e.Id);
                grid.Rows.Add(fila);
            }
        }

        grid.ResumeLayout();
        grid.ClearSelection();
        ActualizarResumen();
    }

    private static DataGridViewTextBoxColumn Columna(string titulo, int ancho)
    {
        var columna = new DataGridViewTextBoxColumn
        {
            HeaderText = titulo,
            Width = ancho,
            ReadOnly = true,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        columna.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        columna.DefaultCellStyle.Padding = new Padding(8, 0, 4, 0);
        columna.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
        columna.HeaderCell.Style.Padding = new Padding(8, 0, 4, 0);
        return columna;
    }

    private LimpiezaElemento? Elemento(int fila) =>
        fila >= 0 && fila < grid.Rows.Count ? grid.Rows[fila].Tag as LimpiezaElemento : null;

    private (LimpiezaElemento Elemento, DateTime Dia)? Casilla(int fila, int columna)
    {
        if (Elemento(fila) is not LimpiezaElemento elemento || columna < 0 || columna >= grid.Columns.Count
            || grid.Columns[columna].Tag is not DateTime dia) return null;
        return (elemento, dia);
    }

    private void PintarCasilla(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.Graphics != null && e.RowIndex == -1 && e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Tag is DateTime diaCabecera)
        {
            PintarCabeceraDia(e, diaCabecera);
            return;
        }
        if (e.Graphics == null || e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var g = e.Graphics;
        var r = e.CellBounds;

        // Cabecera de zona: una franja de color; el nombre lo pinta PintarZona encima de toda la fila
        if (grid.Rows[e.RowIndex].Tag is LimpiezaZona)
        {
            using (var fondo = new SolidBrush(Tema.AcentoSuave))
                g.FillRectangle(fondo, r);
            using (var linea = new Pen(Tema.LineaTabla))
                g.DrawLine(linea, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
            e.Handled = true;
            return;
        }

        if (Casilla(e.RowIndex, e.ColumnIndex) is not var (elemento, dia)) return;

        bool seleccionada = (e.State & DataGridViewElementStates.Selected) != 0;
        string? estado = hechas.GetValueOrDefault((elemento.Id, dia))?.Estado;
        Color fondoCasilla = dia > DateTime.Today ? Tema.FondoSoloLectura
            : dia == DateTime.Today ? FondoHoy : Color.White;
        Color colorTexto = Tema.Texto;
        bool cubierta = estado == null && Cubierta(elemento, dia) != null;
        if (estado != null) (fondoCasilla, colorTexto) = ColorEstado(estado);
        else if (seleccionada) fondoCasilla = Tema.AcentoSuave;
        else if (cubierta) fondoCasilla = FondoCubierta;

        using (var relleno = new SolidBrush(fondoCasilla))
            g.FillRectangle(relleno, r);
        using (var borde = new Pen(Tema.LineaTabla))
        {
            g.DrawLine(borde, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
            g.DrawLine(borde, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
        }
        // Línea más marcada al empezar cada semana
        if (dia.DayOfWeek == DayOfWeek.Monday)
            using (var semana = new Pen(LineaSemana))
                g.DrawLine(semana, r.Left, r.Top, r.Left, r.Bottom - 1);

        if (estado != null)
            TextRenderer.DrawText(g, estado, Tema.FuentePequenaNegrita, r, colorTexto,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        else if (cubierta)
            TextRenderer.DrawText(g, "✓", Tema.FuentePequena, r, TextoCubierta,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (seleccionada)
        {
            using var marco = new Pen(Tema.Acento, 2);
            g.DrawRectangle(marco, r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3);
        }
        e.Handled = true;
    }

    // Letra del día encima y número debajo; hoy, en el color de la aplicación
    private static void PintarCabeceraDia(DataGridViewCellPaintingEventArgs e, DateTime dia)
    {
        var g = e.Graphics!;
        var r = e.CellBounds;
        bool hoy = dia == DateTime.Today;
        using (var fondo = new SolidBrush(hoy ? Tema.AcentoSuave : Tema.CabeceraTabla))
            g.FillRectangle(fondo, r);
        var color = hoy ? Tema.Acento : Tema.Suave;
        string letra = Componentes.Es.DateTimeFormat.GetShortestDayName(dia.DayOfWeek).ToUpper();
        var arriba = new Rectangle(r.X, r.Y + 4, r.Width, r.Height / 2 - 2);
        var abajo = new Rectangle(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2 - 4);
        TextRenderer.DrawText(g, letra, Tema.FuenteEtiqueta, arriba, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom);
        TextRenderer.DrawText(g, dia.Day.ToString(), Tema.FuenteEtiqueta, abajo, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
        e.Handled = true;
    }

    private void PintarZona(object? sender, DataGridViewRowPostPaintEventArgs e)
    {
        if (grid.Rows[e.RowIndex].Tag is not LimpiezaZona zona) return;
        var r = new Rectangle(e.RowBounds.Left + 8, e.RowBounds.Top, grid.ClientSize.Width - 16, e.RowBounds.Height);
        string titulo = zona.Codigo != null ? $"{zona.Nombre}   ·   {zona.Codigo}" : zona.Nombre;
        TextRenderer.DrawText(e.Graphics, titulo, Tema.FuenteNegrita, r, Tema.Acento,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private string TextoAyuda(int fila, int columna)
    {
        if (columna == colIncidencias && Elemento(fila) is LimpiezaElemento conTexto)
            return incidencias.GetValueOrDefault(conTexto.Id) ?? "";
        if (Casilla(fila, columna) is not var (elemento, dia)) return "";

        string titulo = $"{elemento.Nombre} · {dia.ToString("ddd d MMM", Componentes.Es)}";
        if (hechas.TryGetValue((elemento.Id, dia), out var hecha))
            return $"{titulo}\n{hecha.Estado} · {EstadoLimpieza.Nombre(hecha.Estado)} · marcado por {hecha.HechaPor}";
        if (Cubierta(elemento, dia) is LimpiezaHecha antes)
            return $"{titulo}\nYa hecho {LimpiezaServicio.NombrePeriodo(elemento.Frecuencia)}: " +
                   $"{antes.Fecha.ToString("ddd d MMM", Componentes.Es)}, por {antes.HechaPor}";
        return dia > DateTime.Today ? $"{titulo}\nTodavía no ha llegado" : $"{titulo}\nSin marcar";
    }

    // La limpieza (X) de otro día del periodo de ese elemento (semana, mes...), si la hay
    private LimpiezaHecha? Cubierta(LimpiezaElemento elemento, DateTime dia) =>
        LimpiezaServicio.HechaEnPeriodo(elemento, dia, porElemento[elemento.Id]);

    private void Reindexar() => porElemento = hechas.Values.ToLookup(h => h.ElementoId);

    // Marcar casillas

    // Al pulsar una casilla: X, P o R, y "Quitar" si ya tiene algo
    private void ElegirMarca(LimpiezaElemento elemento, DateTime dia, int fila, int columna)
    {
        if (dia > DateTime.Today)
        {
            Mensajes.Aviso(this, "Día sin llegar", "No se puede marcar un día que todavía no ha llegado.");
            return;
        }
        string? actual = hechas.GetValueOrDefault((elemento.Id, dia))?.Estado;
        var panel = new ElegirOpcion($"{elemento.Nombre} · {dia.ToString("ddd d MMM", Componentes.Es)}",
            EstadoLimpieza.Todos.Select(e => (e, $"{e}  {EstadoLimpieza.Nombre(e)}", true)).ToList(),
            actual, textoQuitar: actual != null ? "Quitar" : null);
        var celda = grid.GetCellDisplayRectangle(columna, fila, false);
        panel.Abrir(this, grid.PointToScreen(new Point(celda.Left, celda.Bottom)), () =>
        {
            if (panel.Quitar) Marcar(new[] { (elemento.Id, dia) }, null);
            else if (panel.Elegida is string elegida) Marcar(new[] { (elemento.Id, dia) }, elegida);
        });
    }

    private static readonly Dictionary<Keys, string> Teclas = new()
    {
        [Keys.X] = EstadoLimpieza.Limpieza,
        [Keys.P] = EstadoLimpieza.Parada,
        [Keys.R] = EstadoLimpieza.Revisado
    };

    private void TeclaPulsada(object? sender, KeyEventArgs e)
    {
        if (e.Modifiers != Keys.None || grid.IsCurrentCellInEditMode) return;
        string? estado;
        if (Teclas.TryGetValue(e.KeyCode, out var marca)) estado = marca;
        else if (e.KeyCode is Keys.Delete or Keys.Back) estado = null;
        else return;

        var seleccion = grid.SelectedCells.Cast<DataGridViewCell>()
            .Select(c => Casilla(c.RowIndex, c.ColumnIndex))
            .OfType<(LimpiezaElemento Elemento, DateTime Dia)>()
            .Select(c => (c.Elemento.Id, c.Dia))
            .ToList();
        if (seleccion.Count == 0) return;

        e.Handled = e.SuppressKeyPress = true;
        // Los días que no han llegado no se marcan: se dejan fuera sin avisar
        if (estado != null) seleccion = seleccion.Where(c => c.Dia <= DateTime.Today).ToList();
        Marcar(seleccion, estado);
    }

    // Pone X, P o R (null = quitar) en las casillas que cambian, y se guarda en el momento
    private void Marcar(IReadOnlyCollection<(int ElementoId, DateTime Dia)> casillas, string? estado)
    {
        var cambian = casillas.Where(c => hechas.GetValueOrDefault(c)?.Estado != estado).ToList();
        if (cambian.Count == 0) return;

        try
        {
            servicio.Marcar(cambian, estado);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se puede marcar", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar la limpieza.", ex);
            return;
        }

        string nombre = Sesion.UsuarioActual?.Nombre ?? "";
        foreach (var c in cambian)
            if (estado != null) hechas[c] = new LimpiezaHecha(c.ElementoId, c.Dia, estado, nombre);
            else hechas.Remove(c);
        Reindexar();
        grid.Invalidate();
        ActualizarResumen();
    }

    private void GuardarIncidencia(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.ColumnIndex != colIncidencias || Elemento(e.RowIndex) is not LimpiezaElemento elemento) return;
        var celda = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
        string? texto = celda.Value as string;
        texto = string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
        if (texto == incidencias.GetValueOrDefault(elemento.Id)) return;

        try
        {
            servicio.GuardarIncidencia(elemento.Id, mes, texto);
        }
        catch (Exception ex) when (ex is ReglaNegocioException or DbException)
        {
            if (ex is DbException db) Mensajes.ErrorBaseDatos(this, "No se pudo guardar la incidencia.", db);
            else Mensajes.Aviso(this, "No se puede guardar", ex.Message);
            BeginInvoke(() => celda.Value = incidencias.GetValueOrDefault(elemento.Id));
            return;
        }

        if (texto == null) incidencias.Remove(elemento.Id);
        else incidencias[elemento.Id] = texto;
        BeginInvoke(() => celda.Value = texto);
    }

    // Cargar

    private void Cargar(bool recargarPlantilla)
    {
        try
        {
            if (recargarPlantilla) plantilla = servicio.ObtenerPlantilla();
            var leido = servicio.ObtenerMes(mes);
            hechas = leido.Hechas.ToDictionary(h => (h.ElementoId, h.Fecha.Date));
            Reindexar();
            incidencias = leido.Incidencias;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar la limpieza de la base de datos.", ex);
            return;
        }

        string nombreMes = mes.ToString("MMMM yyyy", Componentes.Es);
        lblMes.Text = char.ToUpper(nombreMes[0]) + nombreMes[1..];
        Construir();
    }

    private void AbrirPlantilla()
    {
        grid.EndEdit();
        using (var ventana = new FormPlantillaLimpieza())
        {
            ventana.ShowDialog(this);
            if (!ventana.HayCambiosGuardados) return;
        }
        Cargar(recargarPlantilla: true);
        if (zonaId != 0 && !plantilla.Zonas.Any(z => z.Id == zonaId))
        {
            zonaId = 0;   // la zona que se estaba viendo se ha quitado
            Construir();
        }
    }

    private void CambiarMes(DateTime nuevo)
    {
        grid.EndEdit();
        mes = LimpiezaServicio.PrimerDia(nuevo);
        Cargar(recargarPlantilla: false);
    }

    // "Este mes en lo que se ve: 40 X · 3 P · 5 R"
    private void ActualizarResumen()
    {
        var ids = grid.Rows.Cast<DataGridViewRow>().Select(f => f.Tag).OfType<LimpiezaElemento>().Select(e => e.Id).ToHashSet();
        // "hechas" trae también días de otros meses, para saber qué semanales o semestrales ya están hechos
        var marcadas = hechas.Values.Where(h => ids.Contains(h.ElementoId) && LimpiezaServicio.PrimerDia(h.Fecha) == mes).ToList();
        lblResumen.Text = marcadas.Count == 0
            ? "Nada marcado este mes en lo que se ve"
            : "Este mes en lo que se ve: " + string.Join(" · ",
                EstadoLimpieza.Todos.Select(e => $"{marcadas.Count(h => h.Estado == e)} {e}"));
    }
}
