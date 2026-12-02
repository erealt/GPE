using GPE.Datos;

namespace GPE.Logica;

// Mantenimiento de instalaciones (Excel MT-RG21): una inspección al mes, por zonas. Cada requisito queda
// correcto o incorrecto ese mes. Se guarda al marcar, sin botón "Guardar".
public class MantenimientoServicio
{
    private readonly MantenimientoRepositorio repositorio = new();

    public static readonly string[] Estados = { EstadoCasilla.Correcto, EstadoCasilla.NoCorrecto };

    // Como en la hoja: CORRECTO / INCORRECTO
    public static string NombreEstado(string estado) => estado == EstadoCasilla.NoCorrecto ? "Incorrecto" : "Correcto";

    public PlantillaMantenimiento ObtenerPlantilla() => repositorio.ObtenerPlantilla();

    public MantenimientoAnio ObtenerAnio(int anio) => repositorio.ObtenerAnio(anio);

    public static DateTime PrimerDia(DateTime dia) => new(dia.Year, dia.Month, 1);

    // "Próxima: 02/01/2027" o "⚠ Toca desde el 02/01/2027", para la tarjeta del inicio
    public string ResumenMes() => ProximaInspeccion() switch
    {
        null => "Sin inspecciones todavía",
        DateTime proxima when proxima <= DateTime.Today => $"⚠ Toca desde el {proxima:dd/MM/yyyy}",
        DateTime proxima => $"Próxima: {proxima:dd/MM/yyyy}"
    };

    // Un mes después de la última inspección: si se hizo el 2/12, el 2/1. null si no hay ninguna.
    public DateTime? ProximaInspeccion() => repositorio.UltimaInspeccion()?.Date.AddMonths(1);

    // Texto del aviso si ya ha pasado un mes desde la última inspección; null si todavía no toca
    public string? AvisoInspeccion()
    {
        var ultima = repositorio.UltimaInspeccion()?.Date;
        if (ultima == null || ultima.Value.AddMonths(1) > DateTime.Today) return null;
        return $"Toca la inspección mensual de las instalaciones (MT-RG21): la última fue el {ultima:dd/MM/yyyy}.";
    }

    // Día que se pone a la inspección de un mes al marcar la primera casilla: hoy si es ese mes;
    // si es un mes pasado, su último día (se puede cambiar pulsando el mes)
    public static DateTime FechaPropuesta(DateTime mes)
    {
        var hoy = DateTime.Today;
        var ultimo = PrimerDia(mes).AddMonths(1).AddDays(-1);
        return hoy <= ultimo ? hoy : ultimo;
    }

    // OK o NO en las casillas; null las deja en blanco
    public void Marcar(IReadOnlyCollection<(int RequisitoId, DateTime Mes)> casillas, string? estado)
    {
        int usuarioId = Usuario();
        if (estado != null && !Estados.Contains(estado))
            throw new ReglaNegocioException("Marca no válida: tiene que ser correcto o incorrecto.");
        if (estado != null && casillas.Any(c => PrimerDia(c.Mes) > PrimerDia(DateTime.Today)))
            throw new ReglaNegocioException("No se puede marcar un mes que todavía no ha llegado.");
        if (casillas.Count > 0)
            repositorio.Marcar(casillas.Select(c => (c.RequisitoId, PrimerDia(c.Mes))).ToList(), estado, usuarioId, FechaPropuesta);
    }

    public void CambiarFecha(DateTime mes, DateTime fecha)
    {
        int usuarioId = Usuario();
        if (PrimerDia(fecha) != PrimerDia(mes))
            throw new ReglaNegocioException("La fecha de la inspección tiene que ser de ese mes.");
        if (fecha.Date > DateTime.Today)
            throw new ReglaNegocioException("La fecha de la inspección no puede ser posterior a hoy.");
        repositorio.CambiarFecha(PrimerDia(mes), fecha, usuarioId);
    }

    public static NoConformidad BorradorIncidencia(DateTime fecha, MantZona zona, MantRequisito requisito) =>
        new(Id: 0, TipoRegistro: TipoRegistro.Incidencia, Numero: null, FechaDetectado: fecha.Date,
            Origen: null, Seccion: "INSTALACIONES", Tipo: null,
            Problema: $"Mantenimiento de instalaciones (MT-RG21), {zona.Nombre}: {requisito.Nombre} INCORRECTO.",
            DescripcionCausa: null, FechaPrevista: null, FechaFin: null,
            Cliente: null, Proveedor: null, McPccBpm: null, Parametro: "Mantenimiento", Operario: null,
            CapituloNorma: null, AnalisisCausaRaiz: null, CosteEconomico: null, HorasManoObra: null);

    public void Vincular(int requisitoId, DateTime mes, int noConformidadId)
    {
        if (!repositorio.Vincular(requisitoId, PrimerDia(mes), noConformidadId))
            throw new ReglaNegocioException(
                "La incidencia se ha guardado, pero la casilla ya no está marcada: puede que otra persona la haya quitado.");
    }

    private static int Usuario() =>
        Sesion.UsuarioActual?.Id ?? throw new ReglaNegocioException("No hay ningún usuario elegido.");
}
