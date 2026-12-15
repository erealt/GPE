using System.Data.Common;
using GPE.Datos;

namespace GPE.Logica;

// Nombre y apellidos de los operarios para quien los quiere ver así (15/12/2026: Antonio Raúl).
// Calidad sigue viendo y guardando la lista de siempre; lo que se guarda en las fichas no cambia, solo lo que se
// enseña a ese usuario. El nombre completo está en CALIDAD_LISTA.descripcion de cada operario
// (BaseDatos/operarios_nombre_completo.sql); el que no lo tiene se enseña como está.
public static class NombresOperario
{
    private static readonly string[] UsuariosConNombreCompleto = ["Antonio Raúl"];

    private static Dictionary<string, string>? completos;

    public static bool Activo =>
        Sesion.UsuarioActual?.Nombre is { } nombre
        && UsuariosConNombreCompleto.Contains(nombre.Trim(), StringComparer.OrdinalIgnoreCase);

    public static string De(string operario)
    {
        if (!Activo) return operario;
        return Completos().TryGetValue(operario.Trim(), out var completo) ? completo : operario;
    }

    // "A, B" → los de la lista, cada uno con su nombre completo
    public static string? Varios(string? operarios)
    {
        if (!Activo || string.IsNullOrWhiteSpace(operarios)) return operarios;
        return NoConformidadServicio.UnirOperarios(NoConformidadServicio.Operarios(operarios).Select(De));
    }

    // Texto con el que se enseña una opción de la lista (el valor que se guarda es el de siempre)
    public static Func<string, string> Etiqueta => De;

    private static Dictionary<string, string> Completos()
    {
        if (completos != null) return completos;
        var nuevos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var lista = new NoConformidadServicio().ObtenerListas().GetValueOrDefault(ListaCalidad.Operario) ?? new();
            foreach (var o in lista.Where(o => !string.IsNullOrWhiteSpace(o.Descripcion)))
                nuevos[o.Valor.Trim()] = o.Descripcion!.Trim();
            completos = nuevos;
        }
        catch (DbException)
        {
            // Sin conexión se enseñan los de siempre y se vuelve a intentar la próxima vez
        }
        return nuevos;
    }
}
