using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Qué pide un autocontrol: sus datos, nombres, apartados, columnas y las casillas.
public class FormAutocontrol : Form
{
    private readonly AutocontrolServicio servicio = new();
    private readonly AutoMaquina maquina;

    private readonly TextBox txtNombre = new();
    private readonly TextBox txtRegistro = new();
    private readonly ListaEditable lstNombres = new("Nombres que se piden (máximo 4)", "+ Añadir nombre", "No se pide ningún nombre");
    private readonly ListaEditable lstApartados = new("Apartados", "+ Añadir apartado", "Sin apartados: todo seguido");
    private readonly ListaEditable lstColumnas = new("Columnas fijas", "+ Añadir columna", "Sin columnas: una por producto/lote");
    private readonly TextBox txtNota = new();
    private readonly CheckBox chkMecanicos = new() { Text = "Con el bloque de intervención de mecánicos", AutoSize = true };
    private readonly DataGridView grid = new();
    private readonly DataGridViewComboBoxColumn colApartado = new() { HeaderText = "APARTADO", FlatStyle = FlatStyle.Flat };
    private int siguienteNuevo;   // ids negativos para las casillas que se añaden
    private readonly FlowLayoutPanel pestanas = new() { AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 0) };
    private object? filtro;       // lo que se está viendo: un apartado (su TextBox) o un título (su texto); null = todo
    private bool hayCambios;

    private const int ColGrupo = 1, ColTexto = 2, ColTipo = 3, ColUnaVez = 4, ColAviso = 5;

    public FormAutocontrol(AutoMaquina maquina, List<AutoPunto> puntos)
    {
        this.maquina = maquina;
        Text = maquina.Id == 0 ? "Nuevo autocontrol" : $"Autocontrol · {maquina.Nombre}";
        Size = new Size(1300, 850);
        MinimumSize = new Size(1000, 650);
        StartPosition = FormStartPosition.CenterParent;
        Componentes.AjustarAPantalla(this);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(30, 20, 30, 20)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(CrearDatos(), 0, 0);
        layout.Controls.Add(pestanas, 0, 1);
        layout.Controls.Add(CrearBotonesCasillas(), 0, 2);
        layout.Controls.Add(ConfigurarGrid(), 0, 3);

        var btnGuardar = Tema.BotonPrincipal("Guardar", 160, Tema.Acento);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;
        var acciones = Componentes.Acciones(btnGuardar, btnCancelar);
        acciones.Margin = new Padding(0, 15, 0, 0);
        layout.Controls.Add(acciones, 0, 4);
        Controls.Add(layout);

        txtNombre.Text = maquina.Nombre;
        txtRegistro.Text = maquina.Registro;
        lstNombres.Valores = maquina.Nombres;
        lstApartados.Valores = maquina.Apartados;
        lstColumnas.Valores = maquina.Columnas;
        txtNota.Text = maquina.Nota ?? "";
        chkMecanicos.Checked = maquina.Mecanicos;
        siguienteNuevo = Math.Min(0, puntos.Select(p => p.Id).DefaultIfEmpty(0).Min()) - 1;

        Load += (s, e) =>
        {
            PonerApartados();
            foreach (var p in puntos)
                PonerFila(grid.Rows.Count, p);
            PonerApartados();   // las pestañas por título salen de las filas
            hayCambios = false;
        };
        foreach (var caja in new[] { txtNombre, txtRegistro, txtNota })
            caja.TextChanged += (s, e) => hayCambios = true;
        chkMecanicos.CheckedChanged += (s, e) => hayCambios = true;
        foreach (var lista in new[] { lstNombres, lstApartados, lstColumnas })
            lista.Cambiada += () => hayCambios = true;
        lstApartados.Cambiada += () => { if (IsHandleCreated) BeginInvoke(PonerApartados); };
        FormClosing += (s, e) =>
        {
            if (DialogResult != DialogResult.OK && hayCambios
                && !Mensajes.DescartarCambios(this, "Hay cambios sin guardar. ¿Salir sin guardarlos?"))
                e.Cancel = true;
        };
    }

    private Control CrearDatos()
    {
        var datos = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 3 };
        for (int i = 0; i < 3; i++)
            datos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));

        datos.Controls.Add(Campo("Nombre del autocontrol", txtNombre), 0, 0);
        datos.Controls.Add(Campo("Registro", txtRegistro), 1, 0);
        datos.Controls.Add(Campo("Nota que se ve arriba (opcional)", txtNota, lineas: 2), 2, 0);
        datos.Controls.Add(lstNombres, 0, 1);
        datos.Controls.Add(lstApartados, 1, 1);
        datos.Controls.Add(lstColumnas, 2, 1);
        datos.Controls.Add(chkMecanicos, 0, 2);
        datos.SetColumnSpan(chkMecanicos, 3);
        return datos;
    }

    private static Control Campo(string etiqueta, TextBox caja, int lineas = 1)
    {
        var campo = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Margin = new Padding(0, 0, 15, 8) };
        campo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        campo.Controls.Add(new Label { Text = etiqueta, AutoSize = true, ForeColor = Tema.Suave, Font = Tema.FuentePequena });
        if (lineas > 1)
        {
            caja.Multiline = true;
            caja.ScrollBars = ScrollBars.Vertical;
            caja.Height = lineas * 22 + 6;
        }
        caja.Dock = DockStyle.Top;
        campo.Controls.Add(caja);
        return campo;
    }

    private Control CrearBotonesCasillas()
    {
        var botones = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 8, 0, 8) };
        Button Anadir(string texto, int ancho, Action accion)
        {
            var boton = Tema.BotonSecundario(texto, ancho);
            boton.Margin = new Padding(0, 0, 10, 0);
            boton.Click += (s, e) => { grid.EndEdit(); accion(); };
            botones.Controls.Add(boton);
            return boton;
        }
        Anadir("+ Añadir casilla", 170, AnadirCasilla);
        Anadir("▲ Subir", 100, () => Mover(-1));
        Anadir("▼ Bajar", 100, () => Mover(1));
        Anadir("Eliminar casillas", 170, EliminarCasillas).ForeColor = Tema.Error;
        return botones;
    }

    private Control ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid, altoFila: 30);
        Componentes.CabeceraGris(grid);
        grid.Dock = DockStyle.Fill;
        grid.MultiSelect = false;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;

        var colTipo = new DataGridViewComboBoxColumn { HeaderText = "TIPO", FlatStyle = FlatStyle.Flat };
        colTipo.Items.AddRange(AutocontrolServicio.Tipos.Select(t => (object)t.Nombre).ToArray());
        grid.Columns.Add(colApartado);
        grid.Columns.Add("grupo", "GRUPO");
        grid.Columns.Add("casilla", "CASILLA");
        grid.Columns.Add(colTipo);
        grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "UNA VEZ POR TURNO" });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "aviso", HeaderText = "AVISO (al marcar Sí o NOK)",
            ToolTipText = "Texto que se resalta en ámbar al rellenar. En las casillas Sí/No sale al marcar Sí; en OK/NOK, al marcar NOK; "
                + "en las demás (texto, número…) se ve siempre. Vacío = sin aviso."
        });
        int[] pesos = { 110, 170, 260, 100, 80, 200 };
        for (int i = 0; i < pesos.Length; i++)
        {
            grid.Columns[i].FillWeight = pesos[i];
            grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
        }
        grid.CellValueChanged += (s, e) =>
        {
            hayCambios = true;
            if (e.RowIndex >= 0 && e.ColumnIndex == ColGrupo && lstApartados.Valores.Length == 0 && grid.IsCurrentCellInEditMode)
            {
                if (filtro is string) filtro = (grid.Rows[e.RowIndex].Cells[ColGrupo].Value as string)?.Trim();
                BeginInvoke(() => PonerPestanas([]));   // sin filtrar, para no mover el cursor
            }
            // Al elegir otro apartado en una fila, pasa a ser ese el suyo
            if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
            var celda = grid.Rows[e.RowIndex].Cells[0];
            if (celda.Value is string nombre && lstApartados.Elementos.FirstOrDefault(c => c.Text.Trim() == nombre) is { } elegido)
                celda.Tag = elegido;
        };
        grid.DataError += (s, e) => e.ThrowException = false;
        return grid;
    }

    // Las opciones de la columna APARTADO son los de la lista de arriba. Cada fila guarda en el Tag de su celda la
    // casilla de su apartado, para seguir en él aunque se le cambie el nombre o se quiten otros.
    private void PonerApartados()
    {
        grid.EndEdit();
        var elementos = lstApartados.Elementos;
        foreach (DataGridViewRow fila in grid.Rows)
            fila.Cells[0].Value = null;

        colApartado.Items.Clear();
        colApartado.Items.AddRange(lstApartados.Valores.Distinct().Cast<object>().ToArray());
        colApartado.Visible = elementos.Count > 0;
        if (filtro is TextBox caja && !elementos.Contains(caja)) filtro = null;
        if (elementos.Count == 0)
        {
            PonerPestanas(elementos);
            Filtrar();
            return;
        }

        foreach (DataGridViewRow fila in grid.Rows)
        {
            var suyo = fila.Cells[0].Tag is TextBox t && elementos.Contains(t) ? t : elementos[0];
            fila.Cells[0].Tag = suyo;
            fila.Cells[0].Value = suyo.Text.Trim();
        }
        PonerPestanas(elementos);
        Filtrar();
    }

    // "Todas" y una pestaña por apartado; si la hoja no tiene apartados, una por cada título (grupo). Cada botón
    // guarda en su Tag lo que enseña (null = Todas). Los que ya están no se vuelven a crear: esto puede llegar
    // mientras se está pulsando uno de ellos (al salir de la casilla del nombre).
    private void PonerPestanas(List<TextBox> elementos)
    {
        var claves = elementos.Count > 0
            ? elementos.Cast<object>().ToList()
            : grid.Rows.Cast<DataGridViewRow>().Select(f => (f.Cells[ColGrupo].Value as string)?.Trim() ?? "")
                .Where(g => g != "").Distinct().Cast<object>().ToList();
        if (filtro != null && !claves.Contains(filtro)) filtro = null;

        foreach (var sobra in pestanas.Controls.OfType<RadioButton>().ToList()
                     .Where(b => claves.Count == 0 || b.Tag != null && !claves.Contains(b.Tag)))
        {
            pestanas.Controls.Remove(sobra);
            sobra.Dispose();
        }
        if (claves.Count == 0) return;

        int posicion = 0;
        foreach (var clave in claves.Prepend(null!))
        {
            object? suya = clave;
            var boton = pestanas.Controls.OfType<RadioButton>().FirstOrDefault(b => Equals(b.Tag, suya)) ?? CrearPestana(suya);
            boton.Text = suya is TextBox t ? t.Text.Trim() : suya as string ?? "Todas";
            pestanas.Controls.SetChildIndex(boton, posicion++);
            boton.Checked = Equals(suya, filtro);
            ModuloRutinaCalidad.PintarPestana(boton);
        }
    }

    private RadioButton CrearPestana(object? suya)
    {
        var boton = new RadioButton
        {
            Tag = suya,
            Appearance = Appearance.Button,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = true,
            MinimumSize = new Size(130, 40),
            Padding = new Padding(12, 0, 12, 0),
            Margin = new Padding(0, 0, 6, 4),
            Cursor = Cursors.Hand,
            UseMnemonic = false
        };
        boton.CheckedChanged += (s, e) =>
        {
            ModuloRutinaCalidad.PintarPestana(boton);
            if (!boton.Checked || Equals(filtro, suya)) return;
            filtro = suya;
            Filtrar();
        };
        pestanas.Controls.Add(boton);
        return boton;
    }

    private void Filtrar()
    {
        grid.EndEdit();
        grid.CurrentCell = null;   // no se puede ocultar la fila en la que se está
        foreach (DataGridViewRow fila in grid.Rows)
            fila.Visible = filtro switch
            {
                null => true,
                string grupo => (fila.Cells[ColGrupo].Value as string)?.Trim() == grupo,
                _ => fila.Cells[0].Tag == filtro
            };
        if (grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(f => f.Visible) is { } primera)
            grid.CurrentCell = primera.Cells[ColTexto];
    }

    private void PonerFila(int indice, AutoPunto p)
    {
        grid.Rows.Insert(indice, 1);
        var fila = grid.Rows[indice];
        fila.Tag = p;
        var elementos = lstApartados.Elementos;
        if (elementos.Count > 0)
        {
            var suyo = elementos[Math.Clamp(p.Apartado - 1, 0, elementos.Count - 1)];
            fila.Cells[0].Tag = suyo;
            fila.Cells[0].Value = suyo.Text.Trim();
        }
        fila.Cells[ColGrupo].Value = p.Grupo;
        fila.Cells[ColTexto].Value = p.Nombre;
        fila.Cells[ColTipo].Value = AutocontrolServicio.Tipos.First(t => t.Codigo == p.Tipo).Nombre;
        fila.Cells[ColUnaVez].Value = p.UnaVez;
        fila.Cells[ColAviso].Value = p.Aviso;
    }

    private AutoPunto Leer(DataGridViewRow fila)
    {
        string? Texto(int i) => fila.Cells[i].Value as string;
        return (AutoPunto)fila.Tag! with
        {
            Apartado = Math.Max(0, Array.IndexOf(lstApartados.Valores, fila.Cells[0].Value)) + 1,
            Grupo = Texto(ColGrupo) ?? "",
            Nombre = Texto(ColTexto) ?? "",
            Tipo = AutocontrolServicio.Tipos.FirstOrDefault(t => t.Nombre == Texto(ColTipo)).Codigo ?? "",
            UnaVez = fila.Cells[ColUnaVez].Value is true,
            Aviso = Texto(ColAviso)
        };
    }

    // Debajo de la elegida y con su mismo apartado y grupo
    private void AnadirCasilla()
    {
        var actual = grid.CurrentRow;
        PonerApartados();
        if (actual != null) grid.CurrentCell = actual.Cells[ColTexto];
        // Sin ninguna elegida va al final; si el apartado que se ve está vacío, es para él
        var antes = grid.CurrentRow == null ? new AutoPunto() : Leer(grid.CurrentRow);
        if (filtro is TextBox apartado)
            antes = antes with { Apartado = lstApartados.Elementos.IndexOf(apartado) + 1 };
        else if (filtro is string grupo)
            antes = antes with { Grupo = grupo };
        int indice = grid.CurrentRow == null ? grid.Rows.Count : grid.CurrentRow.Index + 1;
        PonerFila(indice, new AutoPunto { Id = siguienteNuevo--, Apartado = antes.Apartado, Grupo = antes.Grupo });
        grid.CurrentCell = grid.Rows[indice].Cells[ColTexto];
        hayCambios = true;
    }

    // Abre la pantalla de eliminar con todas las casillas; las marcadas se quitan de la tabla al guardar allí
    private void EliminarCasillas()
    {
        grid.EndEdit();
        string Texto(DataGridViewRow f, int i) => (f.Cells[i].Value as string)?.Trim() ?? "";
        var filas = grid.Rows.Cast<DataGridViewRow>().ToList();
        var casillas = filas.Select(f => (Texto(f, 0), Texto(f, ColGrupo), Texto(f, ColTexto) is { Length: > 0 } t ? t : "(sin texto)",
            Texto(f, ColTipo))).ToList();

        using var pantalla = new FormEliminarCasillas(casillas);
        if (pantalla.ShowDialog(this) != DialogResult.OK || pantalla.Marcadas.Count == 0) return;

        grid.CurrentCell = null;
        foreach (int i in pantalla.Marcadas.OrderByDescending(i => i))
            grid.Rows.Remove(filas[i]);
        hayCambios = true;
        PonerApartados();   // por si era la última de su título
    }

    private void Mover(int paso)
    {
        if (grid.CurrentRow is not { } fila) return;
        int destino = fila.Index + paso, columna = grid.CurrentCell!.ColumnIndex;
        // Se salta las de otros apartados, que no se ven
        while (destino >= 0 && destino < grid.Rows.Count && !grid.Rows[destino].Visible)
            destino += paso;
        if (destino < 0 || destino >= grid.Rows.Count) return;
        grid.CurrentCell = null;
        grid.Rows.Remove(fila);
        grid.Rows.Insert(destino, fila);
        grid.CurrentCell = fila.Cells[columna];
        hayCambios = true;
    }

    private void Guardar()
    {
        grid.EndEdit();
        PonerApartados();
        var editada = maquina with
        {
            Nombre = txtNombre.Text,
            Registro = txtRegistro.Text,
            Nombres = lstNombres.Valores,
            Apartados = lstApartados.Valores,
            Columnas = lstColumnas.Valores,
            Nota = txtNota.Text,
            Mecanicos = chkMecanicos.Checked
        };
        try
        {
            servicio.Guardar(editada, grid.Rows.Cast<DataGridViewRow>().Select(Leer).ToList());
            DialogResult = DialogResult.OK;
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se ha guardado", ex.Message);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se ha podido guardar el autocontrol.", ex);
        }
    }
}
