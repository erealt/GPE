using GPE.Datos;

namespace GPE.Logica;

// Producto que se ha pedido por primera vez a un proveedor de GPE y aún no está en su ficha
public record ProductoNuevo(int ProveedorId, int NumeroProveedor, string NombreProveedor, string Codigo, string Descripcion);

// Proveedores y productos nuevos de TenDB que faltan en GPE
public record NovedadesTenDB(List<ProveedorTenDB> Proveedores, List<ProductoNuevo> Productos)
{
    public bool HayNovedades => Proveedores.Count > 0 || Productos.Count > 0;

    // "1 proveedor nuevo y 3 productos nuevos"
    public string Resumen()
    {
        var partes = new List<string>();
        if (Proveedores.Count > 0)
            partes.Add(Proveedores.Count == 1 ? "1 proveedor nuevo" : $"{Proveedores.Count} proveedores nuevos");
        if (Productos.Count > 0)
            partes.Add(Productos.Count == 1 ? "1 producto nuevo" : $"{Productos.Count} productos nuevos");
        return string.Join(" y ", partes);
    }
}
