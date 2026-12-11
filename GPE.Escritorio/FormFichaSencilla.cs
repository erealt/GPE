using System.Data.Common;

namespace GPE.Escritorio;

// Ventana de alta y cambio de una fila: los campos en dos columnas y Guardar / Cancelar.
// guardar: devuelve null si se ha guardado o el mensaje que explica por qué no.
public class FormFichaSencilla : Form
{
    public FormFichaSencilla(string titulo, Func<string?> guardar, params (string Etiqueta, Control Campo)[] campos)
    {
        Text = titulo;
        Icon = Tema.Icono;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.White;
        Font = Tema.Fuente;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var rejilla = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(20, 15, 20, 10)
        };
        foreach (var (etiqueta, campo) in campos)
        {
            var panel = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, 20, 12)
            };
            panel.Controls.Add(new Label { Text = etiqueta, AutoSize = true, Font = Tema.FuentePequenaNegrita });
            campo.Width = 320;
            panel.Controls.Add(campo);
            rejilla.Controls.Add(panel);
        }

        var btnGuardar = Tema.BotonPrincipal("Guardar", 130);
        btnGuardar.Height = 40;
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.Height = 40;
        btnCancelar.DialogResult = DialogResult.Cancel;
        btnGuardar.Click += (s, e) =>
        {
            string? error;
            try
            {
                error = guardar();
            }
            catch (DbException ex)
            {
                Mensajes.ErrorBaseDatos(this, "No se pudo guardar.", ex);
                return;
            }
            if (error != null) Mensajes.Aviso(this, "No se puede guardar", error);
            else DialogResult = DialogResult.OK;
        };

        var botones = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 5, 20, 5)
        };
        botones.Controls.Add(btnGuardar);
        botones.Controls.Add(btnCancelar);
        rejilla.Controls.Add(botones);
        rejilla.SetColumnSpan(botones, 2);

        Controls.Add(rejilla);
        AcceptButton = btnGuardar;
        CancelButton = btnCancelar;
    }
}
