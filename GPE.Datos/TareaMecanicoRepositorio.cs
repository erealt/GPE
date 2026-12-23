using Microsoft.Data.SqlClient;
using System.Data;

namespace GPE.Datos;

// Tareas de los mecánicos (MEC_TAREA): las del escritorio y las de la web
public class TareaMecanicoRepositorio
{
    private const string Select = @"
        SELECT t.id, t.tarea, t.descripcion, t.maquina, t.fecha_limite, c.nombre, t.creada_en,
               t.hecha_por, t.hecha_en, t.comentario, r.nombre, t.revisada_en, t.motivo_devolucion, t.version
        FROM MEC_TAREA t
        JOIN USUARIO c ON c.id = t.creada_por
        LEFT JOIN USUARIO r ON r.id = t.revisada_por";

    // Primero las que hay que revisar, luego las pendientes por fecha límite y al final las hechas
    public List<TareaMecanico> ObtenerTodas() => Leer(Select + @"
        ORDER BY CASE WHEN t.revisada_en IS NOT NULL THEN 2 WHEN t.hecha_en IS NOT NULL THEN 0 ELSE 1 END,
                 t.revisada_en DESC,
                 CASE WHEN t.fecha_limite IS NULL THEN 1 ELSE 0 END, t.fecha_limite, t.id;");

    public List<TareaMecanico> ObtenerPendientes() => Leer(Select + @"
        WHERE t.hecha_en IS NULL
        ORDER BY CASE WHEN t.fecha_limite IS NULL THEN 1 ELSE 0 END, t.fecha_limite, t.id;");

    public List<TareaMecanico> ObtenerHechas(int dias) => Leer(Select + @"
        WHERE t.hecha_en >= DATEADD(DAY, -@dias, CAST(GETDATE() AS DATE))
        ORDER BY t.hecha_en DESC, t.id DESC;", ("@dias", dias));

    public List<TareaMecanico> ObtenerPorRevisar() => Leer(Select + @"
        WHERE t.hecha_en IS NOT NULL AND t.revisada_en IS NULL
        ORDER BY t.hecha_en, t.id;");

    public TareaMecanico? Obtener(int id) => Leer(Select + " WHERE t.id = @id;", ("@id", id)).FirstOrDefault();

    // Máquinas para elegir: las de la rutina y los autocontroles, y las que ya se hayan escrito en otras tareas
    public List<string> ObtenerMaquinas() => Nombres(@"
        SELECT nombre FROM RUTINA_SECCION WHERE activo = 1 AND planta IN ('BAJA', 'SUPERIOR')
        UNION SELECT maquina FROM MEC_TAREA WHERE maquina IS NOT NULL
        ORDER BY 1;");

    // Los mecánicos que ya han puesto su nombre, para elegirlo sin escribirlo otra vez
    public List<string> ObtenerMecanicos() => Nombres(@"
        SELECT hecha_por FROM MEC_TAREA WHERE hecha_por IS NOT NULL
        GROUP BY hecha_por ORDER BY MAX(hecha_en) DESC;");

    public void Crear(DatosTarea datos, int usuarioId) => Ejecutar(@"
        INSERT INTO MEC_TAREA (tarea, descripcion, maquina, fecha_limite, creada_por)
        VALUES (@tarea, @descripcion, @maquina, @fecha, @usuario);", null, datos, ("@usuario", usuarioId));

    // Estos devuelven false si otro la ha cambiado desde que se leyó (version)
    public bool Cambiar(int id, byte[] version, DatosTarea datos) => Ejecutar(@"
        UPDATE MEC_TAREA SET tarea = @tarea, descripcion = @descripcion, maquina = @maquina, fecha_limite = @fecha
        WHERE id = @id AND version = @version;", (id, version), datos) == 1;

    public bool Borrar(int id, byte[] version) =>
        Ejecutar("DELETE FROM MEC_TAREA WHERE id = @id AND version = @version;", (id, version), null) == 1;

    public bool Revisar(int id, byte[] version, int usuarioId) => Ejecutar(@"
        UPDATE MEC_TAREA SET revisada_por = @usuario, revisada_en = SYSDATETIME()
        WHERE id = @id AND version = @version AND hecha_en IS NOT NULL AND revisada_en IS NULL;",
        (id, version), null, ("@usuario", usuarioId)) == 1;

    // No estaba bien hecha: vuelve a pendiente con el motivo
    public bool Devolver(int id, byte[] version, string motivo) => Ejecutar(@"
        UPDATE MEC_TAREA SET hecha_por = NULL, hecha_en = NULL, comentario = NULL, revisada_por = NULL,
                             revisada_en = NULL, motivo_devolucion = @motivo
        WHERE id = @id AND version = @version AND hecha_en IS NOT NULL;",
        (id, version), null, ("@motivo", motivo)) == 1;

    public bool MarcarHecha(int id, byte[] version, string mecanico, string? comentario) => Ejecutar(@"
        UPDATE MEC_TAREA SET hecha_por = @mecanico, hecha_en = SYSDATETIME(), comentario = @comentario
        WHERE id = @id AND version = @version AND hecha_en IS NULL;",
        (id, version), null, ("@mecanico", mecanico), ("@comentario", (object?)comentario ?? DBNull.Value)) == 1;

    private static List<TareaMecanico> Leer(string sql, params (string Nombre, object Valor)[] parametros)
    {
        var tareas = new List<TareaMecanico>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        foreach (var (nombre, valor) in parametros)
            comando.Parameters.AddWithValue(nombre, valor);
        using var lector = comando.ExecuteReader();
        string? Texto(int i) => lector.IsDBNull(i) ? null : lector.GetString(i);
        DateTime? Fecha(int i) => lector.IsDBNull(i) ? null : lector.GetDateTime(i);
        while (lector.Read())
            tareas.Add(new TareaMecanico(
                lector.GetInt32(0), lector.GetString(1), Texto(2), Texto(3), Fecha(4), lector.GetString(5),
                lector.GetDateTime(6), Texto(7), Fecha(8), Texto(9), Texto(10), Fecha(11), Texto(12),
                (byte[])lector[13]));
        return tareas;
    }

    private static List<string> Nombres(string sql)
    {
        var nombres = new List<string>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            nombres.Add(lector.GetString(0));
        return nombres;
    }

    private static int Ejecutar(string sql, (int Id, byte[] Version)? fila, DatosTarea? datos,
        params (string Nombre, object Valor)[] parametros)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        if (fila is var (id, version))
        {
            comando.Parameters.AddWithValue("@id", id);
            comando.Parameters.Add("@version", SqlDbType.Binary, 8).Value = version;
        }
        if (datos != null)
        {
            comando.Parameters.AddWithValue("@tarea", datos.Tarea);
            comando.Parameters.AddWithValue("@descripcion", (object?)datos.Descripcion ?? DBNull.Value);
            comando.Parameters.AddWithValue("@maquina", (object?)datos.Maquina ?? DBNull.Value);
            comando.Parameters.Add("@fecha", SqlDbType.Date).Value = (object?)datos.FechaLimite ?? DBNull.Value;
        }
        foreach (var (nombre, valor) in parametros)
            comando.Parameters.AddWithValue(nombre, valor);
        return comando.ExecuteNonQuery() > 0 ? 1 : 0;
    }
}

// Lo que se rellena al poner una tarea
public record DatosTarea(string Tarea, string? Descripcion, string? Maquina, DateTime? FechaLimite);

public record TareaMecanico(
    int Id,
    string Tarea,
    string? Descripcion,
    string? Maquina,
    DateTime? FechaLimite,
    string CreadaPor,
    DateTime CreadaEn,
    string? HechaPor,
    DateTime? HechaEn,
    string? Comentario,
    string? RevisadaPor,
    DateTime? RevisadaEn,
    string? MotivoDevolucion,
    byte[] Version)
{
    public bool Pendiente => HechaEn == null;
    public bool PorRevisar => HechaEn != null && RevisadaEn == null;
    public bool Revisada => RevisadaEn != null;
    public bool FueraDePlazo => Pendiente && FechaLimite < DateTime.Today;
}
