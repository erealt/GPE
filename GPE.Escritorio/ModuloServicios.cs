using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Hoja SERVICIOS del Excel CP-RG05 en tres pestañas: empresas de servicios, productos de limpieza y transportes.
// "+ Nuevo" añade, doble clic o Enter cambia.
public class ModuloServicios : UserControl
{
    public const int PestanaServicios = 0;
    public const int PestanaLimpieza = 1;
    public const int PestanaTransportes = 2;

    // Una fila de la tabla, venga de la lista que venga. Etiquetas: columnas que se pintan como etiqueta de color.
    private record Fila(object Dato, bool Baja, string[] Celdas);

    private record Pestana(string Nombre, string Nuevo, (string Nombre, int Ancho)[] Columnas, string[] Etiquetas,
        Func<List<Fila>> Leer, Func<object?, bool> Abrir);

    private readonly ServiciosServicio servicio = new();
    private readonly Pestana[] pestanas;
    private int elegida;
    private List<Fila> filas = new();

    private readonly List<Button> botonesPestana = new();
    private readonly TextBox txtBuscar = new();
    private readonly ComboBox cmbEstado = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button btnNuevo = Tema.BotonPrincipal("+  Nuevo", 230);
    private readonly Label lblContador = new();
    private readonly DataGridView grid = new();

    public ModuloServicios()
    {
        pestanas = new[]
        {
            new Pestana("Servicios", "+  Nuevo servicio",
                new[] { ("PROVEEDOR", 260), ("FUNCIÓN", 340), ("ACCEDE A PLANTA", 100), ("PUEDE COMPROMETER", 150),
                        ("CON QUÍMICOS", 100), ("HABITUAL", 115), ("ESTADO", 160), ("INCIDENCIAS", 135), ("REVISIÓN", 110) },
                new[] { "ESTADO" }, LeerEmpresas, x => AbrirEmpresa(x as EmpresaServicio)),
            new Pestana("Productos de limpieza", "+  Nuevo producto",
                new[] { ("PRODUCTO", 260), ("PROVEEDOR", 220), ("FICHA TÉCNICA", 100), ("FS", 80), ("IMPACTO", 90),
                        ("ESTATUS", 90), ("INCIDENCIAS", 110), ("EVALUACIÓN", 110), ("REVISIÓN", 110) },
                new[] { "EVALUACIÓN" }, LeerProductos, x => AbrirProducto(x as ProductoLimpieza)),
            new Pestana("Transportes", "+  Nuevo transporte",
                new[] { ("AGENCIA", 240), ("ESTATUS", 90), ("IMPACTO", 90), ("RECLAMACIONES", 130), ("EVALUACIÓN", 110),
                        ("MEDIDAS", 320), ("REVISIÓN", 110) },
                new[] { "EVALUACIÓN" }, LeerTransportes, x => AbrirTransporte(x as Transporte))
        };

        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => Elegir(elegida);
        VisibleChanged += (s, e) => { if (Visible && Created) CargarDatos(); };
    }

    private Control CrearContenido()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(40, 30, 40, 20) };
        foreach (float alto in new[] { 95f, 52f, 90f, 40f })
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, alto));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var cabecera = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
        var titulos = new Panel { Dock = DockStyle.Fill };
        titulos.Controls.Add(new Label { Text = "Servicios, productos de limpieza y transportes (CP-RG05).", Dock = DockStyle.Top, Height = 28, ForeColor = Tema.Suave });
        titulos.Controls.Add(new Label { Text = "Servicios", Dock = DockStyle.Top, Height = 50, Font = Tema.FuenteTitulo, ForeColor = Tema.Texto });
        btnNuevo.Height = 46;
        btnNuevo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnNuevo.Margin = new Padding(0, 10, 0, 0);
        btnNuevo.Click += (s, e) => Abrir(null);
        cabecera.Controls.Add(titulos, 0, 0);
        cabecera.Controls.Add(btnNuevo, 1, 0);

        var barraPestanas = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        for (int i = 0; i < pestanas.Length; i++)
        {
            int numero = i;
            var boton = Tema.BotonSecundario(pestanas[i].Nombre, 210);
            boton.Height = 40;
            boton.Margin = new Padding(0, 0, 8, 0);
            boton.Click += (s, e) => Elegir(numero);
            botonesPestana.Add(boton);
            barraPestanas.Controls.Add(boton);
        }

        var filtros = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(15, 8, 15, 0) };
        txtBuscar.Width = 260;
        cmbEstado.Width = 130;
        cmbEstado.Items.AddRange(new object[] { CamposProveedor.FiltroActivos, CamposProveedor.FiltroBaja, CamposProveedor.FiltroTodos });
        cmbEstado.SelectedIndex = 0;
        filtros.Controls.Add(Componentes.CampoFiltro("Buscar", txtBuscar));
        filtros.Controls.Add(Componentes.CampoFiltro("Estado", cmbEstado));
        txtBuscar.TextChanged += (s, e) => Mostrar();
        cmbEstado.SelectedIndexChanged += (s, e) => Mostrar();

        lblContador.Dock = DockStyle.Fill;
        lblContador.Font = Tema.FuenteNegrita;
        lblContador.ForeColor = Tema.Texto;
        lblContador.TextAlign = ContentAlignment.MiddleLeft;

        Componentes.EstiloTabla(grid, altoFila: 46);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ShowCellToolTips = true;
        grid.ColumnHeadersHeight = 45;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        grid.DefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        EstiloProveedores.TablaMarcada(grid);
        grid.CellPainting += PintarEtiquetas;
        grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is Fila f) Abrir(f.Dato);
        };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow?.Tag is not Fila f) return;
            e.Handled = true;
            Abrir(f.Dato);
        };

        layout.Controls.Add(cabecera, 0, 0);
        layout.Controls.Add(barraPestanas, 0, 1);
        layout.Controls.Add(filtros, 0, 2);
        layout.Controls.Add(lblContador, 0, 3);
        layout.Controls.Add(grid, 0, 4);
        return layout;
    }

    // También desde la campana, para abrir la pestaña que toca
    public void Elegir(int numero)
    {
        elegida = numero;
        var pestana = pestanas[numero];
        for (int i = 0; i < botonesPestana.Count; i++)
        {
            bool esta = i == numero;
            botonesPestana[i].BackColor = esta ? Tema.Acento : Color.White;
            botonesPestana[i].ForeColor = esta ? Color.White : Tema.Texto;
        }
        btnNuevo.Text = pestana.Nuevo;

        grid.Rows.Clear();
        grid.Columns.Clear();
        foreach (var (nombre, ancho) in pestana.Columnas)
        {
            int i = grid.Columns.Add(nombre, nombre);
            grid.Columns[i].MinimumWidth = ancho;
            grid.Columns[i].FillWeight = ancho;
        }
        CargarDatos();
    }

    private void CargarDatos()
    {
        try
        {
            filas = pestanas[elegida].Leer();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron cargar los datos.", ex);
            return;
        }
        Mostrar();
    }

    private void Mostrar()
    {
        // Sin mirar mayúsculas ni tildes
        var comparar = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
        var opciones = System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace;
        string texto = txtBuscar.Text.Trim();
        string estado = cmbEstado.Text;

        var visibles = filas.Where(f =>
                (estado == CamposProveedor.FiltroTodos || f.Baja == (estado == CamposProveedor.FiltroBaja))
                && (texto == "" || f.Celdas.Any(c => comparar.IndexOf(c, texto, opciones) >= 0)))
            .ToList();

        grid.Rows.Clear();
        foreach (var f in visibles)
        {
            var fila = grid.Rows[grid.Rows.Add(f.Celdas.Cast<object>().ToArray())];
            fila.Tag = f;
            if (f.Baja) fila.DefaultCellStyle.ForeColor = Tema.Suave;
        }
        grid.ClearSelection();
        lblContador.Text = visibles.Count == 1 ? "1 en la lista" : $"{visibles.Count} en la lista";
    }

    private void PintarEtiquetas(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null) return;
        if (!pestanas[elegida].Etiquetas.Contains(grid.Columns[e.ColumnIndex].Name)) return;
        if (e.Value is not string texto || texto == CamposProveedor.SinNota) return;

        string nota = texto switch
        {
            ServiciosServicio.Supervision => "A",
            ServiciosServicio.Acompanamiento => "B",
            _ => texto
        };
        var (fondo, color) = Tema.ColorNotaProveedor(nota);
        Componentes.PintarEtiqueta(e, texto, fondo, color);
    }

    private void Abrir(object? dato)
    {
        if (pestanas[elegida].Abrir(dato)) CargarDatos();
    }

    // Celdas

    private static string T(object? valor) => valor?.ToString() is { Length: > 0 } t ? t : CamposProveedor.SinNota;
    private static string F(DateTime? fecha) => fecha?.ToString("dd/MM/yy") ?? CamposProveedor.SinNota;
    private static string SiNo(bool? valor) => valor switch { true => "SÍ", false => "NO", null => CamposProveedor.SinNota };

    private List<Fila> LeerEmpresas() => servicio.Empresas().Select(x => new Fila(x, x.Baja, new[]
    {
        x.Proveedor, T(x.Funcion), SiNo(x.AccedePlanta), SiNo(x.Compromete), SiNo(x.Quimicos), SiNo(x.Habitual),
        T(ServiciosServicio.Estado(x)), T(x.Incidencias), F(x.Revision)
    })).ToList();

    private List<Fila> LeerProductos() => servicio.Productos().Select(x => new Fila(x, x.Baja, new[]
    {
        x.Producto, T(x.Proveedor), T(x.FichaTecnica), T(x.FichaSeguridad), T(x.Impacto), T(x.Estatus), T(x.Incidencias),
        T(ServiciosServicio.Evaluacion(x.Impacto, x.Estatus, x.Incidencias)), F(x.Revision)
    })).ToList();

    private List<Fila> LeerTransportes() => servicio.Transportes().Select(x => new Fila(x, x.Baja, new[]
    {
        x.Agencia, T(x.Estatus), T(x.Impacto), T(x.Reclamaciones),
        T(ServiciosServicio.Evaluacion(x.Estatus, x.Impacto, x.Reclamaciones)), T(x.Medidas), F(x.Revision)
    })).ToList();

    // Fichas. Devuelven true si se ha guardado.

    private const string CambiadoPorOtro =
        "Otra persona lo ha cambiado mientras lo tenías abierto. Apunta lo que hayas escrito y vuelve a abrirlo.";

    private static TextBox Texto(string? valor, int largo) => new() { Text = valor ?? "", MaxLength = largo };
    private static string? Limpio(TextBox caja) => string.IsNullOrWhiteSpace(caja.Text) ? null : caja.Text.Trim();

    private static ComboBox Pregunta(bool? valor)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        combo.Items.AddRange(new object[] { CamposProveedor.SinNota, "SÍ", "NO" });
        combo.SelectedIndex = valor switch { true => 1, false => 2, null => 0 };
        return combo;
    }

    private static bool? Respuesta(ComboBox combo) => combo.SelectedIndex switch { 1 => true, 2 => false, _ => null };

    private static ComboBox Nota(byte? valor)
    {
        var combo = CamposProveedor.ComboNota(0, 3);
        CamposProveedor.PonerNota(combo, valor);
        return combo;
    }

    private static DateTimePicker Fecha(DateTime? valor)
    {
        var fecha = CamposProveedor.Fecha();
        CamposProveedor.PonerFecha(fecha, valor);
        return fecha;
    }

    private static ComboBox Estado(bool baja)
    {
        var combo = CamposProveedor.ComboEstado();
        CamposProveedor.PonerEstado(combo, baja);
        return combo;
    }

    private bool Mostrar(Form ficha)
    {
        using (ficha)
            return ficha.ShowDialog(this) == DialogResult.OK;
    }

    private bool AbrirEmpresa(EmpresaServicio? x)
    {
        x ??= new EmpresaServicio(0, "", null, null, null, null, null, null, null, false, null);
        var proveedor = Texto(x.Proveedor, 200);
        var funcion = Texto(x.Funcion, 300);
        var accede = Pregunta(x.AccedePlanta);
        var compromete = Pregunta(x.Compromete);
        var quimicos = Pregunta(x.Quimicos);
        var habitual = Pregunta(x.Habitual);
        var incidencias = Texto(x.Incidencias, 500);
        var revision = Fecha(x.Revision);
        var estado = Estado(x.Baja);

        return Mostrar(new FormFichaSencilla(x.Id == 0 ? "Nuevo servicio" : x.Proveedor, () =>
            {
                if (Limpio(proveedor) is not string nombre) return "Falta el proveedor.";
                return servicio.Guardar(x with
                {
                    Proveedor = nombre, Funcion = Limpio(funcion), AccedePlanta = Respuesta(accede),
                    Compromete = Respuesta(compromete), Quimicos = Respuesta(quimicos), Habitual = Respuesta(habitual),
                    Incidencias = Limpio(incidencias), Revision = CamposProveedor.LeerFecha(revision),
                    Baja = CamposProveedor.LeerBaja(estado)
                }) ? null : CambiadoPorOtro;
            },
            ("Proveedor", proveedor), ("Función", funcion),
            ("¿Tiene que acceder a planta?", accede), ("¿Su trabajo puede comprometer el producto?", compromete),
            ("¿Accede con productos químicos?", quimicos), ("¿Es proveedor habitual?", habitual),
            ("Incidencias del último año", incidencias), ("Revisión", revision), ("Estado", estado)));
    }

    private bool AbrirProducto(ProductoLimpieza? x)
    {
        x ??= new ProductoLimpieza(0, null, "", null, null, null, null, null, null, false, null);
        var producto = Texto(x.Producto, 200);
        var proveedor = Texto(x.Proveedor, 200);
        var ficha = Texto(x.FichaTecnica?.ToString(), 4);
        var seguridad = Texto(x.FichaSeguridad, 50);
        var impacto = Nota(x.Impacto);
        var estatus = Nota(x.Estatus);
        var incidencias = Nota(x.Incidencias);
        var revision = Fecha(x.Revision);
        var estado = Estado(x.Baja);

        return Mostrar(new FormFichaSencilla(x.Id == 0 ? "Nuevo producto de limpieza" : x.Producto, () =>
            {
                if (Limpio(producto) is not string nombre) return "Falta el producto.";
                short anio = 0;
                if (Limpio(ficha) != null && !short.TryParse(ficha.Text.Trim(), out anio))
                    return "En la ficha técnica escribe solo el año, por ejemplo 2024.";
                return servicio.Guardar(x with
                {
                    Producto = nombre, Proveedor = Limpio(proveedor), FichaTecnica = anio == 0 ? null : anio,
                    FichaSeguridad = Limpio(seguridad), Impacto = CamposProveedor.LeerNota(impacto),
                    Estatus = CamposProveedor.LeerNota(estatus), Incidencias = CamposProveedor.LeerNota(incidencias),
                    Revision = CamposProveedor.LeerFecha(revision), Baja = CamposProveedor.LeerBaja(estado)
                }) ? null : CambiadoPorOtro;
            },
            ("Producto", producto), ("Proveedor", proveedor), ("Ficha técnica (año)", ficha),
            ("Ficha de seguridad (FS)", seguridad), ("Impacto", impacto), ("Estatus", estatus),
            ("Incidencias", incidencias), ("Revisión", revision), ("Estado", estado)));
    }

    private bool AbrirTransporte(Transporte? x)
    {
        x ??= new Transporte(0, "", null, null, null, null, null, false, null);
        var agencia = Texto(x.Agencia, 200);
        var estatus = Nota(x.Estatus);
        var impacto = Nota(x.Impacto);
        var reclamaciones = Nota(x.Reclamaciones);
        var medidas = Texto(x.Medidas, 500);
        var revision = Fecha(x.Revision);
        var estado = Estado(x.Baja);

        return Mostrar(new FormFichaSencilla(x.Id == 0 ? "Nuevo transporte" : x.Agencia, () =>
            {
                if (Limpio(agencia) is not string nombre) return "Falta la agencia.";
                return servicio.Guardar(x with
                {
                    Agencia = nombre, Estatus = CamposProveedor.LeerNota(estatus), Impacto = CamposProveedor.LeerNota(impacto),
                    Reclamaciones = CamposProveedor.LeerNota(reclamaciones), Medidas = Limpio(medidas),
                    Revision = CamposProveedor.LeerFecha(revision), Baja = CamposProveedor.LeerBaja(estado)
                }) ? null : CambiadoPorOtro;
            },
            ("Agencia", agencia), ("Estatus", estatus), ("Impacto", impacto), ("Reclamaciones", reclamaciones),
            ("Medidas", medidas), ("Revisión", revision), ("Estado", estado)));
    }
}
