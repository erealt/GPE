namespace GPE.Logica;

// Lo que cambia entre los controles mensuales por zonas, que por lo demás funcionan igual (MantenimientoServicio,
// ModuloMantenimiento en el escritorio y la página /mantenimiento o /fragiles de la web).
//   Prefijo: el de sus tablas (MANT_ZONA, FRAG_ZONA...).
//   Clave: va en la clave del borrador de incidencia de la web ("1|mant|2026-12|5"); Ruta: la página de la web.
//   ColumnaFilas / ColumnaGrupo: cabeceras de la hoja; ColumnaGrupo es null si las filas no van agrupadas.
//   ConObservaciones: cada casilla puede llevar un texto (columna OBSERVACIONES de frágiles) y fotos (FRAG_FOTO).
public sealed record ControlMensual(
    string Prefijo,
    string Codigo,
    string Titulo,
    string NombreModulo,
    string Descripcion,
    string QueToca,
    string Clave,
    string Ruta,
    string ColumnaFilas,
    string? ColumnaGrupo,
    bool ConObservaciones)
{
    public static readonly ControlMensual Mantenimiento = new(
        Prefijo: "MANT",
        Codigo: "MT-RG21",
        Titulo: "Mantenimiento de instalaciones",
        NombreModulo: "Mantenimiento",
        Descripcion: "Control mensual de las instalaciones por zonas (MT-RG21).",
        QueToca: "la inspección mensual de las instalaciones",
        Clave: "mant",
        Ruta: "/mantenimiento",
        ColumnaFilas: "REQUISITOS",
        ColumnaGrupo: null,
        ConObservaciones: false);

    public static readonly ControlMensual Fragiles = new(
        Prefijo: "FRAG",
        Codigo: "CP-RG02",
        Titulo: "Control de frágiles",
        NombreModulo: "Frágiles",
        Descripcion: "Control mensual de los materiales frágiles y quebradizos por zonas (CP-RG02).",
        QueToca: "la revisión mensual de frágiles",
        Clave: "frag",
        Ruta: "/fragiles",
        ColumnaFilas: "DESCRIPCIÓN DEL ELEMENTO",
        ColumnaGrupo: "ELEMENTO",
        ConObservaciones: true);

    public static readonly ControlMensual[] Todos = { Mantenimiento, Fragiles };
}
