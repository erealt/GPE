namespace GPE.Datos;

// Pantallas que se pueden quitar a un usuario (tabla USUARIO_PANTALLA_OCULTA). Los roles dicen qué pantallas
// le tocan; en su ficha se desmarcan las que no quiere ver. El nombre es el que se guarda y, en el
// escritorio, el del módulo del menú: si se cambia, hay que cambiarlo también en la tabla.
public static class Pantallas
{
    public const string Devoluciones = "Devoluciones";
    public const string NoConformidades = "No conformidades";
    public const string AccionesPendientes = "Acciones pendientes";
    public const string Rutina = "Rutina de calidad";   // y el control diario de la web
    public const string Mantenimiento = "Mantenimiento";
    public const string Fragiles = "Frágiles";
    public const string Agua = "Control de agua";
    public const string Analisis = "Análisis";
    public const string Proveedores = "Proveedores";
    public const string Productos = "Productos";
    public const string Alergenos = "Simulador de alérgenos";
    public const string Servicios = "Servicios";
    public const string Deca = "DeCA";
    public const string AlmacenWeb = "Almacén";
    public const string MisAcciones = "Mis acciones";

    // Roles: con cualquiera de ellos sale la pantalla. Nota: lo que se aclara al lado de su nombre.
    // Grupo: el apartado de Inicio en el que está, para separarlas igual en la ficha del usuario.
    public record Pantalla(string Nombre, string[] Roles, string? Nota = null, string? Grupo = null);

    private static readonly string[] Calidad = { Rol.Calidad };
    // En la web, Administración también las tiene
    private static readonly string[] CalidadYWeb = { Rol.Calidad, Rol.Administracion };

    public static readonly Pantalla[] Todas =
    {
        new(Devoluciones, Rol.ConDevoluciones),
        new(NoConformidades, Calidad, Grupo: "Calidad"),
        new(AccionesPendientes, CalidadYWeb, Grupo: "Calidad"),
        new(Analisis, Calidad, Grupo: "Calidad"),
        new(Alergenos, Calidad, Grupo: "Calidad"),
        new(Rutina, CalidadYWeb, Grupo: "Controles"),
        new(Agua, CalidadYWeb, Grupo: "Controles"),
        new(Fragiles, CalidadYWeb, Grupo: "Controles"),
        new(Mantenimiento, CalidadYWeb, Grupo: "Controles"),
        new(Proveedores, Calidad, Grupo: "Proveedores"),
        new(Productos, Calidad, Grupo: "Proveedores"),
        new(Servicios, Calidad, Grupo: "Proveedores"),
        new(Deca, new[] { Rol.Transporte }),   // Administración lo tiene siempre en el menú de la web
        new(AlmacenWeb, new[] { Rol.Almacen, Rol.Administracion }, "en la web"),
        new(MisAcciones, new[] { Rol.Trabajador, Rol.Administracion }, "en la web")
    };
}