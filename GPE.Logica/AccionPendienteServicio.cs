using GPE.Datos;

namespace GPE.Logica;

// Pantalla "Acciones pendientes" del escritorio: las de todos los responsables y cambiarles el responsable
public class AccionPendienteServicio
{
    private readonly AccionPendienteRepositorio repositorio = new();

    public List<AccionPendiente> ObtenerTodas() => repositorio.ObtenerTodas();

    // Devuelve cuántas ha cambiado (las que otro ha hecho o cerrado mientras tanto no se tocan).
    // Uno o varios responsables.
    public int CambiarResponsables(IReadOnlyCollection<int> accionIds, IEnumerable<string> personas)
    {
        if (accionIds.Count == 0 || ResponsablesAccion.Unir(personas) is not string responsables) return 0;

        int cambiadas = repositorio.CambiarResponsable(accionIds, responsables);
        return cambiadas;
    }

    // Una de PrioridadAccion.Todas o null (sin prioridad). Devuelve cuántas ha cambiado.
    public int CambiarPrioridad(IReadOnlyCollection<int> accionIds, string? prioridad)
    {
        if (prioridad != null && !PrioridadAccion.Todas.Contains(prioridad))
            throw new ReglaNegocioException("Prioridad no válida: tiene que ser " + string.Join(", ", PrioridadAccion.Todas).ToLower() + ".");
        return accionIds.Count == 0 ? 0 : repositorio.CambiarPrioridad(accionIds, prioridad);
    }

    // Lo que hay que hacer; no puede quedar vacío, como en la ficha
    public int CambiarAccion(int accionId, string accion)
    {
        if (string.IsNullOrWhiteSpace(accion))
            throw new ReglaNegocioException("Describe la acción.");
        return repositorio.CambiarAccion(accionId, accion.Trim());
    }
}
