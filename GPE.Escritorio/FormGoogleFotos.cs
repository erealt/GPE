namespace GPE.Escritorio;

// Ventanita mientras se eligen las fotos en Google Fotos (en el navegador): dice qué está pasando y deja cancelar.
// Al cerrarse con OK, Rutas tiene las fotos descargadas.
public class FormGoogleFotos : Form
{
    private readonly CancellationTokenSource cancelar = new();
    private readonly Label lblEstado = new()
    {
        AutoSize = true,
        MaximumSize = new Size(440, 0),
        Margin = new Padding(0, 0, 0, 20)
    };

    public List<string> Rutas { get; private set; } = new();

    public FormGoogleFotos()
    {
        Text = "Añadir fotos de Google Fotos";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(30, 25, 30, 20) };
        lblEstado.Text = "Conectando con Google...";
        layout.Controls.Add(lblEstado);

        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.Click += (s, e) => Close();
        layout.Controls.Add(btnCancelar);
        Controls.Add(layout);

        Shown += async (s, e) => await ElegirAsync();
        FormClosing += (s, e) => cancelar.Cancel();
    }

    private async Task ElegirAsync()
    {
        try
        {
            Rutas = await GoogleFotos.ElegirAsync(Estado, cancelar.Token);
            Activate();   // al cerrarse la ventana de Google, que GPE quede delante
            DialogResult = DialogResult.OK;
        }
        catch (OperationCanceledException) when (cancelar.IsCancellationRequested)
        {
            // Cancelado o ventana cerrada
        }
        catch (GoogleFotosException ex)
        {
            Mensajes.Aviso(this, "Google Fotos", ex.Message);
            Close();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException
                                       or System.Net.HttpListenerException or System.Text.Json.JsonException)
        {
            Mensajes.Error(this, "No se pudo traer las fotos de Google Fotos.", ex);
            Close();
        }
    }

    // Llega desde otro hilo cuando la tarea sigue tras un await
    private void Estado(string texto)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(new Action(() => lblEstado.Text = texto));
        else lblEstado.Text = texto;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) cancelar.Dispose();
        base.Dispose(disposing);
    }
}
