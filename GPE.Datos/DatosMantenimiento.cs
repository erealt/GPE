namespace GPE.Datos;

// Mantenimiento de instalaciones (Excel MT-RG21): una inspección al mes, por zonas.
// Las casillas usan los estados de la rutina: EstadoCasilla.Correcto (OK) y EstadoCasilla.NoCorrecto (NO).

// Zona de la hoja (Exteriores, Accesos y perímetros...): cada una es una pestaña
public record MantZona(int Id, string Nombre);

// Fila de la hoja (columna REQUISITOS)
public record MantRequisito(int Id, int ZonaId, string Nombre);

// Zonas y requisitos activos, en el orden de la hoja
public record PlantillaMantenimiento(List<MantZona> Zonas, List<MantRequisito> Requisitos);

// Casilla de un requisito en un mes (Mes = día 1). NoConformidadId: incidencia abierta desde la casilla
// (NumeroIncidencia solo para mostrarla). MarcadoPor: quien la marcó por última vez.
public record MantResultado(
    int RequisitoId,
    DateTime Mes,
    string Estado,
    string MarcadoPor,
    int? NoConformidadId = null,
    string? NumeroIncidencia = null);

// Fila "Fecha:" de la hoja: el día de la inspección de ese mes
public record MantInspeccion(DateTime Mes, DateTime Fecha, string CreadoPor);

// Lo de un año: las casillas y la fecha de inspección de cada mes
public record MantenimientoAnio(List<MantResultado> Resultados, List<MantInspeccion> Inspecciones);
