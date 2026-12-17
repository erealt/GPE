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

    // Roles: con cualquiera de ellos sale la pantalla. Nota: lo que se aclara al lado de la casilla.
    public record Pantalla(string Nombre, string[] Roles, string? Nota = null);

    private static readonly string[] Calidad = { Rol.Calidad };
    // En la web, Administración también las tiene
    private static readonly string[] CalidadYWeb = { Rol.Calidad, Rol.Administracion };

    public static readonly Pantalla[] Todas =
    {
        new(Devoluciones, Rol.ConDevoluciones),
        new(NoConformidades, Calidad),
        new(AccionesPendientes, CalidadYWeb),
        new(Rutina, CalidadYWeb),
        new(Mantenimiento, CalidadYWeb),
        new(Fragiles, CalidadYWeb),
        new(Agua, CalidadYWeb),
        new(Analisis, Calidad),
        new(Proveedores, Calidad),
        new(Productos, Calidad),
        new(Alergenos, Calidad),
        new(Servicios, Calidad),
        new(Deca, new[] { Rol.Transporte }),   // Administración lo tiene siempre en el menú de la web
        new(AlmacenWeb, new[] { Rol.Almacen, Rol.Administracion }, "en la web"),
        new(MisAcciones, new[] { Rol.Trabajador, Rol.Administracion }, "en la web")
    };
}