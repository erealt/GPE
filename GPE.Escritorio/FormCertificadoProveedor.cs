using System.Data.Common;
using System.Diagnostics;
using GPE.Datos;
using GPE.Logica;

namespace GPE.Escritorio;

// Ventana pequeña para añadir, cambiar o quitar un certificado del proveedor. Guarda al momento.
// En un certificado ya guardado se puede adjuntar el PDF que manda el proveedor: se guarda junto con la fecha nueva
// y quedan todos los PDF recibidos, para ver el historial.
public class FormCertificadoProveedor : Form
{
    private readonly ProveedorServicio servicio = new();
    private readonly CamposFormulario campos = new();
    private readonly CertificadoProveedor original;
    private readonly ComboBox cmbNombre = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly DateTimePicker dtpCaduca = new() { Format = DateTimePickerFormat.Short };

    private readonly Label lblPdf = new();
    private readonly ListView lstDocumentos = new();
    private readonly Button btnVer = Tema.BotonSecundario("Ver PDF", 120);
    private string? rutaPdf;   // el PDF elegido, aún sin guardar

    // certificado == null: certificado nuevo de este proveedor
    public FormCertificadoProveedor(Proveedor proveedor, CertificadoProveedor? certificado)
    {
        bool nuevo = certificado == null;
        original = certificado ?? new CertificadoProveedor(0, proveedor.Id, "", DateTime.Today.AddYears(1), null);

        Text = nuevo ? $"Nuevo certificado - {proveedor.Nombre}" : $"Certificado {original.Nombre} - {proveedor.Nombre}";
        ClientSize = new Size(700, nuevo ? 300 : 680);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        cmbNombre.Items.AddRange(ProveedorServicio.NombresCertificado);
        cmbNombre.MaxLength = 100;
        cmbNombre.Text = original.Nombre;
        dtpCaduca.Value = original.Caduca;

        var tarjeta = Componentes.Tarjeta(nuevo ? "Nuevo certificado" : "Certificado",
            $"Se avisará al abrir GPE {ProveedorServicio.DiasAvisoCertificado} días antes de que caduque.");
        var rejilla = Componentes.Rejilla(2);
        rejilla.Controls.Add(campos.Campo("Certificado", cmbNombre));
        rejilla.Controls.Add(campos.Campo("Caduca el", dtpCaduca));
        tarjeta.Controls.Add(rejilla);
        tarjeta.Margin = nuevo ? Padding.Empty : new Padding(0, 0, 0, 15);

        var btnGuardar = Tema.BotonPrincipal(nuevo ? "Guardar certificado" : "Guardar cambios", 190);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 120);
        btnCancelar.DialogResult = DialogResult.Cancel;

        var botones = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 70,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(20, 15, 20, 0)
        };
        var lista = new List<Button> { btnGuardar, btnCancelar };
        if (!nuevo)
        {
            var btnQuitar = Tema.BotonSecundario("Quitar certificado", 170);
            btnQuitar.ForeColor = Tema.Error;
            btnQuitar.Click += (s, e) => Quitar();
            lista.Add(btnQuitar);
        }
        foreach (var boton in lista)
        {
            boton.Height = 40;
            boton.Margin = new Padding(10, 0, 0, 0);
            botones.Controls.Add(boton);
        }

        var pila = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        pila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pila.Controls.Add(tarjeta);
        if (!nuevo)
            pila.Controls.Add(TarjetaDocumentos());

        var marco = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 20, 20, 0) };
        marco.Controls.Add(pila);
        Controls.Add(marco);
        Controls.Add(botones);

        AcceptButton = btnGuardar;
        CancelButton = btnCancelar;
        Shown += (s, e) => cmbNombre.Focus();
    }

    // PDF recibidos: elegir uno nuevo y ver los que ya están guardados
    private Control TarjetaDocumentos()
    {
        var tarjeta = Componentes.Tarjeta("Certificado recibido",
            "Adjunta el PDF que ha mandado el proveedor y pon arriba la fecha de caducidad nueva. Se guardan juntos al pulsar Guardar.");
        tarjeta.Margin = Padding.Empty;

        var btnAdjuntar = Tema.BotonSecundario("Adjuntar PDF...", 170);
        btnAdjuntar.Height = 36;
        btnAdjuntar.Margin = new Padding(0, 0, 12, 0);
        btnAdjuntar.Click += (s, e) => ElegirPdf();
        lblPdf.AutoSize = true;
        lblPdf.Margin = new Padding(0, 9, 0, 0);
        PonerTextoPdf();

        var fila = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 15) };
        fila.Controls.Add(btnAdjuntar);
        fila.Controls.Add(lblPdf);
        tarjeta.Controls.Add(fila);

        tarjeta.Controls.Add(new Label
        {
            Text = "PDF guardados",
            AutoSize = true,
            Font = Tema.FuenteNegrita,
            Margin = new Padding(0, 0, 0, 6)
        });

        lstDocumentos.Size = new Size(570, 96);
        lstDocumentos.View = View.Details;
        lstDocumentos.FullRowSelect = true;
        lstDocumentos.MultiSelect = false;
        lstDocumentos.HideSelection = false;
        lstDocumentos.BorderStyle = BorderStyle.FixedSingle;
        lstDocumentos.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        lstDocumentos.Columns.Add("Archivo", 270);
        lstDocumentos.Columns.Add("Caduca el", 100);
        lstDocumentos.Columns.Add("Guardado el", 170);
        lstDocumentos.SelectedIndexChanged += (s, e) => btnVer.Enabled = lstDocumentos.SelectedItems.Count > 0;
        lstDocumentos.DoubleClick += (s, e) => VerPdf();
        tarjeta.Controls.Add(lstDocumentos);

        btnVer.Height = 36;
        btnVer.Margin = new Padding(0, 10, 0, 0);
        btnVer.Enabled = false;
        btnVer.Click += (s, e) => VerPdf();
        tarjeta.Controls.Add(btnVer);

        CargarDocumentos();
        return tarjeta;
    }

    private void CargarDocumentos()
    {
        lstDocumentos.Items.Clear();
        try
        {
            foreach (var d in servicio.ObtenerDocumentos(original.Id))
                lstDocumentos.Items.Add(new ListViewItem(new[]
                {
                    d.NombreArchivo,
                    d.Caduca.ToString("dd/MM/yyyy", Componentes.Es),
                    d.SubidoEn.ToString("dd/MM/yyyy HH:mm", Componentes.Es)
                }) { Tag = d });
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron leer los PDF guardados.", ex);
        }
    }

    private void PonerTextoPdf()
    {
        lblPdf.Text = rutaPdf == null ? "Ningún archivo elegido" : Path.GetFileName(rutaPdf);
        lblPdf.ForeColor = rutaPdf == null ? Tema.Suave : Tema.Texto;
    }

    private void ElegirPdf()
    {
        using var dialogo = new OpenFileDialog { Title = "Certificado del proveedor", Filter = "PDF (*.pdf)|*.pdf" };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;

        if (ProveedorServicio.ErrorDocumento(dialogo.FileName) is string error)
        {
            Mensajes.Aviso(this, "Archivo no válido", error);
            return;
        }
        rutaPdf = dialogo.FileName;
        PonerTextoPdf();
    }

    // Se copia a la carpeta temporal y se abre con el programa de Windows, como los adjuntos de las devoluciones
    private void VerPdf()
    {
        if (lstDocumentos.SelectedItems.Count == 0) return;
        var documento = (DocumentoCertificado)lstDocumentos.SelectedItems[0].Tag!;
        try
        {
            string carpeta = Path.Combine(Path.GetTempPath(), "GPE");
            Directory.CreateDirectory(carpeta);
            string ruta = Path.Combine(carpeta, $"cert{documento.Id}_{documento.NombreArchivo}");
            File.WriteAllBytes(ruta, servicio.ObtenerContenidoDocumento(documento.Id));
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se puede abrir", ex.Message);
        }
        catch (Exception ex) when (ex is DbException or IOException or System.ComponentModel.Win32Exception)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo abrir el PDF.", ex);
        }
    }

    private void Guardar()
    {
        campos.LimpiarErrores();
        var leido = original with { Nombre = cmbNombre.Text.Trim(), Caduca = dtpCaduca.Value.Date };
        if (ProveedorServicio.ErrorCertificado(leido) is string error)
        {
            campos.MarcarError(cmbNombre, error);
            cmbNombre.Focus();
            return;
        }

        // Un certificado nuevo suele traer una fecha más lejana: si es la misma, quizá falta ponerla
        if (rutaPdf != null && leido.Caduca == original.Caduca.Date &&
            !Mensajes.Confirmar(this, "Misma fecha de caducidad",
                "Has adjuntado un PDF pero la fecha de caducidad es la misma que tenía. ¿Guardar así?", aviso: true))
        {
            dtpCaduca.Focus();
            return;
        }

        try
        {
            if (rutaPdf != null)
                servicio.GuardarCertificadoConDocumento(leido, rutaPdf);
            else
                servicio.GuardarCertificado(leido);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se puede guardar", ex.Message);
            return;
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar el certificado.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }

    private void Quitar()
    {
        string documentos = lstDocumentos.Items.Count > 0 ? $" y sus {lstDocumentos.Items.Count} PDF guardados" : "";
        if (!Mensajes.Confirmar(this, "Quitar certificado",
                $"¿Quitar el certificado {original.Nombre} de este proveedor{documentos}?", aviso: true))
            return;

        try
        {
            servicio.BorrarCertificado(original);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se puede quitar", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo quitar el certificado.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
