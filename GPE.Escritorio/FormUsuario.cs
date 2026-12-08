using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Ventanita de un usuario: nuevo, o cambiar sus datos, contraseña y permisos, y darlo de baja.
public class FormUsuario : Form
{
    private const int Ancho = 520;

    private readonly UsuarioServicio servicio = new();
    private readonly UsuarioFicha usuario;   // Id 0 si es nuevo
    private readonly CamposFormulario campos = new();

    private readonly ComboBox cmbNombre = new();
    private readonly TextBox txtLogin = new();
    private readonly TextBox txtEmail = new();
    private readonly TextBox txtClave = new();
    private readonly List<(CheckBox Casilla, string Rol)> permisos = new();

    // roles: los que se pueden dar. personas: la lista de responsables, para elegir el nombre.
    public FormUsuario(UsuarioFicha? usuario, List<string> roles, List<string> personas)
    {
        bool nuevo = usuario == null;
        this.usuario = usuario ?? new UsuarioFicha(0, "", "", "", true, new());

        Text = nuevo ? "Nuevo usuario" : "Usuario: " + this.usuario.Nombre;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(30, 20, 30, 10) };

        // Se puede escribir cualquiera; los de la lista son los responsables de las acciones
        cmbNombre.Width = Ancho;
        cmbNombre.MaxLength = UsuarioServicio.LargoNombre;
        cmbNombre.MaxDropDownItems = 15;
        cmbNombre.Items.AddRange(personas.ToArray());
        cmbNombre.Text = this.usuario.Nombre;
        layout.Controls.Add(campos.Campo("Nombre", cmbNombre,
            Nota("Si es responsable de acciones, elígelo de la lista: tiene que ser igual para que le salgan.")));

        txtLogin.Width = Ancho;
        txtLogin.MaxLength = UsuarioServicio.LargoLogin;
        txtLogin.Text = this.usuario.Login;
        txtLogin.ReadOnly = this.usuario.EsAdmin;
        layout.Controls.Add(campos.Campo("Usuario (con el que entra)", txtLogin));

        txtClave.Width = Ancho;
        txtClave.UseSystemPasswordChar = true;
        var chkVer = new CheckBox { Text = "Ver la contraseña", AutoSize = true, ForeColor = Tema.Suave };
        chkVer.CheckedChanged += (s, e) => txtClave.UseSystemPasswordChar = !chkVer.Checked;
        var ayudaClave = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
        ayudaClave.Controls.Add(Nota($"Al menos {UsuarioServicio.MinimoClave} caracteres."
            + (nuevo ? "" : " Déjala vacía para no cambiarla.")));
        ayudaClave.Controls.Add(chkVer);
        layout.Controls.Add(campos.Campo(nuevo ? "Contraseña" : "Nueva contraseña", txtClave, ayudaClave));

        txtEmail.Width = Ancho;
        txtEmail.MaxLength = UsuarioServicio.LargoEmail;
        txtEmail.Text = this.usuario.Email;
        layout.Controls.Add(campos.Campo("Correo (opcional)", txtEmail, Nota("Para los avisos de las devoluciones.")));

        layout.Controls.Add(new Label { Text = "Permisos", AutoSize = true, Font = Tema.FuentePequenaNegrita, Margin = new Padding(0, 0, 0, 4) });
        foreach (string rol in roles)
        {
            var casilla = new CheckBox
            {
                Text = UsuarioServicio.DescripcionRol(rol) is string descripcion ? $"{rol}: {descripcion}" : rol,
                AutoSize = true,
                Checked = this.usuario.Roles.Contains(rol),
                Margin = new Padding(0, 0, 0, 6)
            };
            permisos.Add((casilla, rol));
            layout.Controls.Add(casilla);
        }

        var btnGuardar = Tema.BotonPrincipal("Guardar", 130);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        AcceptButton = btnGuardar;
        CancelButton = btnCancelar;

        var botones = new List<Button> { btnGuardar, btnCancelar };
        if (!nuevo && !this.usuario.EsAdmin)
        {
            var btnActivo = Tema.BotonSecundario(this.usuario.Activo ? "Dar de baja" : "Volver a dar de alta",
                this.usuario.Activo ? 130 : 190);
            if (this.usuario.Activo) btnActivo.ForeColor = Tema.Error;
            btnActivo.Click += (s, e) => CambiarActivo();
            botones.Add(btnActivo);
        }
        var acciones = Componentes.Acciones(botones.ToArray());
        acciones.Margin = new Padding(0, 15, 0, 20);
        layout.Controls.Add(acciones);

        Controls.Add(layout);
        Shown += (s, e) => (nuevo ? cmbNombre : (Control)txtClave).Focus();
    }

    private static Label Nota(string texto) => new()
    {
        Text = texto,
        AutoSize = true,
        ForeColor = Tema.Suave,
        Font = Tema.FuenteNota,
        Margin = new Padding(0, 4, 0, 0)
    };

    private void Guardar() => Hacer("No se ha guardado", "No se pudo guardar el usuario.", () =>
        servicio.Guardar(usuario with
        {
            Nombre = cmbNombre.Text,
            Login = txtLogin.Text,
            Email = txtEmail.Text,
            Roles = permisos.Where(p => p.Casilla.Checked).Select(p => p.Rol).ToList()
        }, txtClave.Text));

    private void CambiarActivo()
    {
        if (!usuario.Activo)
        {
            Hacer("No se ha dado de alta", "No se pudo dar de alta el usuario.", () => servicio.VolverADarDeAlta(usuario));
            return;
        }
        if (Mensajes.Confirmar(this, "Dar de baja",
                $"¿Dar de baja a {usuario.Nombre}? Ya no podrá entrar en el programa ni en la web.\n\n"
                + "Lo que ha hecho sigue a su nombre, y se puede volver a dar de alta.", aviso: true))
            Hacer("No se ha dado de baja", "No se pudo dar de baja el usuario.", () => servicio.DarDeBaja(usuario));
    }

    // Si sale bien cierra la ventana; si no, dice por qué y la deja abierta
    private void Hacer(string titulo, string errorBaseDatos, Action accion)
    {
        try
        {
            accion();
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Informacion(this, titulo, ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, errorBaseDatos, ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
