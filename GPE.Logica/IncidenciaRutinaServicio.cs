using GPE.Datos;

namespace GPE.Logica;

// Pantalla "Incidencias del día": los NO de la rutina y las incidencias y NC apuntadas a mano
public class IncidenciaRutinaServicio
{
    private readonly IncidenciaRutinaRepositorio repositorio = new();

    public List<IncidenciaRutina> Obtener(bool soloAbiertas) => repositorio.Obtener(soloAbiertas);
}
