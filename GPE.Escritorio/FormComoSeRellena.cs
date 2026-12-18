namespace GPE.Escritorio;

// Lo primero al crear un autocontrol: cómo se rellena. De ahí depende lo que se configura después.
public class FormComoSeRellena : Form
{
    // true = por columnas fijas; false = por producto y lote
    public bool PorColumnas { get; private set; }

    public FormComoSeRellena()
    {
        Text = "Nuevo autocontrol";
        ClientSize = new Size(620, 10);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(25, 20, 25, 20)
        };
        layout.Controls.Add(new Label { Text = "¿Cómo se rellena?", AutoSize = true, Font = Tema.FuenteApartado, Margin = new Padding(0, 0, 0, 4) });
        layout.Controls.Add(new Label
        {
            Text = "Elígelo primero: según lo que elijas se te pide una configuración u otra.",
            AutoSize = true, ForeColor = Tema.Suave, Font = Tema.FuentePequena, Margin = new Padding(0, 0, 0, 14)
        });
        layout.Controls.Add(Opcion("Por producto y lote",
            "Una columna por cada producto que se haga. Se apunta el producto y el lote al empezar.", false));
        layout.Controls.Add(Opcion("Por columnas fijas",
            "Columnas que siempre son las mismas, las que escribas tú (por ejemplo Inicio, Después del descanso y Final).", true));

        var cancelar = Tema.BotonSecundario("Cancelar", 130);
        cancelar.DialogResult = DialogResult.Cancel;
        cancelar.Margin = new Padding(0, 10, 0, 0);
        CancelButton = cancelar;
        layout.Controls.Add(cancelar);
        Controls.Add(layout);
    }

    private Button Opcion(string titulo, string explicacion, bool porColumnas)
    {
        var boton = new Button
        {
            Text = titulo + "\n" + explicacion, Size = new Size(570, 84), FlatStyle = FlatStyle.Flat, BackColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 14, 0), Margin = new Padding(0, 0, 0, 10),
            Cursor = Cursors.Hand, UseMnemonic = false
        };
        boton.FlatAppearance.BorderColor = Tema.Borde;
        boton.FlatAppearance.MouseOverBackColor = Tema.AcentoSuave;
        boton.Click += (s, e) =>
        {
            PorColumnas = porColumnas;
            DialogResult = DialogResult.OK;
        };
        return boton;
    }
}
