using GPE.Datos;
using GPE.Logica;

namespace GPE.Escritorio;

// Mini pantalla para añadir una casilla: se rellena todo aquí y al aceptar se pone en la tabla.
public class FormNuevaCasilla : Form
{
    private readonly ComboBox cmbApartado = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox cmbGrupo = new() { DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems };
    private readonly TextBox txtCasilla = new();
    private readonly ComboBox cmbTipo = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox chkUnaVez = new() { Text = "Una vez por turno (una sola casilla, en su propia columna)", AutoSize = true };
    private readonly TextBox txtAviso = new();
    private readonly FlowLayoutPanel panelColumnas = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
    private readonly List<(string Apartado, string Grupo)> gruposExistentes;
    private readonly string[] apartados, columnas;

    // Lo que se ha elegido, para crear la casilla
    public int Apartado => Math.Max(1, cmbApartado.SelectedIndex + 1);
    public string Grupo => cmbGrupo.Text.Trim();
    public string Casilla => txtCasilla.Text.Trim();
    public string TipoCodigo => AutocontrolServicio.Tipos.First(t => t.Nombre == (string)cmbTipo.SelectedItem!).Codigo;
    public bool UnaVez => chkUnaVez.Checked;
    public string? Aviso => string.IsNullOrWhiteSpace(txtAviso.Text) ? null : txtAviso.Text.Trim();
    // Posiciones (desde 1) de las columnas fijas sin marcar; null si sale en todas
    public string? SinColumnas
    {
        get
        {
            var no = panelColumnas.Controls.OfType<CheckBox>().Select((c, i) => (c, i)).Where(t => !t.c.Checked)
                .Select(t => (t.i + 1).ToString()).ToList();
            return UnaVez || no.Count == 0 ? null : string.Join(',', no);
        }
    }

    // gruposExistentes: (apartado, grupo) de las casillas que ya hay, en orden. apartados vacío = todo seguido.
    public FormNuevaCasilla(string[] apartados, string[] columnas, List<(string Apartado, string Grupo)> gruposExistentes,
        string? apartadoInicial, string? grupoInicial, AutoPunto? editar = null)
    {
        this.apartados = apartados;
        this.columnas = columnas;
        this.gruposExistentes = gruposExistentes;
        Text = "Añadir casilla";
        ClientSize = new Size(640, 10);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, Padding = new Padding(25, 20, 25, 20)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label { Text = "Nueva casilla", AutoSize = true, Font = Tema.FuenteApartado, Margin = new Padding(0, 0, 0, 12) });

        if (apartados.Length > 0)
        {
            cmbApartado.Items.AddRange(apartados.Cast<object>().ToArray());
            cmbApartado.SelectedIndex = Math.Max(0, Array.IndexOf(apartados, apartadoInicial));
            cmbApartado.SelectedIndexChanged += (s, e) => PonerGrupos();
            layout.Controls.Add(Campo("Apartado", cmbApartado));
        }
        layout.Controls.Add(Campo("Subgrupo (elige uno de la lista o escribe uno nuevo)", cmbGrupo));
        PonerGrupos();
        if (!string.IsNullOrWhiteSpace(grupoInicial)) cmbGrupo.Text = grupoInicial;

        layout.Controls.Add(Campo("Casilla (lo que se comprueba)", txtCasilla));
        cmbTipo.Items.AddRange(AutocontrolServicio.Tipos.Select(t => (object)t.Nombre).ToArray());
        cmbTipo.SelectedIndex = 0;
        layout.Controls.Add(Campo("Tipo", cmbTipo));

        chkUnaVez.Margin = new Padding(0, 4, 0, 10);
        chkUnaVez.CheckedChanged += (s, e) =>
        {
            if (panelColumnas.Parent != null) panelColumnas.Parent.Enabled = !chkUnaVez.Checked;
        };
        layout.Controls.Add(chkUnaVez);

        if (columnas.Length > 0)
        {
            foreach (string c in columnas)
                panelColumnas.Controls.Add(new CheckBox { Text = c, Checked = true, AutoSize = true });
            var cuadro = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
            cuadro.Controls.Add(new Label { Text = "Se rellena en", AutoSize = true, ForeColor = Tema.Suave, Font = Tema.FuentePequena });
            cuadro.Controls.Add(panelColumnas);
            layout.Controls.Add(cuadro);
        }

        layout.Controls.Add(Campo("Aviso (opcional): texto que se resalta al marcar Sí o NOK", txtAviso));

        var btnAceptar = Tema.BotonPrincipal("Añadir", 150, Tema.Acento);
        btnAceptar.Click += (s, e) => Aceptar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;
        AcceptButton = btnAceptar;
        var acciones = Componentes.Acciones(btnAceptar, btnCancelar);
        acciones.Margin = new Padding(0, 10, 0, 0);
        layout.Controls.Add(acciones);
        Controls.Add(layout);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Shown += (s, e) => txtCasilla.Focus();

        // La misma pantalla sirve para cambiar una casilla que ya está
        if (editar != null)
        {
            Text = "Editar casilla";
            ((Label)layout.Controls[0]).Text = "Editar casilla";
            btnAceptar.Text = "Aceptar";
            txtCasilla.Text = editar.Nombre;
            cmbTipo.SelectedItem = AutocontrolServicio.Tipos.First(t => t.Codigo == editar.Tipo).Nombre;
            chkUnaVez.Checked = editar.UnaVez;
            txtAviso.Text = editar.Aviso ?? "";
            var cajas = panelColumnas.Controls.OfType<CheckBox>().ToList();
            for (int i = 0; i < cajas.Count; i++)
                cajas[i].Checked = editar.SaleEn(i + 1);
        }
    }

    private static Control Campo(string etiqueta, Control control)
    {
        var campo = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Margin = new Padding(0, 0, 0, 10) };
        campo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        campo.Controls.Add(new Label { Text = etiqueta, AutoSize = true, ForeColor = Tema.Suave, Font = Tema.FuentePequena });
        control.Dock = DockStyle.Top;
        campo.Controls.Add(control);
        return campo;
    }

    // Los grupos que ya hay en el apartado elegido (o en todos, si no hay apartados)
    private void PonerGrupos()
    {
        string? apartado = apartados.Length > 0 ? cmbApartado.SelectedItem as string : null;
        string escrito = cmbGrupo.Text;
        cmbGrupo.Items.Clear();
        cmbGrupo.Items.AddRange(gruposExistentes.Where(g => apartado == null || g.Apartado == apartado)
            .Select(g => g.Grupo).Where(g => g != "").Distinct().Cast<object>().ToArray());
        cmbGrupo.Text = escrito;
    }

    private void Aceptar()
    {
        if (Grupo == "") { Mensajes.Aviso(this, "Falta el subgrupo", "Elige un subgrupo de la lista o escribe uno nuevo."); return; }
        if (Casilla == "") { Mensajes.Aviso(this, "Falta la casilla", "Escribe lo que se comprueba."); return; }
        DialogResult = DialogResult.OK;
    }
}
