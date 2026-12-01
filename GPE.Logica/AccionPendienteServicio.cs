using GPE.Datos;

namespace GPE.Logica;

// Pantalla "Acciones pendientes" del escritorio: las de todos los responsables y cambiarles el responsable
public class AccionPendienteServicio
{
    private readonly AccionPendienteRepositorio repositorio = new();

    public List<AccionPendiente> ObtenerTodas() => repositorio.ObtenerTodas();

    // Devuelve cuántas ha cambiado (las que otro ha hecho o cerrado mientras tanto no se tocan).
    // Al nuevo responsable le llega el correo de acción asignada, como al cambiarlo en la ficha.
    public int CambiarResponsable(IReadOnlyCollection<int> accionIds, string responsable)
    {
        if (accionIds.Count == 0 || string.IsNullOrWhiteSpace(responsable)) return 0;

        int cambiadas = repositorio.CambiarResponsable(accionIds, responsable.Trim());
        if (cambiadas > 0) AvisoServicio.EnviarAsignacionesEnSegundoPlano();
        return cambiadas;
    }
}
