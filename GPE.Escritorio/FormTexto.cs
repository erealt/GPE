namespace GPE.Escritorio;

// Pide un texto corto (el nombre de un apartado o de un subgrupo).
public class FormTexto : Form
{
    private readonly TextBox caja = new() { Width = 440, MaxLength = 100 };

    private FormTexto(string titulo, string etiqueta, string valor)
    {
        Text = titulo;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new FlowLayoutPanel
        {
            AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(25, 20, 25, 20)
        };
        layout.Controls.Add(new Label { Text = etiqueta, AutoSize = true, ForeColor = Tema.Suave, UseMnemonic = false });
        caja.Text = valor;
        layout.Controls.Add(caja);

        var botones = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 14, 0, 0) };
        var aceptar = Tema.BotonPrincipal("Aceptar", 140, Tema.Acento);
        aceptar.Click += (s, e) => { if (caja.Text.Trim() != "") DialogResult = DialogResult.OK; };
        var cancelar = Tema.BotonSecundario("Cancelar", 130);
        cancelar.DialogResult = DialogResult.Cancel;
        botones.Controls.Add(aceptar);
        botones.Controls.Add(cancelar);
        layout.Controls.Add(botones);
        Controls.Add(layout);
        AcceptButton = aceptar;
        CancelButton = cancelar;
        Shown += (s, e) => { caja.Focus(); caja.SelectAll(); };
    }

    // null = se ha cancelado
    public static string? Pedir(IWin32Window dueno, string titulo, string etiqueta, string valor = "", int largo = 100)
    {
        using var pantalla = new FormTexto(titulo, etiqueta, valor);
        pantalla.caja.MaxLength = largo;
        return pantalla.ShowDialog(dueno) == DialogResult.OK ? pantalla.caja.Text.Trim() : null;
    }
}
