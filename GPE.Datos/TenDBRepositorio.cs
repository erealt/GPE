using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Proveedor de TenDB: el Código es nuestro Nº
public record ProveedorTenDB(int Codigo, string Nombre, DateTime? FechaAlta);

// Producto de TenDB: el Código es el código de PROVEEDOR_PRODUCTO
public record ProductoTenDB(string Codigo, string Descripcion)
{
    public override string ToString() => $"{Codigo}  ·  {Descripcion}";
}

// Producto pedido por primera vez a un proveedor (Nº = Código del proveedor en TenDB)
public record ProductoNuevoTenDB(int NumeroProveedor, string NombreProveedor, string Codigo, string Descripcion);

// Producto terminado de TenDB (bombones, tabletas, bollería y gominolas). Comprado: tiene pedidos de compra
// en los últimos 3 años, así que no es de fabricación propia.
public record ProductoTerminadoTenDB(string Codigo, string Descripcion, string Familia, DateTime? FechaAlta, bool Comprado)
{
    // Lo que se enseña donde en los demás productos va el proveedor
    public string Origen => Comprado ? "Comprado, sin ficha" : "Fabricación propia";
}

// Base de datos TenDB de la empresa, solo para leer (usuario de lectura). Los proveedores se dan de alta y se
// cambian allí. La conexión, por orden: la variable de entorno TENDB_CONEXION o el archivo tendb.txt junto al
// programa. No se guarda en el proyecto porque lleva la contraseña.
public class TenDBRepositorio
{
    // En TenDB hay varias empresas; la de Eurochoc es la 7
    private const int EmpresaEurochoc = 7;

    private static readonly string? CadenaConexion =
        Environment.GetEnvironmentVariable("TENDB_CONEXION") ?? LeerArchivo();

    private static string? LeerArchivo()
    {
        string ruta = Path.Combine(AppContext.BaseDirectory, "tendb.txt");
        if (!File.Exists(ruta)) return null;
        string texto = File.ReadAllText(ruta).Trim();
        return texto == "" ? null : texto;
    }

    private static SqlConnection Abrir()
    {
        if (CadenaConexion == null)
            throw new InvalidOperationException("Falta la conexión a TenDB (archivo tendb.txt junto al programa).");
        var conexion = new SqlConnection(CadenaConexion);
        conexion.Open();
        return conexion;
    }

    // Productos de un proveedor (por nuestro Nº, que es su Código): los que se le han pedido en los últimos 3 años.
    // tblProductos.Proveedor no sirve: es el proveedor de cuando se dio de alta el producto (el 8009 sale con
    // MIESZKO, al que se compró hasta 2015, y ahora se compra a TRIGORICO).
    // En las líneas de pedido, IdNumero es el de la propia línea; el pedido es IdItemParent.
    // Los productos bloqueados (tenBloqueado) ya no se usan y no salen.
    public List<ProductoTenDB> ProductosDeProveedor(int numero)
    {
        const string sql = @"
            SELECT DISTINCT LTRIM(RTRIM(pr.Codigo)), LTRIM(RTRIM(ISNULL(pr.Descripcion, '')))
            FROM dbo.tblPedidosCompraLineas l
            JOIN dbo.tblPedidosCompra c ON c.IdEmpresa = l.IdEmpresa AND c.IdNumero = l.IdItemParent
            JOIN dbo.tblProveedores v ON v.IdEmpresa = c.IdEmpresa AND v.IdNumero = c.Proveedor
            JOIN dbo.tblProductos pr ON pr.IdEmpresa = l.IdEmpresa AND pr.IdNumero = l.Producto
            WHERE l.IdEmpresa = @empresa AND TRY_CAST(v.Codigo AS INT) = @numero
              AND c.Fecha >= DATEADD(YEAR, -3, CAST(GETDATE() AS DATE))
              AND pr.tenBloqueado = 0
            ORDER BY 1;";

        using var conexion = Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@empresa", EmpresaEurochoc);
        comando.Parameters.AddWithValue("@numero", numero);
        using var lector = comando.ExecuteReader();

        var productos = new List<ProductoTenDB>();
        while (lector.Read())
            productos.Add(new ProductoTenDB(lector.GetString(0), lector.GetString(1)));
        return productos;
    }

    // Productos que se han pedido por primera vez a un proveedor en los últimos "dias" días. Un producto que
    // nunca se ha pedido es de la propia fábrica (bombones, rocas...) y no es de ningún proveedor, así que no sale.
    public List<ProductoNuevoTenDB> ProductosPedidosPorPrimeraVez(int dias)
    {
        const string sql = @"
            SELECT TRY_CAST(v.Codigo AS INT), LTRIM(RTRIM(v.Nombre)),
                   LTRIM(RTRIM(pr.Codigo)), LTRIM(RTRIM(ISNULL(pr.Descripcion, '')))
            FROM dbo.tblPedidosCompraLineas l
            JOIN dbo.tblPedidosCompra c ON c.IdEmpresa = l.IdEmpresa AND c.IdNumero = l.IdItemParent
            JOIN dbo.tblProveedores v ON v.IdEmpresa = c.IdEmpresa AND v.IdNumero = c.Proveedor
            JOIN dbo.tblProductos pr ON pr.IdEmpresa = l.IdEmpresa AND pr.IdNumero = l.Producto
            WHERE l.IdEmpresa = @empresa AND pr.tenBloqueado = 0 AND TRY_CAST(v.Codigo AS INT) IS NOT NULL
            GROUP BY TRY_CAST(v.Codigo AS INT), LTRIM(RTRIM(v.Nombre)),
                     LTRIM(RTRIM(pr.Codigo)), LTRIM(RTRIM(ISNULL(pr.Descripcion, '')))
            HAVING MIN(c.Fecha) >= DATEADD(DAY, -@dias, CAST(GETDATE() AS DATE))
            ORDER BY 2, 3;";

        using var conexion = Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@empresa", EmpresaEurochoc);
        comando.Parameters.AddWithValue("@dias", dias);
        using var lector = comando.ExecuteReader();

        var productos = new List<ProductoNuevoTenDB>();
        while (lector.Read())
            productos.Add(new ProductoNuevoTenDB(lector.GetInt32(0), lector.GetString(1), lector.GetString(2), lector.GetString(3)));
        return productos;
    }

    // Productos sin bloquear de las familias 2 Bombones, 5 Bollería y Galletas, 7 Tabletas y 8 Gominolas y caramelos
    public List<ProductoTerminadoTenDB> ProductosTerminados()
    {
        const string sql = @"
            SELECT LTRIM(RTRIM(pr.Codigo)), LTRIM(RTRIM(ISNULL(pr.Descripcion, ''))), LTRIM(RTRIM(f.Nombre)), pr.FechaAlta,
                   CAST(CASE WHEN EXISTS (
                       SELECT 1 FROM dbo.tblPedidosCompraLineas l
                       JOIN dbo.tblPedidosCompra c ON c.IdEmpresa = l.IdEmpresa AND c.IdNumero = l.IdItemParent
                       WHERE l.IdEmpresa = pr.IdEmpresa AND l.Producto = pr.IdNumero
                         AND c.Fecha >= DATEADD(YEAR, -3, CAST(GETDATE() AS DATE))) THEN 1 ELSE 0 END AS BIT)
            FROM dbo.tblProductos pr
            JOIN dbo.tblFamilias f ON f.IdEmpresa = pr.IdEmpresa AND f.IdNumero = pr.Familia
            WHERE pr.IdEmpresa = @empresa AND pr.tenBloqueado = 0 AND pr.Familia IN (2, 5, 7, 8)
            ORDER BY 2;";

        using var conexion = Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@empresa", EmpresaEurochoc);
        using var lector = comando.ExecuteReader();

        var productos = new List<ProductoTerminadoTenDB>();
        while (lector.Read())
            productos.Add(new ProductoTerminadoTenDB(lector.GetString(0), lector.GetString(1), lector.GetString(2),
                lector.IsDBNull(3) ? null : lector.GetDateTime(3).Date, lector.GetBoolean(4)));
        return productos;
    }

    // Proveedores de dbo.tblProveedores de Eurochoc, por orden alfabético. soloActivos: sin los bloqueados
    // (tenBloqueado), para elegir uno nuevo; para poner al día los nombres de GPE hacen falta todos.
    public List<ProveedorTenDB> Proveedores(bool soloActivos = false)
    {
        const string sql = @"
            SELECT Codigo, LTRIM(RTRIM(Nombre)), FechaAlta
            FROM dbo.tblProveedores
            WHERE IdEmpresa = @empresa AND Nombre IS NOT NULL AND LTRIM(RTRIM(Nombre)) <> ''
              AND (@soloActivos = 0 OR tenBloqueado = 0)
            ORDER BY 2;";

        using var conexion = Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@empresa", EmpresaEurochoc);
        comando.Parameters.AddWithValue("@soloActivos", soloActivos);
        using var lector = comando.ExecuteReader();

        var proveedores = new List<ProveedorTenDB>();
        while (lector.Read())
        {
            // Los códigos son números con ceros delante ("00005"); uno que no lo sea no puede ser un Nº
            if (!int.TryParse(lector.GetString(0), out int codigo)) continue;
            proveedores.Add(new ProveedorTenDB(codigo, lector.GetString(1),
                lector.IsDBNull(2) ? null : lector.GetDateTime(2).Date));
        }
        return proveedores;
    }
}
