using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Plantilla de la limpieza: las zonas (y máquinas) de cada hoja y sus tareas con la frecuencia.
// Lo que se cambia aquí es lo que sale en la hoja del escritorio y en el móvil.
// Las zonas se añaden, renombran y quitan al momento; las tareas de una zona se guardan con "Guardar tareas".
// Quitar no borra: lo marcado antes se queda guardado.
public class FormPlantillaLimpieza : Form
{
    private readonly LimpiezaServicio servicio = new();
    private PlantillaLimpieza plantilla = new(new(), new());
    private readonly ComboBox cmbHoja = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly ListBox lstZonas = new() { IntegralHeight = false, Font = Tema.FuenteOpcion, ItemHeight = 28, DrawMode = DrawMode.OwnerDrawFixed };
    private readonly Label lblZona = new() { AutoSize = true, Font = Tema.FuenteApartado, Margin = new Padding(0, 0, 0, 10) };
    private readonly DataGridView grid = new();
    private readonly Button btnGuardar = Tema.BotonPrincipal("Guardar tareas", 170);
    private readonly List<Button> botonesTareas = new();
    private int zonaElegida;          // id de la zona cuyas tareas están en la tabla
    private bool hayCambios;          // tareas cambiadas sin guardar
    private bool cambiandoZona;       // al volver atrás la lista por cancelar, que no se dispare otra vez

    // Se ha cambiado algo (zonas o tareas): el módulo tiene que recargar la plantilla
    public bool HayCambiosGuardados { get; private set; }

    public FormPlantillaLimpieza()
    {
        Text = "Plantilla de limpieza";
        Size = new Size(1200, 780);
        MinimumSize = new Size(900, 500);
        StartPosition = FormStartPosition.CenterParent;
        Componentes.AjustarAPantalla(this);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(30, 20, 30, 20)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var explicacion = new Label
        {
            Text = "Elige la hoja y la zona (o máquina) a la izquierda. A la derecha, sus tareas: escribe encima para cambiar " +
                   "el nombre y elige la frecuencia en el desplegable. Lo que cambies aquí sale en la hoja y en el móvil.\n" +
                   "Quitar una zona o una tarea no borra lo ya marcado: se sigue viendo en los meses anteriores.",
            AutoSize = true,
            MaximumSize = new Size(1100, 0),
            ForeColor = Tema.Suave,
            Margin = new Padding(0, 0, 0, 14)
        };
        layout.Controls.Add(explicacion, 0, 0);
        layout.SetColumnSpan(explicacion, 2);

        layout.Controls.Add(CrearZonas(), 0, 1);
        layout.Controls.Add(CrearTareas(), 1, 1);

        btnGuardar.Click += (s, e) => GuardarTareas();
        var btnCerrar = Tema.BotonSecundario("Cerrar", 130);
        btnCerrar.Click += (s, e) => Close();
        CancelButton = btnCerrar;
        var acciones = Componentes.Acciones(btnGuardar, btnCerrar);
        acciones.Margin = new Padding(0, 15, 0, 0);
        layout.Controls.Add(acciones, 0, 2);
        layout.SetColumnSpan(acciones, 2);

        Controls.Add(layout);
        Load += (s, e) => Cargar(null);
        FormClosing += (s, e) =>
        {
            grid.EndEdit();
            if (hayCambios && !Mensajes.DescartarCambios(this, "Hay cambios en las tareas sin guardar. ¿Salir sin guardarlos?"))
                e.Cancel = true;
        };
    }

    private Control CrearZonas()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(0, 0, 20, 0) };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        panel.Controls.Add(new Label { Text = "Hoja", AutoSize = true, Font = Tema.FuentePequenaNegrita, Margin = new Padding(0, 0, 0, 4) });
        foreach (var hoja in HojaLimpieza.Todas) cmbHoja.Items.Add(HojaLimpieza.Nombre(hoja));
        cmbHoja.Margin = new Padding(0, 0, 0, 12);
        cmbHoja.SelectedIndexChanged += (s, e) =>
        {
            if (cambiandoZona) return;
            if (!SoltarZona()) { Volver(); return; }
            LlenarZonas(null);
        };
        panel.Controls.Add(cmbHoja);

        panel.Controls.Add(new Label { Text = "Zonas o máquinas", AutoSize = true, Font = Tema.FuentePequenaNegrita, Margin = new Padding(0, 0, 0, 4) });
        lstZonas.Dock = DockStyle.Fill;
        lstZonas.BorderStyle = BorderStyle.FixedSingle;
        lstZonas.DrawItem += (s, e) =>
        {
            if (e.Index < 0) return;
            bool elegida = (e.State & DrawItemState.Selected) != 0;
            using (var fondo = new SolidBrush(elegida ? Tema.AcentoSuave : Color.White))
                e.Graphics.FillRectangle(fondo, e.Bounds);
            var zona = (LimpiezaZona)lstZonas.Items[e.Index];
            var texto = zona.Codigo == null ? zona.Nombre : $"{zona.Nombre} · {zona.Codigo}";
            TextRenderer.DrawText(e.Graphics, texto, elegida ? Tema.FuenteOpcionElegida : Tema.FuenteOpcion,
                new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height),
                elegida ? Tema.Acento : Tema.Texto, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        lstZonas.SelectedIndexChanged += (s, e) =>
        {
            if (cambiandoZona) return;
            if (!SoltarZona()) { Volver(); return; }
            MostrarTareas();
        };
        panel.Controls.Add(lstZonas);

        var btnAnadir = Tema.BotonSecundario("+ Añadir", 100);
        btnAnadir.Click += (s, e) => AnadirZona();
        var btnNombre = Tema.BotonSecundario("Cambiar nombre", 175);
        btnNombre.Click += (s, e) => RenombrarZona();
        var btnQuitar = Tema.BotonSecundario("Quitar", 90);
        btnQuitar.Click += (s, e) => QuitarZona();
        var botones = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 10, 0, 0) };
        foreach (var boton in new[] { btnAnadir, btnNombre, btnQuitar })
        {
            boton.Margin = new Padding(0, 0, 6, 0);
            botones.Controls.Add(boton);
        }
        panel.Controls.Add(botones);
        return panel;
    }

    private Control CrearTareas()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(lblZona);

        var botones = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        void Boton(string texto, int ancho, Action accion)
        {
            var boton = Tema.BotonSecundario(texto, ancho);
            boton.Margin = new Padding(0, 0, 6, 0);
            boton.Click += (s, e) => { grid.EndEdit(); accion(); };
            botones.Controls.Add(boton);
            botonesTareas.Add(boton);
        }
        Boton("+ Añadir tarea", 150, AnadirTarea);
        Boton("Quitar tarea", 130, QuitarTarea);
        Boton("▲ Subir", 100, () => Mover(-1));
        Boton("▼ Bajar", 100, () => Mover(1));
        panel.Controls.Add(botones);

        Componentes.EstiloTabla(grid, altoFila: 34);
        grid.Dock = DockStyle.Fill;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;

        var tarea = new DataGridViewTextBoxColumn
        {
            HeaderText = "TAREA",
            MaxInputLength = LimpiezaServicio.LargoNombreTarea,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        };
        var frecuencia = new DataGridViewComboBoxColumn
        {
            HeaderText = "FRECUENCIA",
            Width = 180,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            FlatStyle = FlatStyle.Flat,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox
        };
        frecuencia.Items.AddRange(LimpiezaServicio.Frecuencias.Cast<object>().ToArray());
        grid.Columns.Add(tarea);
        grid.Columns.Add(frecuencia);

        grid.CellValueChanged += (s, e) => { if (e.RowIndex >= 0) hayCambios = true; };
        // El desplegable guarda el valor al elegirlo, sin tener que salir de la celda
        grid.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell)
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.DataError += (s, e) => e.ThrowException = false;
        panel.Controls.Add(grid);
        return panel;
    }

    // Lee la plantilla y deja elegida la zona "zonaId" (o la primera de la hoja)
    private void Cargar(int? zonaId)
    {
        try
        {
            plantilla = servicio.ObtenerPlantilla();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar la plantilla de limpieza.", ex);
            return;
        }
        var zona = plantilla.Zonas.FirstOrDefault(z => z.Id == zonaId);
        cambiandoZona = true;
        cmbHoja.SelectedIndex = Math.Max(0, Array.IndexOf(HojaLimpieza.Todas, zona?.Hoja ?? HojaActual()));
        cambiandoZona = false;
        LlenarZonas(zona?.Id);
    }

    private string HojaActual() => cmbHoja.SelectedIndex < 0 ? HojaLimpieza.General : HojaLimpieza.Todas[cmbHoja.SelectedIndex];

    private LimpiezaZona? ZonaActual() => lstZonas.SelectedItem as LimpiezaZona;

    private void LlenarZonas(int? zonaId)
    {
        cambiandoZona = true;
        lstZonas.Items.Clear();
        foreach (var z in plantilla.Zonas.Where(z => z.Hoja == HojaActual()))
            lstZonas.Items.Add(z);
        var elegir = lstZonas.Items.Cast<LimpiezaZona>().FirstOrDefault(z => z.Id == zonaId);
        if (elegir != null) lstZonas.SelectedItem = elegir;
        else if (lstZonas.Items.Count > 0) lstZonas.SelectedIndex = 0;
        cambiandoZona = false;
        MostrarTareas();
    }

    private void MostrarTareas()
    {
        var zona = ZonaActual();
        zonaElegida = zona?.Id ?? 0;
        grid.Rows.Clear();
        lblZona.Text = zona == null ? "No hay ninguna zona en esta hoja" : zona.Nombre;
        foreach (var e in plantilla.Elementos.Where(e => e.ZonaId == zonaElegida))
            AnadirFila(e.Id, e.Nombre, e.Frecuencia);
        grid.ClearSelection();
        foreach (var boton in botonesTareas) boton.Enabled = zona != null;
        btnGuardar.Enabled = zona != null;
        hayCambios = false;
    }

    private int AnadirFila(int id, string nombre, string frecuencia)
    {
        var columna = (DataGridViewComboBoxColumn)grid.Columns[1];
        if (!columna.Items.Contains(frecuencia)) columna.Items.Add(frecuencia);   // por si hay alguna rara en la base
        int i = grid.Rows.Add(nombre, frecuencia);
        grid.Rows[i].Tag = id;
        return i;
    }

    // Antes de cambiar de zona u hoja: si hay tareas sin guardar, pregunta
    private bool SoltarZona()
    {
        grid.EndEdit();
        return !hayCambios || Mensajes.DescartarCambios(this,
            $"Hay cambios sin guardar en las tareas de {lblZona.Text}. ¿Descartarlos?");
    }

    // Deja la hoja y la zona como estaban (al cancelar el cambio)
    private void Volver()
    {
        var zona = plantilla.Zonas.FirstOrDefault(z => z.Id == zonaElegida);
        if (zona == null) return;
        cambiandoZona = true;
        cmbHoja.SelectedIndex = Array.IndexOf(HojaLimpieza.Todas, zona.Hoja);
        if (lstZonas.Items.Cast<LimpiezaZona>().FirstOrDefault(z => z.Id == zona.Id) is { } item)
            lstZonas.SelectedItem = item;
        cambiandoZona = false;
    }

    private void AnadirZona()
    {
        if (!SoltarZona()) return;
        string hoja = HojaActual();
        int? id = null;
        using (var ventana = new FormNombreLimpieza($"Añadir en {HojaLimpieza.Nombre(hoja)}", "Nombre de la zona o máquina", "",
                   nombre => id = servicio.AnadirZona(plantilla, hoja, nombre)))
            if (ventana.ShowDialog(this) != DialogResult.OK) return;
        HayCambiosGuardados = true;
        hayCambios = false;
        Cargar(id);
    }

    private void RenombrarZona()
    {
        if (ZonaActual() is not { } zona) return;
        if (!SoltarZona()) return;
        using (var ventana = new FormNombreLimpieza("Cambiar nombre", "Nombre de la zona o máquina", zona.Nombre,
                   nombre => servicio.RenombrarZona(plantilla, zona, nombre)))
            if (ventana.ShowDialog(this) != DialogResult.OK) return;
        HayCambiosGuardados = true;
        hayCambios = false;
        Cargar(zona.Id);
    }

    private void QuitarZona()
    {
        if (ZonaActual() is not { } zona) return;
        if (!Mensajes.Confirmar(this, "Quitar " + zona.Nombre,
                $"Se quita \"{zona.Nombre}\" con sus tareas: ya no saldrá en la hoja ni en el móvil.\n" +
                "Lo marcado hasta ahora no se borra. ¿Quitarla?", aviso: true))
            return;
        try
        {
            servicio.QuitarZona(zona);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo quitar la zona.", ex);
            return;
        }
        HayCambiosGuardados = true;
        hayCambios = false;
        Cargar(null);
    }

    private void AnadirTarea()
    {
        int i = AnadirFila(0, "", "DIARIO");
        hayCambios = true;
        grid.CurrentCell = grid.Rows[i].Cells[0];
        grid.BeginEdit(true);
    }

    private void QuitarTarea()
    {
        if (grid.CurrentRow is not { } fila) return;
        string nombre = fila.Cells[0].Value as string ?? "";
        if ((int)fila.Tag! > 0 && !Mensajes.Confirmar(this, "Quitar tarea",
                $"Se quita \"{nombre}\" al guardar. Lo marcado hasta ahora no se borra. ¿Quitarla?"))
            return;
        grid.Rows.Remove(fila);
        hayCambios = true;
    }

    private void Mover(int paso)
    {
        if (grid.CurrentRow is not { } fila) return;
        int desde = fila.Index, hasta = desde + paso;
        if (hasta < 0 || hasta >= grid.Rows.Count) return;
        int columna = grid.CurrentCell?.ColumnIndex ?? 0;
        grid.Rows.RemoveAt(desde);
        grid.Rows.Insert(hasta, fila);
        grid.CurrentCell = grid.Rows[hasta].Cells[columna];
        hayCambios = true;
    }

    private void GuardarTareas()
    {
        grid.EndEdit();
        if (zonaElegida == 0) return;
        var tareas = grid.Rows.Cast<DataGridViewRow>()
            .Select(f => new LimpiezaElemento((int)f.Tag!, zonaElegida, f.Cells[0].Value as string ?? "", f.Cells[1].Value as string ?? ""));
        try
        {
            servicio.GuardarTareas(zonaElegida, tareas);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se puede guardar", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron guardar las tareas.", ex);
            return;
        }
        HayCambiosGuardados = true;
        hayCambios = false;
        Cargar(zonaElegida);
    }
}

// Ventanita para escribir el nombre de una zona o máquina. "guardar" lo guarda (y avisa con
// ReglaNegocioException si no vale); si va bien, se cierra.
public class FormNombreLimpieza : Form
{
    private readonly CamposFormulario campos = new();
    private readonly TextBox txtNombre = new() { Width = 420, MaxLength = LimpiezaServicio.LargoNombreZona };
    private readonly Action<string> guardar;

    public FormNombreLimpieza(string titulo, string etiqueta, string valor, Action<string> guardar)
    {
        this.guardar = guardar;
        Text = titulo;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(30, 20, 30, 20) };
        txtNombre.Text = valor;
        layout.Controls.Add(campos.Campo(etiqueta, txtNombre));

        var btnAceptar = Tema.BotonPrincipal("Aceptar", 130);
        btnAceptar.Click += (s, e) => Aceptar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        AcceptButton = btnAceptar;
        CancelButton = btnCancelar;
        layout.Controls.Add(Componentes.Acciones(btnAceptar, btnCancelar));
        Controls.Add(layout);
    }

    private void Aceptar()
    {
        try
        {
            guardar(txtNombre.Text);
        }
        catch (ReglaNegocioException ex)
        {
            campos.MarcarError(txtNombre, ex.Message);
            txtNombre.Focus();
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
