using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Cola de avisos por correo (tabla AVISO_CORREO)
public class AvisoRepositorio
{
    // Tras este número de fallos un aviso se deja de reintentar
    public const int MaximoIntentos = 5;

    // Un aviso por usuario con el rol de la fase en la fábrica de la devolución, dentro de la transacción del cambio.
    public static void Apuntar(SqlConnection conexion, SqlTransaction transaccion,
        int devolucionId, string tipo, int faseResponsable)
    {
        const string sql = @"
            INSERT INTO AVISO_CORREO (devolucion_id, tipo, destinatario)
            SELECT DISTINCT d.id, @tipo, u.email
            FROM DEVOLUCION d
            JOIN ESTADO_DEVOLUCION e ON e.fase = @fase
            JOIN USUARIO_ROL ur ON ur.rol_id = e.rol_responsable_id AND ur.fabrica_id = d.fabrica_id
            JOIN USUARIO u ON u.id = ur.usuario_id
            WHERE d.id = @devolucion
              AND u.activo = 1 AND u.email LIKE N'%@%';";

        using var comando = new SqlCommand(sql, conexion, transaccion);
        comando.Parameters.AddWithValue("@devolucion", devolucionId);
        comando.Parameters.AddWithValue("@tipo", tipo);
        comando.Parameters.AddWithValue("@fase", faseResponsable);
        comando.ExecuteNonQuery();
    }

    // Reserva los pendientes unos minutos para que otro equipo no los envíe a la vez.
    public List<AvisoPendiente> ReservarPendientes()
    {
        const string sql = @"
            UPDATE AVISO_CORREO
            SET bloqueado_hasta = DATEADD(MINUTE, 5, SYSDATETIME())
            OUTPUT inserted.id
            WHERE enviado_en IS NULL
              AND intentos < @maximo
              AND (bloqueado_hasta IS NULL OR bloqueado_hasta < SYSDATETIME());";

        const string sqlDatos = @"
            SELECT a.id, a.tipo, a.destinatario, d.numero, c.nombre, c.codigo,
                   d.motivo, d.fecha_solicitud, d.observaciones,
                   t.nombre, r.fecha_recogida, r.direccion,
                   (SELECT ISNULL(SUM(rl.cantidad), 0) FROM REVISION_LINEA rl WHERE rl.devolucion_id = d.id AND rl.apto = 1),
                   (SELECT ISNULL(SUM(rl.cantidad), 0) FROM REVISION_LINEA rl WHERE rl.devolucion_id = d.id AND rl.apto = 0),
                   d.resultado_abono, d.numero_abono, d.importe_abono, d.observaciones_abono
            FROM AVISO_CORREO a
            JOIN DEVOLUCION d ON d.id = a.devolucion_id
            JOIN CLIENTE c ON c.id = d.cliente_id
            LEFT JOIN RECOGIDA r ON r.devolucion_id = d.id
            LEFT JOIN TRANSPORTISTA t ON t.id = r.transportista_id
            WHERE a.id IN (SELECT value FROM STRING_SPLIT(@ids, ','))
            ORDER BY a.id;";

        using var conexion = Conexion.Abrir();

        var ids = new List<int>();
        using (var reserva = new SqlCommand(sql, conexion))
        {
            reserva.Parameters.AddWithValue("@maximo", MaximoIntentos);
            using var lector = reserva.ExecuteReader();
            while (lector.Read())
                ids.Add(lector.GetInt32(0));
        }
        if (ids.Count == 0) return new List<AvisoPendiente>();

        var avisos = new List<AvisoPendiente>();
        using var comando = new SqlCommand(sqlDatos, conexion);
        comando.Parameters.AddWithValue("@ids", string.Join(",", ids));

        using var datos = comando.ExecuteReader();
        while (datos.Read())
        {
            avisos.Add(new AvisoPendiente(
                Id: datos.GetInt32(0),
                Tipo: datos.GetString(1),
                Destinatario: datos.GetString(2),
                NumeroDevolucion: datos.GetString(3),
                Cliente: datos.GetString(4),
                CodigoCliente: datos.GetString(5),
                Motivo: datos.GetString(6),
                FechaSolicitud: datos.GetDateTime(7),
                Observaciones: datos.IsDBNull(8) ? null : datos.GetString(8),
                Transportista: datos.IsDBNull(9) ? null : datos.GetString(9),
                FechaRecogidaPrevista: datos.IsDBNull(10) ? null : datos.GetDateTime(10),
                DireccionRecogida: datos.IsDBNull(11) ? null : datos.GetString(11),
                UnidadesAptas: datos.GetInt32(12),
                UnidadesNoAptas: datos.GetInt32(13),
                ResultadoAbono: datos.IsDBNull(14) ? null : datos.GetString(14),
                NumeroAbono: datos.IsDBNull(15) ? null : datos.GetString(15),
                ImporteAbono: datos.IsDBNull(16) ? null : datos.GetDecimal(16),
                ObservacionesAbono: datos.IsDBNull(17) ? null : datos.GetString(17)));
        }
        return avisos;
    }

    // Devoluciones paradas en la fase, por cada usuario con el rol del paso siguiente.
    // Se salta a quien ya recibió hoy ese resumen.
    public List<DevolucionPendiente> ObtenerPendientes(int faseActual, string tipoResumen)
    {
        const string sql = @"
            SELECT u.email, d.numero, c.nombre, c.codigo, d.fecha_solicitud, d.fecha_llegada,
                   t.nombre, r.fecha_recogida, r.creada_en
            FROM DEVOLUCION d
            JOIN ESTADO_DEVOLUCION e ON e.id = d.estado_id AND e.fase = @faseActual
            JOIN ESTADO_DEVOLUCION siguiente ON siguiente.fase = @faseSiguiente
            JOIN USUARIO_ROL ur ON ur.rol_id = siguiente.rol_responsable_id AND ur.fabrica_id = d.fabrica_id
            JOIN USUARIO u ON u.id = ur.usuario_id
            JOIN CLIENTE c ON c.id = d.cliente_id
            LEFT JOIN RECOGIDA r ON r.devolucion_id = d.id
            LEFT JOIN TRANSPORTISTA t ON t.id = r.transportista_id
            WHERE u.activo = 1 AND u.email LIKE N'%@%'
              AND NOT EXISTS (
                SELECT 1 FROM AVISO_RESUMEN ar
                WHERE ar.fecha = CAST(SYSDATETIME() AS DATE) AND ar.tipo = @tipo AND ar.destinatario = u.email)
            ORDER BY u.email, ISNULL(d.fecha_llegada, d.fecha_solicitud), d.id;";

        var pendientes = new List<DevolucionPendiente>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@faseActual", faseActual);
        comando.Parameters.AddWithValue("@faseSiguiente", faseActual + 1);
        comando.Parameters.AddWithValue("@tipo", tipoResumen);

        using var lector = comando.ExecuteReader();
        while (lector.Read())
        {
            pendientes.Add(new DevolucionPendiente(
                Destinatario: lector.GetString(0),
                Numero: lector.GetString(1),
                Cliente: lector.GetString(2),
                CodigoCliente: lector.GetString(3),
                FechaSolicitud: lector.GetDateTime(4),
                FechaLlegada: lector.IsDBNull(5) ? null : lector.GetDateTime(5),
                Transportista: lector.IsDBNull(6) ? null : lector.GetString(6),
                FechaRecogidaPrevista: lector.IsDBNull(7) ? null : lector.GetDateTime(7),
                RecogidaGestionadaEn: lector.IsDBNull(8) ? null : lector.GetDateTime(8)));
        }
        return pendientes;
    }

    // Para no mandar el mismo resumen dos veces el mismo día
    public void MarcarResumenEnviado(string tipo, string destinatario)
    {
        const string sql = @"
            INSERT INTO AVISO_RESUMEN (fecha, tipo, destinatario)
            VALUES (CAST(SYSDATETIME() AS DATE), @tipo, @destinatario);";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@tipo", tipo);
        comando.Parameters.AddWithValue("@destinatario", destinatario);
        comando.ExecuteNonQuery();
    }

    public void MarcarEnviado(int avisoId)
    {
        const string sql = @"
            UPDATE AVISO_CORREO
            SET enviado_en = SYSDATETIME(), intentos = intentos + 1,
                ultimo_error = NULL, bloqueado_hasta = NULL
            WHERE id = @aviso;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@aviso", avisoId);
        comando.ExecuteNonQuery();
    }

    // Se libera para que se reintente la próxima vez
    public void MarcarFallo(int avisoId, string error)
    {
        const string sql = @"
            UPDATE AVISO_CORREO
            SET intentos = intentos + 1, ultimo_error = @error, bloqueado_hasta = NULL
            WHERE id = @aviso;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@aviso", avisoId);
        comando.Parameters.AddWithValue("@error", error.Length > 1000 ? error[..1000] : error);
        comando.ExecuteNonQuery();
    }
}
