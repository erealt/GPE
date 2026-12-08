using GPE.Datos;

namespace GPE.Web;

// Clases de app.css con el color de cada prioridad (los mismos que Tema.ColorPrioridad del escritorio)
public static class ColoresPrioridad
{
    public static string Clase(string? prioridad) => "prioridad " + prioridad switch
    {
        PrioridadAccion.MuyAlta => "prioridad-roja",
        PrioridadAccion.Alta => "prioridad-lila",
        PrioridadAccion.MediaAlta => "prioridad-rosa",
        PrioridadAccion.MediaBaja => "prioridad-naranja",
        PrioridadAccion.Baja => "prioridad-amarilla",
        PrioridadAccion.MuyBaja => "prioridad-verde",
        _ => "prioridad-gris"
    };
}
