using GPE.Datos;
using GPE.Logica;
using System.Data.Common;
using System.Diagnostics;

namespace GPE.Escritorio;

// Revisar un informe microbiológico leído del PDF antes de guardarlo: una fila por ensayo, todas con el PDF.
public class FormImportarInforme : Form
{
    private const int AnchoDatos = 460, AnchoResultados = 300, AnchoFecha = 140;
    private const int Ancho = AnchoDatos + 20 + AnchoResultados + 24;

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
    private readonly List<(CheckBox Marca, TextBox Resultado)> ensayos = new();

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

        var columnas = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 16, 0, 12) };
        columnas.Controls.Add(ColumnaDatos(errorProductos), 0, 0);
        columnas.Controls.Add(ColumnaResultados(), 1, 0);

        var btnGuardar = Tema.BotonPrincipal("Guardar", 190);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(24, 20, 24, 16) };
        layout.Controls.Add(Cabecera());
        layout.Controls.Add(columnas);
        layout.Controls.Add(Componentes.Acciones(btnGuardar, btnCancelar));
        Controls.Add(layout);
    }

    // De qué informe es, y el PDF a mano
    private Control Cabecera()
    {
        var textos = Pila();
        textos.Controls.Add(new Label
        {
            Text = informe.Muestra,
            AutoSize = true,
            MaximumSize = new Size(Ancho - 170, 0),
            Font = Tema.FuenteTituloTarjeta,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        });
        textos.Controls.Add(Nota($"Informe {informe.NumeroEnsayo}   ·   recogida {informe.FechaRecogida:dd/MM/yyyy}" +
            $"   ·   recepción {informe.FechaRecepcion:dd/MM/yyyy}", Tema.Suave, Ancho - 170));
        // Los que calidad marca en el nombre del archivo
        if (Path.GetFileName(archivo).Contains("NO VALID", StringComparison.OrdinalIgnoreCase))
            textos.Controls.Add(Nota("El nombre del archivo dice NO VÁLIDO: desmarca los ensayos que no valgan.", Tema.Error, Ancho - 170));

        var btnVer = Tema.BotonSecundario("Ver PDF", 110);
        btnVer.Anchor = AnchorStyles.Right;
        btnVer.Click += (s, e) => AbrirPdf(this, Path.GetFileName(archivo), pdf);

        var cabecera = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            BackColor = Color.White,
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 14, 18, 10),
            Margin = new Padding(0)
        };
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        cabecera.Controls.Add(textos, 0, 0);
        cabecera.Controls.Add(btnVer, 1, 0);
        // Raya lila a la izquierda
        cabecera.Paint += (s, e) =>
        {
            using var lila = new SolidBrush(Tema.Lila);
            e.Graphics.FillRectangle(lila, 0, 0, 5, cabecera.Height);
        };
        return cabecera;
    }

    private Control ColumnaDatos(string? errorProductos)
    {
        var columna = Pila();
        columna.Margin = new Padding(0, 0, 20, 0);

        txtDescripcion.Width = AnchoDatos;
        txtDescripcion.MaxLength = AnalisisServicio.LargoDescripcion;
        txtDescripcion.Text = informe.Muestra;
        columna.Controls.Add(campos.Campo("Descripción", txtDescripcion));

        cmbProducto.Width = AnchoDatos;
        cmbProducto.MaxDropDownItems = 20;
        cmbProducto.Items.AddRange(productos.Where(p => !p.Baja && !string.IsNullOrWhiteSpace(p.Codigo))
            .OrderBy(p => p.Codigo, StringComparer.CurrentCultureIgnoreCase).Select(p => (object)new Opcion(p)).ToArray());
        cmbProducto.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        cmbProducto.AutoCompleteSource = AutoCompleteSource.ListItems;
        columna.Controls.Add(campos.Campo("Producto (se puede dejar en blanco)", cmbProducto));
        string? notaProducto = errorProductos ?? NotaLotes();
        if (notaProducto != null) columna.Controls.Add(Nota(notaProducto, errorProductos != null ? Tema.Error : Tema.Suave));

        cmbTipo.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbTipo.Width = AnchoFecha;
        cmbTipo.Items.AddRange(ListasAnalisis.Tipos);
        cmbTipo.SelectedItem = "PRODUCTO";
        cmbProducto.SelectedIndexChanged += (s, e) =>
        {
            if (cmbProducto.SelectedItem is Opcion o && o.Producto.TipoAnalisis is string tipo) cmbTipo.SelectedItem = tipo;
        };
        PonerProducto();

        dtpFecha.Format = DateTimePickerFormat.Short;
        dtpFecha.Width = AnchoFecha;
        dtpFecha.MaxDate = DateTime.Today;
        dtpFecha.ShowCheckBox = true;
        DateTime? fecha = informe.FechaRecepcion ?? informe.FechaRecogida;
        if (fecha <= DateTime.Today) dtpFecha.Value = fecha.Value;
        dtpFecha.Checked = fecha <= DateTime.Today;

        dtpCaducidad.Format = DateTimePickerFormat.Short;
        dtpCaducidad.Width = AnchoFecha;
        dtpCaducidad.ShowCheckBox = true;
        if (informe.Caducidad is DateTime caducidad) dtpCaducidad.Value = caducidad;
        dtpCaducidad.Checked = informe.Caducidad != null;
        columna.Controls.Add(Fila(campos.Campo("Tipo", cmbTipo), campos.Campo("Fecha análisis", dtpFecha),
            campos.Campo("Caducidad", dtpCaducidad)));

        txtLote.Width = AnchoDatos;
        txtLote.MaxLength = AnalisisServicio.LargoLote;
        txtLote.Text = informe.Lote;
        columna.Controls.Add(campos.Campo("Lote", txtLote));

        return columna;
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
            .Select(p => $"{p.Codigo}  {(p.Descripcion.Length > 44 ? p.Descripcion[..44].TrimEnd() + "…" : p.Descripcion)}")
            .ToList();
        if (encontrados.Count == 0) return "Los lotes no dicen de qué producto es: elígelo o déjalo en blanco.";
        return "Según los lotes:\n" + string.Join("\n", encontrados);
    }

    // Una tarjeta por ensayo: se marca si se guarda y el resultado se puede corregir
    private Control ColumnaResultados()
    {
        var columna = Pila();
        columna.BackColor = Color.FromArgb(236, 238, 236);
        columna.Padding = new Padding(12, 12, 12, 4);
        columna.Controls.Add(new Label
        {
            Text = "Resultados",
            AutoSize = true,
            Font = Tema.FuenteNegrita,
            Margin = new Padding(0, 0, 0, 10)
        });

        foreach (var ensayo in informe.Ensayos)
        {
            var marca = new CheckBox
            {
                Text = ensayo.Detalle,
                Checked = true,
                AutoSize = true,
                MaximumSize = new Size(AnchoResultados - 20, 0),
                Font = Tema.FuenteEtiqueta,
                UseMnemonic = false,
                Margin = new Padding(0, 0, 0, 2)
            };
            var resultado = new TextBox
            {
                Text = ensayo.NoCumple ? ensayo.Resultado + " · NO CUMPLE" : ensayo.Resultado,
                MaxLength = AnalisisServicio.LargoResultado,
                BorderStyle = BorderStyle.None,
                Width = AnchoResultados - 40,
                ForeColor = ensayo.NoCumple ? Tema.Error : Tema.Texto,
                Margin = new Padding(18, 0, 0, 0)
            };
            var tarjeta = Pila();
            tarjeta.BackColor = ensayo.NoCumple ? Tema.FondoError : Color.White;
            resultado.BackColor = tarjeta.BackColor;
            tarjeta.MinimumSize = new Size(AnchoResultados, 0);
            tarjeta.Padding = new Padding(10, 6, 6, 6);
            tarjeta.Margin = new Padding(0, 0, 0, 6);
            tarjeta.Controls.Add(marca);
            tarjeta.Controls.Add(resultado);
            marca.CheckedChanged += (s, e) => resultado.Enabled = marca.Checked;

            columna.Controls.Add(tarjeta);
            ensayos.Add((marca, resultado));
        }
        return columna;
    }

    private void Guardar()
    {
        campos.LimpiarErrores();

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

        var filas = ensayos
            .Where(f => f.Marca.Checked)
            .Select(f => new Analisis(0, (string)cmbTipo.SelectedItem!, txtDescripcion.Text, txtLote.Text,
                dtpCaducidad.Checked ? dtpCaducidad.Value : null, null, "MICROBIOLÓGICO",
                f.Marca.Text, dtpFecha.Checked ? dtpFecha.Value : null, f.Resultado.Text,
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

    private static Label Nota(string texto, Color color, int ancho = AnchoDatos) => new()
    {
        Text = texto,
        AutoSize = true,
        MaximumSize = new Size(ancho, 0),
        Font = Tema.FuentePequena,
        ForeColor = color,
        UseMnemonic = false,
        Margin = new Padding(0, 0, 0, 8)
    };

    private static FlowLayoutPanel Pila() =>
        new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };

    private static FlowLayoutPanel Fila(params Control[] controles)
    {
        var fila = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        fila.Controls.AddRange(controles);
        return fila;
    }
}
