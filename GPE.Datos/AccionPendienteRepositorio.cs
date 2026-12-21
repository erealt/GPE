using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Pantalla "Acciones pendientes" del escritorio: las acciones sin hacer de todos los responsables
public class AccionPendienteRepositorio
{

    private const string Pendientes = @"
        WHERE a.hecha = 0
          AND a.clase IN (N'INMEDIATA', N'CORRECTORA')
          AND n.fecha_fin IS NULL";

    public List<AccionPendiente> ObtenerTodas()
    {
        // Quién puso la acción sale del historial; si no consta, quién creó el registro
        string sql = $@"
            SELECT a.id, n.numero, n.tipo_registro, n.problema, a.clase, a.accion, a.fecha, a.prioridad,
                   a.responsable, n.id, n.fecha_detectado, u.nombre
            FROM NC_ACCION a
            JOIN NO_CONFORMIDAD n ON n.id = a.no_conformidad_id
            LEFT JOIN HISTORIAL_CAMBIOS h ON h.tabla_afectada = 'NC_ACCION' AND h.accion = 'INSERT' AND h.registro_id = a.id
            JOIN USUARIO u ON u.id = ISNULL(h.usuario_id, n.creado_por)
            {Pendientes}
            ORDER BY CASE a.prioridad WHEN N'Muy alta' THEN 1 WHEN N'Alta' THEN 2 WHEN N'Media-alta' THEN 3
                         WHEN N'Media-baja' THEN 4 WHEN N'Baja' THEN 5 WHEN N'Muy baja' THEN 6 ELSE 7 END,
                     CASE WHEN a.fecha IS NULL THEN 1 ELSE 0 END, a.fecha, a.id;";

        var acciones = new List<AccionPendiente>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            acciones.Add(new AccionPendiente(
                Id: lector.GetInt32(0),
                NumeroNc: lector.IsDBNull(1) ? null : lector.GetString(1),
                TipoRegistro: lector.GetString(2),
                Problema: lector.GetString(3),
                Clase: lector.GetString(4),
                Accion: lector.GetString(5),
                Fecha: lector.IsDBNull(6) ? null : lector.GetDateTime(6),
                Prioridad: lector.IsDBNull(7) ? null : lector.GetString(7),
                Responsable: lector.IsDBNull(8) ? null : lector.GetString(8),
                NoConformidadId: lector.GetInt32(9),
                FechaDetectado: lector.GetDateTime(10),
                CreadaPor: lector.GetString(11)));
        return acciones;
    }

    // Pone ese responsable a las acciones que sigan pendientes; devuelve cuántas ha cambiado.
    // Como al marcarlas hechas desde la web, cambia la versión de sus registros: si alguien tiene la
    // ficha abierta, al guardar se le avisa de que ha cambiado en vez de volver a poner el responsable de antes.
    public int CambiarResponsable(IEnumerable<int> accionIds, string responsable) =>
        Cambiar("responsable", accionIds, responsable, -1);

    
    // Al poner prioridad, la fecha pasa a ser su plazo contado desde hoy; al quitarla, la fecha se queda
    public int CambiarPrioridad(IEnumerable<int> accionIds, string? prioridad) =>
        Cambiar("prioridad", accionIds, prioridad, 20, PrioridadAccion.Plazo(prioridad, DateTime.Today));


    public int CambiarAccion(int accionId, string accion) =>
        Cambiar("accion", new[] { accionId }, accion, -1);


    private static int Cambiar(string columna, IEnumerable<int> accionIds, string? valor, int largo, DateTime? fecha = null)
    {
        string sql = $@"
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;

            DECLARE @cambiadas TABLE (accion_id INT, no_conformidad_id INT);

            UPDATE a SET {columna} = @valor, fecha = ISNULL(@fecha, a.fecha)
            OUTPUT inserted.id, inserted.no_conformidad_id INTO @cambiadas
            FROM NC_ACCION a
            JOIN NO_CONFORMIDAD n ON n.id = a.no_conformidad_id
            {Pendientes}
              AND a.id IN (SELECT CAST(value AS INT) FROM STRING_SPLIT(@ids, ','))
              AND ISNULL(a.{columna}, N'') <> ISNULL(@valor, N'');

            -- problema = problema no cambia ningún dato (el historial no apunta nada), solo la versión
            UPDATE NO_CONFORMIDAD SET problema = problema
            WHERE id IN (SELECT no_conformidad_id FROM @cambiadas);

            COMMIT;
            SELECT COUNT(*) FROM @cambiadas;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@ids", string.Join(",", accionIds));
        comando.Parameters.Add("@valor", System.Data.SqlDbType.NVarChar, largo).Value = (object?)valor ?? DBNull.Value;
        comando.Parameters.Add("@fecha", System.Data.SqlDbType.Date).Value = (object?)fecha ?? DBNull.Value;
        return (int)comando.ExecuteScalar();
    }
}

public record AccionPendiente(
    int Id,
    string? NumeroNc,
    string TipoRegistro,
    string Problema,
    string Clase,
    string Accion,
    DateTime? Fecha,
    string? Prioridad,
    string? Responsable,
    int NoConformidadId,
    DateTime FechaDetectado,
    string CreadaPor);
