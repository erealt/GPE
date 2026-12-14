using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Hoja SERVICIOS del Excel CP-RG05 (BaseDatos/servicios.sql): tres listas. Id 0 = nuevo, sin guardar.
public record EmpresaServicio(int Id, string Proveedor, string? Funcion, bool? AccedePlanta, bool? Compromete,
    bool? Quimicos, bool? Habitual, string? Incidencias, DateTime? Revision, bool Baja, byte[]? Version);

public record ProductoLimpieza(int Id, string? Proveedor, string Producto, short? FichaTecnica, string? FichaSeguridad,
    byte? Impacto, byte? Estatus, byte? Incidencias, DateTime? Revision, bool Baja, byte[]? Version);

public record Transporte(int Id, string Agencia, byte? Estatus, byte? Impacto, byte? Reclamaciones, string? Medidas,
    DateTime? Revision, bool Baja, byte[]? Version);

// Hoja REVISIONES (BaseDatos/revisiones_proveedores.sql)
public record RevisionProveedores(int Id, int Numero, DateTime Fecha, string Modificacion, byte[]? Version);

public class ServiciosRepositorio
{
    public List<EmpresaServicio> Empresas() => Leer(
        @"SELECT id, proveedor, funcion, accede_planta, compromete, quimicos, habitual, incidencias, revision, baja, version
          FROM SERVICIO ORDER BY proveedor;",
        l => new EmpresaServicio(l.GetInt32(0), l.GetString(1), Texto(l, 2), Si(l, 3), Si(l, 4), Si(l, 5), Si(l, 6),
            Texto(l, 7), Fecha(l, 8), l.GetBoolean(9), (byte[])l[10]));

    public List<ProductoLimpieza> Productos() => Leer(
        @"SELECT id, proveedor, producto, ficha_tecnica, ficha_seguridad, impacto, estatus, incidencias, revision, baja, version
          FROM PRODUCTO_LIMPIEZA ORDER BY producto;",
        l => new ProductoLimpieza(l.GetInt32(0), Texto(l, 1), l.GetString(2), l.IsDBNull(3) ? null : l.GetInt16(3),
            Texto(l, 4), Nota(l, 5), Nota(l, 6), Nota(l, 7), Fecha(l, 8), l.GetBoolean(9), (byte[])l[10]));

    public List<Transporte> Transportes() => Leer(
        @"SELECT id, agencia, estatus, impacto, reclamaciones, medidas, revision, baja, version
          FROM TRANSPORTE ORDER BY agencia;",
        l => new Transporte(l.GetInt32(0), l.GetString(1), Nota(l, 2), Nota(l, 3), Nota(l, 4), Texto(l, 5),
            Fecha(l, 6), l.GetBoolean(7), (byte[])l[8]));

    public List<RevisionProveedores> Revisiones() => Leer(
        "SELECT id, numero, fecha, modificacion, version FROM PROVEEDOR_REVISION ORDER BY numero DESC;",
        l => new RevisionProveedores(l.GetInt32(0), l.GetInt32(1), l.GetDateTime(2), l.GetString(3), (byte[])l[4]));

    public bool Guardar(RevisionProveedores x) => Guardar("PROVEEDOR_REVISION", x.Id, x.Version,
        ("numero", x.Numero), ("fecha", x.Fecha), ("modificacion", x.Modificacion));

    // Guardar: nuevo si el id es 0. false si otro lo ha cambiado desde que se leyó (no se guarda nada).
    public bool Guardar(EmpresaServicio x) => Guardar("SERVICIO", x.Id, x.Version,
        ("proveedor", x.Proveedor), ("funcion", x.Funcion), ("accede_planta", x.AccedePlanta),
        ("compromete", x.Compromete), ("quimicos", x.Quimicos), ("habitual", x.Habitual),
        ("incidencias", x.Incidencias), ("revision", x.Revision), ("baja", x.Baja));

    public bool Guardar(ProductoLimpieza x) => Guardar("PRODUCTO_LIMPIEZA", x.Id, x.Version,
        ("proveedor", x.Proveedor), ("producto", x.Producto), ("ficha_tecnica", x.FichaTecnica),
        ("ficha_seguridad", x.FichaSeguridad), ("impacto", x.Impacto), ("estatus", x.Estatus),
        ("incidencias", x.Incidencias), ("revision", x.Revision), ("baja", x.Baja));

    public bool Guardar(Transporte x) => Guardar("TRANSPORTE", x.Id, x.Version,
        ("agencia", x.Agencia), ("estatus", x.Estatus), ("impacto", x.Impacto), ("reclamaciones", x.Reclamaciones),
        ("medidas", x.Medidas), ("revision", x.Revision), ("baja", x.Baja));

    // La tabla y las columnas son siempre las de arriba, nunca texto escrito por nadie
    private static bool Guardar(string tabla, int id, byte[]? version, params (string Columna, object? Valor)[] datos)
    {
        string sql = id == 0
            ? $"INSERT INTO {tabla} ({string.Join(", ", datos.Select(d => d.Columna))}) "
              + $"VALUES ({string.Join(", ", datos.Select(d => "@" + d.Columna))});"
            : $"UPDATE {tabla} SET {string.Join(", ", datos.Select(d => $"{d.Columna} = @{d.Columna}"))} "
              + "WHERE id = @id AND version = @version;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        foreach (var (columna, valor) in datos)
            comando.Parameters.AddWithValue("@" + columna, valor ?? DBNull.Value);
        if (id != 0)
        {
            comando.Parameters.AddWithValue("@id", id);
            comando.Parameters.Add("@version", System.Data.SqlDbType.Timestamp).Value = version!;
        }
        // Los triggers de historial también cuentan filas: con 0 no se ha tocado nada
        return comando.ExecuteNonQuery() > 0;
    }

    private static List<T> Leer<T>(string sql, Func<SqlDataReader, T> fila)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        using var lector = comando.ExecuteReader();
        var lista = new List<T>();
        while (lector.Read())
            lista.Add(fila(lector));
        return lista;
    }

    private static string? Texto(SqlDataReader l, int i) => l.IsDBNull(i) ? null : l.GetString(i);
    private static DateTime? Fecha(SqlDataReader l, int i) => l.IsDBNull(i) ? null : l.GetDateTime(i);
    private static bool? Si(SqlDataReader l, int i) => l.IsDBNull(i) ? null : l.GetBoolean(i);
    private static byte? Nota(SqlDataReader l, int i) => l.IsDBNull(i) ? null : l.GetByte(i);
}
