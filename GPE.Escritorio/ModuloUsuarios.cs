using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Usuarios del programa y de la web (solo lo ve admin): doble clic para cambiar datos, contraseña
// o permisos, o dar de baja.
public class ModuloUsuarios : UserControl
{
    private const int ColumnaNombre = 0;
    private const int ColumnaEstado = 4;

    private readonly UsuarioServicio servicio = new();
    private List<UsuarioFicha> usuarios = new();

    private readonly TextBox txtBuscar = new();
    private readonly CheckBox chkBajas = new() { Text = "Ver también los dados de baja", AutoSize = true };
    private readonly Label lblContador = new();
    private readonly DataGridView grid = new();

    public ModuloUsuarios()
    {
        Dock = DockStyle.Fill;
        Controls.Add(CrearContenido());
        Load += (s, e) => CargarDatos();
    }

    private Panel CrearContenido()
    {
        var contenido = new Panel { Dock = DockStyle.Fill, Padding = new Padding(40, 30, 40, 20) };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 95));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(CrearCabecera(), 0, 0);
        layout.Controls.Add(CrearFiltros(), 0, 1);
        layout.Controls.Add(CrearBarra(), 0, 2);
        layout.Controls.Add(ConfigurarGrid(), 0, 3);

        contenido.Controls.Add(layout);
        return contenido;
    }

    private static Control CrearCabecera()
    {
        var titulos = new Panel { Dock = DockStyle.Fill };
        titulos.Controls.Add(new Label
        {
            Text = "Quién puede entrar en el programa y en la web, y qué ve cada uno. En el programa, los cambios valen desde la próxima vez que entre.",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Tema.Suave
        });
        titulos.Controls.Add(new Label
        {
            Text = "Usuarios",
            Dock = DockStyle.Top,
            Height = 50,
            Font = Tema.FuenteTitulo,
            ForeColor = Tema.Texto
        });
        return titulos;
    }

    private Control CrearFiltros()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(15, 8, 15, 0)
        };

        txtBuscar.Width = 260;
        txtBuscar.PlaceholderText = "Nombre, usuario, permiso...";
        txtBuscar.TextChanged += (s, e) => AplicarFiltros();
        panel.Controls.Add(Componentes.CampoFiltro("Buscar", txtBuscar));

        chkBajas.Margin = new Padding(8, 24, 0, 0);
        chkBajas.CheckedChanged += (s, e) => AplicarFiltros();
        panel.Controls.Add(chkBajas);
        return panel;
    }

    private Control CrearBarra()
    {
        var barra = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = Color.White,
            Margin = new Padding(0, 10, 0, 0),
            Padding = new Padding(15, 0, 10, 0)
        };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        lblContador.Dock = DockStyle.Fill;
        lblContador.ForeColor = Tema.Suave;
        lblContador.TextAlign = ContentAlignment.MiddleLeft;

        var btnNuevo = Tema.BotonPrincipal("+ Nuevo usuario", 160);
        btnNuevo.Height = 34;
        btnNuevo.Anchor = AnchorStyles.Right;
        btnNuevo.Margin = new Padding(0);
        btnNuevo.Click += (s, e) => Abrir(null);

        barra.Controls.Add(lblContador, 0, 0);
        barra.Controls.Add(btnNuevo, 1, 0);
        return barra;
    }

    private Control ConfigurarGrid()
    {
        Componentes.EstiloTabla(grid, altoFila: 46);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ColumnHeadersHeight = 45;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        grid.DefaultCellStyle.Padding = new Padding(10, 0, 0, 0);

        grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is UsuarioFicha u) Abrir(u);
        };
        grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || grid.CurrentRow?.Tag is not UsuarioFicha u) return;
            e.Handled = true;
            Abrir(u);
        };

        // El ancho de la pantalla se reparte entre todas en esta proporción
        (string Nombre, int Proporcion)[] columnas =
            { ("NOMBRE", 210), ("USUARIO", 160), ("PERMISOS", 430), ("CORREO", 350), ("ESTADO", 100) };
        foreach (var (nombre, proporcion) in columnas)
            grid.Columns[grid.Columns.Add(nombre, nombre)].FillWeight = proporcion;
        grid.Columns[ColumnaNombre].DefaultCellStyle.Font = Tema.FuenteNegrita;
        return grid;
    }

    private void CargarDatos()
    {
        try
        {
            usuarios = servicio.ObtenerTodos();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron cargar los usuarios de la base de datos.", ex);
            return;
        }
        AplicarFiltros();
    }

    private void AplicarFiltros()
    {
        string texto = txtBuscar.Text.Trim();
        bool Contiene(string campo) => campo.Contains(texto, StringComparison.CurrentCultureIgnoreCase);

        var visibles = usuarios.Where(u => (u.Activo || chkBajas.Checked)
                && (texto == "" || Contiene(u.Nombre) || Contiene(u.Login) || Contiene(u.Email) || u.Roles.Any(Contiene)))
            .ToList();

        grid.Rows.Clear();
        foreach (var u in visibles)
        {
            var fila = grid.Rows[grid.Rows.Add(u.Nombre, u.Login == "" ? "—" : u.Login,
                u.Roles.Count == 0 ? "—" : string.Join(", ", u.Roles)
                    + (u.PantallasOcultas.Count == 0 ? "" : $"  (sin: {string.Join(", ", u.PantallasOcultas)})"),
                u.Email == "" ? "—" : u.Email, u.Activo ? "Activo" : "De baja")];
            fila.Tag = u;
            if (u.Activo) continue;
            fila.DefaultCellStyle.ForeColor = Tema.Suave;
            fila.Cells[ColumnaEstado].Style.ForeColor = Tema.Error;
        }
        grid.ClearSelection();

        lblContador.Text = $"{visibles.Count} {(visibles.Count == 1 ? "usuario" : "usuarios")}"
            + "   —   Doble clic para cambiar sus datos, la contraseña o los permisos, o darlo de baja.";
    }

    private void Abrir(UsuarioFicha? usuario)
    {
        List<string> roles, personas;
        try
        {
            roles = servicio.ObtenerRolesPosibles();
            personas = new NoConformidadServicio().ObtenerListas()
                .GetValueOrDefault(ListaCalidad.Persona)?.Select(p => p.Valor).ToList() ?? new();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo abrir el usuario.", ex);
            return;
        }

        using var ventana = new FormUsuario(usuario, roles, personas);
        if (ventana.ShowDialog(this) == DialogResult.OK) CargarDatos();
    }
}
