namespace GPE.Datos;

// Columna "NC/I" del Excel: qué clase de registro es
public static class TipoRegistro
{
    public const string NoConformidad = "NC";
    public const string Incidencia = "INCIDENCIA";
    public const string Mejora = "MEJORA";

    public static readonly string[] Todos = { NoConformidad, Incidencia, Mejora };

    public static string Nombre(string tipo) => tipo switch
    {
        NoConformidad => "No conformidad",
        Incidencia => "Incidencia",
        Mejora => "Acción de mejora",
        _ => tipo
    };
}

// Desplegables de la hoja LISTAS (columna CALIDAD_LISTA.lista)
public static class ListaCalidad
{
    public const string Origen = "ORIGEN";
    public const string Seccion = "SECCION";
    public const string Tipo = "TIPO";
    public const string Persona = "PERSONA";
    public const string McPccBpm = "MC_PCC_BPM";
    public const string Parametro = "PARAMETRO";
    public const string Operario = "OPERARIO";
    public const string CapituloNorma = "CAPITULO_NORMA";
}

// Una opción de un desplegable. Solo los orígenes I, R, A, P llevan descripción.
public record OpcionLista(string Valor, string? Descripcion)
{
    public override string ToString() => Descripcion == null ? Valor : $"{Valor} · {Descripcion}";
}

// Número = Prefijo + siguiente de la serie ("" → 1, 2...; "AC-2026-" → AC-2026-1, AC-2026-2...)
public record SerieNumero(string TipoRegistro, string Prefijo);

// Uno de los 5 porqués del análisis de la causa: la pregunta y su respuesta
public record PorQue(string? Pregunta, string? Respuesta)
{
    public bool Vacio => string.IsNullOrWhiteSpace(Pregunta) && string.IsNullOrWhiteSpace(Respuesta);
}

// Fila de la hoja INCIDENCIAS (Id = 0: nuevo). Tipo es solo de NC; McPccBpm, Parametro y Operario, de incidencias.
// DescripcionCausa y AnalisisCausaRaiz: textos libres de antes de los 5 porqués; ya no se piden.
// PorQues: siempre 5 (null = todos vacíos). CausaRaiz: uno de los grupos de CausasRaiz;
// CausaRaizSubgrupo: uno de los subgrupos de ese grupo (25/11).
// Version: la ROWVERSION leída, para no pisar lo que otro haya guardado.
// ProveedorId: el proveedor de la lista de proveedores. Con él, Proveedor es su nombre en la lista; sin él,
// Proveedor es el nombre escrito a mano en las NC antiguas (o null).
// SeguridadAlimentaria: si la NC de un proveedor afecta a la seguridad alimentaria (null = sin indicar, cuenta como no).
public record NoConformidad(
    int Id,
    string TipoRegistro,
    string? Numero,
    DateTime FechaDetectado,
    string? Origen,
    string? Seccion,
    string? Tipo,
    string Problema,
    string? DescripcionCausa,
    DateTime? FechaPrevista,
    DateTime? FechaFin,
    string? Cliente,
    string? Proveedor,
    string? McPccBpm,
    string? Parametro,
    string? Operario,
    string? CapituloNorma,
    string? AnalisisCausaRaiz,
    decimal? CosteEconomico,
    decimal? HorasManoObra,
    IReadOnlyList<PorQue>? PorQues = null,
    string? CausaRaiz = null,
    byte[]? Version = null,
    int? ProveedorId = null,
    bool? SeguridadAlimentaria = null,
    string? CausaRaizSubgrupo = null,
    string? Lote = null)
{
    public const int NumeroPorQues = 5;
}

// Quién tiene abierta una ficha (NC_BLOQUEO). MismoUsuario: el usuario actual, en otro GPE.
public record BloqueoNc(string Usuario, string Equipo, DateTime Desde, bool MismoUsuario);

// Columna NC_ACCION.clase: en qué tabla de la ficha va la acción
public static class ClaseAccion
{
    public const string Inmediata = "INMEDIATA";
    public const string Correctora = "CORRECTORA";
    // Comprobaciones antes del cierre: cada una con su fecha. En ellas Hecha no se usa.
    public const string Seguimiento = "SEGUIMIENTO";
}

// Columna NC_ACCION.prioridad (solo inmediatas y correctoras; null = sin prioridad)
public static class PrioridadAccion
{
    public const string Alta = "Alta";
    public const string Media = "Media";
    public const string Baja = "Baja";

    public static readonly string[] Todas = { Alta, Media, Baja };

    // Para ordenar: primero las altas, al final las que no tienen
    public static int Orden(string? prioridad) => prioridad switch
    {
        Alta => 0,
        Media => 1,
        Baja => 2,
        _ => 3
    };

    // Fecha límite al poner la prioridad (03/12): alta el mismo día, media una semana y baja un mes.
    // Pasada esa fecha, la acción sale como fuera de plazo.
    public static DateTime? Plazo(string? prioridad, DateTime dia) => prioridad switch
    {
        Alta => dia.Date,
        Media => dia.Date.AddDays(7),
        Baja => dia.Date.AddMonths(1),
        _ => null
    };
}

// Acción inmediata, correctora o seguimiento (NC_ACCION). Id = 0 si es nueva.
public record AccionNc(
    int Id,
    string Clase,
    string Accion,
    DateTime? Fecha,
    string? Responsable,
    string? Observaciones,
    bool Hecha,
    string? Prioridad = null);

// Acción de calidad para avisar a su responsable por correo (al asignarla y en el resumen diario)
public record AccionPendienteAviso(
    int AccionId,
    int NoConformidadId,
    string Destinatario,
    string Responsable,
    string? NumeroNc,
    string TipoRegistro,
    string Problema,
    string Clase,
    string Accion,
    DateTime? Fecha,
    string? Prioridad,
    // Clasificación de la incidencia (vacía en las no conformidades)
    string? McPccBpm = null,
    string? Parametro = null,
    string? Operario = null);
