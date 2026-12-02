using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Pantalla "Acciones pendientes" del escritorio: las acciones sin hacer de todos los responsables
// (lo mismo que cada trabajador ve en el móvil, pero de todos) y cambiarles el responsable.
public class AccionPendienteRepositorio
{
    // Las mismas que salen en el móvil y en el correo: inmediatas y correctoras sin hacer, de registros sin cerrar.
    // Aquí también las que no tienen responsable, para poder ponérselo.
    private const string Pendientes = @"
        FROM NC_ACCION a
        JOIN NO_CONFORMIDAD n ON n.id = a.no_conformidad_id
        WHERE a.hecha = 0
          AND a.clase IN (N'INMEDIATA', N'CORRECTORA')
          AND n.fecha_fin IS NULL";

    public List<AccionPendiente> ObtenerTodas()
    {
        string sql = $@"
            SELECT a.id, n.numero, n.tipo_registro, n.problema, a.clase, a.accion, a.fecha, a.prioridad,
                   a.responsable, n.id, n.fecha_detectado
            {Pendientes}
            ORDER BY CASE a.prioridad WHEN N'Alta' THEN 1 WHEN N'Media' THEN 2 WHEN N'Baja' THEN 3 ELSE 4 END,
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
                FechaDetectado: lector.GetDateTime(10)));
        return acciones;
    }

    // Pone ese responsable a las acciones que sigan pendientes; devuelve cuántas ha cambiado.
    // Como al marcarlas hechas desde la web, cambia la versión de sus registros: si alguien tiene la
    // ficha abierta, al guardar se le avisa de que ha cambiado en vez de volver a poner el responsable de antes.
    public int CambiarResponsable(IEnumerable<int> accionIds, string responsable) =>
        Cambiar("responsable", accionIds, responsable, -1);

    // Lo mismo con la prioridad (null = sin prioridad)
    public int CambiarPrioridad(IEnumerable<int> accionIds, string? prioridad) =>
        Cambiar("prioridad", accionIds, prioridad, 20);

    // Y con el texto de la acción (lo que hay que hacer)
    public int CambiarAccion(int accionId, string accion) =>
        Cambiar("accion", new[] { accionId }, accion, -1);

    // columna es siempre una de las de arriba, nunca un dato de fuera. largo -1 = NVARCHAR(MAX).
    private static int Cambiar(string columna, IEnumerable<int> accionIds, string? valor, int largo)
    {
        string sql = $@"
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;

            DECLARE @cambiadas TABLE (accion_id INT, no_conformidad_id INT);

            UPDATE a SET {columna} = @valor
            OUTPUT inserted.id, inserted.no_conformidad_id INTO @cambiadas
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
    DateTime FechaDetectado);
