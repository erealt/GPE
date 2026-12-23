using GPE.Datos;

namespace GPE.Logica;

// Pantalla Usuarios del escritorio: altas, bajas, contraseñas y permisos. Solo para el usuario admin.
public class UsuarioServicio
{
    public const int LargoNombre = 100;
    public const int LargoLogin = 50;
    public const int LargoEmail = 150;
    public const int MinimoClave = 8;

    private readonly UsuarioRepositorio repositorio = new();

    public List<UsuarioFicha> ObtenerTodos()
    {
        ExigirAdmin();
        return repositorio.ObtenerTodos();
    }

    public List<string> ObtenerRolesPosibles() => repositorio.ObtenerRolesPosibles();

    // Qué puede hacer cada rol, para explicarlo al dar los permisos
    public static string? DescripcionRol(string rol) => rol switch
    {
        Rol.Administracion => "todas las páginas de la web; las devoluciones solo en consulta",
        Rol.Devoluciones => "devoluciones: nueva, recogida, abono y cierre",
        Rol.Transporte => "DeCA",
        Rol.Almacen => "llegada y revisión de la mercancía, en el programa y en la web",
        Rol.Calidad => "no conformidades, rutina, agua, análisis, proveedores...",
        Rol.Trabajador => "sus acciones, solo en la web o el móvil",
        Rol.Autocontroles => "crear y cambiar los autocontroles de las máquinas, en el programa",
        Rol.Tablet => "rellenar los autocontroles, solo en la web (para las tablets de las máquinas)",
        Rol.Mecanico => "sus tareas, solo en la web o el móvil",
        Rol.TareasMecanicos => "poner y revisar las tareas de los mecánicos, en el programa",
        _ => null
    };

    // clave vacía: se queda la que tiene (en uno nuevo es obligatoria)
    public void Guardar(UsuarioFicha usuario, string clave)
    {
        ExigirAdmin();

        usuario = usuario with
        {
            Nombre = usuario.Nombre.Trim(),
            Login = usuario.Login.Trim(),
            Email = usuario.Email.Trim()
        };

        if (usuario.Nombre == "") throw new ReglaNegocioException("Escribe el nombre.");
        if (usuario.Login == "") throw new ReglaNegocioException("Escribe el usuario con el que va a entrar.");
        if (usuario.Login.Any(char.IsWhiteSpace))
            throw new ReglaNegocioException("El usuario no puede llevar espacios.");
        if (usuario.Email != "" && !System.Net.Mail.MailAddress.TryCreate(usuario.Email, out _))
            throw new ReglaNegocioException("El correo no está bien escrito. Si no tiene, déjalo vacío.");
        if (usuario.Id == 0 && clave == "") throw new ReglaNegocioException("Escribe la contraseña.");
        if (clave != "" && clave.Length < MinimoClave)
            throw new ReglaNegocioException($"La contraseña tiene que tener al menos {MinimoClave} caracteres.");
        if (usuario.Roles.Count == 0) throw new ReglaNegocioException("Marca al menos un permiso.");

        var todos = repositorio.ObtenerTodos();
        var anterior = todos.FirstOrDefault(u => u.Id == usuario.Id);
        if (usuario.Id != 0 && anterior == null)
            throw new ReglaNegocioException("Este usuario ya no existe.");

        // Que admin no se pueda quedar fuera del programa ni de esta pantalla
        if (anterior?.EsAdmin == true && !usuario.EsAdmin)
            throw new ReglaNegocioException("El usuario admin no puede cambiar de nombre de usuario: es el que gestiona los demás.");
        if (usuario.EsAdmin && !usuario.Roles.Contains(Rol.Administracion))
            throw new ReglaNegocioException("El usuario admin tiene que tener el permiso de Administración.");

        var otros = todos.Where(u => u.Id != usuario.Id).ToList();
        if (otros.FirstOrDefault(u => Iguales(u.Login, usuario.Login)) is { } mismoLogin)
            throw new ReglaNegocioException($"El usuario \"{usuario.Login}\" ya lo tiene {mismoLogin.Nombre}"
                + (mismoLogin.Activo ? "." : ", que está de baja."));
        if (usuario.Email != "" && otros.FirstOrDefault(u => Iguales(u.Email, usuario.Email)) is { } mismoCorreo)
            throw new ReglaNegocioException($"Ese correo ya lo tiene {mismoCorreo.Nombre}.");

        repositorio.Guardar(usuario, clave == "" ? null : Clave.Cifrar(clave));
    }

    public void DarDeBaja(UsuarioFicha usuario)
    {
        ExigirAdmin();
        if (usuario.EsAdmin)
            throw new ReglaNegocioException("El usuario admin no se puede dar de baja: es el que gestiona los demás.");
        repositorio.CambiarActivo(usuario.Id, false);
    }

    public void VolverADarDeAlta(UsuarioFicha usuario)
    {
        ExigirAdmin();
        repositorio.CambiarActivo(usuario.Id, true);
    }

    // Para la web, donde la sesión dura meses: cómo está ahora el usuario, o null si está de baja
    public UsuarioFicha? ObtenerSiActivo(int id) => repositorio.Obtener(id) is { Activo: true } usuario ? usuario : null;

    private static bool Iguales(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static void ExigirAdmin()
    {
        if (!Sesion.VeUsuarios) throw new ReglaNegocioException("Solo el usuario admin puede gestionar los usuarios.");
    }
}
