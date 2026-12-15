using GPE.Datos;

namespace GPE.Logica;

// Pantalla "Incidencias de la rutina": lo que calidad ha puesto en NO, por días
public class IncidenciaRutinaServicio
{
    private readonly IncidenciaRutinaRepositorio repositorio = new();

    public List<IncidenciaRutina> Obtener(bool soloAbiertas) => repositorio.Obtener(soloAbiertas);
}
