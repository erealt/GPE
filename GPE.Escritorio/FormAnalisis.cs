using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Ventanita de un análisis (una fila de la hoja MICRO & FYQ): nuevo o corregir uno apuntado (y borrarlo).
public class FormAnalisis : Form
{
    private const int Ancho = 520;

    private readonly AnalisisServicio servicio = new();
    private readonly Analisis analisis;   // Id 0 si es nuevo
    private readonly CamposFormulario campos = new();

    private readonly ComboBox cmbTipo = new();
    // El producto (por código o nombre) y de qué proveedor
    private readonly ComboBox cmbProducto = new();
    private readonly ComboBox cmbProveedor = new();
    private readonly Control filaProducto;
    private string? codigoSinMostrar;
    private readonly Dictionary<string, List<ProductoAnalizable>> productos = new(StringComparer.CurrentCultureIgnoreCase);
    // Lo que se puede escribir en Producto ("código · nombre" o "nombre · código") -> su texto en la lista
    private readonly Dictionary<string, string> formas = new(StringComparer.CurrentCultureIgnoreCase);
    private readonly TextBox txtDescripcion = new();
    private readonly TextBox txtLote = new();
    private readonly DateTimePicker dtpCaducidad = new();
    private readonly ComboBox cmbParametro = new();
    private readonly ComboBox cmbDetalle = new();
    private readonly DateTimePicker dtpFecha = new();
    private readonly TextBox txtResultado = new();

    // El análisis tal como se ha guardado (null si se ha borrado o cancelado)
    public Analisis? Guardado { get; private set; }

    // apuntados: los que ya hay; sus descripciones se autocompletan y sus detalles nuevos entran en la lista
    public FormAnalisis(Analisis? analisis, IReadOnlyCollection<Analisis> apuntados)
    {
        bool nuevo = analisis == null || analisis.Id == 0;
        this.analisis = analisis ?? new Analisis(0, "", "", null, null, null, null, null, DateTime.Today, null);

        Text = nuevo ? "Nuevo análisis" : "Corregir análisis";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(30, 20, 30, 10) };

        // Tipo y fecha del análisis en una fila
        cmbTipo.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbTipo.Width = 160;
        cmbTipo.Items.AddRange(ListasAnalisis.Tipos);
        cmbTipo.SelectedItem = ListasAnalisis.Tipos.FirstOrDefault(t => t == this.analisis.Tipo);
        dtpFecha.Format = DateTimePickerFormat.Short;
        dtpFecha.Width = 160;
        dtpFecha.MaxDate = DateTime.Today;
        dtpFecha.ShowCheckBox = true;   // sin marcar = todavía sin fecha
        dtpFecha.Value = this.analisis.FechaAnalisis is DateTime f && f <= DateTime.Today ? f : DateTime.Today;
        dtpFecha.Checked = this.analisis.FechaAnalisis != null;
        layout.Controls.Add(Fila(campos.Campo("Tipo", cmbTipo), campos.Campo("Fecha análisis", dtpFecha)));

        filaProducto = CrearProducto();
        layout.Controls.Add(filaProducto);

        txtDescripcion.Width = Ancho;
        txtDescripcion.MaxLength = AnalisisServicio.LargoDescripcion;
        txtDescripcion.Text = this.analisis.Descripcion;
        txtDescripcion.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        txtDescripcion.AutoCompleteSource = AutoCompleteSource.CustomSource;
        txtDescripcion.AutoCompleteCustomSource.AddRange(apuntados.Select(a => a.Descripcion).Distinct().ToArray());
        layout.Controls.Add(campos.Campo("Descripción", txtDescripcion));

        // Lote y caducidad (si solo se sabe el mes, el día 1)
        txtLote.Width = 330;
        txtLote.MaxLength = AnalisisServicio.LargoLote;
        txtLote.Text = this.analisis.Lote ?? "";
        dtpCaducidad.Format = DateTimePickerFormat.Short;
        dtpCaducidad.Width = 160;
        dtpCaducidad.ShowCheckBox = true;
        dtpCaducidad.Value = this.analisis.Caducidad ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dtpCaducidad.Checked = this.analisis.Caducidad != null;
        layout.Controls.Add(Fila(campos.Campo("Lote", txtLote), campos.Campo("Caducidad", dtpCaducidad)));

        // Parámetro de la lista; el detalle se elige de la lista o se escribe
        cmbParametro.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbParametro.Width = 200;
        cmbParametro.Items.Add("");
        cmbParametro.Items.AddRange(ListasAnalisis.Parametros);
        if (this.analisis.Parametro is string p && !ListasAnalisis.Parametros.Contains(p))
            cmbParametro.Items.Add(p);   // uno que ya no está en la lista
        cmbParametro.SelectedItem = this.analisis.Parametro ?? "";
        cmbDetalle.DropDownStyle = ComboBoxStyle.DropDown;
        cmbDetalle.Width = 290;
        cmbDetalle.MaxLength = AnalisisServicio.LargoDetalle;
        cmbDetalle.MaxDropDownItems = 20;
        // Los fijos y, detrás, los que se han escrito a mano en otros análisis
        var escritos = apuntados.Select(a => a.ParametroDetalle?.Trim()).OfType<string>().Where(d => d != "")
            .Order(StringComparer.CurrentCultureIgnoreCase);
        cmbDetalle.Items.AddRange(ListasAnalisis.Detalles.Concat(escritos)
            .Distinct(StringComparer.CurrentCultureIgnoreCase).ToArray<object>());
        cmbDetalle.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        cmbDetalle.AutoCompleteSource = AutoCompleteSource.ListItems;
        cmbDetalle.Text = this.analisis.ParametroDetalle ?? "";
        layout.Controls.Add(Fila(campos.Campo("Parámetro", cmbParametro), campos.Campo("Parámetro - detalle", cmbDetalle)));

        txtResultado.Multiline = true;
        txtResultado.Height = 70;
        txtResultado.Width = Ancho;
        txtResultado.MaxLength = AnalisisServicio.LargoResultado;
        txtResultado.ScrollBars = ScrollBars.Vertical;
        txtResultado.Text = this.analisis.Resultado ?? "";
        layout.Controls.Add(campos.Campo("Resultado", txtResultado));

        var btnGuardar = Tema.BotonPrincipal("Guardar", 130);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;

        var botones = new List<Button> { btnGuardar, btnCancelar };
        if (!nuevo)
        {
            var btnBorrar = Tema.BotonSecundario("Borrar", 110);
            btnBorrar.ForeColor = Tema.Error;
            btnBorrar.Click += (s, e) => Borrar();
            botones.Add(btnBorrar);
        }
        layout.Controls.Add(Componentes.Acciones(botones.ToArray()));

        Controls.Add(layout);
        
        
        Shown += (s, e) => (cmbTipo.SelectedItem == null ? cmbTipo : (Control)txtResultado).Focus();
    }

    private FlowLayoutPanel CrearProducto()
    {
        cmbProducto.Width = 330;
        cmbProducto.DropDownWidth = 430;
        cmbProducto.MaxDropDownItems = 20;
        cmbProveedor.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbProveedor.Width = 160;
        cmbProveedor.DropDownWidth = 380;

        var fila = Fila(campos.Campo("Producto (código o nombre)", cmbProducto), campos.Campo("Proveedor", cmbProveedor));

        List<ProductoAnalizable> todos;
        try
        {
            todos = servicio.ObtenerProductosAnalizables();
        }
        catch (DbException ex)
        {
            // Sin la lista no se toca el enlace que tuviera: se guarda como estaba
            cmbProducto.Enabled = cmbProveedor.Enabled = false;
            campos.MarcarError(cmbProducto, "No se pudieron leer los productos: " + ex.Message);
            return fila;
        }

        // Los de TenDB que no están en ningún proveedor (Id 0: el análisis no queda enlazado a ninguno)
        var codigos = todos.Select(x => x.Codigo?.Trim()).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        try
        {
            todos.AddRange(new ProveedorServicio().ProductosTerminadosTenDB()
                .Where(t => !codigos.Contains(t.Codigo))
                .Select(t => new ProductoAnalizable(0, t.Codigo, t.Descripcion, t.Origen, false, "PRODUCTO FINAL")));
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException)
        {
            campos.MarcarError(cmbProducto, "No se pudo leer TenDB: faltan los de fabricación propia.");
        }

        // Una línea por código, aunque lo sirvan varios proveedores. Los de baja solo si es el que ya tiene puesto.
        var textos = new List<string>();
        foreach (var grupo in todos.Where(x => !x.Baja || x.Id == analisis.ProveedorProductoId)
                     .GroupBy(x => string.IsNullOrWhiteSpace(x.Codigo) ? x.Descripcion : x.Codigo, StringComparer.CurrentCultureIgnoreCase))
        {
            var primero = grupo.First();
            string texto = string.IsNullOrWhiteSpace(primero.Codigo) ? primero.Descripcion : $"{primero.Codigo}  ·  {primero.Descripcion}";
            if (!productos.TryAdd(texto, grupo.ToList())) continue;
            textos.Add(texto);
            formas[texto] = texto;
            if (!string.IsNullOrWhiteSpace(primero.Codigo))
            {
                formas[primero.Codigo] = texto;
            }
        }
        cmbProducto.Items.AddRange(textos.ToArray());

        // Sin enlace a un proveedor: si es de TenDB se reconoce por su código o, sin él, por la descripción
        var actual = productos.FirstOrDefault(p => p.Value.Any(x => analisis.ProveedorProductoId != null
            ? x.Id == analisis.ProveedorProductoId
            : x.Id == 0 && (analisis.ProductoCodigo != null
                ? string.Equals(x.Codigo, analisis.ProductoCodigo, StringComparison.OrdinalIgnoreCase)
                : string.Equals(x.Descripcion, analisis.Descripcion, StringComparison.CurrentCultureIgnoreCase))));
        // El código que no sale en la lista (bloqueado, o sin leer TenDB) no se pierde al guardar
        codigoSinMostrar = actual.Key == null ? analisis.ProductoCodigo : null;
        if (actual.Key != null)
        {
            cmbProducto.Text = actual.Key;
            PonerProveedores(actual.Value);
        }
        cmbProducto.TextChanged += (s, e) => CambiarProducto();
        cmbProducto.TextUpdate += (s, e) => FiltrarProductos(textos);
        return fila;
    }

    // Al escribir, la lista deja solo los que tienen todas las palabras, en cualquier orden y sin mirar tildes.
    // No se usa el autocompletar de Windows: abre una segunda lista encima de la del desplegable.
    private void FiltrarProductos(List<string> textos)
    {
        string escrito = cmbProducto.Text;
        int cursor = cmbProducto.SelectionStart;
        var comparar = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
        var opciones = System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace;
        var palabras = escrito.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var visibles = textos.Where(t => palabras.All(p => comparar.IndexOf(t, p, opciones) >= 0)).ToArray();

        cmbProducto.BeginUpdate();
        cmbProducto.Items.Clear();
        cmbProducto.Items.AddRange(visibles);
        cmbProducto.EndUpdate();
        cmbProducto.DroppedDown = visibles.Length > 0 && escrito != "";

        // Al abrir la lista, Windows pone en la caja el primero que empieza igual y esconde el ratón
        cmbProducto.Text = escrito;
        cmbProducto.SelectionStart = cursor;
        Cursor.Current = Cursors.Default;
    }

    private List<ProductoAnalizable>? ProductoElegido() =>
        formas.TryGetValue(cmbProducto.Text.Trim(), out var texto) ? productos[texto] : null;

    // Al elegir producto se rellenan la descripción y el tipo y, si solo lo sirve uno, el proveedor
    private void CambiarProducto()
    {
        var filas = ProductoElegido();
        PonerProveedores(filas);
        if (filas == null) return;
        txtDescripcion.Text = filas[0].Descripcion;
        if (filas[0].TipoAnalisis is string tipo) cmbTipo.SelectedItem = tipo;
    }

    private void PonerProveedores(List<ProductoAnalizable>? filas)
    {
        cmbProveedor.Items.Clear();
        if (filas == null) return;

        foreach (var x in filas)
        {
            // El mismo proveedor puede tener el código en dos líneas: se distinguen por la descripción
            bool repetido = filas.Count(o => o.Proveedor == x.Proveedor) > 1;
            cmbProveedor.Items.Add(new OpcionProveedor(x.Id, repetido ? $"{x.Proveedor} ({x.Descripcion})" : x.Proveedor));
        }
        cmbProveedor.SelectedItem = filas.Count == 1
            ? cmbProveedor.Items[0]
            : cmbProveedor.Items.Cast<OpcionProveedor>().FirstOrDefault(o => o.Id == analisis.ProveedorProductoId);
    }

    private sealed record OpcionProveedor(int Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    private static FlowLayoutPanel Fila(params Control[] controles)
    {
        var fila = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        fila.Controls.AddRange(controles);
        return fila;
    }

    private void Guardar()
    {
        campos.LimpiarErrores();

        if (cmbTipo.SelectedItem is not string tipo)
        {
            campos.MarcarError(cmbTipo, "Elige el tipo.");
            cmbTipo.Focus();
            return;
        }
        // El producto es opcional, pero si se escribe tiene que ser uno de la lista y con su proveedor
        int? productoId = analisis.ProveedorProductoId;
        string? productoCodigo = analisis.ProductoCodigo;
        if (cmbProducto.Enabled)
        {
            productoId = (cmbProveedor.SelectedItem as OpcionProveedor)?.Id;
            bool sinElegir = productoId == null;
            productoCodigo = productoId == 0 ? ProductoElegido()?.FirstOrDefault()?.Codigo
                : cmbProducto.Text.Trim() == "" ? codigoSinMostrar : null;
            if (productoId == 0) productoId = null;   // de TenDB
            if (cmbProducto.Text.Trim() != "" && sinElegir)
            {
                Control mal = ProductoElegido() == null ? cmbProducto : cmbProveedor;
                campos.MarcarError(mal, mal == cmbProducto ? "Elígelo de la lista o déjalo en blanco." : "Elige el proveedor.");
                mal.Focus();
                return;
            }
        }
        if (txtDescripcion.Text.Trim() == "")
        {
            campos.MarcarError(txtDescripcion, "Escribe la descripción.");
            txtDescripcion.Focus();
            return;
        }

        try
        {
            Guardado = servicio.Guardar(analisis with
            {
                Tipo = tipo,
                Descripcion = txtDescripcion.Text,
                Lote = txtLote.Text,
                Caducidad = dtpCaducidad.Checked ? dtpCaducidad.Value : null,
                Parametro = cmbParametro.SelectedItem as string,
                ParametroDetalle = cmbDetalle.Text,
                FechaAnalisis = dtpFecha.Checked ? dtpFecha.Value : null,
                Resultado = txtResultado.Text,
                ProveedorProductoId = productoId,
                ProductoCodigo = productoCodigo
            });
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Informacion(this, "No se ha guardado", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar el análisis.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }

    private void Borrar()
    {
        if (!Mensajes.Confirmar(this, "Borrar análisis", "¿Borrar este análisis? No se puede deshacer.", aviso: true))
            return;
        try
        {
            servicio.Borrar(analisis);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Informacion(this, "No se ha borrado", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo borrar el análisis.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
