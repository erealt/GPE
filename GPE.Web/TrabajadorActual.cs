using GPE.Datos;
using System.Security.Claims;

namespace GPE.Web;

// Quién ha entrado en la web (lo guarda la cookie al entrar, en /acciones/iniciar-sesion).
// Entran con su usuario del escritorio (tabla USUARIO) y sus roles deciden qué ven:
// Trabajador, sus acciones; Calidad, el control diario, el de agua, el mantenimiento, los frágiles y las acciones pendientes de todos; Administración, todo (también
// el DeCA); Almacén, la llegada y revisión de la mercancía. Transporte o sin rol no tienen nada
// en la web y no pueden entrar. Tablet, solo rellenar los autocontroles. Mecánico, sus tareas.
public static class TrabajadorActual
{
    public static bool HaEntrado(ClaimsPrincipal usuario) => usuario.Identity?.IsAuthenticated == true;

    // Para guardar a su nombre: using (Sesion.Como(TrabajadorActual.Usuario(...))) { ... }
    public static Usuario? Usuario(ClaimsPrincipal usuario) =>
        HaEntrado(usuario) && int.TryParse(usuario.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int id)
            ? new Usuario(id, usuario.Identity!.Name ?? "")
            : null;

    // Su nombre, que es el que se pone de responsable en las acciones (lista PERSONA)
    public static string? Nombre(ClaimsPrincipal usuario) => HaEntrado(usuario) ? usuario.Identity!.Name : null;

    // Autocontroles de las máquinas: las tablets (rol Tablet), Calidad y Administración
    public static bool VeAutocontroles(ClaimsPrincipal usuario) =>
        usuario.IsInRole(Rol.Tablet) || VeControl(usuario);

    // La lista, la de una máquina (/autocontroles/2) o la de un detector (/autocontroles/detector/3), que es la que se deja abierta en su tablet
    public static bool EsAutocontrol(string? pagina) =>
        pagina != null && System.Text.RegularExpressions.Regex.IsMatch(pagina, @"^/autocontroles(/detector)?(/[0-9]{1,9})?$");

    public static bool VeControl(ClaimsPrincipal usuario) =>
        usuario.IsInRole(Rol.Calidad) || usuario.IsInRole(Rol.Administracion);

    // "Mis acciones" es para los trabajadores
    public static bool VeAcciones(ClaimsPrincipal usuario) =>
        usuario.IsInRole(Rol.Trabajador) || usuario.IsInRole(Rol.Administracion);

    // Llegada y revisión de la mercancía de las devoluciones. Administración la ve en solo consulta,
    // como en el escritorio: solo el rol Almacén hace los pasos.
    public static bool VeAlmacen(ClaimsPrincipal usuario) =>
        usuario.IsInRole(Rol.Almacen) || usuario.IsInRole(Rol.Administracion);

    // Las tareas de los mecánicos (se marcan hechas aquí)
    public static bool VeTareas(ClaimsPrincipal usuario) =>
        usuario.IsInRole(Rol.Mecanico) || usuario.IsInRole(Rol.Administracion);

    // Si no puede ver ninguna página, no se le deja entrar
    public static bool VeAlgo(ClaimsPrincipal usuario) =>
        VeAcciones(usuario) || VeControl(usuario) || VeAlmacen(usuario) || VeAutocontroles(usuario) || VeTareas(usuario);

    // El DeCA se abre sin entrar; en el menú solo le sale a Administración
    public static bool VeDeca(ClaimsPrincipal usuario) => usuario.IsInRole(Rol.Administracion);

    // Sus roles, para Sesion.Como(usuario, roles) cuando el servicio pide un rol
    public static List<string> Roles(ClaimsPrincipal usuario) =>
        usuario.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    // Su página de inicio: la primera que puede ver
    public static string Inicio(ClaimsPrincipal usuario) =>
        VeAcciones(usuario) ? "/acciones" : VeControl(usuario) ? "/control"
        : VeAlmacen(usuario) ? "/almacen" : VeTareas(usuario) ? "/tareas" : "/autocontroles";

    // Si puede ver la página a la que iba después de entrar
    public static bool PuedeVer(ClaimsPrincipal usuario, string pagina) => pagina switch
    {
        "/control" or "/agua" or "/mantenimiento" or "/fragiles" or "/pendientes" => VeControl(usuario),
        "/almacen" => VeAlmacen(usuario),
        "/tareas" => VeTareas(usuario),
        _ when EsAutocontrol(pagina) => VeAutocontroles(usuario),
        _ => VeAcciones(usuario)
    };
}
