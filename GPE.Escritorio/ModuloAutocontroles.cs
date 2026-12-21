namespace GPE.Escritorio;

// Los autocontroles de las máquinas: los que se han rellenado en las tablets y las plantillas de lo que piden
public class ModuloAutocontroles : UserControl
{
    public ModuloAutocontroles()
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(40, 30, 40, 20);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label
        {
            Text = "Autocontroles", AutoSize = true, Font = Tema.FuenteTitulo, ForeColor = Tema.Texto
        }, 0, 0);

        var pestanas = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 12) };
        var zona = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        layout.Controls.Add(pestanas, 0, 1);
        layout.Controls.Add(zona, 0, 2);

        Pestana("Hechos", new PanelAutocontrolesHechos(), elegida: true);
        Pestana("Detector de metales", new PanelDetectorMetales(), elegida: false);
        Pestana("Plantillas", new PanelPlantillasAutocontrol(), elegida: false);
        Controls.Add(layout);

        void Pestana(string texto, Control panel, bool elegida)
        {
            var boton = new RadioButton
            {
                Text = texto, Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter, Size = new Size(220, 44),
                Margin = new Padding(0, 0, 6, 0), Cursor = Cursors.Hand, Checked = elegida
            };
            panel.Visible = elegida;
            zona.Controls.Add(panel);
            boton.CheckedChanged += (s, e) =>
            {
                ModuloRutinaCalidad.PintarPestana(boton);
                panel.Visible = boton.Checked;
            };
            ModuloRutinaCalidad.PintarPestana(boton);
            pestanas.Controls.Add(boton);
        }
    }
}
