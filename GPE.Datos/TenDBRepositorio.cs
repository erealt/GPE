using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Proveedor de TenDB: el Código es nuestro Nº
public record ProveedorTenDB(int Codigo, string Nombre, DateTime? FechaAlta);

// Cliente de TenDB: el Código es el de CLIENTE.codigo
public record ClienteTenDB(string Codigo, string Nombre);

// Producto de TenDB: el Código es el código de PROVEEDOR_PRODUCTO
public record ProductoTenDB(string Codigo, string Descripcion)
{
    public override string ToString() => $"{Codigo}  ·  {Descripcion}";
}

// Producto pedido por primera vez a un proveedor (Nº = Código del proveedor en TenDB)
public record ProductoNuevoTenDB(int NumeroProveedor, string NombreProveedor, string Codigo, string Descripcion);

// Receta de un producto. Linea es la sección de TenDB donde se fabrica (0: sin poner) y Almacen es el almacén
// donde entra lo fabricado, que dice en qué fábrica se hace (1: Central; 2: Aparadoras)
public record RecetaTenDB(int Id, int Producto, string Codigo, string Descripcion, int Linea, bool PorDefecto, bool Activa, int Almacen)
{
    public override string ToString() => $"{Codigo}  ·  {Descripcion}";
}

public record IngredienteTenDB(int Producto, string Codigo, string Descripcion, int Receta);

public record LineaTenDB(int Numero, string Nombre)
{
    public override string ToString() => Nombre;
}

public record RecetasTenDB(List<RecetaTenDB> Recetas, ILookup<int, IngredienteTenDB> Ingredientes, List<LineaTenDB> Lineas);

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

    // Clientes de dbo.tblClientes de Eurochoc con alguna factura en los últimos 3 años. TenDB no marca las bajas
    // (tenBloqueado y demás están a 0 en todos), así que "activo" es "ha comprado hace poco" (15/12/2026).
    // tblFacturasClientes.Cliente es el IdNumero del cliente, no su Codigo.
    public List<ClienteTenDB> Clientes()
    {
        const string sql = @"
            SELECT LTRIM(RTRIM(c.Codigo)), LTRIM(RTRIM(c.Nombre))
            FROM dbo.tblClientes c
            WHERE c.IdEmpresa = @empresa
              AND c.Codigo IS NOT NULL AND LTRIM(RTRIM(c.Codigo)) <> ''
              AND c.Nombre IS NOT NULL AND LTRIM(RTRIM(c.Nombre)) <> ''
              AND EXISTS (
                SELECT 1 FROM dbo.tblFacturasClientes f
                WHERE f.IdEmpresa = c.IdEmpresa AND f.Cliente = c.IdNumero
                  AND f.Fecha >= DATEADD(YEAR, -3, CAST(GETDATE() AS DATE)))
            ORDER BY 2;";

        using var conexion = Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@empresa", EmpresaEurochoc);
        using var lector = comando.ExecuteReader();

        var clientes = new List<ClienteTenDB>();
        while (lector.Read())
        {
            string codigo = lector.GetString(0);
            if (codigo.Length > 20) continue;   // CLIENTE.codigo es NVARCHAR(20)
            clientes.Add(new ClienteTenDB(codigo, lector.GetString(1)));
        }
        return clientes;
    }

    // Recetas (plantillas de fabricación) con sus ingredientes y las líneas (secciones) donde se fabrica.
    // En las líneas de la plantilla, Codigo es el IdNumero del producto y Plantilla la sub-receta, si la tiene.
    // Fuera de los ingredientes: cajas y estuches (familia 3), papeles (10), envases (11), recursos (19), alvéolos, etiquetas
    // y la línea "PRODUCTO ACABADO", que no es un ingrediente.
    public RecetasTenDB Recetas()
    {
        const string sql = @"
            SELECT f.IdNumero, f.Producto, LTRIM(RTRIM(ISNULL(p.Codigo, ''))), LTRIM(RTRIM(ISNULL(p.Descripcion, ''))),
                   ISNULL(f.Seccion, 0), CAST(CASE WHEN f.PlantillaDefecto <> 0 THEN 1 ELSE 0 END AS BIT),
                   CAST(CASE WHEN f.tenBloqueado = 0 AND p.tenBloqueado = 0 THEN 1 ELSE 0 END AS BIT), ISNULL(f.AlmacenEntrada, 0)
            FROM dbo.tblProductosPlantillasFabricacion f
            JOIN dbo.tblProductos p ON p.IdEmpresa = f.IdEmpresa AND p.IdNumero = f.Producto
            WHERE f.IdEmpresa = @empresa;

            SELECT l.IdItemParent, p.IdNumero, LTRIM(RTRIM(ISNULL(p.Codigo, ''))), LTRIM(RTRIM(ISNULL(p.Descripcion, ''))),
                   ISNULL(l.Plantilla, 0)
            FROM dbo.tblProductosPlantillasFabricacionLineas l
            JOIN dbo.tblProductos p ON p.IdEmpresa = l.IdEmpresa AND p.IdNumero = l.Codigo
            WHERE l.IdEmpresa = @empresa AND ISNULL(p.Familia, 0) NOT IN (3, 10, 11, 19)
              AND p.Descripcion NOT LIKE 'ALVEOLO%' AND p.Descripcion NOT LIKE 'ETIQUETA%' AND p.Codigo <> 'PRODUCTO ACABADO'
            ORDER BY l.IdItemParent, l.IdLinea;

            SELECT IdNumero, LTRIM(RTRIM(Codigo))
            FROM dbo.tblSecciones
            WHERE IdEmpresa = @empresa AND tenBloqueado = 0;";

        using var conexion = Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@empresa", EmpresaEurochoc);
        using var lector = comando.ExecuteReader();

        var recetas = new List<RecetaTenDB>();
        while (lector.Read())
            recetas.Add(new RecetaTenDB(Convert.ToInt32(lector[0]), Convert.ToInt32(lector[1]), lector.GetString(2),
                lector.GetString(3), Convert.ToInt32(lector[4]), lector.GetBoolean(5), lector.GetBoolean(6), Convert.ToInt32(lector[7])));

        lector.NextResult();
        var ingredientes = new List<(int Receta, IngredienteTenDB Ingrediente)>();
        while (lector.Read())
            ingredientes.Add((Convert.ToInt32(lector[0]), new IngredienteTenDB(Convert.ToInt32(lector[1]),
                lector.GetString(2), lector.GetString(3), Convert.ToInt32(lector[4]))));

        lector.NextResult();
        var lineas = new List<LineaTenDB>();
        while (lector.Read())
            lineas.Add(new LineaTenDB(Convert.ToInt32(lector[0]), lector.GetString(1)));

        return new RecetasTenDB(recetas, ingredientes.ToLookup(x => x.Receta, x => x.Ingrediente), lineas);
    }

    // Productos sin bloquear de las familias 2 Bombones, 5 Bollería y Galletas, 7 Tabletas y 8 Gominolas y caramelos
    public List<ProductoTerminadoTenDB> ProductosTerminados()
    {
        const string sql = @"
            SELECT LTRIM(RTRIM(pr.Codigo)), LTRIM(RTRIM(ISNULL(pr.Descripcion, ''))), LTRIM(RTRIM(f.Nombre)), pr.FechaAlta,
                   CAST(CASE WHEN co.Producto IS NULL THEN 0 ELSE 1 END AS BIT)
            FROM dbo.tblProductos pr
            JOIN dbo.tblFamilias f ON f.IdEmpresa = pr.IdEmpresa AND f.IdNumero = pr.Familia
            -- Los comprados se sacan una sola vez: preguntarlo producto a producto tardaba varios segundos
            LEFT JOIN (SELECT DISTINCT l.Producto
                       FROM dbo.tblPedidosCompra c
                       JOIN dbo.tblPedidosCompraLineas l ON l.IdEmpresa = c.IdEmpresa AND l.IdItemParent = c.IdNumero
                       WHERE c.IdEmpresa = @empresa AND c.Fecha >= DATEADD(YEAR, -3, CAST(GETDATE() AS DATE))) co
                   ON co.Producto = pr.IdNumero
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
