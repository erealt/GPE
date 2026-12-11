using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Calidad marca qué alérgenos hay en cada línea de fabricación. Se guarda línea a línea.
public class FormAlergenosLinea : Form
{
    private readonly AlergenosRepositorio repositorio = new();
    private readonly ILookup<int, string> guardados;
    private readonly ListBox lstLineas = new();
    private readonly CheckedListBox lstAlergenos = new();
    private readonly Dictionary<int, HashSet<string>> marcados = new();
    private readonly HashSet<int> cambiadas = new();
    private bool cargando;

    public FormAlergenosLinea(List<LineaTenDB> lineas, ILookup<int, string> guardados, LineaTenDB? elegida)
    {
        this.guardados = guardados;

        Text = "Alérgenos de cada línea";
        Font = Tema.Fuente;
        BackColor = Color.White;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 640);
        MinimizeBox = MaximizeBox = false;
        Padding = new Padding(20);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));

        var ayuda = new Label
        {
            Text = "Elige una línea y marca los alérgenos que hay en ella.",
            AutoSize = true,
            ForeColor = Tema.Suave,
            Margin = new Padding(0, 0, 0, 12)
        };
        layout.Controls.Add(ayuda, 0, 0);
        layout.SetColumnSpan(ayuda, 2);

        lstLineas.Dock = DockStyle.Fill;
        lstLineas.IntegralHeight = false;
        lstLineas.Items.AddRange(lineas.ToArray());
        lstLineas.SelectedIndexChanged += (s, e) => CargarLinea();

        lstAlergenos.Dock = DockStyle.Fill;
        lstAlergenos.IntegralHeight = false;
        lstAlergenos.CheckOnClick = true;
        lstAlergenos.Items.AddRange(SimuladorAlergenos.Lista.ToArray());
        lstAlergenos.ItemCheck += Marcar;

        layout.Controls.Add(lstLineas, 0, 1);
        layout.Controls.Add(lstAlergenos, 1, 1);

        var botones = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 10, 0, 0) };
        var btnGuardar = Tema.BotonPrincipal("Guardar", 120);
        var btnCancelar = Tema.BotonSecundario("Cancelar", 120);
        btnGuardar.Click += (s, e) => Guardar();
        btnCancelar.Click += (s, e) => Close();
        CancelButton = btnCancelar;
        botones.Controls.Add(btnGuardar);
        botones.Controls.Add(btnCancelar);
        layout.Controls.Add(botones, 0, 2);
        layout.SetColumnSpan(botones, 2);

        Controls.Add(layout);
        if (lineas.Count > 0)
            lstLineas.SelectedIndex = Math.Max(0, lineas.FindIndex(l => l == elegida));
    }

    private HashSet<string> De(int linea)
    {
        if (!marcados.TryGetValue(linea, out var suyos))
            marcados[linea] = suyos = guardados[linea].ToHashSet();
        return suyos;
    }

    private void CargarLinea()
    {
        if (lstLineas.SelectedItem is not LineaTenDB linea) return;
        var suyos = De(linea.Numero);
        cargando = true;
        for (int i = 0; i < lstAlergenos.Items.Count; i++)
            lstAlergenos.SetItemChecked(i, suyos.Contains((string)lstAlergenos.Items[i]!));
        cargando = false;
    }

    private void Marcar(object? sender, ItemCheckEventArgs e)
    {
        if (cargando || lstLineas.SelectedItem is not LineaTenDB linea) return;
        string alergeno = (string)lstAlergenos.Items[e.Index]!;
        if (e.NewValue == CheckState.Checked) De(linea.Numero).Add(alergeno);
        else De(linea.Numero).Remove(alergeno);
        cambiadas.Add(linea.Numero);
    }

    private void Guardar()
    {
        try
        {
            foreach (int linea in cambiadas)
                repositorio.GuardarLinea(linea, De(linea));
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron guardar los alérgenos de la línea.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
