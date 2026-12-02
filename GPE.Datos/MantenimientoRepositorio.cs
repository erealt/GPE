using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Mantenimiento de instalaciones, MT-RG21 (tablas MANT_ZONA, MANT_REQUISITO, MANT_RESULTADO y MANT_INSPECCION)
public class MantenimientoRepositorio
{
    public PlantillaMantenimiento ObtenerPlantilla()
    {
        var zonas = new List<MantZona>();
        var requisitos = new List<MantRequisito>();

        using var conexion = Conexion.Abrir();
        using (var comando = new SqlCommand(
            "SELECT id, nombre FROM MANT_ZONA WHERE activo = 1 ORDER BY orden, id;", conexion))
        using (var lector = comando.ExecuteReader())
            while (lector.Read())
                zonas.Add(new MantZona(lector.GetInt32(0), lector.GetString(1)));

        using (var comando = new SqlCommand(@"
            SELECT r.id, r.zona_id, r.nombre
            FROM MANT_REQUISITO r
            JOIN MANT_ZONA z ON z.id = r.zona_id
            WHERE r.activo = 1 AND z.activo = 1
            ORDER BY z.orden, r.orden, r.id;", conexion))
        using (var lector = comando.ExecuteReader())
            while (lector.Read())
                requisitos.Add(new MantRequisito(lector.GetInt32(0), lector.GetInt32(1), lector.GetString(2)));

        return new PlantillaMantenimiento(zonas, requisitos);
    }

    public MantenimientoAnio ObtenerAnio(int anio)
    {
        var desde = new DateTime(anio, 1, 1);
        var hasta = desde.AddYears(1);
        var resultados = new List<MantResultado>();
        var inspecciones = new List<MantInspeccion>();

        using var conexion = Conexion.Abrir();
        using (var comando = new SqlCommand(@"
            SELECT r.requisito_id, r.mes, r.estado, u.nombre, r.no_conformidad_id, nc.numero
            FROM MANT_RESULTADO r
            JOIN USUARIO u ON u.id = r.creado_por
            LEFT JOIN NO_CONFORMIDAD nc ON nc.id = r.no_conformidad_id
            WHERE r.mes >= @desde AND r.mes < @hasta;", conexion))
        {
            comando.Parameters.AddWithValue("@desde", desde);
            comando.Parameters.AddWithValue("@hasta", hasta);
            using var lector = comando.ExecuteReader();
            while (lector.Read())
                resultados.Add(new MantResultado(lector.GetInt32(0), lector.GetDateTime(1), lector.GetString(2),
                    lector.GetString(3), lector.IsDBNull(4) ? null : lector.GetInt32(4),
                    lector.IsDBNull(5) ? null : lector.GetString(5)));
        }

        using (var comando = new SqlCommand(@"
            SELECT i.mes, i.fecha, u.nombre
            FROM MANT_INSPECCION i
            JOIN USUARIO u ON u.id = i.creado_por
            WHERE i.mes >= @desde AND i.mes < @hasta;", conexion))
        {
            comando.Parameters.AddWithValue("@desde", desde);
            comando.Parameters.AddWithValue("@hasta", hasta);
            using var lector = comando.ExecuteReader();
            while (lector.Read())
                inspecciones.Add(new MantInspeccion(lector.GetDateTime(0), lector.GetDateTime(1), lector.GetString(2)));
        }

        return new MantenimientoAnio(resultados, inspecciones);
    }

    // Día de la última inspección (null si no hay ninguna)
    public DateTime? UltimaInspeccion()
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("SELECT MAX(fecha) FROM MANT_INSPECCION;", conexion);
        return comando.ExecuteScalar() is DateTime fecha ? fecha : null;
    }

    // Cuántas casillas hay marcadas ese mes
    public int ContarMarcadas(DateTime mes)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("SELECT COUNT(*) FROM MANT_RESULTADO WHERE mes = @mes;", conexion);
        comando.Parameters.AddWithValue("@mes", mes.Date);
        return (int)comando.ExecuteScalar();
    }

    // Pone OK o NO en las casillas (estado null = se quitan), todas o ninguna. Queda a nombre de quien la cambia.
    // Si se marca un mes que aún no tiene fecha de inspección, se le pone fechaNueva(mes).
    // La incidencia abierta desde una casilla se conserva al cambiarla de estado.
    public void Marcar(IReadOnlyCollection<(int RequisitoId, DateTime Mes)> casillas, string? estado, int usuarioId,
        Func<DateTime, DateTime> fechaNueva)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();
        foreach (var (requisitoId, mes) in casillas)
        {
            using var comando = new SqlCommand(estado != null
                ? @"UPDATE MANT_RESULTADO WITH (UPDLOCK, HOLDLOCK)
                    SET estado = @estado, creado_por = @usuario, creado_en = SYSDATETIME()
                    WHERE requisito_id = @requisito AND mes = @mes AND estado <> @estado;
                    IF @@ROWCOUNT = 0 AND NOT EXISTS (SELECT 1 FROM MANT_RESULTADO WHERE requisito_id = @requisito AND mes = @mes)
                        INSERT INTO MANT_RESULTADO (requisito_id, mes, estado, creado_por) VALUES (@requisito, @mes, @estado, @usuario);"
                : "DELETE FROM MANT_RESULTADO WHERE requisito_id = @requisito AND mes = @mes;",
                conexion, transaccion);
            comando.Parameters.AddWithValue("@estado", (object?)estado ?? DBNull.Value);
            comando.Parameters.AddWithValue("@requisito", requisitoId);
            comando.Parameters.AddWithValue("@mes", mes.Date);
            comando.Parameters.AddWithValue("@usuario", usuarioId);
            comando.ExecuteNonQuery();
        }

        if (estado != null)
            foreach (var mes in casillas.Select(c => c.Mes.Date).Distinct())
            {
                using var comando = new SqlCommand(@"
                    IF NOT EXISTS (SELECT 1 FROM MANT_INSPECCION WITH (UPDLOCK, HOLDLOCK) WHERE mes = @mes)
                        INSERT INTO MANT_INSPECCION (mes, fecha, creado_por) VALUES (@mes, @fecha, @usuario);",
                    conexion, transaccion);
                comando.Parameters.AddWithValue("@mes", mes);
                comando.Parameters.AddWithValue("@fecha", fechaNueva(mes).Date);
                comando.Parameters.AddWithValue("@usuario", usuarioId);
                comando.ExecuteNonQuery();
            }
        transaccion.Commit();
    }

    // Cambia el día de la inspección de un mes (o la crea)
    public void CambiarFecha(DateTime mes, DateTime fecha, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(@"
            UPDATE MANT_INSPECCION SET fecha = @fecha WHERE mes = @mes;
            IF @@ROWCOUNT = 0
                INSERT INTO MANT_INSPECCION (mes, fecha, creado_por) VALUES (@mes, @fecha, @usuario);", conexion);
        comando.Parameters.AddWithValue("@mes", mes.Date);
        comando.Parameters.AddWithValue("@fecha", fecha.Date);
        comando.Parameters.AddWithValue("@usuario", usuarioId);
        comando.ExecuteNonQuery();
    }

    // Apunta en la casilla la incidencia que se ha abierto desde ella. false si la casilla ya no existe.
    public bool Vincular(int requisitoId, DateTime mes, int noConformidadId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(@"
            UPDATE MANT_RESULTADO SET no_conformidad_id = @nc
            WHERE requisito_id = @requisito AND mes = @mes;", conexion);
        comando.Parameters.AddWithValue("@nc", noConformidadId);
        comando.Parameters.AddWithValue("@requisito", requisitoId);
        comando.Parameters.AddWithValue("@mes", mes.Date);
        return comando.ExecuteNonQuery() > 0;
    }
}
