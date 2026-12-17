namespace GPE.Datos;

// Una fila de la hoja MICRO & FYQ del plan de análisis
public record Analisis(
    int Id,
    string Tipo,
    string Descripcion,
    string? Lote,
    DateTime? Caducidad,       // si solo se sabe el mes, el día 1
    string? AnalisisTotales,
    string? Parametro,
    string? ParametroDetalle,
    DateTime? FechaAnalisis,
    string? Resultado,
    string? CreadoPor = null,
    byte[]? Version = null,
    int? ProveedorProductoId = null,    // de qué producto y proveedor es (si es de un proveedor)
    string? ProductoCodigo = null);     // si es de un producto sin proveedor: su código de TenDB

// Un producto de proveedor que se puede elegir al apuntar un análisis
public record ProductoAnalizable(int Id, string? Codigo, string Descripcion, string Proveedor, bool Baja, string? TipoProducto)
{
    // El tipo de análisis que le toca (columna TIPO del Excel); null si no se sabe: M.PRIMA/MMPP, materiales de
    // contacto (envases) y producto final. Los textos son los de la ficha y los del Excel antiguo.
    public string? TipoAnalisis => TipoProducto?.Trim().ToUpperInvariant() switch
    {
        "MMPP" or "M.PRIMA" => "MMPP",
        "M. C. DIRECTO" or "M. C. INDIRECTO" or "M.CONT.D" or "M.CONT.IN" => "ENVUELTA",
        "PRODUCTO FINAL" => "PRODUCTO",
        _ => null
    };
}
