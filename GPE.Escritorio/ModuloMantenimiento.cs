using GPE.Datos;
using GPE.Logica;
using System.Data.Common;
using System.Reflection;

namespace GPE.Escritorio;

// Controles de una inspección al mes por zonas, según el ControlMensual: mantenimiento de instalaciones
// (Excel MT-RG21) y frágiles (Excel CP-RG02). Una pestaña por zona y, dentro, las filas de la hoja y los meses
// del año en columnas. Cada casilla, correcto o incorrecto; desde una incorrecta se abre la incidencia, como
// en la rutina de calidad. Se guarda al marcar.
public class ModuloMantenimiento : UserControl
{
    private const int AnchoRequisitoMinimo = 300;

    // Columnas estrechas (ENE, FEB... y el símbolo en la casilla), para que quepan los doce meses sin desplazar
    private const int AnchoMes = 56;
    private const string ClaveIncidencia = "INCIDENCIA";

    private const int ZonaRoturas = -1;   // la pestaña "Registro de roturas" de frágiles, que no es una zona

    private readonly ControlMensual control;
    private readonly MantenimientoServicio servicio;
    private PlantillaMantenimiento plantilla = new(new(), new());
    private int anio = DateTime.Today.Year;
    private int zonaId;
    private Dictionary<(int RequisitoId, DateTime Mes), MantResultado> resultados = new();
    private Dictionary<DateTime, MantInspeccion> inspecciones = new();

    private readonly Label lblAnio = new();
    private readonly Label lblResumen = new();
    private readonly FlowLayoutPanel pestanas = new();
    private readonly Dictionary<int, BotonZona> botonesZona = new();
    private readonly List<Control> filasZonas = new();   // etiquetas y botones de zonas, que se ocultan en roturas
    private BotonZona? btnRevision, btnRoturas;
    private int ultimaZona;
    private readonly DataGridView grid = new();
    private PanelRoturas? roturas;        // solo en frágiles
    private Control? leyenda, filtroElemento;
    private readonly ToolTip ayuda = new();

    private static readonly Color FondoMesActual = Color.FromArgb(250, 248, 255);
    private static readonly Color LineaSuave = Color.FromArgb(218, 222, 216);   // todas las líneas de la tabla

    public ModuloMantenimiento(ControlMensual control)
    {
        this.control = control;
        servicio = new MantenimientoServicio(control);
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => Cargar(recargarPlantilla: true);
    }

    private Control CrearContenido()
    {
        // Lo de arriba, lo más bajo posible: el sitio es para la tabla
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(24, 14, 24, 12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // zonas: si no caben, en varias filas
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        pestanas.Dock = DockStyle.Fill;
        pestanas.AutoSize = true;
        pestanas.WrapContents = true;
        pestanas.Padding = new Padding(0, 8, 0, 0);

        var tabla = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        tabla.Controls.Add(ConfigurarGrid());
        if (control == ControlMensual.Fragiles)
        {
            roturas = new PanelRoturas { Dock = DockStyle.Fill, Visible = false };
            roturas.Cambiado += (s, e) => ActualizarResumen();
            tabla.Controls.Add(roturas);
        }

        layout.Controls.Add(CrearCabecera(), 0, 0);
        layout.Controls.Add(CrearBarra(), 0, 1);
        layout.Controls.Add(pestanas, 0, 2);
        layout.Controls.Add(tabla, 0, 3);
        return layout;
    }

    // Filtro por elemento (LINEA 1, AWEMA MINI 2...) de la zona elegida
    private const string TodosLosElementos = "Todos";
    private readonly ComboBox cmbElemento = new();
    private string? elemento;          // null = todos
    private int zonaDeLosElementos = -1;
    private bool llenandoElementos;

    private Control CrearFiltroElemento()
    {
        cmbElemento.Width = 260;
        cmbElemento.DropDownWidth = 420;
        cmbElemento.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbElemento.MaxDropDownItems = 25;
        cmbElemento.Margin = new Padding(0, 6, 0, 0);
        cmbElemento.SelectedIndexChanged += (s, e) =>
        {
            if (llenandoElementos) return;
            elemento = cmbElemento.SelectedItem as string is string elegido && elegido != TodosLosElementos ? elegido : null;
            grid.ClearSelection();
            Construir();
        };
        var panel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 16, 0) };
        panel.Controls.Add(new Label
        {
            Text = char.ToUpper(control.ColumnaGrupo![0]) + control.ColumnaGrupo[1..].ToLower(),
            AutoSize = true,
            ForeColor = Tema.Suave,
            Margin = new Padding(0, 10, 6, 0)
        });
        panel.Controls.Add(cmbElemento);
        return panel;
    }
    // Al cambiar de zona, sus elementos; el elegido se mantiene si sigue en la lista
    private void LlenarElementos()
    {
        if (control.ColumnaGrupo == null) return;
        var grupos = plantilla.Requisitos.Where(r => r.ZonaId == zonaId && r.Grupo != null)
            .Select(r => r.Grupo!).Distinct().ToList();
        if (zonaDeLosElementos != zonaId || (elemento != null && !grupos.Contains(elemento))) elemento = null;
        zonaDeLosElementos = zonaId;

        llenandoElementos = true;
        cmbElemento.Items.Clear();
        cmbElemento.Items.Add(TodosLosElementos);
        cmbElemento.Items.AddRange(grupos.ToArray<object>());
        cmbElemento.SelectedItem = elemento ?? TodosLosElementos;
        llenandoElementos = false;
    }

    // Título y descripción; en frágiles, a la derecha, el cambio entre la revisión mensual y las roturas
    private Control CrearCabecera()
    {
        var titulos = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        titulos.Controls.Add(new Label
        {
            Text = control.Descripcion,
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = Tema.Suave
        });
        titulos.Controls.Add(new Label
        {
            Text = control.Titulo,
            Dock = DockStyle.Top,
            Height = 46,
            Font = Tema.FuenteTitulo,
            ForeColor = Tema.Texto
        });
        if (roturas == null) return titulos;

        btnRevision = new BotonZona("Revisión mensual", subrayado: true);
        btnRevision.Click += (s, e) => ElegirZona(ultimaZona);
        btnRoturas = new BotonZona("Registro de roturas", subrayado: true);
        btnRoturas.Click += (s, e) => ElegirZona(ZonaRoturas);
        btnRoturas.Margin = new Padding(0);
        var vistas = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Bottom, Margin = new Padding(0, 0, 0, 10) };
        vistas.Controls.Add(btnRevision);
        vistas.Controls.Add(btnRoturas);

        var cabecera = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        cabecera.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        cabecera.Controls.Add(titulos, 0, 0);
        cabecera.Controls.Add(vistas, 1, 0);
        return cabecera;
    }
    // El año con flechas y el resumen; a la derecha, recargar
    private Control CrearBarra()
    {
        var barra = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            BackColor = Color.White,
            Padding = new Padding(12, 7, 12, 0),
            Margin = new Padding(0)
        };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        lblAnio.AutoSize = false;
        lblAnio.Size = new Size(64, 38);
        lblAnio.TextAlign = ContentAlignment.MiddleCenter;
        lblAnio.Font = Tema.FuenteNegrita;
        lblAnio.Margin = new Padding(0, 0, 6, 0);

        Button Flecha(string texto, int anios)
        {
            var boton = Tema.BotonSecundario(texto, 40);
            boton.Height = 38;
            boton.Margin = new Padding(0, 0, 6, 0);
            boton.Click += (s, e) => CambiarAnio(anio + anios);
            return boton;
        }
        var btnEsteAnio = Tema.BotonSecundario("Este año", 90);
        btnEsteAnio.Height = 38;
        btnEsteAnio.Margin = new Padding(0, 0, 18, 0);
        btnEsteAnio.Click += (s, e) => CambiarAnio(DateTime.Today.Year);

        lblResumen.AutoSize = true;
        lblResumen.ForeColor = Tema.Suave;
        lblResumen.Margin = new Padding(0, 10, 0, 0);

        var filtros = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        filtros.Controls.Add(Flecha("◀", -1));
        filtros.Controls.Add(lblAnio);
        filtros.Controls.Add(Flecha("▶", 1));
        filtros.Controls.Add(btnEsteAnio);
        if (control.ColumnaGrupo != null) filtros.Controls.Add(filtroElemento = CrearFiltroElemento());
        filtros.Controls.Add(lblResumen);

        var btnRecargar = Tema.BotonSecundario("Recargar", 110);
        btnRecargar.Height = 38;
        btnRecargar.Margin = new Padding(0);
        btnRecargar.Click += (s, e) => Cargar(recargarPlantilla: true);
        ayuda.SetToolTip(btnRecargar, "Ver lo que hayan marcado otras personas");

        barra.Controls.Add(filtros, 0, 0);
        barra.Controls.Add(leyenda = CrearLeyenda(), 1, 0);
        barra.Controls.Add(btnRecargar, 2, 0);
        return barra;
    }

    // Qué significa cada símbolo; cómo se marca, al dejar el ratón encima
    private Control CrearLeyenda()
    {
        var leyenda = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 7, 12, 0) };
        string como = "Pulsa una casilla y elige; se guarda en el momento."
            + (control.ConObservaciones ? " Esquina morada: tiene observaciones. Cuadrado gris: tiene fotos." : "");
        foreach (string estado in MantenimientoServicio.Estados)
        {
            var (fondo, texto) = Tema.ColorEstadoCasilla(estado);
            var etiqueta = new Label
            {
                Text = $"{Simbolo(estado)}  {MantenimientoServicio.NombreEstado(estado)} ({Tecla(estado)})",
                AutoSize = true,
                BackColor = fondo,
                ForeColor = texto,
                Font = Tema.FuenteEtiqueta,
                Padding = new Padding(6, 3, 6, 3),
                Margin = new Padding(0, 0, 8, 0)
            };
            ayuda.SetToolTip(etiqueta, como);
            leyenda.Controls.Add(etiqueta);
        }
        return leyenda;
    }
    // Las zonas como píldoras, una fila por planta. En frágiles, encima, el cambio entre la revisión
    // mensual y el registro de roturas.
    private void CrearPestanas()
    {
        pestanas.SuspendLayout();
        foreach (Control anterior in pestanas.Controls.Cast<Control>().ToList()) anterior.Dispose();
        pestanas.Controls.Clear();
        botonesZona.Clear();
        filasZonas.Clear();

        if (!(zonaId == ZonaRoturas && roturas != null) && !plantilla.Zonas.Any(z => z.Id == zonaId))
            zonaId = plantilla.Zonas.FirstOrDefault()?.Id ?? 0;

        foreach (var (titulo, zonas) in ZonasPorPlanta.Agrupar(plantilla.Zonas))
        {
            if (titulo != null)
            {
                var etiqueta = new Label
                {
                    Text = titulo.ToUpper(),
                    Size = new Size(144, 30),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = Tema.FuenteEtiqueta,
                    ForeColor = Tema.Suave,
                    Margin = new Padding(0, 0, 6, 6)
                };
                pestanas.Controls.Add(etiqueta);
                filasZonas.Add(etiqueta);
            }
            foreach (var (zona, nombre) in zonas)
            {
                int id = zona.Id;
                var boton = new BotonZona(nombre);
                boton.Click += (s, e) => ElegirZona(id);
                botonesZona[id] = boton;
                pestanas.Controls.Add(boton);
                filasZonas.Add(boton);
            }
            pestanas.SetFlowBreak(filasZonas[^1], true);
        }
        pestanas.ResumeLayout();
        MarcarZona();
    }

    private void ElegirZona(int id)
    {
        if (id == zonaId) return;
        zonaId = id;
        MarcarZona();
        Construir();
    }

    private void MarcarZona()
    {
        bool enRoturas = zonaId == ZonaRoturas;
        if (!enRoturas) ultimaZona = zonaId;
        if (btnRevision != null) btnRevision.Elegido = !enRoturas;
        if (btnRoturas != null) btnRoturas.Elegido = enRoturas;
        foreach (var fila in filasZonas) fila.Visible = !enRoturas;
        foreach (var (id, boton) in botonesZona) boton.Elegido = id == zonaId;
    }

    // Tabla

    private Control ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid, altoFila: 34, tarjetas: false);
        grid.Dock = DockStyle.Fill;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.None;   // las líneas las pinta PintarCasilla, todas iguales
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        grid.AllowUserToResizeColumns = false;
        grid.AllowUserToOrderColumns = false;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.MultiSelect = true;
        grid.ReadOnly = true;
        grid.ShowCellToolTips = true;
        grid.ColumnHeadersHeight = 52;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        grid.DefaultCellStyle.SelectionForeColor = Tema.Texto;

        // Sin esto, al desplazar quedan restos de letras entre las filas
        typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(grid, true);
        grid.CellPainting += PintarCasilla;
        grid.RowPostPaint += PintarTituloElemento;
        grid.KeyDown += TeclaPulsada;
        grid.CellMouseClick += (s, e) =>
        {
            if (e.Button != MouseButtons.Left || ModifierKeys != Keys.None || grid.SelectedCells.Count != 1) return;
            if (Casilla(e.RowIndex, e.ColumnIndex) is var (requisito, mes))
                ElegirMarca(requisito, mes, e.RowIndex, e.ColumnIndex);
        };
        grid.CellToolTipTextNeeded += (s, e) => e.ToolTipText = TextoAyuda(e.RowIndex, e.ColumnIndex);
        return grid;
    }

    // Rehace la tabla con los requisitos de la zona elegida y los meses del año
    private void Construir()
    {
        if (MostrarRoturas()) return;
        grid.SuspendLayout();
        grid.Rows.Clear();
        grid.Columns.Clear();

        var requisito = new DataGridViewTextBoxColumn
        {
            HeaderText = control.ColumnaFilas,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = AnchoRequisitoMinimo,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        requisito.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        requisito.DefaultCellStyle.Font = control.ColumnaGrupo != null ? Tema.FuentePequena : Tema.FuentePequenaNegrita;
        requisito.DefaultCellStyle.Padding = new Padding(control.ColumnaGrupo != null ? 22 : 10, 7, 8, 7);
        requisito.HeaderCell.Style.Padding = new Padding(10, 0, 4, 0);
        grid.Columns.Add(requisito);

        for (int m = 1; m <= 12; m++)
        {
            var mes = new DateTime(anio, m, 1);
            var columna = new DataGridViewTextBoxColumn
            {
                HeaderText = NombreMes(mes),   // la cabecera la pinta PintarCabeceraMes
                Width = AnchoMes,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Tag = mes,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            columna.HeaderCell.ToolTipText = AyudaMes(mes);
            grid.Columns.Add(columna);
        }

        LlenarElementos();
        string? grupoAnterior = null;
        foreach (var r in plantilla.Requisitos.Where(r => r.ZonaId == zonaId && (elemento == null || r.Grupo == elemento)))
        {
            // Frágiles: cada ELEMENTO, un título a todo lo ancho encima de sus filas
            if (r.Grupo != null && r.Grupo != grupoAnterior)
            {
                var titulo = new DataGridViewRow { Tag = r.Grupo };
                titulo.CreateCells(grid);
                titulo.DefaultCellStyle.Padding = new Padding(0, 9, 0, 9);
                grid.Rows.Add(titulo);
                grupoAnterior = r.Grupo;
            }
            var fila = new DataGridViewRow { Tag = r };
            fila.CreateCells(grid);
            // Los saltos de línea de las celdas del Excel; la tabla de Windows necesita "\r\n"
            fila.Cells[0].Value = r.Nombre.ReplaceLineEndings("\r\n");
            grid.Rows.Add(fila);
        }

        grid.ResumeLayout();
        grid.ClearSelection();
        ActualizarResumen();
    }

    // En la pestaña de roturas, su panel en el sitio de la tabla, sin leyenda ni filtro. true si es esa.
    private bool MostrarRoturas()
    {
        if (roturas == null) return false;
        bool enRoturas = zonaId == ZonaRoturas;
        roturas.Visible = enRoturas;
        grid.Visible = !enRoturas;
        leyenda!.Visible = !enRoturas;
        if (filtroElemento != null) filtroElemento.Visible = !enRoturas;
        if (!enRoturas) return false;

        grid.ClearSelection();
        roturas.Cargar(anio);   // avisa con Cambiado, que rehace el resumen
        return true;
    }

    private static string NombreMes(DateTime mes) => mes.ToString("MMMM", Componentes.Es).ToUpper();

    private string AyudaMes(DateTime mes) => inspecciones.TryGetValue(mes, out var inspeccion)
        ? $"Inspección del {inspeccion.Fecha:dd/MM/yyyy} ({inspeccion.CreadoPor})."
        : mes > MantenimientoServicio.PrimerDia(DateTime.Today) ? "Todavía no ha llegado" : "Sin inspección";

    private MantRequisito? Requisito(int fila) =>
        fila >= 0 && fila < grid.Rows.Count ? grid.Rows[fila].Tag as MantRequisito : null;

    private (MantRequisito Requisito, DateTime Mes)? Casilla(int fila, int columna)
    {
        if (Requisito(fila) is not MantRequisito requisito || columna < 0 || columna >= grid.Columns.Count
            || grid.Columns[columna].Tag is not DateTime mes) return null;
        return (requisito, mes);
    }

    private static bool HaLlegado(DateTime mes) => mes <= MantenimientoServicio.PrimerDia(DateTime.Today);

    private void PintarCasilla(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.Graphics == null) return;
        if (e.ColumnIndex < 0) return;
        if (e.RowIndex == -1 && grid.Columns[e.ColumnIndex].Tag is DateTime mesCabecera)
        {
            PintarCabeceraMes(e, mesCabecera);
            return;
        }
        if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is string)
        {
            // Título de elemento: solo el fondo; el texto, a todo lo ancho, en PintarTituloElemento
            using (var fondoTitulo = new SolidBrush(Tema.CabeceraTabla))
                e.Graphics.FillRectangle(fondoTitulo, e.CellBounds);
            PintarLineas(e.Graphics, e.CellBounds, derecha: false);
            e.Handled = true;
            return;
        }
        if (Casilla(e.RowIndex, e.ColumnIndex) is not var (requisito, mes))
        {
            // La descripción y su cabecera: como siempre, con las mismas líneas que las casillas
            e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground
                | DataGridViewPaintParts.ContentForeground);
            PintarLineas(e.Graphics, e.CellBounds);
            e.Handled = true;
            return;
        }

        var g = e.Graphics;
        var r = e.CellBounds;
        bool seleccionada = (e.State & DataGridViewElementStates.Selected) != 0;
        var resultado = resultados.GetValueOrDefault((requisito.Id, mes));

        Color fondo = !HaLlegado(mes) ? Tema.FondoSoloLectura
            : mes == MantenimientoServicio.PrimerDia(DateTime.Today) ? FondoMesActual : Color.White;
        Color colorTexto = Tema.Texto;
        string texto = "";
        if (resultado != null)
        {
            (fondo, colorTexto) = Tema.ColorEstadoCasilla(resultado.Estado);
            texto = Simbolo(resultado.Estado);
        }
        else if (seleccionada) fondo = Tema.AcentoSuave;

        using (var relleno = new SolidBrush(fondo))
            g.FillRectangle(relleno, r);
        PintarLineas(g, r);
        TextRenderer.DrawText(g, texto, Tema.FuenteDestacada, r, colorTexto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        // Esquina morada si tiene observación, como el comentario de la rutina
        if (resultado?.Observacion != null)
        {
            using var esquina = new SolidBrush(Tema.Acento);
            g.FillPolygon(esquina, new[] { new Point(r.Right - 10, r.Top), new Point(r.Right - 1, r.Top), new Point(r.Right - 1, r.Top + 9) });
        }
        // Cuadrado gris si tiene fotos
        if (resultado?.Fotos > 0)
        {
            using var foto = new SolidBrush(Tema.Suave);
            g.FillRectangle(foto, r.Left + 4, r.Bottom - 11, 8, 6);
        }
        // Punto azul si se abrió una incidencia desde la casilla, como en la rutina
        if (resultado?.NoConformidadId != null)
        {
            using var marca = new SolidBrush(Color.FromArgb(30, 80, 170));
            g.FillEllipse(marca, r.Right - 11, r.Bottom - 11, 7, 7);
        }
        if (seleccionada)
        {
            using var marco = new Pen(Tema.Acento, 2);
            g.DrawRectangle(marco, r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3);
        }
        e.Handled = true;
    }

    // Línea de abajo y, salvo en los títulos, la de la derecha
    private static void PintarLineas(Graphics g, Rectangle r, bool derecha = true)
    {
        using var linea = new SolidBrush(LineaSuave);
        g.FillRectangle(linea, r.Left, r.Bottom - 1, r.Width, 1);
        if (derecha) g.FillRectangle(linea, r.Right - 1, r.Top, 1, r.Height);
    }

    private void PintarTituloElemento(object? sender, DataGridViewRowPostPaintEventArgs e)
    {
        if (grid.Rows[e.RowIndex].Tag is not string titulo) return;
        var r = new Rectangle(e.RowBounds.X + 10, e.RowBounds.Y, e.RowBounds.Width - 20, e.RowBounds.Height - 1);
        TextRenderer.DrawText(e.Graphics, titulo.ReplaceLineEndings(" "), Tema.FuentePequenaNegrita, r, Tema.Acento,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    // Nombre del mes y, debajo, la fecha de la inspección (la fila "Fecha:" de la hoja)
    private void PintarCabeceraMes(DataGridViewCellPaintingEventArgs e, DateTime mes)
    {
        var g = e.Graphics!;
        var r = e.CellBounds;
        bool actual = mes == MantenimientoServicio.PrimerDia(DateTime.Today);
        using (var fondo = new SolidBrush(actual ? Tema.AcentoSuave : Tema.CabeceraTabla))
            g.FillRectangle(fondo, r);
        PintarLineas(g, r);
        var color = actual ? Tema.Acento : Tema.Texto;
        var arriba = new Rectangle(r.X, r.Y + 4, r.Width, r.Height / 2 - 2);
        var abajo = new Rectangle(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2 - 4);
        TextRenderer.DrawText(g, NombreMes(mes)[..3], Tema.FuenteEtiqueta, arriba, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom);
        string fecha = inspecciones.TryGetValue(mes, out var inspeccion) ? inspeccion.Fecha.ToString("dd/MM") : "";
        TextRenderer.DrawText(g, fecha, Tema.FuenteNota, abajo, Tema.Suave,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
        e.Handled = true;
    }

    private string TextoAyuda(int fila, int columna)
    {
        if (Casilla(fila, columna) is not var (requisito, mes)) return "";
        string titulo = $"{Etiqueta(requisito)}\n{mes.ToString("MMMM yyyy", Componentes.Es)}";
        if (resultados.TryGetValue((requisito.Id, mes), out var resultado))
        {
            string texto = $"{titulo}: {MantenimientoServicio.NombreEstado(resultado.Estado)} · marcado por {resultado.MarcadoPor}";
            if (resultado.NoConformidadId != null)
                texto += $"\nIncidencia {resultado.NumeroIncidencia ?? "abierta"} (pulsa la casilla para verla)";
            if (resultado.Observacion != null)
                texto += $"\nObservaciones: {resultado.Observacion}";
            if (resultado.Fotos > 0)
                texto += $"\nFotos: {resultado.Fotos}";
            return texto;
        }
        return HaLlegado(mes) ? $"{titulo}: sin marcar" : $"{titulo}: todavía no ha llegado";
    }

    // Marcar casillas

    private static readonly Dictionary<Keys, string> Teclas = new()
    {
        [Keys.C] = EstadoCasilla.Correcto,
        [Keys.I] = EstadoCasilla.NoCorrecto
    };

    private static string Tecla(string estado) => Teclas.First(t => t.Value == estado).Key.ToString();

    // Al pulsar una casilla: correcto o incorrecto, "Quitar" si ya tiene algo y la incidencia si es incorrecta
    private void ElegirMarca(MantRequisito requisito, DateTime mes, int fila, int columna)
    {
        if (!HaLlegado(mes))
        {
            Mensajes.Aviso(this, "Mes sin llegar", "No se puede marcar un mes que todavía no ha llegado.");
            return;
        }
        var resultado = resultados.GetValueOrDefault((requisito.Id, mes));
        if (control.ConObservaciones)
        {
            ElegirMarcaConObservacion(requisito, mes, fila, columna, resultado);
            return;
        }
        var opciones = MantenimientoServicio.Estados
            .Select(e => (e, $"{Simbolo(e)}  {MantenimientoServicio.NombreEstado(e)}", true)).ToList();
        if (resultado?.NoConformidadId != null)
            opciones.Add((ClaveIncidencia, $"Ver incidencia {resultado.NumeroIncidencia}", true));
        else if (resultado?.Estado == EstadoCasilla.NoCorrecto)
            opciones.Add((ClaveIncidencia, "Abrir incidencia…", true));

        var panel = new ElegirOpcion($"{Etiqueta(requisito)} · {mes.ToString("MMMM yyyy", Componentes.Es)}",
            opciones, resultado?.Estado, textoQuitar: resultado != null ? "Quitar" : null);
        var celda = grid.GetCellDisplayRectangle(columna, fila, false);
        panel.Abrir(this, grid.PointToScreen(new Point(celda.Left, celda.Bottom)), () =>
        {
            if (panel.Quitar) Marcar(new[] { (requisito.Id, mes) }, null);
            else if (panel.Elegida == ClaveIncidencia)
            {
                // Se abre cuando el panel ya se ha cerrado del todo
                if (resultado?.NoConformidadId is int ncId) BeginInvoke(() => VerIncidencia(ncId));
                else BeginInvoke(() => AbrirIncidencia(requisito, mes));
            }
            else if (panel.Elegida is string elegida) Marcar(new[] { (requisito.Id, mes) }, elegida);
        });
    }

    // Frágiles: el panel lleva también la observación de la casilla; se guarda al cerrarlo
    private void ElegirMarcaConObservacion(MantRequisito requisito, DateTime mes, int fila, int columna, MantResultado? resultado)
    {
        string? incidencia = resultado?.NoConformidadId != null ? $"Ver incidencia {resultado.NumeroIncidencia}"
            : resultado?.Estado == EstadoCasilla.NoCorrecto ? "Abrir incidencia…" : null;
        var panel = new PanelCasillaMensual($"{Etiqueta(requisito)} · {mes.ToString("MMMM yyyy", Componentes.Es)}",
            resultado?.Estado, resultado?.Observacion, resultado?.Fotos ?? 0, incidencia);
        var celda = grid.GetCellDisplayRectangle(columna, fila, false);
        panel.Abrir(this, grid.PointToScreen(new Point(celda.Left, celda.Bottom)), () =>
        {
            if (panel.Quitar)
            {
                Marcar(new[] { (requisito.Id, mes) }, null);
                return;
            }
            if (panel.Estado != null && !Marcar(new[] { (requisito.Id, mes) }, panel.Estado)) return;
            if (panel.CambioObservacion) GuardarObservacion(requisito, mes, panel.Observacion);
            if (panel.PideFotos)
            {
                // Se abre cuando el panel ya se ha cerrado del todo
                BeginInvoke(() => VerFotos(requisito, mes));
            }
            else if (panel.PideIncidencia)
            {
                // Se abre cuando el panel ya se ha cerrado del todo
                if (resultado?.NoConformidadId is int ncId) BeginInvoke(() => VerIncidencia(ncId));
                else BeginInvoke(() => AbrirIncidencia(requisito, mes));
            }
        });
    }

    private void VerFotos(MantRequisito requisito, DateTime mes)
    {
        using (var ventana = new FormFotosCasilla(servicio, requisito.Id, mes,
            $"{Etiqueta(requisito)} · {mes.ToString("MMMM yyyy", Componentes.Es)}"))
            ventana.ShowDialog(this);
        Cargar(recargarPlantilla: false);
    }

    private void GuardarObservacion(MantRequisito requisito, DateTime mes, string? texto)
    {
        try
        {
            servicio.GuardarObservacion(requisito.Id, mes, texto);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "Observación sin guardar", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar la observación.", ex);
            return;
        }
        Cargar(recargarPlantilla: false);
    }

    // "BAÑADORA · Interior: 2 luminarias" en frágiles; el requisito tal cual en mantenimiento
    private static string Etiqueta(MantRequisito r) => r.Grupo != null ? $"{r.Grupo} · {r.Nombre}" : r.Nombre;

    private static string Simbolo(string estado) => estado == EstadoCasilla.NoCorrecto ? "✗" : "✓";

    private MantZona? ZonaActual => plantilla.Zonas.FirstOrDefault(z => z.Id == zonaId);

    private void TeclaPulsada(object? sender, KeyEventArgs e)
    {
        if (e.Modifiers != Keys.None) return;
        string? estado;
        if (Teclas.TryGetValue(e.KeyCode, out var marca)) estado = marca;
        else if (e.KeyCode == Keys.N) estado = EstadoCasilla.NoCorrecto;
        else if (e.KeyCode == Keys.Space) estado = EstadoCasilla.Correcto;
        else if (e.KeyCode is Keys.Delete or Keys.Back) estado = null;
        else return;

        var seleccion = grid.SelectedCells.Cast<DataGridViewCell>()
            .Select(c => Casilla(c.RowIndex, c.ColumnIndex))
            .OfType<(MantRequisito Requisito, DateTime Mes)>()
            .Where(c => HaLlegado(c.Mes))   // los meses que no han llegado se dejan fuera sin avisar
            .Select(c => (c.Requisito.Id, c.Mes))
            .ToList();
        if (seleccion.Count == 0) return;

        e.Handled = e.SuppressKeyPress = true;
        Marcar(seleccion, estado);
    }

    // Pone correcto o incorrecto (null = quitar) en las casillas que cambian, y se guarda en el momento
    // false si no se ha podido guardar
    private bool Marcar(IReadOnlyCollection<(int RequisitoId, DateTime Mes)> casillas, string? estado)
    {
        var cambian = casillas.Where(c => resultados.GetValueOrDefault(c)?.Estado != estado).ToList();
        if (cambian.Count == 0) return true;

        // Una casilla con incidencia no se deja en blanco: se perdería a qué incidencia lleva
        if (estado == null && cambian.Any(c => resultados.GetValueOrDefault(c)?.NoConformidadId != null))
        {
            if (cambian.Count == 1)
            {
                Mensajes.Aviso(this, "Casilla con incidencia",
                    "Esta casilla tiene una incidencia abierta desde ella. Se puede cambiar a correcto, pero no dejarla en blanco.");
                return false;
            }
            cambian = cambian.Where(c => resultados.GetValueOrDefault(c)?.NoConformidadId == null).ToList();
            if (cambian.Count == 0) return false;
        }

        // Tampoco las que tienen fotos: se perderían
        if (estado == null && cambian.Any(c => resultados.GetValueOrDefault(c)?.Fotos > 0))
        {
            if (cambian.Count == 1)
            {
                Mensajes.Aviso(this, "Casilla con fotos", MantenimientoServicio.MensajeConFotos);
                return false;
            }
            cambian = cambian.Where(c => (resultados.GetValueOrDefault(c)?.Fotos ?? 0) == 0).ToList();
            if (cambian.Count == 0) return false;
        }

        try
        {
            servicio.Marcar(cambian, estado);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se puede marcar", ex.Message);
            return false;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar la marca.", ex);
            return false;
        }
        Cargar(recargarPlantilla: false);   // así sale también la fecha de la inspección si era la primera casilla del mes
        return true;
    }

    private void AbrirIncidencia(MantRequisito requisito, DateTime mes)
    {
        if (ZonaActual is not MantZona zona) return;
        var fecha = inspecciones.GetValueOrDefault(mes)?.Fecha ?? MantenimientoServicio.FechaPropuesta(mes);

        int ncId;
        using (var ficha = new FormNoConformidad(null, servicio.BorradorIncidencia(fecha, zona, requisito)))
        {
            if (ficha.ShowDialog(this) != DialogResult.OK) return;
            ncId = ficha.IdGuardado;
        }

        try
        {
            servicio.Vincular(requisito.Id, mes, ncId);
        }
        catch (Exception ex) when (ex is DbException or ReglaNegocioException)
        {
            Mensajes.Aviso(this, "Incidencia sin apuntar", "La incidencia se ha guardado, pero no se ha podido apuntar en la casilla.\n\n" + ex.Message);
        }
        Cargar(recargarPlantilla: false);
    }

    private void VerIncidencia(int id)
    {
        NoConformidad? nc;
        try
        {
            nc = new NoConformidadServicio().ObtenerRegistro(id);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar la incidencia.", ex);
            return;
        }
        if (nc == null)
        {
            Mensajes.Informacion(this, "Incidencia no encontrada", "Esta incidencia ya no existe: puede que otro usuario la haya borrado.");
            return;
        }

        using (var ficha = new FormNoConformidad(nc))
            ficha.ShowDialog(this);
        Cargar(recargarPlantilla: false);   // el número puede haber cambiado
    }

    // Cargar

    private void Cargar(bool recargarPlantilla)
    {
        try
        {
            if (recargarPlantilla) plantilla = servicio.ObtenerPlantilla();
            var leido = servicio.ObtenerAnio(anio);
            resultados = leido.Resultados.ToDictionary(r => (r.RequisitoId, r.Mes.Date));
            inspecciones = leido.Inspecciones.ToDictionary(i => i.Mes.Date);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, $"No se pudo cargar de la base de datos: {control.Titulo}.", ex);
            return;
        }

        lblAnio.Text = anio.ToString();
        if (recargarPlantilla) CrearPestanas();

        // Se conserva lo seleccionado y la posición al volver a cargar tras marcar
        var seleccion = grid.SelectedCells.Cast<DataGridViewCell>().Select(c => (c.RowIndex, c.ColumnIndex)).ToList();
        int primera = grid.FirstDisplayedScrollingRowIndex;
        Construir();
        if (primera >= 0 && primera < grid.Rows.Count) grid.FirstDisplayedScrollingRowIndex = primera;
        foreach (var (f, c) in seleccion)
            if (f >= 0 && f < grid.Rows.Count && c >= 0 && c < grid.Columns.Count) grid.Rows[f].Cells[c].Selected = true;
    }

    private void CambiarAnio(int nuevo)
    {
        if (nuevo == anio) return;
        anio = nuevo;
        grid.ClearSelection();
        Cargar(recargarPlantilla: false);
    }

    // Este año: "Diciembre: 12 de 80 revisados · 1 incorrecto"; otros años, lo del año
    private void ActualizarResumen()
    {
        if (zonaId == ZonaRoturas && roturas != null)
        {
            lblResumen.Text = roturas.Resumen;
            return;
        }
        int total = plantilla.Requisitos.Count;
        if (anio == DateTime.Today.Year)
        {
            var mes = MantenimientoServicio.PrimerDia(DateTime.Today);
            var delMes = resultados.Values.Where(r => r.Mes == mes).ToList();
            string nombre = mes.ToString("MMMM", Componentes.Es);
            nombre = char.ToUpper(nombre[0]) + nombre[1..];
            lblResumen.Text = delMes.Count == 0
                ? $"{nombre}: sin hacer"
                : $"{nombre}: {delMes.Count} de {total} revisados" + Incorrectos(delMes.Count(r => r.Estado == EstadoCasilla.NoCorrecto));
        }
        else
        {
            int meses = resultados.Values.Select(r => r.Mes).Distinct().Count();
            lblResumen.Text = meses == 0
                ? "Sin inspecciones este año"
                : $"{meses} {(meses == 1 ? "mes" : "meses")} con inspección"
                  + Incorrectos(resultados.Values.Count(r => r.Estado == EstadoCasilla.NoCorrecto));
        }
    }

    private static string Incorrectos(int n) => n == 0 ? "" : $"  ·  {n} {(n == 1 ? "incorrecto" : "incorrectos")}";

}
