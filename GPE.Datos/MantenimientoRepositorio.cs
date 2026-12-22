using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Controles mensuales por zonas: tablas {prefijo}_ZONA, _REQUISITO, _RESULTADO y _INSPECCION, iguales en el
// mantenimiento de instalaciones (MANT, MT-RG21) y en el control de frágiles (FRAG, CP-RG02)
public class MantenimientoRepositorio
{
    private readonly string p;

    public MantenimientoRepositorio(string prefijo)
    {
        // El prefijo va dentro del SQL: solo los conocidos
        p = prefijo is "MANT" or "FRAG" ? prefijo : throw new ArgumentException("Prefijo de tablas desconocido: " + prefijo);
    }

    public PlantillaMantenimiento ObtenerPlantilla()
    {
        var zonas = new List<MantZona>();
        var requisitos = new List<MantRequisito>();

        using var conexion = Conexion.Abrir();
        using (var comando = new SqlCommand(
            $"SELECT id, nombre FROM {p}_ZONA WHERE activo = 1 ORDER BY orden, id;", conexion))
        using (var lector = comando.ExecuteReader())
            while (lector.Read())
                zonas.Add(new MantZona(lector.GetInt32(0), lector.GetString(1)));

        using (var comando = new SqlCommand($@"
            SELECT r.id, r.zona_id, r.nombre, r.grupo
            FROM {p}_REQUISITO r
            JOIN {p}_ZONA z ON z.id = r.zona_id
            WHERE r.activo = 1 AND z.activo = 1
            ORDER BY z.orden, r.orden, r.id;", conexion))
        using (var lector = comando.ExecuteReader())
            while (lector.Read())
                requisitos.Add(new MantRequisito(lector.GetInt32(0), lector.GetInt32(1), lector.GetString(2),
                    lector.IsDBNull(3) ? null : lector.GetString(3)));

        return new PlantillaMantenimiento(zonas, requisitos);
    }

    public MantenimientoAnio ObtenerAnio(int anio, bool conFotos = false)
    {
        var desde = new DateTime(anio, 1, 1);
        var hasta = desde.AddYears(1);
        var resultados = new List<MantResultado>();
        var inspecciones = new List<MantInspeccion>();

        string fotos = conFotos ? $"(SELECT COUNT(*) FROM {p}_FOTO f WHERE f.resultado_id = r.id)" : "0";

        using var conexion = Conexion.Abrir();
        using (var comando = new SqlCommand($@"
            SELECT r.requisito_id, r.mes, r.estado, u.nombre, r.no_conformidad_id, nc.numero, r.observacion, {fotos}
            FROM {p}_RESULTADO r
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
                    lector.IsDBNull(5) ? null : lector.GetString(5), lector.IsDBNull(6) ? null : lector.GetString(6), lector.GetInt32(7)));
        }

        using (var comando = new SqlCommand($@"
            SELECT i.mes, i.fecha, u.nombre
            FROM {p}_INSPECCION i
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
        using var comando = new SqlCommand($"SELECT MAX(fecha) FROM {p}_INSPECCION;", conexion);
        return comando.ExecuteScalar() is DateTime fecha ? fecha : null;
    }

    // Cuántas casillas hay marcadas ese mes
    public int ContarMarcadas(DateTime mes)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand($"SELECT COUNT(*) FROM {p}_RESULTADO WHERE mes = @mes;", conexion);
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
                ? $@"UPDATE {p}_RESULTADO WITH (UPDLOCK, HOLDLOCK)
                    SET estado = @estado, creado_por = @usuario, creado_en = SYSDATETIME()
                    WHERE requisito_id = @requisito AND mes = @mes AND estado <> @estado;
                    IF @@ROWCOUNT = 0 AND NOT EXISTS (SELECT 1 FROM {p}_RESULTADO WHERE requisito_id = @requisito AND mes = @mes)
                        INSERT INTO {p}_RESULTADO (requisito_id, mes, estado, creado_por) VALUES (@requisito, @mes, @estado, @usuario);"
                : $"DELETE FROM {p}_RESULTADO WHERE requisito_id = @requisito AND mes = @mes;",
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
                using var comando = new SqlCommand($@"
                    IF NOT EXISTS (SELECT 1 FROM {p}_INSPECCION WITH (UPDLOCK, HOLDLOCK) WHERE mes = @mes)
                        INSERT INTO {p}_INSPECCION (mes, fecha, creado_por) VALUES (@mes, @fecha, @usuario);",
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
        using var comando = new SqlCommand($@"
            UPDATE {p}_INSPECCION SET fecha = @fecha WHERE mes = @mes;
            IF @@ROWCOUNT = 0
                INSERT INTO {p}_INSPECCION (mes, fecha, creado_por) VALUES (@mes, @fecha, @usuario);", conexion);
        comando.Parameters.AddWithValue("@mes", mes.Date);
        comando.Parameters.AddWithValue("@fecha", fecha.Date);
        comando.Parameters.AddWithValue("@usuario", usuarioId);
        comando.ExecuteNonQuery();
    }

    // Cambia la observación de una casilla marcada (null = se quita). false si la casilla no está marcada.
    public bool GuardarObservacion(int requisitoId, DateTime mes, string? observacion)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand($@"
            UPDATE {p}_RESULTADO SET observacion = @observacion
            WHERE requisito_id = @requisito AND mes = @mes;", conexion);
        comando.Parameters.AddWithValue("@observacion", (object?)observacion ?? DBNull.Value);
        comando.Parameters.AddWithValue("@requisito", requisitoId);
        comando.Parameters.AddWithValue("@mes", mes.Date);
        return comando.ExecuteNonQuery() > 0;
    }

    // Apunta en la casilla la incidencia que se ha abierto desde ella. false si la casilla ya no existe.
    public bool Vincular(int requisitoId, DateTime mes, int noConformidadId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand($@"
            UPDATE {p}_RESULTADO SET no_conformidad_id = @nc
            WHERE requisito_id = @requisito AND mes = @mes;", conexion);
        comando.Parameters.AddWithValue("@nc", noConformidadId);
        comando.Parameters.AddWithValue("@requisito", requisitoId);
        comando.Parameters.AddWithValue("@mes", mes.Date);
        return comando.ExecuteNonQuery() > 0;
    }

    // Fotos de una casilla ({p}_FOTO, solo frágiles)

    public List<AdjuntoInfo> ObtenerFotos(int requisitoId, DateTime mes)
    {
        var fotos = new List<AdjuntoInfo>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand($@"
            SELECT f.id, f.nombre_archivo, f.tamano_bytes, f.subido_en, u.nombre
            FROM {p}_FOTO f
            JOIN {p}_RESULTADO r ON r.id = f.resultado_id
            JOIN USUARIO u ON u.id = f.usuario_id
            WHERE r.requisito_id = @requisito AND r.mes = @mes
            ORDER BY f.subido_en, f.id;", conexion);
        comando.Parameters.AddWithValue("@requisito", requisitoId);
        comando.Parameters.AddWithValue("@mes", mes.Date);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            fotos.Add(new AdjuntoInfo(lector.GetInt32(0), lector.GetString(1), lector.GetInt32(2),
                lector.GetDateTime(3), lector.GetString(4)));
        return fotos;
    }

    // null si la foto ya no está
    public ArchivoNuevo? ObtenerFoto(int fotoId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand($"SELECT nombre_archivo, contenido FROM {p}_FOTO WHERE id = @id;", conexion);
        comando.Parameters.AddWithValue("@id", fotoId);
        using var lector = comando.ExecuteReader();
        return lector.Read() ? new ArchivoNuevo(lector.GetString(0), (byte[])lector[1]) : null;
    }

    // Añade y quita fotos de una casilla, todo o nada. false si la casilla ya no está marcada.
    public bool GuardarFotos(int requisitoId, DateTime mes, IReadOnlyList<ArchivoNuevo> nuevas,
        IReadOnlyList<int> quitadas, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        int resultadoId;
        using (var comando = new SqlCommand(
            $"SELECT id FROM {p}_RESULTADO WITH (UPDLOCK, HOLDLOCK) WHERE requisito_id = @requisito AND mes = @mes;",
            conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@requisito", requisitoId);
            comando.Parameters.AddWithValue("@mes", mes.Date);
            if (comando.ExecuteScalar() is not int id) return false;
            resultadoId = id;
        }

        foreach (int fotoId in quitadas)
        {
            using var borrar = new SqlCommand(
                $"DELETE FROM {p}_FOTO WHERE id = @id AND resultado_id = @resultado;", conexion, transaccion);
            borrar.Parameters.AddWithValue("@id", fotoId);
            borrar.Parameters.AddWithValue("@resultado", resultadoId);
            borrar.ExecuteNonQuery();
        }

        foreach (var foto in nuevas)
        {
            using var insertar = new SqlCommand($@"
                INSERT INTO {p}_FOTO (resultado_id, nombre_archivo, tamano_bytes, contenido, usuario_id)
                VALUES (@resultado, @nombre, @tamano, @contenido, @usuario);", conexion, transaccion);
            insertar.Parameters.AddWithValue("@resultado", resultadoId);
            insertar.Parameters.AddWithValue("@nombre", foto.NombreArchivo);
            insertar.Parameters.AddWithValue("@tamano", foto.Contenido.Length);
            insertar.Parameters.Add("@contenido", System.Data.SqlDbType.VarBinary, -1).Value = foto.Contenido;
            insertar.Parameters.AddWithValue("@usuario", usuarioId);
            insertar.ExecuteNonQuery();
        }
        transaccion.Commit();
        return true;
    }
}
