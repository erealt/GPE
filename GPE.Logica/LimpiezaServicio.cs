using GPE.Datos;

namespace GPE.Logica;

// Limpieza de zonas comunes (Excel RG-LP-01): por cada mes, los días en que se ha limpiado cada elemento
// y la columna INCIDENCIAS. Se guarda al marcar, sin botón "Guardar".
public class LimpiezaServicio
{
    private readonly LimpiezaRepositorio repositorio = new();

    public const int LargoIncidencia = 1000;

    public PlantillaLimpieza ObtenerPlantilla() => repositorio.ObtenerPlantilla();

    public LimpiezaMes ObtenerMes(DateTime mes) => repositorio.ObtenerMes(PrimerDia(mes));

    public static DateTime PrimerDia(DateTime dia) => new(dia.Year, dia.Month, 1);

    // Los días de la hoja: de lunes a viernes, como las columnas del Excel
    public static List<DateTime> DiasDelMes(DateTime mes)
    {
        var primero = PrimerDia(mes);
        return Enumerable.Range(0, DateTime.DaysInMonth(primero.Year, primero.Month))
            .Select(d => primero.AddDays(d))
            .Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            .ToList();
    }

    // "Hoy: sin marcar" o "Hoy: 12 marcadas", para la tarjeta del inicio
    public string ResumenHoy()
    {
        int hechas = repositorio.ContarHechas(DateTime.Today);
        return hechas == 0 ? "Hoy: sin marcar" : $"Hoy: {hechas} {(hechas == 1 ? "marcada" : "marcadas")}";
    }

    // X, P o R en las casillas; null las deja en blanco
    public void Marcar(IReadOnlyCollection<(int ElementoId, DateTime Fecha)> casillas, string? estado)
    {
        int usuarioId = Usuario();
        if (estado != null && !EstadoLimpieza.Todos.Contains(estado))
            throw new ReglaNegocioException("Marca no válida: tiene que ser X, P o R.");
        if (estado != null && casillas.Any(c => c.Fecha.Date > DateTime.Today))
            throw new ReglaNegocioException("No se puede marcar un día que todavía no ha llegado.");
        if (casillas.Count > 0) repositorio.Marcar(casillas, estado, usuarioId);
    }

    public void GuardarIncidencia(int elementoId, DateTime mes, string? texto)
    {
        int usuarioId = Usuario();
        texto = string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
        if (texto?.Length > LargoIncidencia)
            throw new ReglaNegocioException($"La incidencia no puede pasar de {LargoIncidencia} caracteres.");
        repositorio.GuardarIncidencia(elementoId, PrimerDia(mes), texto, usuarioId);
    }

    private static int Usuario() =>
        Sesion.UsuarioActual?.Id ?? throw new ReglaNegocioException("No hay ningún usuario elegido.");
}
