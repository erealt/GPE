using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Pantalla "Incidencias de la rutina": las casillas que calidad ha puesto en NO, con la incidencia que se abrió
// desde cada una (puede no haberse abierto ninguna).
public class IncidenciaRutinaRepositorio
{
    // soloAbiertas: quita las que ya tienen la incidencia cerrada (fecha fin puesta)
    public List<IncidenciaRutina> Obtener(bool soloAbiertas)
    {
        string sql = $@"
            SELECT res.id, r.fecha, res.revision, s.nombre, p.nombre, res.comentario,
                   n.id, n.numero, n.problema, n.operario, n.fecha_fin
            FROM RUTINA_RESULTADO res
            JOIN RUTINA r ON r.id = res.rutina_id
            JOIN RUTINA_SECCION s ON s.id = res.seccion_id
            JOIN RUTINA_PUNTO p ON p.id = res.punto_id
            LEFT JOIN NO_CONFORMIDAD n ON n.id = res.no_conformidad_id
            WHERE res.estado = N'{EstadoCasilla.NoCorrecto}'
              {(soloAbiertas ? "AND (n.id IS NULL OR n.fecha_fin IS NULL)" : "")}
            ORDER BY r.fecha DESC, res.revision, s.orden, p.orden;";

        var lista = new List<IncidenciaRutina>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            lista.Add(new IncidenciaRutina(
                ResultadoId: lector.GetInt32(0),
                Fecha: lector.GetDateTime(1),
                Revision: lector.GetInt32(2),
                Maquina: lector.GetString(3),
                Punto: lector.GetString(4),
                Comentario: lector.IsDBNull(5) ? null : lector.GetString(5),
                NoConformidadId: lector.IsDBNull(6) ? null : lector.GetInt32(6),
                Numero: lector.IsDBNull(7) ? null : lector.GetString(7),
                Problema: lector.IsDBNull(8) ? null : lector.GetString(8),
                Operario: lector.IsDBNull(9) ? null : lector.GetString(9),
                Cerrada: !lector.IsDBNull(10)));
        return lista;
    }
}

// Una casilla en NO de la rutina. Maquina: la columna de la hoja; Punto: la fila.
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
    bool Cerrada);
