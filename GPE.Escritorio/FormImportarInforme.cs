using GPE.Datos;
using GPE.Logica;
using System.Data.Common;
using System.Diagnostics;

namespace GPE.Escritorio;

// Revisar un informe microbiológico leído del PDF antes de guardarlo: una fila por ensayo, todas con el PDF.
public class FormImportarInforme : Form
{
    private const int Ancho = 760;

    private readonly AnalisisServicio servicio = new();
    private readonly CamposFormulario campos = new();
    private readonly InformeAnalisis informe;
    private readonly string archivo;
    private readonly byte[] pdf;
    private readonly List<ProductoAnalizable> productos;

    private readonly TextBox txtDescripcion = new();
    private readonly ComboBox cmbProducto = new();
    private readonly ComboBox cmbTipo = new();
    private readonly TextBox txtLote = new();
    private readonly DateTimePicker dtpCaducidad = new();
    private readonly DateTimePicker dtpFecha = new();
    private readonly DataGridView grid = new();

    // Id de la primera fila guardada (null si no se ha guardado)
    public int? Guardado { get; private set; }

    private sealed record Opcion(ProductoAnalizable Producto)
    {
        public override string ToString() => $"{Producto.Codigo}  ·  {Producto.Descripcion}  ·  {Producto.Proveedor}";
    }

    public FormImportarInforme(InformeAnalisis informe, string archivo, byte[] pdf,
        List<ProductoAnalizable> productos, string? errorProductos)
    {
        this.informe = informe;
        this.archivo = archivo;
        this.pdf = pdf;
        this.productos = productos;

        Text = "Importar informe";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(30, 16, 30, 10) };

        layout.Controls.Add(Nota($"{Path.GetFileName(archivo)}\nInforme {informe.NumeroEnsayo}  ·  " +
            $"recogida {informe.FechaRecogida:dd/MM/yyyy}  ·  recepción {informe.FechaRecepcion:dd/MM/yyyy}", Tema.Suave));
        // Los que calidad marca en el nombre del archivo
        if (Path.GetFileName(archivo).Contains("NO VALID", StringComparison.OrdinalIgnoreCase))
            layout.Controls.Add(Nota("El nombre del archivo dice NO VÁLIDO: desmarca los ensayos que no valgan.", Tema.Error));

        txtDescripcion.Width = Ancho;
        txtDescripcion.MaxLength = AnalisisServicio.LargoDescripcion;
        txtDescripcion.Text = informe.Muestra;
        layout.Controls.Add(campos.Campo("Descripción", txtDescripcion));

        cmbProducto.Width = Ancho;
        cmbProducto.MaxDropDownItems = 20;
        cmbProducto.Items.AddRange(productos.Where(p => !p.Baja && !string.IsNullOrWhiteSpace(p.Codigo))
            .OrderBy(p => p.Codigo, StringComparer.CurrentCultureIgnoreCase).Select(p => (object)new Opcion(p)).ToArray());
        cmbProducto.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        cmbProducto.AutoCompleteSource = AutoCompleteSource.ListItems;
        layout.Controls.Add(campos.Campo("Producto (se puede dejar en blanco)", cmbProducto));
        string? notaProducto = errorProductos ?? NotaLotes();
        if (notaProducto != null) layout.Controls.Add(Nota(notaProducto, errorProductos != null ? Tema.Error : Tema.Suave));

        cmbTipo.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbTipo.Width = 160;
        cmbTipo.Items.AddRange(ListasAnalisis.Tipos);
        cmbTipo.SelectedItem = "PRODUCTO";
        cmbProducto.SelectedIndexChanged += (s, e) =>
        {
            if (cmbProducto.SelectedItem is Opcion o && o.Producto.TipoAnalisis is string tipo) cmbTipo.SelectedItem = tipo;
        };
        PonerProducto();

        dtpFecha.Format = DateTimePickerFormat.Short;
        dtpFecha.Width = 160;
        dtpFecha.MaxDate = DateTime.Today;
        dtpFecha.ShowCheckBox = true;
        DateTime? fecha = informe.FechaRecepcion ?? informe.FechaRecogida;
        if (fecha <= DateTime.Today) dtpFecha.Value = fecha.Value;
        dtpFecha.Checked = fecha <= DateTime.Today;

        dtpCaducidad.Format = DateTimePickerFormat.Short;
        dtpCaducidad.Width = 160;
        dtpCaducidad.ShowCheckBox = true;
        if (informe.Caducidad is DateTime caducidad) dtpCaducidad.Value = caducidad;
        dtpCaducidad.Checked = informe.Caducidad != null;
        layout.Controls.Add(Fila(campos.Campo("Tipo", cmbTipo), campos.Campo("Fecha análisis", dtpFecha),
            campos.Campo("Caducidad", dtpCaducidad)));

        txtLote.Width = Ancho;
        txtLote.MaxLength = AnalisisServicio.LargoLote;
        txtLote.Text = informe.Lote;
        layout.Controls.Add(campos.Campo("Lote", txtLote));

        layout.Controls.Add(campos.Campo("Ensayos que se guardan", Tabla()));

        var btnGuardar = Tema.BotonPrincipal("Guardar", 130);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;
        var btnVer = Tema.BotonSecundario("Ver PDF", 110);
        btnVer.Click += (s, e) => AbrirPdf(this, Path.GetFileName(archivo), pdf);
        layout.Controls.Add(Componentes.Acciones(btnGuardar, btnCancelar, btnVer));

        Controls.Add(layout);
    }

    // Se copia el PDF a la carpeta temporal y se abre con el programa de Windows
    public static void AbrirPdf(IWin32Window dueno, string nombre, byte[] contenido)
    {
        try
        {
            string carpeta = Path.Combine(Path.GetTempPath(), "GPE", "informes");
            Directory.CreateDirectory(carpeta);
            string ruta = Path.Combine(carpeta, nombre);
            // Si ya está abierto, no se puede volver a escribir: se abre el que hay
            if (!File.Exists(ruta) || !File.ReadAllBytes(ruta).SequenceEqual(contenido))
                File.WriteAllBytes(ruta, contenido);
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Mensajes.Error(dueno, "No se pudo abrir el PDF.", ex);
        }
    }

    // El producto se elige solo cuando todos los lotes llevan el mismo código y lo sirve uno
    private void PonerProducto()
    {
        var codigos = informe.CodigosDeLote;
        if (codigos.Count != 1) return;
        var iguales = cmbProducto.Items.Cast<Opcion>()
            .Where(o => string.Equals(o.Producto.Codigo?.Trim(), codigos[0], StringComparison.OrdinalIgnoreCase)).ToList();
        if (iguales.Count == 1) cmbProducto.SelectedItem = iguales[0];
    }

    // Qué productos dicen los lotes, para elegir o para saber de qué es la mezcla
    private string? NotaLotes()
    {
        var encontrados = informe.CodigosDeLote
            .Select(c => productos.FirstOrDefault(p => string.Equals(p.Codigo?.Trim(), c, StringComparison.OrdinalIgnoreCase)))
            .OfType<ProductoAnalizable>()
            .Select(p => $"{p.Codigo} {p.Descripcion}")
            .ToList();
        if (encontrados.Count == 0) return "Los lotes no dicen de qué producto es: elígelo o déjalo en blanco.";
        return "Según los lotes: " + string.Join("; ", encontrados);
    }

    private Control Tabla()
    {
        Componentes.EstiloTabla(grid, altoFila: 32);
        grid.Width = Ancho;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", FillWeight = 10 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "PARÁMETRO - DETALLE", FillWeight = 50, MaxInputLength = AnalisisServicio.LargoDetalle });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "RESULTADO", FillWeight = 50, MaxInputLength = AnalisisServicio.LargoResultado });

        foreach (var ensayo in informe.Ensayos)
        {
            int i = grid.Rows.Add(true, ensayo.Detalle, ensayo.NoCumple ? ensayo.Resultado + " · NO CUMPLE" : ensayo.Resultado);
            if (ensayo.NoCumple) grid.Rows[i].DefaultCellStyle.ForeColor = Tema.Error;
        }
        grid.Height = grid.ColumnHeadersHeight + 32 * grid.Rows.Count + 4;
        return grid;
    }

    private void Guardar()
    {
        campos.LimpiarErrores();
        grid.EndEdit();

        var producto = (cmbProducto.SelectedItem as Opcion)?.Producto;
        if (producto == null && cmbProducto.Text.Trim() != "")
        {
            campos.MarcarError(cmbProducto, "Elígelo de la lista o déjalo en blanco.");
            cmbProducto.Focus();
            return;
        }
        if (txtDescripcion.Text.Trim() == "")
        {
            campos.MarcarError(txtDescripcion, "Escribe la descripción.");
            txtDescripcion.Focus();
            return;
        }

        var filas = grid.Rows.Cast<DataGridViewRow>()
            .Where(f => f.Cells[0].Value is true)
            .Select(f => new Analisis(0, (string)cmbTipo.SelectedItem!, txtDescripcion.Text, txtLote.Text,
                dtpCaducidad.Checked ? dtpCaducidad.Value : null, null, "MICROBIOLÓGICO",
                f.Cells[1].Value as string, dtpFecha.Checked ? dtpFecha.Value : null, f.Cells[2].Value as string,
                // Id 0: de TenDB, se guarda solo el código
                ProveedorProductoId: producto is { Id: > 0 } ? producto.Id : null,
                ProductoCodigo: producto is { Id: 0 } ? producto.Codigo : null))
            .ToList();

        try
        {
            Guardado = servicio.GuardarInforme(informe.NumeroEnsayo, Path.GetFileName(archivo), pdf, filas);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Informacion(this, "No se ha guardado", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar el informe.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }

    private static Label Nota(string texto, Color color) => new()
    {
        Text = texto,
        AutoSize = true,
        MaximumSize = new Size(Ancho, 0),
        Font = Tema.FuentePequena,
        ForeColor = color,
        UseMnemonic = false,
        Margin = new Padding(0, 0, 0, 8)
    };

    private static FlowLayoutPanel Fila(params Control[] controles)
    {
        var fila = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        fila.Controls.AddRange(controles);
        return fila;
    }
}
