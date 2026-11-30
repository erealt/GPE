using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Limpieza de zonas comunes, RG-LP-01 (tablas LIMPIEZA_ZONA, LIMPIEZA_ELEMENTO, LIMPIEZA_HECHA y LIMPIEZA_INCIDENCIA)
public class LimpiezaRepositorio
{
    public PlantillaLimpieza ObtenerPlantilla()
    {
        var zonas = new List<LimpiezaZona>();
        var elementos = new List<LimpiezaElemento>();

        using var conexion = Conexion.Abrir();
        using (var comando = new SqlCommand(
            "SELECT id, hoja, nombre, codigo, sistematica FROM LIMPIEZA_ZONA WHERE activo = 1 ORDER BY orden, id;", conexion))
        using (var lector = comando.ExecuteReader())
            while (lector.Read())
                zonas.Add(new LimpiezaZona(lector.GetInt32(0), lector.GetString(1), lector.GetString(2),
                    lector.IsDBNull(3) ? null : lector.GetString(3), lector.IsDBNull(4) ? null : lector.GetString(4)));

        using (var comando = new SqlCommand(@"
            SELECT e.id, e.zona_id, e.nombre, e.frecuencia
            FROM LIMPIEZA_ELEMENTO e
            JOIN LIMPIEZA_ZONA z ON z.id = e.zona_id
            WHERE e.activo = 1 AND z.activo = 1
            ORDER BY z.orden, e.orden, e.id;", conexion))
        using (var lector = comando.ExecuteReader())
            while (lector.Read())
                elementos.Add(new LimpiezaElemento(lector.GetInt32(0), lector.GetInt32(1), lector.GetString(2), lector.GetString(3)));

        return new PlantillaLimpieza(zonas, elementos);
    }

    // Lo marcado entre dos días (ambos incluidos) y las incidencias del mes que empieza en "mes"
    public LimpiezaMes ObtenerMes(DateTime mes, DateTime desde, DateTime hasta)
    {
        var hechas = new List<LimpiezaHecha>();
        var incidencias = new Dictionary<int, string>();

        using var conexion = Conexion.Abrir();
        using (var comando = new SqlCommand(@"
            SELECT h.elemento_id, h.fecha, h.estado, u.nombre
            FROM LIMPIEZA_HECHA h
            JOIN USUARIO u ON u.id = h.creado_por
            WHERE h.fecha BETWEEN @desde AND @hasta;", conexion))
        {
            comando.Parameters.AddWithValue("@desde", desde.Date);
            comando.Parameters.AddWithValue("@hasta", hasta.Date);
            using var lector = comando.ExecuteReader();
            while (lector.Read())
                hechas.Add(new LimpiezaHecha(lector.GetInt32(0), lector.GetDateTime(1), lector.GetString(2), lector.GetString(3)));
        }

        using (var comando = new SqlCommand(
            "SELECT elemento_id, texto FROM LIMPIEZA_INCIDENCIA WHERE mes = @mes;", conexion))
        {
            comando.Parameters.AddWithValue("@mes", mes.Date);
            using var lector = comando.ExecuteReader();
            while (lector.Read())
                incidencias[lector.GetInt32(0)] = lector.GetString(1);
        }

        return new LimpiezaMes(hechas, incidencias);
    }

    // Cuántas casillas hay marcadas ese día
    public int ContarHechas(DateTime fecha)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("SELECT COUNT(*) FROM LIMPIEZA_HECHA WHERE fecha = @fecha;", conexion);
        comando.Parameters.AddWithValue("@fecha", fecha.Date);
        return (int)comando.ExecuteScalar();
    }

    // Pone X, P o R en las casillas (estado null = se quitan), todas o ninguna. Queda a nombre de quien la cambia.
    public void Marcar(IReadOnlyCollection<(int ElementoId, DateTime Fecha)> casillas, string? estado, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();
        foreach (var (elementoId, fecha) in casillas)
        {
            using var comando = new SqlCommand(estado != null
                ? @"UPDATE LIMPIEZA_HECHA WITH (UPDLOCK, HOLDLOCK)
                    SET estado = @estado, creado_por = @usuario, creado_en = SYSDATETIME()
                    WHERE elemento_id = @elemento AND fecha = @fecha AND estado <> @estado;
                    IF @@ROWCOUNT = 0 AND NOT EXISTS (SELECT 1 FROM LIMPIEZA_HECHA WHERE elemento_id = @elemento AND fecha = @fecha)
                        INSERT INTO LIMPIEZA_HECHA (elemento_id, fecha, estado, creado_por) VALUES (@elemento, @fecha, @estado, @usuario);"
                : "DELETE FROM LIMPIEZA_HECHA WHERE elemento_id = @elemento AND fecha = @fecha;",
                conexion, transaccion);
            comando.Parameters.AddWithValue("@estado", (object?)estado ?? DBNull.Value);
            comando.Parameters.AddWithValue("@elemento", elementoId);
            comando.Parameters.AddWithValue("@fecha", fecha.Date);
            comando.Parameters.AddWithValue("@usuario", usuarioId);
            comando.ExecuteNonQuery();
        }
        transaccion.Commit();
    }

    // Texto de INCIDENCIAS de un elemento en un mes (null = se quita)
    public void GuardarIncidencia(int elementoId, DateTime mes, string? texto, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(texto == null
            ? "DELETE FROM LIMPIEZA_INCIDENCIA WHERE elemento_id = @elemento AND mes = @mes;"
            : @"UPDATE LIMPIEZA_INCIDENCIA SET texto = @texto, modificado_por = @usuario, modificado_en = SYSDATETIME()
                WHERE elemento_id = @elemento AND mes = @mes;
                IF @@ROWCOUNT = 0
                    INSERT INTO LIMPIEZA_INCIDENCIA (elemento_id, mes, texto, modificado_por)
                    VALUES (@elemento, @mes, @texto, @usuario);", conexion);
        comando.Parameters.AddWithValue("@elemento", elementoId);
        comando.Parameters.AddWithValue("@mes", mes.Date);
        comando.Parameters.AddWithValue("@texto", (object?)texto ?? DBNull.Value);
        comando.Parameters.AddWithValue("@usuario", usuarioId);
        comando.ExecuteNonQuery();
    }
}
