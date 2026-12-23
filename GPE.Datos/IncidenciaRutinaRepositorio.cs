using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Pantalla "Incidencias del día": las casillas que calidad ha puesto en NO en la rutina, con la incidencia que se
// abrió desde cada una (puede no haberse abierto ninguna), y las incidencias y no conformidades apuntadas a mano.
public class IncidenciaRutinaRepositorio
{
    // soloAbiertas: quita las que ya tienen la incidencia cerrada (fecha fin puesta)
    public List<IncidenciaRutina> Obtener(bool soloAbiertas)
    {
        // Las de la rutina salen por el día de la casilla; las demás, por la fecha en que se detectaron.
        // Creada por: quien abrió la incidencia; si la casilla no tiene, quien hizo esa revisión.
        string sql = $@"
            SELECT res.id, r.fecha, res.revision, s.nombre, p.nombre, res.comentario,
                   n.id, n.numero, n.problema, n.operario, n.fecha_fin,
                   CAST(NULL AS NVARCHAR(10)) AS tipo, s.orden AS orden_seccion, p.orden AS orden_punto,
                   u.nombre AS creada_por
            FROM RUTINA_RESULTADO res
            JOIN RUTINA r ON r.id = res.rutina_id
            JOIN RUTINA_SECCION s ON s.id = res.seccion_id
            JOIN RUTINA_PUNTO p ON p.id = res.punto_id
            LEFT JOIN NO_CONFORMIDAD n ON n.id = res.no_conformidad_id
            LEFT JOIN RUTINA_REVISION v ON v.rutina_id = res.rutina_id AND v.numero = res.revision
            LEFT JOIN USUARIO u ON u.id = ISNULL(n.creado_por, v.creado_por)
            WHERE res.estado = N'{EstadoCasilla.NoCorrecto}'
              {(soloAbiertas ? "AND (n.id IS NULL OR n.fecha_fin IS NULL)" : "")}
            UNION ALL
            SELECT 0, n.fecha_detectado, 0, n.seccion, NULL, NULL,
                   n.id, n.numero, n.problema, n.operario, n.fecha_fin,
                   n.tipo_registro, NULL, NULL, u.nombre
            FROM NO_CONFORMIDAD n
            JOIN USUARIO u ON u.id = n.creado_por
            WHERE n.tipo_registro IN (N'{TipoRegistro.NoConformidad}', N'{TipoRegistro.Incidencia}')
              AND NOT EXISTS (SELECT 1 FROM RUTINA_RESULTADO res
                              WHERE res.no_conformidad_id = n.id AND res.estado = N'{EstadoCasilla.NoCorrecto}')
              {(soloAbiertas ? "AND n.fecha_fin IS NULL" : "")}
            ORDER BY 2 DESC, tipo, 3, orden_seccion, orden_punto, 7;";
        var lista = new List<IncidenciaRutina>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            lista.Add(new IncidenciaRutina(
                ResultadoId: lector.GetInt32(0),
                Fecha: lector.GetDateTime(1),
                Revision: lector.GetInt32(2),
                Maquina: lector.IsDBNull(3) ? "" : lector.GetString(3),
                Punto: lector.IsDBNull(4) ? "" : lector.GetString(4),
                Comentario: lector.IsDBNull(5) ? null : lector.GetString(5),
                NoConformidadId: lector.IsDBNull(6) ? null : lector.GetInt32(6),
                Numero: lector.IsDBNull(7) ? null : lector.GetString(7),
                Problema: lector.IsDBNull(8) ? null : lector.GetString(8),
                Operario: lector.IsDBNull(9) ? null : lector.GetString(9),
                Cerrada: !lector.IsDBNull(10),
                Tipo: lector.IsDBNull(11) ? null : lector.GetString(11),
                CreadaPor: lector.IsDBNull(14) ? null : lector.GetString(14)));
        return lista;
    }
}

// Una casilla en NO de la rutina (Maquina: la columna de la hoja; Punto: la fila), o una incidencia o NC
// apuntada a mano (Tipo relleno; Maquina es su sección y no tiene Punto).
public record IncidenciaRutina(
    int ResultadoId,
    DateTime Fecha,
    int Revision,
    string Maquina,
    string Punto,
    string? Comentario,
    int? NoConformidadId,
    string? Numero,
    string? Problema,
    string? Operario,
    bool Cerrada,
    string? Tipo,
    string? CreadaPor);
