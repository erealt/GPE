namespace GPE.Datos;

public record Analisis(
    int Id,
    string Tipo,
    string Descripcion,
    string? Lote,
    DateTime? Caducidad,       
    string? AnalisisTotales,
    string? Parametro,
    string? ParametroDetalle,
    DateTime? FechaAnalisis,
    string? Resultado,
    string? CreadoPor = null,
    byte[]? Version = null,
    int? ProveedorProductoId = null,    
    string? ProductoCodigo = null,      
    int? InformeId = null);             

// Un producto de proveedor que se puede elegir al apuntar un análisis
public record ProductoAnalizable(int Id, string? Codigo, string Descripcion, string Proveedor, bool Baja, string? TipoProducto)
{
    public string? TipoAnalisis => TipoProducto?.Trim().ToUpperInvariant() switch
    {
        "MMPP" or "M.PRIMA" => "MMPP",
        "M. C. DIRECTO" or "M. C. INDIRECTO" or "M.CONT.D" or "M.CONT.IN" => "ENVUELTA",
        "PRODUCTO FINAL" => "PRODUCTO",
        _ => null
    };
}
