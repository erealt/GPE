using GPE.Datos;

namespace GPE.Logica;

// Controles de una inspección al mes, por zonas: el mantenimiento de instalaciones (Excel MT-RG21) y el
// control de frágiles (Excel CP-RG02). Cada fila queda correcta o incorrecta ese mes. Se guarda al marcar,
// sin botón "Guardar".
public class MantenimientoServicio
{
    private readonly MantenimientoRepositorio repositorio;

    public ControlMensual Control { get; }

    public MantenimientoServicio(ControlMensual control)
    {
        Control = control;
        repositorio = new MantenimientoRepositorio(control.Prefijo);
    }

    public static readonly string[] Estados = { EstadoCasilla.Correcto, EstadoCasilla.NoCorrecto };

    // Como en la hoja: CORRECTO / INCORRECTO
    public static string NombreEstado(string estado) => estado == EstadoCasilla.NoCorrecto ? "Incorrecto" : "Correcto";

    public PlantillaMantenimiento ObtenerPlantilla() => repositorio.ObtenerPlantilla();

    public MantenimientoAnio ObtenerAnio(int anio) => repositorio.ObtenerAnio(anio, Control.ConObservaciones);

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
        return $"Toca {Control.QueToca} ({Control.Codigo}): la última fue el {ultima:dd/MM/yyyy}.";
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
        if (estado == null && Control.ConObservaciones
            && casillas.Any(c => repositorio.ObtenerFotos(c.RequisitoId, PrimerDia(c.Mes)).Count > 0))
            throw new ReglaNegocioException(MensajeConFotos);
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

    public NoConformidad BorradorIncidencia(DateTime fecha, MantZona zona, MantRequisito requisito) =>
        new(Id: 0, TipoRegistro: TipoRegistro.Incidencia, Numero: null, FechaDetectado: fecha.Date,
            Origen: null, Seccion: "INSTALACIONES", Tipo: null,
            Problema: $"{Control.Titulo} ({Control.Codigo}), {zona.Nombre}: "
                + (requisito.Grupo != null ? $"{requisito.Grupo}, " : "") + $"{requisito.Nombre} INCORRECTO.",
            DescripcionCausa: null, FechaPrevista: null, FechaFin: null,
            Cliente: null, Proveedor: null, McPccBpm: null, Parametro: "Mantenimiento", Operario: null,
            CapituloNorma: null, AnalisisCausaRaiz: null, CosteEconomico: null, HorasManoObra: null);

    public const int LargoObservacion = 1000;

    // Observación de una casilla ya marcada (correcto o incorrecto). Vacía = se quita.
    public void GuardarObservacion(int requisitoId, DateTime mes, string? observacion)
    {
        Usuario();
        string? texto = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        if (texto?.Length > LargoObservacion)
            throw new ReglaNegocioException($"La observación no puede pasar de {LargoObservacion} caracteres.");
        if (!repositorio.GuardarObservacion(requisitoId, PrimerDia(mes), texto))
            throw new ReglaNegocioException("Marca primero correcto o incorrecto; después se puede escribir la observación.");
    }

    // Fotos de una casilla marcada (frágiles), esté correcta o incorrecta

    public const string MensajeConFotos = "Tiene fotos: quítalas antes de dejarla en blanco.";

    public List<AdjuntoInfo> ObtenerFotos(int requisitoId, DateTime mes) => repositorio.ObtenerFotos(requisitoId, PrimerDia(mes));

    public ArchivoNuevo? ObtenerFoto(int fotoId) => repositorio.ObtenerFoto(fotoId);

    public void GuardarFotos(int requisitoId, DateTime mes, IReadOnlyList<ArchivoNuevo> nuevas, IReadOnlyList<int> quitadas)
    {
        int usuarioId = Usuario();
        foreach (var foto in nuevas)
            if (NoConformidadServicio.ErrorFoto(foto.NombreArchivo, foto.Contenido.LongLength) is string error)
                throw new ReglaNegocioException(error);
        if (!repositorio.GuardarFotos(requisitoId, PrimerDia(mes), nuevas, quitadas, usuarioId))
            throw new ReglaNegocioException("Marca primero correcto o incorrecto; después se pueden añadir fotos.");
    }

    public void Vincular(int requisitoId, DateTime mes, int noConformidadId)
    {
        if (!repositorio.Vincular(requisitoId, PrimerDia(mes), noConformidadId))
            throw new ReglaNegocioException(
                "La incidencia se ha guardado, pero la casilla ya no está marcada: puede que otra persona la haya quitado.");
    }

    private static int Usuario() =>
        Sesion.UsuarioActual?.Id ?? throw new ReglaNegocioException("No hay ningún usuario elegido.");
}
