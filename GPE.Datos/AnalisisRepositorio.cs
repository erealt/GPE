using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Plan de análisis de calidad (tabla ANALISIS)
public class AnalisisRepositorio
{
    private const string Seleccion = @"
            SELECT a.id, a.tipo, a.descripcion, a.lote, a.caducidad, a.analisis_totales, a.parametro,
                   a.parametro_detalle, a.fecha_analisis, a.resultado, u.nombre, a.version, a.proveedor_producto_id,
                   a.producto_codigo, a.informe_id
            FROM ANALISIS a
            JOIN USUARIO u ON u.id = a.creado_por";

    // Todos, los últimos analizados primero (los que no tienen fecha, arriba)
    public List<Analisis> ObtenerTodos() => Leer(Seleccion + @"
            ORDER BY CASE WHEN a.fecha_analisis IS NULL THEN 0 ELSE 1 END, a.fecha_analisis DESC, a.id DESC;");

    // Los de un producto de un proveedor, los últimos primero
    public List<Analisis> ObtenerDeProducto(int proveedorProductoId) => Leer(Seleccion + @"
            WHERE a.proveedor_producto_id = @producto
            ORDER BY a.fecha_analisis DESC, a.id DESC;",
        new SqlParameter("@producto", proveedorProductoId));

    // Los de un producto sin proveedor: por su código y, los apuntados sin producto, por la descripción
    public List<Analisis> ObtenerDeProductoPropio(string codigo, string descripcion) => Leer(Seleccion + @"
            WHERE a.producto_codigo = @codigo
               OR (a.producto_codigo IS NULL AND a.proveedor_producto_id IS NULL AND a.descripcion = @descripcion)
            ORDER BY a.fecha_analisis DESC, a.id DESC;",
        new SqlParameter("@codigo", codigo), new SqlParameter("@descripcion", descripcion));

    private static List<Analisis> Leer(string sql, params SqlParameter[] parametros)
    {
        var lista = new List<Analisis>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddRange(parametros);
        using var lector = comando.ExecuteReader();
        string? Texto(int i) => lector.IsDBNull(i) ? null : lector.GetString(i);
        DateTime? Fecha(int i) => lector.IsDBNull(i) ? null : lector.GetDateTime(i);
        while (lector.Read())
            lista.Add(new Analisis(
                Id: lector.GetInt32(0),
                Tipo: lector.GetString(1),
                Descripcion: lector.GetString(2),
                Lote: Texto(3),
                Caducidad: Fecha(4),
                AnalisisTotales: Texto(5),
                Parametro: Texto(6),
                ParametroDetalle: Texto(7),
                FechaAnalisis: Fecha(8),
                Resultado: Texto(9),
                CreadoPor: lector.GetString(10),
                Version: (byte[])lector[11],
                ProveedorProductoId: lector.IsDBNull(12) ? null : lector.GetInt32(12),
                ProductoCodigo: Texto(13),
                InformeId: lector.IsDBNull(14) ? null : lector.GetInt32(14)));
        return lista;
    }

    // Todos los productos de los proveedores, de cualquier tipo (también los de baja: un análisis antiguo puede ser de uno)
    public List<ProductoAnalizable> ObtenerProductosAnalizables()
    {
        const string sql = @"
            SELECT pp.id, pp.codigo, pp.descripcion, p.nombre, CAST(pp.baja | p.baja AS BIT), pp.tipo_producto
            FROM PROVEEDOR_PRODUCTO pp
            JOIN PROVEEDOR p ON p.id = pp.proveedor_id

            ORDER BY pp.codigo, p.nombre, pp.id;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        using var lector = comando.ExecuteReader();
        var productos = new List<ProductoAnalizable>();
        while (lector.Read())
            productos.Add(new ProductoAnalizable(
                lector.GetInt32(0),
                lector.IsDBNull(1) ? null : lector.GetString(1),
                lector.IsDBNull(2) ? "" : lector.GetString(2),
                lector.GetString(3),
                lector.GetBoolean(4),
                lector.IsDBNull(5) ? null : lector.GetString(5)));
        return productos;
    }

    public int Contar()
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("SELECT COUNT(*) FROM ANALISIS;", conexion);
        return (int)comando.ExecuteScalar();
    }

    private const string Alta = @"
            INSERT INTO ANALISIS (tipo, descripcion, lote, caducidad, analisis_totales, parametro, parametro_detalle,
                fecha_analisis, resultado, proveedor_producto_id, producto_codigo, informe_id, creado_por)
            VALUES (@tipo, @descripcion, @lote, @caducidad, @totales, @parametro, @detalle, @fecha, @resultado,
                @producto, @codigo, @informe, @usuario);
            SELECT CAST(SCOPE_IDENTITY() AS INT);";

    // Uno nuevo; devuelve su id
    public int Insertar(Analisis analisis, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        return Insertar(conexion, null, analisis, usuarioId);
    }

    private static int Insertar(SqlConnection conexion, SqlTransaction? transaccion, Analisis analisis, int usuarioId)
    {
        using var comando = new SqlCommand(Alta, conexion, transaccion);
        Parametros(comando, analisis);
        comando.Parameters.AddWithValue("@informe", (object?)analisis.InformeId ?? DBNull.Value);
        comando.Parameters.AddWithValue("@usuario", usuarioId);
        return (int)comando.ExecuteScalar();
    }

    // ¿Hay análisis de ese informe? (si se borraron todos, se puede volver a importar)
    public bool InformeImportado(string numeroEnsayo)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(@"
            SELECT COUNT(*) FROM ANALISIS a
            JOIN ANALISIS_INFORME i ON i.id = a.informe_id
            WHERE i.numero_ensayo = @numero;", conexion);
        comando.Parameters.AddWithValue("@numero", numeroEnsayo);
        return (int)comando.ExecuteScalar() > 0;
    }

    // El PDF y sus filas, todo o nada. Devuelve el id de la primera fila.
    public int InsertarInforme(string numeroEnsayo, string nombreArchivo, byte[] contenido,
        IReadOnlyList<Analisis> filas, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        int informe;
        using (var comando = new SqlCommand(@"
            INSERT INTO ANALISIS_INFORME (numero_ensayo, nombre_archivo, tamano_bytes, contenido, usuario_id)
            VALUES (@numero, @nombre, @tamano, @contenido, @usuario);
            SELECT CAST(SCOPE_IDENTITY() AS INT);", conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@numero", numeroEnsayo);
            comando.Parameters.AddWithValue("@nombre", nombreArchivo);
            comando.Parameters.AddWithValue("@tamano", contenido.Length);
            comando.Parameters.Add("@contenido", System.Data.SqlDbType.VarBinary, -1).Value = contenido;
            comando.Parameters.AddWithValue("@usuario", usuarioId);
            informe = (int)comando.ExecuteScalar();
        }

        // Del último al primero: la lista enseña arriba lo último apuntado y así salen como en el informe
        int primera = 0;
        foreach (var fila in filas.Reverse())
            primera = Insertar(conexion, transaccion, fila with { InformeId = informe }, usuarioId);
        transaccion.Commit();
        return primera;
    }

    public (string Nombre, byte[] Contenido)? ObtenerInforme(int informeId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(
            "SELECT nombre_archivo, contenido FROM ANALISIS_INFORME WHERE id = @id;", conexion);
        comando.Parameters.AddWithValue("@id", informeId);
        using var lector = comando.ExecuteReader();
        return lector.Read() ? (lector.GetString(0), (byte[])lector[1]) : null;
    }

    // false si otro lo ha cambiado o borrado desde que se leyó (no se guarda nada)
    public bool Actualizar(Analisis analisis)
    {
        const string sql = @"
            UPDATE ANALISIS SET tipo = @tipo, descripcion = @descripcion, lote = @lote, caducidad = @caducidad,
                analisis_totales = @totales, parametro = @parametro, parametro_detalle = @detalle,
                fecha_analisis = @fecha, resultado = @resultado, proveedor_producto_id = @producto,
                producto_codigo = @codigo
            WHERE id = @id AND version = @version;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        Parametros(comando, analisis);
        comando.Parameters.AddWithValue("@id", analisis.Id);
        comando.Parameters.Add("@version", System.Data.SqlDbType.Timestamp).Value = (object?)analisis.Version ?? DBNull.Value;
        return comando.ExecuteNonQuery() > 0;
    }

    // false si otro lo ha cambiado o borrado desde que se leyó (no se borra nada)
    public bool Borrar(Analisis analisis)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("DELETE FROM ANALISIS WHERE id = @id AND version = @version;", conexion);
        comando.Parameters.AddWithValue("@id", analisis.Id);
        comando.Parameters.Add("@version", System.Data.SqlDbType.Timestamp).Value = (object?)analisis.Version ?? DBNull.Value;
        return comando.ExecuteNonQuery() > 0;
    }
    private static void Parametros(SqlCommand comando, Analisis a)
    {
        comando.Parameters.AddWithValue("@tipo", a.Tipo);
        comando.Parameters.AddWithValue("@descripcion", a.Descripcion);
        comando.Parameters.AddWithValue("@lote", (object?)a.Lote ?? DBNull.Value);
        comando.Parameters.Add("@caducidad", System.Data.SqlDbType.Date).Value = (object?)a.Caducidad ?? DBNull.Value;
        comando.Parameters.AddWithValue("@totales", (object?)a.AnalisisTotales ?? DBNull.Value);
        comando.Parameters.AddWithValue("@parametro", (object?)a.Parametro ?? DBNull.Value);
        comando.Parameters.AddWithValue("@detalle", (object?)a.ParametroDetalle ?? DBNull.Value);
        comando.Parameters.Add("@fecha", System.Data.SqlDbType.Date).Value = (object?)a.FechaAnalisis ?? DBNull.Value;
        comando.Parameters.AddWithValue("@resultado", (object?)a.Resultado ?? DBNull.Value);
        comando.Parameters.Add("@producto", System.Data.SqlDbType.Int).Value = (object?)a.ProveedorProductoId ?? DBNull.Value;
        comando.Parameters.AddWithValue("@codigo", (object?)a.ProductoCodigo ?? DBNull.Value);
    }
}
