namespace GPE.Datos;

// Controles mensuales por zonas: el mantenimiento de instalaciones (Excel MT-RG21, tablas MANT_*) y el
// control de frágiles (Excel CP-RG02, tablas FRAG_*). Las dos hojas son iguales: una inspección al mes,
// por zonas, y cada fila correcta o incorrecta. Por eso comparten los registros y el repositorio.
// Las casillas usan los estados de la rutina: EstadoCasilla.Correcto (OK) y EstadoCasilla.NoCorrecto (NO).

// Zona de la hoja (Exteriores, Accesos y perímetros...): cada una es una pestaña
public record MantZona(int Id, string Nombre);

// Fila de la hoja (columna REQUISITOS o DESCRIPCIÓN DEL ELEMENTO). Grupo: la columna ELEMENTO de frágiles
// (LINEA 1, BAÑADORA...), que agrupa varias filas; null en mantenimiento.
public record MantRequisito(int Id, int ZonaId, string Nombre, string? Grupo = null);

// Zonas y requisitos activos, en el orden de la hoja
public record PlantillaMantenimiento(List<MantZona> Zonas, List<MantRequisito> Requisitos);

// Casilla de un requisito en un mes (Mes = día 1). NoConformidadId: incidencia abierta desde la casilla
// (NumeroIncidencia solo para mostrarla). MarcadoPor: quien la marcó por última vez.
// Observacion: la columna OBSERVACIONES de la hoja de frágiles (en mantenimiento no se usa).
public record MantResultado(
    int RequisitoId,
    DateTime Mes,
    string Estado,
    string MarcadoPor,
    int? NoConformidadId = null,
    string? NumeroIncidencia = null,
    string? Observacion = null,
    int Fotos = 0);

// Fila "Fecha:" de la hoja: el día de la inspección de ese mes
public record MantInspeccion(DateTime Mes, DateTime Fecha, string CreadoPor);

// Lo de un año: las casillas y la fecha de inspección de cada mes
public record MantenimientoAnio(List<MantResultado> Resultados, List<MantInspeccion> Inspecciones);

// Fila del "Registro de roturas" de frágiles (tabla FRAG_ROTURA): lo que se rompió un día. Las cantidades en
// blanco quedan a null; Tipo es el molde (HUEVOS, ESFERAS...).
public record RoturaFragil(int Id, DateTime Fecha, int? PlacasB, int? PlacasA, int? Moldes, string? Tipo);
