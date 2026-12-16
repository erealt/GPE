using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Qué puntos se revisan en cada máquina o sección (las casillas grises de la hoja).
public class FormPlantillaRutina : Form
{
    private readonly RutinaServicio servicio = new();
    private PlantillaRutina plantilla = new(new(), new(), new());
    private readonly HashSet<(int PuntoId, int SeccionId)> aplica = new();
    private readonly DataGridView grid = new();
    private bool hayCambios;
    private string plantaElegida = Planta.Baja;
    private readonly Dictionary<string, RadioButton> pestanas = new();
    private readonly CheckBox chkOtrosPuntos = new()
    {
        Text = "Ver también los puntos que no se revisan en esta planta",
        AutoSize = true,
        Margin = new Padding(20, 14, 0, 0)
    };

    // Se ha añadido o eliminado alguna máquina, o añadido algún punto (ya está en la base aunque se cancele la plantilla)
    public bool HayNuevos { get; private set; }

    public FormPlantillaRutina()
    {
        Text = "Plantilla de la rutina de calidad";
        Size = new Size(1300, 800);
        MinimumSize = new Size(900, 500);
        StartPosition = FormStartPosition.CenterParent;
        Componentes.AjustarAPantalla(this);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(30, 20, 30, 20)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label
        {
            Text = "Elige la planta o los almacenes en las pestañas. " +
                   "Pulsa una casilla para indicar si ese punto se revisa en esa máquina. " +
                   "Pulsa la cabecera de una máquina o el nombre de un punto para cambiar toda la columna o la fila.\n" +
                   "Lo ya marcado en rondas anteriores no se pierde.",
            AutoSize = true,
            MaximumSize = new Size(1200, 0),
            ForeColor = Tema.Suave,
            Margin = new Padding(0, 0, 0, 12)
        }, 0, 0);

        var btnMaquina = Tema.BotonSecundario("+ Añadir máquina", 180);
        btnMaquina.Click += (s, e) => Anadir(esMaquina: true);
        var btnPunto = Tema.BotonSecundario("+ Añadir punto de control", 230);
        btnPunto.Click += (s, e) => Anadir(esMaquina: false);
        var btnEliminar = Tema.BotonSecundario("− Eliminar máquina", 190);
        btnEliminar.Click += (s, e) => ElegirEliminar(btnEliminar);
        var anadir = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 12) };
        foreach (var boton in new[] { btnMaquina, btnPunto, btnEliminar })
        {
            // Que crezca con el texto: con la letra ampliada de Windows no cabía
            boton.MinimumSize = boton.Size;
            boton.AutoSize = true;
            boton.Padding = new Padding(10, 0, 10, 0);
            boton.Margin = new Padding(0, 0, 10, 0);
            anadir.Controls.Add(boton);
        }
        layout.Controls.Add(anadir, 0, 1);

        layout.Controls.Add(CrearPestanasPlanta(), 0, 2);
        layout.Controls.Add(ConfigurarGrid(), 0, 3);

        var btnGuardar = Tema.BotonPrincipal("Guardar plantilla", 180, Tema.Acento);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;
        var acciones = Componentes.Acciones(btnGuardar, btnCancelar);
        acciones.Margin = new Padding(0, 15, 0, 0);
        layout.Controls.Add(acciones, 0, 4);

        Controls.Add(layout);
        Load += (s, e) => Cargar();
        FormClosing += (s, e) =>
        {
            if (DialogResult != DialogResult.OK && hayCambios
                && !Mensajes.DescartarCambios(this, "Hay cambios sin guardar. ¿Salir sin guardarlos?"))
                e.Cancel = true;
        };
    }

    private Control ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid, altoFila: 30);
        Componentes.CabeceraGris(grid);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        grid.GridColor = Tema.LineaTabla;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.AllowUserToResizeColumns = false;
        grid.MultiSelect = false;
        grid.ColumnHeadersHeight = 76;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        grid.CellPainting += Pintar;
        grid.CellClick += (s, e) =>
        {
            if (e.RowIndex < 0) return;
            var punto = (RutinaPunto)grid.Rows[e.RowIndex].Tag!;
            var secciones = e.ColumnIndex == 0
                ? SeccionesDe(plantaElegida)
                : new List<RutinaSeccion> { (RutinaSeccion)grid.Columns[e.ColumnIndex].Tag! };
            Cambiar(secciones.Select(sec => (punto.Id, sec.Id)));
        };
        grid.ColumnHeaderMouseClick += (s, e) =>
        {
            if (e.ColumnIndex <= 0) return;
            var seccion = (RutinaSeccion)grid.Columns[e.ColumnIndex].Tag!;
            // Solo los puntos que se ven en esta pestaña
            Cambiar(grid.Rows.Cast<DataGridViewRow>().Select(f => (((RutinaPunto)f.Tag!).Id, seccion.Id)));
        };
        return grid;
    }

    private List<RutinaSeccion> SeccionesDe(string planta) =>
        plantilla.Secciones.Where(s => s.Planta == planta).ToList();

    // Las mismas pestañas que en la rutina: Planta baja, Planta superior y Almacenes
    private Control CrearPestanasPlanta()
    {
        var fila = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
        foreach (string planta in Planta.Todas)
        {
            var boton = new RadioButton
            {
                Text = Planta.Nombre(planta),
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(220, 44),
                Margin = new Padding(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                Checked = planta == plantaElegida
            };
            boton.CheckedChanged += (s, e) =>
            {
                ModuloRutinaCalidad.PintarPestana(boton);
                if (!boton.Checked) return;
                plantaElegida = planta;
                Montar();
            };
            ModuloRutinaCalidad.PintarPestana(boton);
            pestanas.Add(planta, boton);
            fila.Controls.Add(boton);
        }
        chkOtrosPuntos.CheckedChanged += (s, e) => Montar();
        fila.Controls.Add(chkOtrosPuntos);
        return fila;
    }

    // Si todas estaban puestas, las quita; si no, las pone todas
    private void Cambiar(IEnumerable<(int, int)> casillas)
    {
        var lista = casillas.ToList();
        bool quitar = lista.All(aplica.Contains);
        foreach (var casilla in lista)
            if (quitar) aplica.Remove(casilla); else aplica.Add(casilla);
        hayCambios = true;
        grid.Invalidate();
    }

    private void Cargar()
    {
        try
        {
            plantilla = servicio.ObtenerPlantilla();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar la plantilla.", ex);
            return;
        }
        aplica.UnionWith(plantilla.Aplica);
        Montar();
    }

    // Las máquinas y puntos nuevos se guardan al momento; lo marcado sin guardar se mantiene
    private void Anadir(bool esMaquina)
    {
        using (var ventana = new FormNuevoRutina(esMaquina, plantaElegida))
            if (ventana.ShowDialog(this) != DialogResult.OK) return;
        HayNuevos = true;

        PlantillaRutina nueva;
        try
        {
            nueva = servicio.ObtenerPlantilla();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "Se ha añadido, pero no se pudo recargar la plantilla.", ex);
            return;
        }
        var maquinaNueva = nueva.Secciones.FirstOrDefault(n => !plantilla.Secciones.Any(s => s.Id == n.Id));
        plantilla = plantilla with { Secciones = nueva.Secciones, Puntos = nueva.Puntos };

        // Que se vea lo añadido: la máquina, en la pestaña de su planta
        if (maquinaNueva != null && maquinaNueva.Planta != plantaElegida && pestanas.ContainsKey(maquinaNueva.Planta))
            pestanas[maquinaNueva.Planta].Checked = true;   // al cambiar de pestaña ya se monta la tabla
        else
            Montar();
        if (esMaquina && grid.Columns.Count > 1)
            grid.FirstDisplayedScrollingColumnIndex = grid.Columns.Count - 1;
        else if (!esMaquina && grid.Rows.Count > 0)
            grid.FirstDisplayedScrollingRowIndex = grid.Rows.Count - 1;
    }

    // Las de la pestaña abierta. Como al añadir, se guarda al momento.
    private void ElegirEliminar(Control boton)
    {
        var secciones = SeccionesDe(plantaElegida);
        if (secciones.Count == 0)
        {
            Mensajes.Informacion(this, "Eliminar máquina", $"No hay máquinas en {Planta.Nombre(plantaElegida)}.");
            return;
        }
        var panel = new ElegirOpcion("¿Qué máquina quieres eliminar?",
            secciones.Select(s => (s.Id.ToString(), s.Nombre, true)).ToList(), null);
        panel.Abrir(this, boton.PointToScreen(new Point(0, boton.Height)), () =>
        {
            var seccion = secciones.FirstOrDefault(s => s.Id.ToString() == panel.Elegida);
            // Después de que se cierre el panel, para que la pregunta no salga por detrás
            if (seccion != null) BeginInvoke(() => Eliminar(seccion));
        });
    }

    private void Eliminar(RutinaSeccion seccion)
    {
        if (!Mensajes.Confirmar(this, "Eliminar máquina",
                $"¿Eliminar {seccion.Nombre} de la plantilla?\n\n" +
                "Lo marcado en días anteriores no se pierde. Si la vuelves a añadir con el mismo nombre, vuelve como estaba.",
                aviso: true))
            return;
        try
        {
            servicio.EliminarSeccion(seccion.Id);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo eliminar la máquina.", ex);
            return;
        }
        HayNuevos = true;
        plantilla = plantilla with { Secciones = plantilla.Secciones.Where(s => s.Id != seccion.Id).ToList() };
        Montar();
    }

    private void Montar()
    {
        grid.Rows.Clear();
        grid.Columns.Clear();

        var columnaPunto = new DataGridViewTextBoxColumn
        {
            HeaderText = "PUNTO DE CONTROL",
            Width = 220,
            Frozen = true,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        columnaPunto.DefaultCellStyle.Padding = new Padding(10, 0, 4, 0);
        columnaPunto.DefaultCellStyle.BackColor = Tema.CabeceraTabla;
        columnaPunto.DefaultCellStyle.SelectionBackColor = Tema.CabeceraTabla;
        columnaPunto.DefaultCellStyle.Font = Tema.FuentePequenaNegrita;
        grid.Columns.Add(columnaPunto);

        var secciones = SeccionesDe(plantaElegida);
        foreach (var seccion in secciones)
        {
            var columna = new DataGridViewTextBoxColumn
            {
                HeaderText = seccion.Nombre,
                Width = ModuloRutinaCalidad.AnchoColumna(seccion.Nombre),
                Tag = seccion,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            columna.HeaderCell.ToolTipText = Planta.Nombre(seccion.Planta);
            grid.Columns.Add(columna);
        }

        // Salen los puntos que se revisan en alguna máquina de esta planta y los que no se revisan
        // en ninguna (recién añadidos). Se decide al montar la pestaña: si se quita una marca,
        // la fila sigue ahí hasta cambiar de pestaña.
        var puntos = chkOtrosPuntos.Checked
            ? plantilla.Puntos
            : plantilla.Puntos.Where(p => secciones.Any(s => aplica.Contains((p.Id, s.Id)))
                                       || !aplica.Any(a => a.PuntoId == p.Id)).ToList();
        foreach (var punto in puntos)
        {
            int i = grid.Rows.Add(punto.Nombre);
            grid.Rows[i].Tag = punto;
        }
        grid.ClearSelection();
    }

    private void Pintar(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.Graphics == null || e.RowIndex < 0 || e.ColumnIndex < 1) return;
        var punto = (RutinaPunto)grid.Rows[e.RowIndex].Tag!;
        var seccion = (RutinaSeccion)grid.Columns[e.ColumnIndex].Tag!;
        bool revisa = aplica.Contains((punto.Id, seccion.Id));

        var r = e.CellBounds;
        using (var relleno = new SolidBrush(revisa ? Color.White : Tema.FondoNoRevisa))
            e.Graphics.FillRectangle(relleno, r);
        using (var borde = new Pen(Tema.LineaTabla))
        {
            e.Graphics.DrawLine(borde, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
            e.Graphics.DrawLine(borde, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
        }
        if (revisa)
            TextRenderer.DrawText(e.Graphics, "✓", Tema.FuenteNegrita, r, Tema.Acento,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        e.Handled = true;
    }

    private void Guardar()
    {
        // Las de puntos o secciones desactivados no salen en la tabla: se quedan como estaban
        var casillas = aplica.Concat(plantilla.Aplica.Where(a =>
                !plantilla.Puntos.Any(p => p.Id == a.PuntoId) || !plantilla.Secciones.Any(s => s.Id == a.SeccionId)))
            .ToHashSet();
        try
        {
            servicio.GuardarPlantilla(casillas);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar la plantilla.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
