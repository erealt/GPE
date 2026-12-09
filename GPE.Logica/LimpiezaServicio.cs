using GPE.Datos;

namespace GPE.Logica;

// Limpieza de zonas comunes (Excel RG-LP-01): por cada mes, los días en que se ha limpiado cada elemento
// y la columna INCIDENCIAS. Se guarda al marcar, sin botón "Guardar".
public class LimpiezaServicio
{
    private readonly LimpiezaRepositorio repositorio = new();

    public const int LargoIncidencia = 1000;

    public PlantillaLimpieza ObtenerPlantilla() => repositorio.ObtenerPlantilla();

    // Lo del mes y, para saber si un semanal, mensual, trimestral o semestral ya está hecho, lo marcado
    // desde el principio de su semestre (o de la semana del día 1) hasta el final de la semana del último día
    public LimpiezaMes ObtenerMes(DateTime mes)
    {
        var primero = PrimerDia(mes);
        var ultimo = primero.AddMonths(1).AddDays(-1);
        var desde = new[] { Periodo("SEMESTRAL", primero)!.Value.Desde, Periodo("SEMANAL", primero)!.Value.Desde }.Min();
        return repositorio.ObtenerMes(primero, desde, Periodo("SEMANAL", ultimo)!.Value.Hasta);
    }

    public static DateTime PrimerDia(DateTime dia) => new(dia.Year, dia.Month, 1);

    // Periodo que cubre una limpieza según su frecuencia: la semana (de lunes a domingo), el mes, el
    // trimestre o el semestre naturales. null en DIARIO, USO y D-B, S-F: cada día (o cada uso) va aparte.
    public static (DateTime Desde, DateTime Hasta)? Periodo(string frecuencia, DateTime dia)
    {
        dia = dia.Date;
        switch (frecuencia.Trim().ToUpperInvariant())
        {
            case "SEMANAL":
                var lunes = dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));
                return (lunes, lunes.AddDays(6));
            case "MENSUAL":
                return (PrimerDia(dia), PrimerDia(dia).AddMonths(1).AddDays(-1));
            case "TRIMESTRAL":
                var trimestre = new DateTime(dia.Year, (dia.Month - 1) / 3 * 3 + 1, 1);
                return (trimestre, trimestre.AddMonths(3).AddDays(-1));
            case "SEMESTRAL":
                var semestre = new DateTime(dia.Year, dia.Month <= 6 ? 1 : 7, 1);
                return (semestre, semestre.AddMonths(6).AddDays(-1));
            default:
                return null;
        }
    }

    // "esta semana", "este mes"... para los avisos
    public static string NombrePeriodo(string frecuencia) => frecuencia.Trim().ToUpperInvariant() switch
    {
        "SEMANAL" => "esta semana",
        "MENSUAL" => "este mes",
        "TRIMESTRAL" => "este trimestre",
        "SEMESTRAL" => "este semestre",
        _ => "hoy"
    };

    // Si el elemento ya se limpió (X) otro día de su periodo, esa limpieza; si no, null.
    // P (parada) y R (revisado) no cuentan como hecho: solo la X.
    public static LimpiezaHecha? HechaEnPeriodo(LimpiezaElemento elemento, DateTime dia, IEnumerable<LimpiezaHecha> delElemento)
    {
        if (Periodo(elemento.Frecuencia, dia) is not var (desde, hasta)) return null;
        return delElemento
            .Where(h => h.Estado == EstadoLimpieza.Limpieza && h.Fecha.Date != dia.Date && h.Fecha.Date >= desde && h.Fecha.Date <= hasta)
            .OrderByDescending(h => h.Fecha)
            .FirstOrDefault();
    }

    // Frecuencias que tocan cada día (o cada producción): salen siempre en "Para hoy" del móvil
    private static readonly HashSet<string> CadaDia = new() { "DIARIO", "D-B, S-F", "FIN. PROD." };

    // En qué apartado sale un elemento en la lista "Hoy" del móvil: "hoy" para los diarios; "esta semana",
    // "este mes"... para los semanales, mensuales... que no se han limpiado (X) otro día de su periodo
    // (si se marcan hoy siguen saliendo, ya hechos); null si no sale (ya hecho, o USO, PARADA...).
    public static string? ApartadoDeHoy(LimpiezaElemento elemento, DateTime hoy, IEnumerable<LimpiezaHecha> delElemento)
    {
        string frecuencia = elemento.Frecuencia.Trim().ToUpperInvariant();
        if (CadaDia.Contains(frecuencia)) return "hoy";
        if (Periodo(frecuencia, hoy) == null) return null;
        return HechaEnPeriodo(elemento, hoy, delElemento) == null ? NombrePeriodo(frecuencia) : null;
    }

    // Orden de los apartados en la lista "Hoy"
    public static readonly string[] ApartadosDeHoy = { "hoy", "esta semana", "este mes", "este trimestre", "este semestre" };

    // Lo que falta por limpiar (X) para el aviso del móvil:
    // - semanales sin hacer esta semana, desde el jueves (antes sale toda la lista y no sirve de aviso)
    // - mensuales, trimestrales y semestrales sin hacer, en la última semana de su periodo
    // Solo de las hojas que se están usando (con algo marcado desde el mes pasado),
    // para que no salgan de golpe todas las máquinas si nadie rellena esa hoja.
    public List<LimpiezaPendiente> Pendientes(PlantillaLimpieza plantilla, DateTime hoy)
    {
        hoy = hoy.Date;
        var desde = new[] { PrimerDia(hoy).AddMonths(-1), Periodo("SEMESTRAL", hoy)!.Value.Desde }.Min();
        var hechas = repositorio.ObtenerMes(PrimerDia(hoy), desde, hoy).Hechas;

        var zonas = plantilla.Zonas.ToDictionary(z => z.Id);
        var hojasEnUso = hechas.Select(h => plantilla.Elementos.FirstOrDefault(e => e.Id == h.ElementoId))
            .Where(e => e != null && zonas.ContainsKey(e.ZonaId))
            .Select(e => zonas[e!.ZonaId].Hoja).ToHashSet();
        var limpias = hechas.Where(h => h.Estado == EstadoLimpieza.Limpieza).ToLookup(h => h.ElementoId);
        bool Hecha(int id, DateTime d, DateTime h) => limpias[id].Any(x => x.Fecha.Date >= d && x.Fecha.Date <= h);

        bool finDeSemana = hoy.DayOfWeek is DayOfWeek.Thursday or DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday;
        var pendientes = new List<LimpiezaPendiente>();
        foreach (var e in plantilla.Elementos)
        {
            if (!zonas.TryGetValue(e.ZonaId, out var zona) || !hojasEnUso.Contains(zona.Hoja)) continue;
            string frecuencia = e.Frecuencia.Trim().ToUpperInvariant();
            if (Periodo(frecuencia, hoy) is not var (inicio, fin)) continue;
            if (Hecha(e.Id, inicio, hoy)) continue;

            bool avisar = frecuencia == "SEMANAL" ? finDeSemana : (fin - hoy).Days < 7;
            if (avisar) pendientes.Add(new(e, zona, NombrePeriodo(frecuencia)));
        }
        return pendientes;
    }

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

    // ---------- Plantilla: zonas (o máquinas) y sus tareas, para que calidad las cambie desde el escritorio ----------

    public const int LargoNombreZona = 100;
    public const int LargoNombreTarea = 150;

    // Las frecuencias que hay en las hojas ("" = sin frecuencia, como algunas columnas de las máquinas)
    public static readonly string[] Frecuencias =
        { "DIARIO", "SEMANAL", "QUINCENAL", "MENSUAL", "TRIMESTRAL", "SEMESTRAL", "D-B, S-F", "FIN. PROD.", "USO", "PARADA", "" };

    public int AnadirZona(PlantillaLimpieza plantilla, string hoja, string? nombre)
    {
        string limpio = NombreZona(plantilla, hoja, nombre, null);
        return repositorio.AnadirZona(hoja, limpio);
    }

    public void RenombrarZona(PlantillaLimpieza plantilla, LimpiezaZona zona, string? nombre) =>
        repositorio.RenombrarZona(zona.Id, NombreZona(plantilla, zona.Hoja, nombre, zona.Id));

    public void QuitarZona(LimpiezaZona zona) => repositorio.QuitarZona(zona.Id);

    // Las tareas de la zona tal como quedan, en su orden (Id 0 = nueva; las que faltan se quitan)
    public void GuardarTareas(int zonaId, IEnumerable<LimpiezaElemento> tareas)
    {
        var lista = tareas.Select(t => t with { Nombre = (t.Nombre ?? "").Trim(), Frecuencia = (t.Frecuencia ?? "").Trim() }).ToList();
        int fila = lista.FindIndex(t => t.Nombre.Length == 0);
        if (fila >= 0)
            throw new ReglaNegocioException($"La tarea de la fila {fila + 1} no tiene nombre.");
        if (lista.FirstOrDefault(t => t.Nombre.Length > LargoNombreTarea) is { } larga)
            throw new ReglaNegocioException($"\"{larga.Nombre[..30]}...\" pasa de {LargoNombreTarea} letras.");
        if (lista.FirstOrDefault(t => !Frecuencias.Contains(t.Frecuencia)) is { } mala)
            throw new ReglaNegocioException($"La frecuencia de \"{mala.Nombre}\" no es válida.");
        var repetida = lista.GroupBy(t => (t.Nombre.ToUpperInvariant(), t.Frecuencia)).FirstOrDefault(g => g.Count() > 1);
        if (repetida != null)
            throw new ReglaNegocioException($"\"{repetida.First().Nombre}\" está dos veces con la misma frecuencia.");
        repositorio.GuardarTareas(zonaId, lista);
    }

    private static string NombreZona(PlantillaLimpieza plantilla, string hoja, string? nombre, int? zonaId)
    {
        string limpio = (nombre ?? "").Trim();
        if (limpio.Length == 0)
            throw new ReglaNegocioException("Escribe el nombre.");
        if (limpio.Length > LargoNombreZona)
            throw new ReglaNegocioException($"El nombre no puede pasar de {LargoNombreZona} letras.");
        if (plantilla.Zonas.Any(z => z.Hoja == hoja && z.Id != zonaId && string.Equals(z.Nombre, limpio, StringComparison.OrdinalIgnoreCase)))
            throw new ReglaNegocioException($"Ya hay una con ese nombre en {HojaLimpieza.Nombre(hoja)}.");
        return limpio;
    }

    private static int Usuario() =>
        Sesion.UsuarioActual?.Id ?? throw new ReglaNegocioException("No hay ningún usuario elegido.");
}

// Elemento sin limpiar para el aviso del móvil.
// Cuando: "esta semana", "este mes"...
public record LimpiezaPendiente(LimpiezaElemento Elemento, LimpiezaZona Zona, string Cuando);
