using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Lo que hace falta para comprobar el login del escritorio
public record UsuarioLogin(Usuario Usuario, string? Clave, bool Activo);

// Un usuario en la pantalla Usuarios (Id 0 si es nuevo). Login es el nombre con el que entra.
public record UsuarioFicha(int Id, string Nombre, string Login, string Email, bool Activo, List<string> Roles)
{
    public bool EsAdmin => Usuario.EsLoginAdmin(Login);

    // Las que no ve aunque sus roles se las den (ver Pantallas)
    public List<string> PantallasOcultas { get; init; } = new();
}

public class UsuarioRepositorio
{
    // USUARIO.email es obligatorio y no se puede repetir: a quien no tiene correo se le guarda este
    // texto con su usuario. No lleva @, así que los avisos se lo saltan.
    private const string SinCorreo = "sin correo: ";

    // El usuario con ese nombre de usuario (sin distinguir mayúsculas), o null si no existe
    public UsuarioLogin? ObtenerPorUsuario(string usuario)
    {
        const string sql = "SELECT id, nombre, clave, activo, usuario FROM USUARIO WHERE usuario = @usuario;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@usuario", usuario);

        using var lector = comando.ExecuteReader();
        if (!lector.Read()) return null;

        return new UsuarioLogin(
            new Usuario(lector.GetInt32(0), lector.GetString(1), Usuario.EsLoginAdmin(lector.GetString(4))),
            lector.IsDBNull(2) ? null : lector.GetString(2),
            lector.GetBoolean(3));
    }

    // Todos, también los dados de baja
    public List<UsuarioFicha> ObtenerTodos() => Leer(null);

    public UsuarioFicha? Obtener(int id) => Leer(id).FirstOrDefault();

    private static List<UsuarioFicha> Leer(int? id)
    {
        const string sql = @"
            SELECT u.id, u.nombre, u.usuario, u.email, u.activo, r.nombre
            FROM USUARIO u
            LEFT JOIN USUARIO_ROL ur ON ur.usuario_id = u.id
            LEFT JOIN ROL r ON r.id = ur.rol_id
            WHERE @id IS NULL OR u.id = @id
            ORDER BY u.activo DESC, u.nombre, u.id, r.nombre;";

        var usuarios = new List<UsuarioFicha>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.Add("@id", System.Data.SqlDbType.Int).Value = (object?)id ?? DBNull.Value;

        using var lector = comando.ExecuteReader();
        while (lector.Read())
        {
            // Una fila por rol: las del mismo usuario vienen seguidas
            if (usuarios.Count == 0 || usuarios[^1].Id != lector.GetInt32(0))
            {
                string email = lector.GetString(3);
                usuarios.Add(new UsuarioFicha(
                    lector.GetInt32(0),
                    lector.GetString(1),
                    lector.IsDBNull(2) ? "" : lector.GetString(2),
                    email.StartsWith(SinCorreo, StringComparison.Ordinal) ? "" : email,
                    lector.GetBoolean(4),
                    new List<string>()));
            }
            if (!lector.IsDBNull(5) && !usuarios[^1].Roles.Contains(lector.GetString(5)))
                usuarios[^1].Roles.Add(lector.GetString(5));
        }
        lector.Close();

        foreach (var usuario in usuarios)
            usuario.PantallasOcultas.AddRange(LeerOcultas(conexion, usuario.Id));
        return usuarios;
    }

    public List<string> ObtenerPantallasOcultas(int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        return LeerOcultas(conexion, usuarioId);
    }

    // Sin la tabla todavía (base de datos sin actualizar) no hay ninguna quitada: se puede seguir entrando
    private static List<string> LeerOcultas(SqlConnection conexion, int usuarioId)
    {
        const string sql = @"
            IF OBJECT_ID('USUARIO_PANTALLA_OCULTA') IS NOT NULL
                SELECT pantalla FROM USUARIO_PANTALLA_OCULTA WHERE usuario_id = @id;";

        var pantallas = new List<string>();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@id", usuarioId);
        using var lector = comando.ExecuteReader();
        while (lector.HasRows && lector.Read())
            pantallas.Add(lector.GetString(0));
        return pantallas;
    }

    // Los permisos que se pueden dar (tabla ROL)
    public List<string> ObtenerRolesPosibles()
    {
        var roles = new List<string>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("SELECT nombre FROM ROL ORDER BY nombre;", conexion);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            roles.Add(lector.GetString(0));
        return roles;
    }

    // Crea el usuario (Id 0) o lo cambia, con sus roles. clave ya cifrada; null: se queda la que tiene.
    // No toca activo: eso es CambiarActivo.
    public void Guardar(UsuarioFicha usuario, string? clave)
    {
        const string sqlNuevo = @"
            INSERT INTO USUARIO (nombre, email, usuario, clave) VALUES (@nombre, @email, @usuario, @clave);
            SELECT CAST(SCOPE_IDENTITY() AS INT);";

        const string sqlCambiar = @"
            UPDATE USUARIO
            SET nombre = @nombre, email = @email, usuario = @usuario, clave = ISNULL(@clave, clave)
            WHERE id = @id;
            SELECT @id;";

        // De momento hay una sola fábrica
        const string sqlPonerRol = @"
            INSERT INTO USUARIO_ROL (usuario_id, rol_id, fabrica_id)
            SELECT @id, r.id, (SELECT MIN(id) FROM FABRICA) FROM ROL r WHERE r.nombre = @rol;";

        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        int id;
        using (var comando = new SqlCommand(usuario.Id == 0 ? sqlNuevo : sqlCambiar, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@id", usuario.Id);
            comando.Parameters.AddWithValue("@nombre", usuario.Nombre);
            comando.Parameters.AddWithValue("@email", usuario.Email == "" ? SinCorreo + usuario.Login : usuario.Email);
            comando.Parameters.AddWithValue("@usuario", usuario.Login);
            comando.Parameters.Add("@clave", System.Data.SqlDbType.NVarChar, 200).Value = (object?)clave ?? DBNull.Value;
            id = (int)comando.ExecuteScalar()!;
        }

        using (var comando = new SqlCommand("DELETE FROM USUARIO_ROL WHERE usuario_id = @id;", conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@id", id);
            comando.ExecuteNonQuery();
        }
        foreach (string rol in usuario.Roles)
        {
            using var comando = new SqlCommand(sqlPonerRol, conexion, transaccion);
            comando.Parameters.AddWithValue("@id", id);
            comando.Parameters.AddWithValue("@rol", rol);
            comando.ExecuteNonQuery();
        }

        const string sqlQuitarOcultas = @"
            IF OBJECT_ID('USUARIO_PANTALLA_OCULTA') IS NOT NULL
                DELETE FROM USUARIO_PANTALLA_OCULTA WHERE usuario_id = @id;";
        using (var comando = new SqlCommand(sqlQuitarOcultas, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@id", id);
            comando.ExecuteNonQuery();
        }
        foreach (string pantalla in usuario.PantallasOcultas)
        {
            using var comando = new SqlCommand(
                "INSERT INTO USUARIO_PANTALLA_OCULTA (usuario_id, pantalla) VALUES (@id, @pantalla);", conexion, transaccion);
            comando.Parameters.AddWithValue("@id", id);
            comando.Parameters.AddWithValue("@pantalla", pantalla);
            comando.ExecuteNonQuery();
        }

        transaccion.Commit();
    }

    // Dar de baja no borra: su nombre sigue en todo lo que hizo
    public void CambiarActivo(int id, bool activo)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("UPDATE USUARIO SET activo = @activo WHERE id = @id;", conexion);
        comando.Parameters.AddWithValue("@id", id);
        comando.Parameters.AddWithValue("@activo", activo);
        comando.ExecuteNonQuery();
    }
}
