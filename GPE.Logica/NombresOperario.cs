using System.Data.Common;
using GPE.Datos;

namespace GPE.Logica;

// Nombre y apellidos de los operarios para quien los quiere ver así (15/12/2026: Antonio Raúl y el administrador).
// Calidad sigue viendo y guardando la lista de siempre; lo que se guarda en las fichas no cambia, solo lo que se
// enseña a ese usuario. El nombre completo está en CALIDAD_LISTA.descripcion de cada operario
// (BaseDatos/operarios_nombre_completo.sql); el que no lo tiene se enseña como está.
public static class NombresOperario
{
    private static Dictionary<string, string>? completos;
    private static Dictionary<string, string>? personas;

    // Los responsables de acciones se escribieron de varias formas ("ANTONIO RAUL", "Ana Lopez"): al buscar su
    // nombre completo no cuentan las mayúsculas ni las tildes
    private static readonly StringComparer SinTildes = StringComparer.Create(
        System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace);

    // Antonio Raúl y el administrador
    public static bool Activo => Sesion.EsAntonioRaul || Sesion.UsuarioActual?.EsAdmin == true;

    public static string De(string operario)
    {
        if (!Activo) return operario;
        return Completos(ref completos, ListaCalidad.Operario, StringComparer.OrdinalIgnoreCase)
            .TryGetValue(operario.Trim(), out var completo) ? completo : operario;
    }

    // Responsable de una acción (lista PERSONA, BaseDatos/personas_nombre_completo.sql)
    public static string Responsable(string persona)
    {
        if (!Activo) return persona;
        return Completos(ref personas, ListaCalidad.Persona, SinTildes)
            .TryGetValue(persona.Trim(), out var completo) ? completo : persona;
    }

    // "A, B" → los de la lista, cada uno con su nombre completo
    public static string? Varios(string? operarios)
    {
        if (!Activo || string.IsNullOrWhiteSpace(operarios)) return operarios;
        return NoConformidadServicio.UnirOperarios(NoConformidadServicio.Operarios(operarios).Select(De));
    }

    // Texto con el que se enseña una opción de la lista (el valor que se guarda es el de siempre)
    public static Func<string, string> Etiqueta => De;

    private static Dictionary<string, string> Completos(ref Dictionary<string, string>? guardados, string cual,
        StringComparer comparador)
    {
        if (guardados != null) return guardados;
        var nuevos = new Dictionary<string, string>(comparador);
        try
        {
            foreach (var (valor, completo) in new NoConformidadRepositorio().ObtenerNombresCompletos(cual))
                if (!string.IsNullOrWhiteSpace(completo))
                    nuevos[valor.Trim()] = completo.Trim();
            guardados = nuevos;
        }
        catch (DbException)
        {
            // Sin conexión se enseñan los de siempre y se vuelve a intentar la próxima vez
        }
        return nuevos;
    }
}
