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
    private readonly List<(CheckBox Boton, Pantallas.Pantalla Pantalla)> pantallas = new();
    private readonly List<(string Rol, Panel Tarjeta, FlowLayoutPanel Pantallas)> secciones = new();

    // El orden de las tarjetas. Una pantalla que dan varios permisos sale en la primera tarjeta marcada.
    private static readonly string[] OrdenRoles =
        { Rol.Calidad, Rol.Devoluciones, Rol.Almacen, Rol.Transporte, Rol.Trabajador, Rol.Administracion };

    private const int AnchoTarjeta = 606;
    private readonly Dictionary<(string Rol, string Grupo), Label> titulos = new();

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

        var derecha = CrearPermisos(roles);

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

        var ventana = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
        ventana.Controls.Add(layout, 0, 0);
        ventana.Controls.Add(derecha, 1, 0);
        acciones.Anchor = AnchorStyles.Right;
        acciones.Margin = new Padding(0, 15, 30, 20);
        ventana.Controls.Add(acciones, 0, 1);
        ventana.SetColumnSpan(acciones, 2);

        Controls.Add(ventana);
        Shown += (s, e) => (nuevo ? cmbNombre : (Control)txtClave).Focus();
    }

    private List<string> RolesMarcados() => permisos.Where(p => p.Casilla.Checked).Select(p => p.Rol).ToList();

    // Una tarjeta por permiso y, al marcarlo, sus pantallas dentro
    private Control CrearPermisos(List<string> roles)
    {
        var columna = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Size = new Size(AnchoTarjeta + 30, Math.Min(760, Screen.PrimaryScreen!.WorkingArea.Height - 180)),
            Margin = new Padding(0, 20, 20, 0)
        };
        columna.Controls.Add(new Label
        {
            Text = "Permisos  ·  pulsa una pantalla para quitarla o ponerla",
            AutoSize = true,
            Font = Tema.FuentePequenaNegrita,
            Margin = new Padding(0, 0, 0, 6)
        });

        foreach (var pantalla in Pantallas.Todas)
            pantallas.Add((BotonPantalla(pantalla), pantalla));

        foreach (string rol in roles.OrderBy(r => Array.IndexOf(OrdenRoles, r) is var i && i < 0 ? int.MaxValue : i))
            columna.Controls.Add(CrearSeccion(rol));

        MostrarPantallas();
        return columna;
    }

    private Control CrearSeccion(string rol)
    {
        var tarjeta = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            MinimumSize = new Size(AnchoTarjeta, 0),
            BackColor = Color.White,
            Padding = new Padding(16, 8, 8, 6),
            Margin = new Padding(0, 0, 0, 8)
        };
        var casilla = new CheckBox
        {
            Text = rol,
            AutoSize = true,
            Font = Tema.FuenteNegrita,
            Checked = usuario.Roles.Contains(rol),
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        tarjeta.Controls.Add(casilla);
        if (UsuarioServicio.DescripcionRol(rol) is string descripcion)
        {
            var nota = Nota(descripcion);
            nota.Margin = new Padding(18, 0, 0, 2);
            tarjeta.Controls.Add(nota);
        }
        var lista = new FlowLayoutPanel
        {
            AutoSize = true,
            MaximumSize = new Size(AnchoTarjeta - 24, 0),
            Margin = new Padding(0, 6, 0, 0)
        };
        tarjeta.Controls.Add(lista);

        // La raya de la izquierda dice de un vistazo qué permisos tiene
        tarjeta.Paint += (s, e) =>
        {
            using var color = new SolidBrush(casilla.Checked ? Tema.Acento : Tema.Linea);
            e.Graphics.FillRectangle(color, 0, 0, 5, tarjeta.Height);
        };
        casilla.CheckedChanged += (s, e) =>
        {
            MostrarPantallas();
            tarjeta.Invalidate();
        };

        permisos.Add((casilla, rol));
        secciones.Add((rol, tarjeta, lista));
        return tarjeta;
    }

    // Se ve encendido (con ✓) si la ve y apagado si se le ha quitado
    private CheckBox BotonPantalla(Pantallas.Pantalla pantalla)
    {
        string texto = pantalla.Nota == null ? pantalla.Nombre : $"{pantalla.Nombre} ({pantalla.Nota})";
        var boton = new CheckBox
        {
            Appearance = Appearance.Button,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Tema.FuentePequena,
            AutoSize = true,
            MinimumSize = new Size(188, 32),
            Margin = new Padding(0, 0, 6, 6),
            Cursor = Cursors.Hand,
            Checked = !usuario.PantallasOcultas.Contains(pantalla.Nombre)
        };
        void Pintar()
        {
            boton.Text = boton.Checked ? "✓ " + texto : texto;
            boton.BackColor = boton.Checked ? Tema.AcentoSuave : Color.White;
            boton.ForeColor = boton.Checked ? Tema.Acento : Tema.Suave;
            boton.FlatAppearance.BorderColor = boton.Checked ? Tema.Lila : Tema.Borde;
        }
        boton.FlatAppearance.CheckedBackColor = Tema.AcentoSuave;
        boton.CheckedChanged += (s, e) => Pintar();
        Pintar();
        return boton;
    }

    // Cada pantalla, en la tarjeta del primer permiso marcado que la da
    private void MostrarPantallas()
    {
        var marcados = RolesMarcados();
        foreach (var seccion in secciones)
            seccion.Pantallas.Controls.Clear();
        foreach (var (boton, pantalla) in pantallas)
        {
            var seccion = secciones.FirstOrDefault(s => marcados.Contains(s.Rol) && pantalla.Roles.Contains(s.Rol));
            if (seccion.Pantallas == null) continue;
            if (pantalla.Grupo != null) PonerTitulo(seccion.Rol, pantalla.Grupo, seccion.Pantallas);
            seccion.Pantallas.Controls.Add(boton);
        }
        foreach (var seccion in secciones)
            seccion.Pantallas.Visible = seccion.Pantallas.Controls.Count > 0;
    }

    // Ocupa todo el ancho, así que las pantallas de su grupo empiezan debajo
    private void PonerTitulo(string rol, string grupo, FlowLayoutPanel lista)
    {
        if (!titulos.TryGetValue((rol, grupo), out var titulo))
            titulos[(rol, grupo)] = titulo = new Label
            {
                Text = grupo,
                Size = new Size(AnchoTarjeta - 30, 22),
                TextAlign = ContentAlignment.BottomLeft,
                Font = Tema.FuentePequenaNegrita,
                ForeColor = Tema.Suave,
                Margin = new Padding(0, 0, 0, 4)
            };
        if (!lista.Controls.Contains(titulo)) lista.Controls.Add(titulo);
    }

    // Desmarcadas, de las que dan los permisos marcados
    private List<string> Quitadas()
    {
        var roles = RolesMarcados();
        return pantallas.Where(p => !p.Boton.Checked && p.Pantalla.Roles.Any(roles.Contains))
            .Select(p => p.Pantalla.Nombre).ToList();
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
            Roles = RolesMarcados(),
            PantallasOcultas = Quitadas()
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
