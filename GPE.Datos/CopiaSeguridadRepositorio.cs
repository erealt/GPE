using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Copia de seguridad de la base de datos (tarea semanal del servidor)
public class CopiaSeguridadRepositorio
{
    // Hace una copia completa (.bak) en la carpeta de copias de SQL Server, la única en la que SQL Server
    // seguro que puede escribir, y devuelve dónde la ha dejado. COPY_ONLY: no cambia las copias que haga otro.
    public string HacerCopia(string prefijo)
    {
        using var conexion = Conexion.Abrir();

        string LeerTexto(string sql)
        {
            using var comando = new SqlCommand(sql, conexion);
            return (string)comando.ExecuteScalar()!;
        }

        string baseDatos = LeerTexto("SELECT DB_NAME();");
        string carpeta = LeerTexto("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400));");
        string ruta = Path.Combine(carpeta, $"{prefijo}{DateTime.Now:yyyy-MM-dd}.bak");

        using var copia = new SqlCommand(
            $"BACKUP DATABASE [{baseDatos.Replace("]", "]]")}] TO DISK = @ruta WITH COPY_ONLY, INIT, CHECKSUM;", conexion);
        copia.Parameters.AddWithValue("@ruta", ruta);
        copia.CommandTimeout = 0;
        copia.ExecuteNonQuery();

        return ruta;
    }
}
