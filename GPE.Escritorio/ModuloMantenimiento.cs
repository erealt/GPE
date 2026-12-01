using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Mantenimiento de instalaciones (Excel MT-RG21): una inspección al mes. Una pestaña por zona y, dentro,
// los requisitos en filas y los meses del año en columnas, como la hoja. Cada casilla, correcto o incorrecto;
// desde una incorrecta se abre la incidencia, como en la rutina de calidad. Se guarda al marcar.
public class ModuloMantenimiento : UserControl
{
    private const int AnchoMes = 84, AnchoRequisitoMinimo = 360;
    private const string ClaveIncidencia = "INCIDENCIA", ClaveTodoCorrecto = "TODO", ClaveFecha = "FECHA";

    private readonly MantenimientoServicio servicio = new();
    private PlantillaMantenimiento plantilla = new(new(), new());
    private int anio = DateTime.Today.Year;
    private int zonaId;
    private Dictionary<(int RequisitoId, DateTime Mes), MantResultado> resultados = new();
    private Dictionary<DateTime, MantInspeccion> inspecciones = new();

    private readonly Label lblAnio = new();
    private readonly Label lblResumen = new();
    private readonly FlowLayoutPanel pestanas = new();
    private readonly DataGridView grid = new();
    private readonly ToolTip ayuda = new();

    private static readonly Color FondoMesActual = Color.FromArgb(250, 248, 255);

    public ModuloMantenimiento()
    {
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => Cargar(recargarPlantilla: true);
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

        pestanas.Dock = DockStyle.Fill;
        pestanas.WrapContents = false;
        pestanas.Padding = new Padding(0, 6, 0, 0);

        layout.Controls.Add(CrearCabecera(), 0, 0);
        layout.Controls.Add(CrearBarra(), 0, 1);
        layout.Controls.Add(CrearLeyenda(), 0, 2);
        layout.Controls.Add(pestanas, 0, 3);
        layout.Controls.Add(ConfigurarGrid(), 0, 4);
        return layout;
    }

    private static Control CrearCabecera()
    {
        var titulos = new Panel { Dock = DockStyle.Fill };
        titulos.Controls.Add(new Label
        {
            Text = "Control mensual de las instalaciones, por zonas (MT-RG21).",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Tema.Suave
        });
        titulos.Controls.Add(new Label
        {
            Text = "Mantenimiento de instalaciones",
            Dock = DockStyle.Top,
            Height = 50,
            Font = Tema.FuenteTitulo,
            ForeColor = Tema.Texto
        });
        return titulos;
    }

    // El año con flechas y el resumen; a la derecha, recargar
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

        lblAnio.AutoSize = false;
        lblAnio.Size = new Size(90, 40);
        lblAnio.TextAlign = ContentAlignment.MiddleCenter;
        lblAnio.Font = Tema.FuenteNegrita;
        lblAnio.Margin = new Padding(0, 10, 6, 0);

        Button Flecha(string texto, int anios)
        {
            var boton = Tema.BotonSecundario(texto, 48);
            boton.Height = 40;
            boton.Margin = new Padding(0, 10, 6, 0);
            boton.Click += (s, e) => CambiarAnio(anio + anios);
            return boton;
        }
        var btnEsteAnio = Tema.BotonSecundario("Este año", 100);
        btnEsteAnio.Height = 40;
        btnEsteAnio.Margin = new Padding(0, 10, 20, 0);
        btnEsteAnio.Click += (s, e) => CambiarAnio(DateTime.Today.Year);

        lblResumen.AutoSize = true;
        lblResumen.ForeColor = Tema.Suave;
        lblResumen.Margin = new Padding(10, 21, 0, 0);

        var filtros = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        filtros.Controls.Add(Flecha("◀", -1));
        filtros.Controls.Add(lblAnio);
        filtros.Controls.Add(Flecha("▶", 1));
        filtros.Controls.Add(btnEsteAnio);
        filtros.Controls.Add(lblResumen);

        var btnRecargar = Tema.BotonSecundario("Recargar", 110);
        btnRecargar.Height = 40;
        btnRecargar.Margin = new Padding(0, 10, 0, 0);
        btnRecargar.Click += (s, e) => Cargar(recargarPlantilla: true);
        ayuda.SetToolTip(btnRecargar, "Ver lo que hayan marcado otras personas");

        barra.Controls.Add(filtros, 0, 0);
        barra.Controls.Add(btnRecargar, 1, 0);
        return barra;
    }

    private static Control CrearLeyenda()
    {
        var leyenda = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
        foreach (string estado in MantenimientoServicio.Estados)
        {
            var (fondo, texto) = Tema.ColorEstadoCasilla(estado);
            leyenda.Controls.Add(new Label
            {
                Text = $"{OpcionesCasilla.Simbolo(estado)}  {MantenimientoServicio.NombreEstado(estado)} ({Tecla(estado)})",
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
            Text = "Pulsa una casilla y elige; se guarda en el momento. Pulsa un mes para marcarlo entero " +
                   "o cambiar la fecha de la inspección.",
            AutoSize = true,
            ForeColor = Tema.Suave,
            Font = Tema.FuentePequena,
            Margin = new Padding(4, 3, 0, 0)
        });
        return leyenda;
    }

    // Una pestaña por zona, con el aspecto de las de planta de la rutina
    private void CrearPestanas()
    {
        pestanas.SuspendLayout();
        foreach (Control control in pestanas.Controls.Cast<Control>().ToList()) control.Dispose();
        pestanas.Controls.Clear();

        if (!plantilla.Zonas.Any(z => z.Id == zonaId)) zonaId = plantilla.Zonas.FirstOrDefault()?.Id ?? 0;
        foreach (var zona in plantilla.Zonas)
        {
            int id = zona.Id;
            var boton = new RadioButton
            {
                Text = zona.Nombre,
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(TextRenderer.MeasureText(zona.Nombre, Tema.FuenteOpcionElegida).Width + 40, 44),
                Margin = new Padding(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                Checked = id == zonaId
            };
            boton.CheckedChanged += (s, e) =>
            {
                ModuloRutinaCalidad.PintarPestana(boton);
                if (!boton.Checked) return;
                zonaId = id;
                Construir();
            };
            ModuloRutinaCalidad.PintarPestana(boton);
            pestanas.Controls.Add(boton);
        }
        pestanas.ResumeLayout();
    }

    // Tabla

    private Control ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid, altoFila: 34);
        grid.Dock = DockStyle.Fill;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        grid.GridColor = Tema.LineaTabla;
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

        grid.CellPainting += PintarCasilla;
        grid.KeyDown += TeclaPulsada;
        grid.CellMouseClick += (s, e) =>
        {
            if (e.Button != MouseButtons.Left || ModifierKeys != Keys.None || grid.SelectedCells.Count != 1) return;
            if (Casilla(e.RowIndex, e.ColumnIndex) is var (requisito, mes))
                ElegirMarca(requisito, mes, e.RowIndex, e.ColumnIndex);
        };
        grid.ColumnHeaderMouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left && grid.Columns[e.ColumnIndex].Tag is DateTime mes)
                OpcionesMes(mes, e.ColumnIndex);
        };
        grid.CellToolTipTextNeeded += (s, e) => e.ToolTipText = TextoAyuda(e.RowIndex, e.ColumnIndex);
        return grid;
    }

    // Rehace la tabla con los requisitos de la zona elegida y los meses del año
    private void Construir()
    {
        grid.SuspendLayout();
        grid.Rows.Clear();
        grid.Columns.Clear();

        var requisito = new DataGridViewTextBoxColumn
        {
            HeaderText = "REQUISITOS",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = AnchoRequisitoMinimo,
            Frozen = false,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        requisito.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        requisito.DefaultCellStyle.Font = Tema.FuentePequenaNegrita;
        requisito.DefaultCellStyle.BackColor = Tema.CabeceraTabla;
        requisito.DefaultCellStyle.SelectionBackColor = Tema.CabeceraTabla;
        requisito.DefaultCellStyle.Padding = new Padding(10, 6, 8, 6);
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

        foreach (var r in plantilla.Requisitos.Where(r => r.ZonaId == zonaId))
        {
            var fila = new DataGridViewRow { Tag = r };
            fila.CreateCells(grid);
            fila.Cells[0].Value = r.Nombre;
            grid.Rows.Add(fila);
        }

        grid.ResumeLayout();
        grid.ClearSelection();
        ActualizarResumen();
    }

    private static string NombreMes(DateTime mes) => mes.ToString("MMMM", Componentes.Es).ToUpper();

    private string AyudaMes(DateTime mes) => inspecciones.TryGetValue(mes, out var inspeccion)
        ? $"Inspección del {inspeccion.Fecha:dd/MM/yyyy} ({inspeccion.CreadoPor}). Pulsa para más opciones."
        : mes > MantenimientoServicio.PrimerDia(DateTime.Today) ? "Todavía no ha llegado" : "Sin inspección. Pulsa para más opciones.";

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
        if (e.RowIndex == -1 && e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Tag is DateTime mesCabecera)
        {
            PintarCabeceraMes(e, mesCabecera);
            return;
        }
        if (Casilla(e.RowIndex, e.ColumnIndex) is not var (requisito, mes)) return;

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
            texto = $"{OpcionesCasilla.Simbolo(resultado.Estado)} {MantenimientoServicio.NombreEstado(resultado.Estado)}";
        }
        else if (seleccionada) fondo = Tema.AcentoSuave;

        using (var relleno = new SolidBrush(fondo))
            g.FillRectangle(relleno, r);
        using (var borde = new Pen(Tema.LineaTabla))
        {
            g.DrawLine(borde, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
            g.DrawLine(borde, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
        }
        TextRenderer.DrawText(g, texto, Tema.FuenteEtiqueta, r, colorTexto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        // Punto azul si se abrió una incidencia desde la casilla, como en la rutina
        if (resultado?.NoConformidadId != null)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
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

    // Nombre del mes y, debajo, la fecha de la inspección (la fila "Fecha:" de la hoja)
    private void PintarCabeceraMes(DataGridViewCellPaintingEventArgs e, DateTime mes)
    {
        var g = e.Graphics!;
        var r = e.CellBounds;
        bool actual = mes == MantenimientoServicio.PrimerDia(DateTime.Today);
        using (var fondo = new SolidBrush(actual ? Tema.AcentoSuave : Tema.CabeceraTabla))
            g.FillRectangle(fondo, r);
        using (var borde = new Pen(Tema.LineaTabla))
        {
            g.DrawLine(borde, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
            g.DrawLine(borde, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
        }
        var color = actual ? Tema.Acento : Tema.Texto;
        var arriba = new Rectangle(r.X, r.Y + 4, r.Width, r.Height / 2 - 2);
        var abajo = new Rectangle(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2 - 4);
        TextRenderer.DrawText(g, NombreMes(mes), Tema.FuenteEtiqueta, arriba, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom);
        string fecha = inspecciones.TryGetValue(mes, out var inspeccion) ? inspeccion.Fecha.ToString("dd/MM") : "";
        TextRenderer.DrawText(g, fecha, Tema.FuenteNota, abajo, Tema.Suave,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
        e.Handled = true;
    }

    private string TextoAyuda(int fila, int columna)
    {
        if (Casilla(fila, columna) is not var (requisito, mes)) return "";
        string titulo = $"{requisito.Nombre}\n{mes.ToString("MMMM yyyy", Componentes.Es)}";
        if (resultados.TryGetValue((requisito.Id, mes), out var resultado))
        {
            string texto = $"{titulo}: {MantenimientoServicio.NombreEstado(resultado.Estado)} · marcado por {resultado.MarcadoPor}";
            if (resultado.NoConformidadId != null)
                texto += $"\nIncidencia {resultado.NumeroIncidencia ?? "abierta"} (pulsa la casilla para verla)";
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
        var opciones = MantenimientoServicio.Estados
            .Select(e => (e, $"{OpcionesCasilla.Simbolo(e)}  {MantenimientoServicio.NombreEstado(e)}", true)).ToList();
        if (resultado?.NoConformidadId != null)
            opciones.Add((ClaveIncidencia, $"Ver incidencia {resultado.NumeroIncidencia}", true));
        else if (resultado?.Estado == EstadoCasilla.NoCorrecto)
            opciones.Add((ClaveIncidencia, "Abrir incidencia…", true));

        var panel = new ElegirOpcion($"{requisito.Nombre} · {mes.ToString("MMMM yyyy", Componentes.Es)}",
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

    // Al pulsar un mes: todo correcto (lo que esté en blanco en esta zona) o cambiar la fecha de la inspección
    private void OpcionesMes(DateTime mes, int columna)
    {
        if (!HaLlegado(mes))
        {
            Mensajes.Aviso(this, "Mes sin llegar", "No se puede marcar un mes que todavía no ha llegado.");
            return;
        }
        var vacias = grid.Rows.Cast<DataGridViewRow>().Select(f => f.Tag).OfType<MantRequisito>()
            .Where(r => !resultados.ContainsKey((r.Id, mes))).Select(r => (r.Id, mes)).ToList();
        var opciones = new List<(string, string, bool)>
        {
            (ClaveTodoCorrecto, vacias.Count > 0 ? $"✓  Correcto lo que está en blanco ({vacias.Count})" : "✓  No hay nada en blanco", vacias.Count > 0),
            (ClaveFecha, "Fecha de la inspección…", true)
        };
        var panel = new ElegirOpcion($"{mes.ToString("MMMM yyyy", Componentes.Es)} · {ZonaActual?.Nombre}", opciones, null);
        var cabecera = grid.GetCellDisplayRectangle(columna, -1, false);
        panel.Abrir(this, grid.PointToScreen(new Point(cabecera.Left, cabecera.Bottom)), () =>
        {
            if (panel.Elegida == ClaveTodoCorrecto) Marcar(vacias, EstadoCasilla.Correcto);
            else if (panel.Elegida == ClaveFecha) BeginInvoke(() => CambiarFecha(mes));
        });
    }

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
    private void Marcar(IReadOnlyCollection<(int RequisitoId, DateTime Mes)> casillas, string? estado)
    {
        var cambian = casillas.Where(c => resultados.GetValueOrDefault(c)?.Estado != estado).ToList();
        if (cambian.Count == 0) return;

        // Una casilla con incidencia no se deja en blanco: se perdería a qué incidencia lleva
        if (estado == null && cambian.Any(c => resultados.GetValueOrDefault(c)?.NoConformidadId != null))
        {
            if (cambian.Count == 1)
            {
                Mensajes.Aviso(this, "Casilla con incidencia",
                    "Esta casilla tiene una incidencia abierta desde ella. Se puede cambiar a correcto, pero no dejarla en blanco.");
                return;
            }
            cambian = cambian.Where(c => resultados.GetValueOrDefault(c)?.NoConformidadId == null).ToList();
            if (cambian.Count == 0) return;
        }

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
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar el mantenimiento.", ex);
            return;
        }
        Cargar(recargarPlantilla: false);   // así sale también la fecha de la inspección si era la primera casilla del mes
    }

    private void CambiarFecha(DateTime mes)
    {
        var actual = inspecciones.GetValueOrDefault(mes)?.Fecha ?? MantenimientoServicio.FechaPropuesta(mes);
        using var formulario = new FormFechaInspeccion(mes, actual);
        if (formulario.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            servicio.CambiarFecha(mes, formulario.Fecha);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se puede cambiar", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar la fecha de la inspección.", ex);
            return;
        }
        Cargar(recargarPlantilla: false);
    }

    private void AbrirIncidencia(MantRequisito requisito, DateTime mes)
    {
        if (ZonaActual is not MantZona zona) return;
        var fecha = inspecciones.GetValueOrDefault(mes)?.Fecha ?? MantenimientoServicio.FechaPropuesta(mes);

        int ncId;
        using (var ficha = new FormNoConformidad(null, MantenimientoServicio.BorradorIncidencia(fecha, zona, requisito)))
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
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar el mantenimiento de la base de datos.", ex);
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

    // Ventanita para la fecha de la inspección de un mes (solo días de ese mes, hasta hoy)
    private sealed class FormFechaInspeccion : Form
    {
        private readonly DateTimePicker dtpFecha = new();
        public DateTime Fecha => dtpFecha.Value.Date;

        public FormFechaInspeccion(DateTime mes, DateTime actual)
        {
            Text = "Fecha de la inspección";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = Tema.Fondo;
            Font = Tema.Fuente;

            var ultimo = mes.AddMonths(1).AddDays(-1);
            dtpFecha.Format = DateTimePickerFormat.Short;
            dtpFecha.MinDate = mes;
            dtpFecha.MaxDate = ultimo < DateTime.Today ? ultimo : DateTime.Today;
            dtpFecha.Value = actual < dtpFecha.MinDate ? dtpFecha.MinDate : actual > dtpFecha.MaxDate ? dtpFecha.MaxDate : actual;
            dtpFecha.Width = 160;

            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(30, 20, 30, 10) };
            string nombre = mes.ToString("MMMM yyyy", Componentes.Es);
            layout.Controls.Add(new CamposFormulario().Campo($"Día de la inspección de {nombre}", dtpFecha));

            var btnGuardar = Tema.BotonPrincipal("Guardar", 130);
            btnGuardar.DialogResult = DialogResult.OK;
            var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
            btnCancelar.DialogResult = DialogResult.Cancel;
            AcceptButton = btnGuardar;
            CancelButton = btnCancelar;
            layout.Controls.Add(Componentes.Acciones(btnGuardar, btnCancelar));
            Controls.Add(layout);
        }
    }
}
