using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Rutina diaria del supervisor de calidad (tablas RUTINA_*)
public class RutinaRepositorio
{
    // Plantilla

    // dia: añade las máquinas ya eliminadas que tienen algo apuntado ese día, para que se siga viendo
    public PlantillaRutina ObtenerPlantilla(DateTime? dia = null)
    {
        var secciones = new List<RutinaSeccion>();
        var puntos = new List<RutinaPunto>();
        var aplica = new HashSet<(int, int)>();

        const string sql = @"
            SELECT id, nombre, planta, seccion_calidad FROM RUTINA_SECCION
            WHERE activo = 1 OR id IN (
                SELECT x.seccion_id FROM RUTINA_RESULTADO x JOIN RUTINA r ON r.id = x.rutina_id WHERE r.fecha = @dia
                UNION
                SELECT o.seccion_id FROM RUTINA_OBSERVACION o JOIN RUTINA r ON r.id = o.rutina_id WHERE r.fecha = @dia)
            ORDER BY orden, id;
            SELECT id, nombre, numerico, mc_pcc_bpm FROM RUTINA_PUNTO
            WHERE activo = 1 ORDER BY orden, id;
            SELECT punto_id, seccion_id FROM RUTINA_APLICA;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.Add("@dia", System.Data.SqlDbType.Date).Value = (object?)dia?.Date ?? DBNull.Value;
        using var lector = comando.ExecuteReader();

        while (lector.Read())
            secciones.Add(new RutinaSeccion(lector.GetInt32(0), lector.GetString(1), lector.GetString(2),
                lector.IsDBNull(3) ? null : lector.GetString(3)));
        lector.NextResult();
        while (lector.Read())
            puntos.Add(new RutinaPunto(lector.GetInt32(0), lector.GetString(1), lector.GetBoolean(2),
                lector.IsDBNull(3) ? null : lector.GetString(3)));
        lector.NextResult();
        while (lector.Read())
            aplica.Add((lector.GetInt32(0), lector.GetInt32(1)));

        return new PlantillaRutina(secciones, puntos, aplica);
    }

    // Deja en RUTINA_APLICA justo estas casillas
    public void GuardarPlantilla(IReadOnlyCollection<(int PuntoId, int SeccionId)> aplica)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        var guardadas = new HashSet<(int, int)>();
        using (var consulta = new SqlCommand("SELECT punto_id, seccion_id FROM RUTINA_APLICA;", conexion, transaccion))
        using (var lector = consulta.ExecuteReader())
            while (lector.Read())
                guardadas.Add((lector.GetInt32(0), lector.GetInt32(1)));

        foreach (var (punto, seccion) in guardadas.Except(aplica))
            Ejecutar("DELETE FROM RUTINA_APLICA WHERE punto_id = @punto AND seccion_id = @seccion;", punto, seccion);
        foreach (var (punto, seccion) in aplica.Except(guardadas))
            Ejecutar("INSERT INTO RUTINA_APLICA (punto_id, seccion_id) VALUES (@punto, @seccion);", punto, seccion);

        transaccion.Commit();

        void Ejecutar(string sql, int punto, int seccion)
        {
            using var comando = new SqlCommand(sql, conexion, transaccion);
            comando.Parameters.AddWithValue("@punto", punto);
            comando.Parameters.AddWithValue("@seccion", seccion);
            comando.ExecuteNonQuery();
        }
    }

    // Se desactiva, no se borra: lo apuntado en ella en otros días tiene que seguir ahí
    public void EliminarSeccion(int id)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("UPDATE RUTINA_SECCION SET activo = 0 WHERE id = @id;", conexion);
        comando.Parameters.AddWithValue("@id", id);
        comando.ExecuteNonQuery();
    }

    // Máquina o sección nueva, al final de las de su planta. False si ya hay una con ese nombre;
    // si la que hay se había eliminado, vuelve, con lo que tenía marcado.
    public bool AnadirSeccion(string nombre, string planta)
    {
        const string sql = @"
            IF EXISTS (SELECT 1 FROM RUTINA_SECCION WHERE nombre = @nombre AND activo = 1) SELECT 0;
            ELSE IF EXISTS (SELECT 1 FROM RUTINA_SECCION WHERE nombre = @nombre)
            BEGIN
                UPDATE RUTINA_SECCION SET activo = 1, planta = @planta,
                    orden = (SELECT MAX(orden) + 1 FROM RUTINA_SECCION)
                WHERE nombre = @nombre;
                SELECT 1;
            END
            ELSE
            BEGIN
                INSERT INTO RUTINA_SECCION (nombre, planta, orden)
                SELECT @nombre, @planta, ISNULL(MAX(orden), 0) + 1 FROM RUTINA_SECCION;
                SELECT 1;
            END";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@nombre", nombre);
        comando.Parameters.AddWithValue("@planta", planta);
        return (int)comando.ExecuteScalar()! == 1;
    }

    // Punto de control nuevo, al final. False si ya hay uno con ese nombre (aunque esté desactivado).
    public bool AnadirPunto(string nombre, bool numerico)
    {
        const string sql = @"
            IF EXISTS (SELECT 1 FROM RUTINA_PUNTO WHERE nombre = @nombre) SELECT 0;
            ELSE
            BEGIN
                INSERT INTO RUTINA_PUNTO (nombre, numerico, orden)
                SELECT @nombre, @numerico, ISNULL(MAX(orden), 0) + 1 FROM RUTINA_PUNTO;
                SELECT 1;
            END";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@nombre", nombre);
        comando.Parameters.AddWithValue("@numerico", numerico);
        return (int)comando.ExecuteScalar()! == 1;
    }

    // Rondas

    // La ronda de ese día, o null si aún no se ha guardado ninguna
    public Rutina? ObtenerRutina(DateTime fecha)
    {
        const string sql = @"
            SELECT r.id, r.fecha, r.caja_operario, r.caja_estado, r.depositos, u.nombre, r.version
            FROM RUTINA r
            JOIN USUARIO u ON u.id = r.creado_por
            WHERE r.fecha = @fecha;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@fecha", fecha.Date);

        using var lector = comando.ExecuteReader();
        if (!lector.Read()) return null;
        string? Texto(int i) => lector.IsDBNull(i) ? null : lector.GetString(i);
        return new Rutina(
            Id: lector.GetInt32(0),
            Fecha: lector.GetDateTime(1),
            CajaOperario: Texto(2),
            CajaEstado: Texto(3),
            Depositos: Texto(4),
            CreadoPor: lector.GetString(5),
            Version: (byte[])lector[6]);
    }

    // Días con ronda guardada entre esas dos fechas (las dos incluidas), del más antiguo al más reciente
    public List<DateTime> FechasConRonda(DateTime desde, DateTime hasta)
    {
        var fechas = new List<DateTime>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(
            "SELECT fecha FROM RUTINA WHERE fecha >= @desde AND fecha <= @hasta ORDER BY fecha;", conexion);
        comando.Parameters.AddWithValue("@desde", desde.Date);
        comando.Parameters.AddWithValue("@hasta", hasta.Date);
        using var lector = comando.ExecuteReader();
        while (lector.Read()) fechas.Add(lector.GetDateTime(0));
        return fechas;
    }

    public List<ObservacionRutina> ObtenerObservaciones(int rutinaId)
    {
        const string sql = @"
            SELECT seccion_id, texto FROM RUTINA_OBSERVACION
            WHERE rutina_id = @rutina ORDER BY orden, id;";

        var observaciones = new List<ObservacionRutina>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@rutina", rutinaId);

        using var lector = comando.ExecuteReader();
        while (lector.Read())
            observaciones.Add(new ObservacionRutina(lector.GetInt32(0), lector.GetString(1)));
        return observaciones;
    }

    public List<RevisionRutina> ObtenerRevisiones(int rutinaId)
    {
        const string sql = @"
            SELECT v.numero, v.hora, u.nombre, v.taquillas
            FROM RUTINA_REVISION v
            JOIN USUARIO u ON u.id = v.creado_por
            WHERE v.rutina_id = @rutina ORDER BY v.numero;";

        var revisiones = new List<RevisionRutina>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@rutina", rutinaId);

        using var lector = comando.ExecuteReader();
        while (lector.Read())
            revisiones.Add(new RevisionRutina(lector.GetInt32(0), lector.GetTimeSpan(1), lector.GetString(2),
                lector.IsDBNull(3) ? null : lector.GetString(3)));
        return revisiones;
    }

    public List<ResultadoRutina> ObtenerResultados(int rutinaId)
    {
        const string sql = @"
            SELECT r.punto_id, r.seccion_id, r.estado, r.valor, r.comentario, r.no_conformidad_id, nc.numero, r.revision
            FROM RUTINA_RESULTADO r
            LEFT JOIN NO_CONFORMIDAD nc ON nc.id = r.no_conformidad_id
            WHERE r.rutina_id = @rutina;";

        var resultados = new List<ResultadoRutina>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@rutina", rutinaId);

        using var lector = comando.ExecuteReader();
        while (lector.Read())
        {
            resultados.Add(new ResultadoRutina(
                PuntoId: lector.GetInt32(0),
                SeccionId: lector.GetInt32(1),
                Estado: lector.IsDBNull(2) ? null : lector.GetString(2),
                Valor: lector.IsDBNull(3) ? null : lector.GetDecimal(3),
                Comentario: lector.IsDBNull(4) ? null : lector.GetString(4),
                NoConformidadId: lector.IsDBNull(5) ? null : lector.GetInt32(5),
                NumeroIncidencia: lector.IsDBNull(6) ? null : lector.GetString(6),
                Revision: lector.GetInt32(7)));
        }
        return resultados;
    }

    // Crea o guarda la ronda con justo estas casillas y observaciones; null si otro la ha guardado antes.
    // La incidencia de cada casilla la apunta Vincular, no esto.
    public int? Guardar(Rutina rutina, IReadOnlyList<RevisionRutina> revisiones,
        IReadOnlyList<ResultadoRutina> resultados, IReadOnlyList<ObservacionRutina> observaciones, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        void Fijas(SqlCommand comando)
        {
            comando.Parameters.AddWithValue("@caja_operario", (object?)rutina.CajaOperario ?? DBNull.Value);
            comando.Parameters.AddWithValue("@caja_estado", (object?)rutina.CajaEstado ?? DBNull.Value);
            comando.Parameters.AddWithValue("@depositos", (object?)rutina.Depositos ?? DBNull.Value);
        }

        int id;
        if (rutina.Id == 0)
        {
            const string sqlInsertar = @"
                INSERT INTO RUTINA (fecha, caja_operario, caja_estado, depositos, creado_por)
                VALUES (@fecha, @caja_operario, @caja_estado, @depositos, @usuario);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";
            using var comando = new SqlCommand(sqlInsertar, conexion, transaccion);
            comando.Parameters.AddWithValue("@fecha", rutina.Fecha.Date);
            Fijas(comando);
            comando.Parameters.AddWithValue("@usuario", usuarioId);
            try
            {
                id = (int)comando.ExecuteScalar();
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)
            {
                return null;   // otro guardó primero la ronda de ese día
            }
        }
        else
        {
            // Siempre, aunque no cambie nada: así cambia la versión y nadie pisa estas casillas
            const string sqlActualizar = @"
                UPDATE RUTINA SET caja_operario = @caja_operario, caja_estado = @caja_estado, depositos = @depositos
                WHERE id = @id AND version = @version;";
            using var comando = new SqlCommand(sqlActualizar, conexion, transaccion);
            Fijas(comando);
            comando.Parameters.AddWithValue("@id", rutina.Id);
            comando.Parameters.Add("@version", System.Data.SqlDbType.Timestamp).Value =
                (object?)rutina.Version ?? DBNull.Value;
            if (comando.ExecuteNonQuery() == 0) return null;
            id = rutina.Id;
        }

        // Se guardan hasta la última revisión con casillas o taquillas; las vacías del final se quitan
        int ultima = resultados.Select(r => r.Revision)
            .Concat(revisiones.Where(r => r.Taquillas != null).Select(r => r.Numero))
            .DefaultIfEmpty(1).Max();
        GuardarRevisiones(id, revisiones, ultima, usuarioId, conexion, transaccion);
        GuardarResultados(id, resultados, conexion, transaccion);
        using (var borrar = new SqlCommand(
            "DELETE FROM RUTINA_REVISION WHERE rutina_id = @rutina AND numero > @ultima;", conexion, transaccion))
        {
            borrar.Parameters.AddWithValue("@rutina", id);
            borrar.Parameters.AddWithValue("@ultima", ultima);
            borrar.ExecuteNonQuery();
        }
        GuardarObservaciones(id, observaciones, conexion, transaccion);
        transaccion.Commit();
        return id;
    }

    // Da de alta las revisiones 1 a ultima que aún no están guardadas, con la hora en que se empezaron,
    // y cambia las taquillas de las que ya estaban
    private static void GuardarRevisiones(int rutinaId, IReadOnlyList<RevisionRutina> revisiones, int ultima,
        int usuarioId, SqlConnection conexion, SqlTransaction transaccion)
    {
        var guardadas = new HashSet<int>();
        using (var consulta = new SqlCommand("SELECT numero FROM RUTINA_REVISION WHERE rutina_id = @rutina;",
            conexion, transaccion))
        {
            consulta.Parameters.AddWithValue("@rutina", rutinaId);
            using var lector = consulta.ExecuteReader();
            while (lector.Read())
                guardadas.Add(lector.GetInt32(0));
        }

        for (int numero = 1; numero <= ultima; numero++)
        {
            var revision = revisiones.FirstOrDefault(r => r.Numero == numero);
            if (guardadas.Contains(numero))
            {
                if (revision != null) CambiarTaquillas(rutinaId, numero, revision.Taquillas, conexion, transaccion);
                continue;
            }
            var hora = revision?.Hora ?? DateTime.Now.TimeOfDay;

            using var comando = new SqlCommand(@"
                INSERT INTO RUTINA_REVISION (rutina_id, numero, hora, creado_por, taquillas)
                VALUES (@rutina, @numero, @hora, @usuario, @taquillas);", conexion, transaccion);
            comando.Parameters.AddWithValue("@taquillas", (object?)revision?.Taquillas ?? DBNull.Value);
            comando.Parameters.AddWithValue("@rutina", rutinaId);
            comando.Parameters.AddWithValue("@numero", numero);
            comando.Parameters.Add("@hora", System.Data.SqlDbType.Time).Value =
                TimeSpan.FromSeconds(Math.Floor(hora.TotalSeconds));
            comando.Parameters.AddWithValue("@usuario", usuarioId);
            comando.ExecuteNonQuery();
        }
    }

    private static void CambiarTaquillas(int rutinaId, int numero, string? taquillas,
        SqlConnection conexion, SqlTransaction transaccion)
    {
        using var comando = new SqlCommand(
            "UPDATE RUTINA_REVISION SET taquillas = @taquillas WHERE rutina_id = @rutina AND numero = @numero;",
            conexion, transaccion);
        comando.Parameters.AddWithValue("@rutina", rutinaId);
        comando.Parameters.AddWithValue("@numero", numero);
        comando.Parameters.AddWithValue("@taquillas", (object?)taquillas ?? DBNull.Value);
        comando.ExecuteNonQuery();
    }

    // Solo escribe las casillas que cambian, para no llenar el historial con cientos de filas
    private static void GuardarResultados(int rutinaId, IReadOnlyList<ResultadoRutina> resultados,
        SqlConnection conexion, SqlTransaction transaccion)
    {
        var guardados = new Dictionary<(int, int, int), (int Id, ResultadoRutina Resultado)>();
        using (var consulta = new SqlCommand(@"
            SELECT id, punto_id, seccion_id, estado, valor, comentario, revision
            FROM RUTINA_RESULTADO WHERE rutina_id = @rutina;", conexion, transaccion))
        {
            consulta.Parameters.AddWithValue("@rutina", rutinaId);
            using var lector = consulta.ExecuteReader();
            while (lector.Read())
            {
                var resultado = new ResultadoRutina(lector.GetInt32(1), lector.GetInt32(2),
                    lector.IsDBNull(3) ? null : lector.GetString(3),
                    lector.IsDBNull(4) ? null : lector.GetDecimal(4),
                    lector.IsDBNull(5) ? null : lector.GetString(5),
                    Revision: lector.GetInt32(6));
                guardados[(resultado.Revision, resultado.PuntoId, resultado.SeccionId)] = (lector.GetInt32(0), resultado);
            }
        }

        var nuevos = resultados.ToDictionary(r => (r.Revision, r.PuntoId, r.SeccionId));

        foreach (var (clave, (id, _)) in guardados)
        {
            if (nuevos.ContainsKey(clave)) continue;
            using var borrar = new SqlCommand("DELETE FROM RUTINA_RESULTADO WHERE id = @id;", conexion, transaccion);
            borrar.Parameters.AddWithValue("@id", id);
            borrar.ExecuteNonQuery();
        }

        const string sqlInsertar = @"
            INSERT INTO RUTINA_RESULTADO (rutina_id, revision, punto_id, seccion_id, estado, valor, comentario)
            VALUES (@rutina, @revision, @punto, @seccion, @estado, @valor, @comentario);";
        const string sqlActualizar = @"
            UPDATE RUTINA_RESULTADO SET estado = @estado, valor = @valor, comentario = @comentario
            WHERE id = @id;";

        foreach (var (clave, resultado) in nuevos)
        {
            bool existe = guardados.TryGetValue(clave, out var guardado);
            if (existe && guardado.Resultado.Estado == resultado.Estado && guardado.Resultado.Valor == resultado.Valor
                && guardado.Resultado.Comentario == resultado.Comentario)
                continue;

            using var comando = new SqlCommand(existe ? sqlActualizar : sqlInsertar, conexion, transaccion);
            void Valor(string nombre, object? valor) =>
                comando.Parameters.AddWithValue(nombre, valor ?? DBNull.Value);

            if (existe)
                Valor("@id", guardado.Id);
            else
            {
                Valor("@rutina", rutinaId);
                Valor("@revision", resultado.Revision);
                Valor("@punto", resultado.PuntoId);
                Valor("@seccion", resultado.SeccionId);
            }
            Valor("@estado", resultado.Estado);
            Valor("@valor", resultado.Valor);
            Valor("@comentario", resultado.Comentario);
            comando.ExecuteNonQuery();
        }
    }

    // Son pocas al día: si algo cambia, se borran y se vuelven a escribir en su orden
    private static void GuardarObservaciones(int rutinaId, IReadOnlyList<ObservacionRutina> observaciones,
        SqlConnection conexion, SqlTransaction transaccion)
    {
        var guardadas = new List<ObservacionRutina>();
        using (var consulta = new SqlCommand(
            "SELECT seccion_id, texto FROM RUTINA_OBSERVACION WHERE rutina_id = @rutina ORDER BY orden, id;",
            conexion, transaccion))
        {
            consulta.Parameters.AddWithValue("@rutina", rutinaId);
            using var lector = consulta.ExecuteReader();
            while (lector.Read())
                guardadas.Add(new ObservacionRutina(lector.GetInt32(0), lector.GetString(1)));
        }
        if (guardadas.SequenceEqual(observaciones)) return;

        using (var borrar = new SqlCommand("DELETE FROM RUTINA_OBSERVACION WHERE rutina_id = @rutina;", conexion, transaccion))
        {
            borrar.Parameters.AddWithValue("@rutina", rutinaId);
            borrar.ExecuteNonQuery();
        }

        int orden = 0;
        foreach (var observacion in observaciones)
        {
            using var comando = new SqlCommand(@"
                INSERT INTO RUTINA_OBSERVACION (rutina_id, seccion_id, texto, orden)
                VALUES (@rutina, @seccion, @texto, @orden);", conexion, transaccion);
            comando.Parameters.AddWithValue("@rutina", rutinaId);
            comando.Parameters.AddWithValue("@seccion", observacion.SeccionId);
            comando.Parameters.AddWithValue("@texto", observacion.Texto);
            comando.Parameters.AddWithValue("@orden", ++orden);
            comando.ExecuteNonQuery();
        }
    }

    // Web del control diario: guarda una sola casilla en el momento (la crea, la cambia o, si viene
    // vacía, la quita). Si aún no hay ronda ese día o no existe esa revisión, las crea.
    // Cambia la versión de la ronda para que el escritorio no borre esta casilla al guardar.
    public void GuardarCasilla(DateTime fecha, ResultadoRutina resultado, bool vacia, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        int rutinaId = RondaDelDia(fecha, usuarioId, conexion, transaccion);
        if (!vacia) CrearRevisionesHasta(rutinaId, resultado.Revision, usuarioId, conexion, transaccion);

        using (var comando = new SqlCommand(vacia
            ? @"DELETE FROM RUTINA_RESULTADO
                WHERE rutina_id = @rutina AND revision = @revision AND punto_id = @punto AND seccion_id = @seccion;"
            : @"UPDATE RUTINA_RESULTADO SET estado = @estado, valor = @valor, comentario = @comentario
                WHERE rutina_id = @rutina AND revision = @revision AND punto_id = @punto AND seccion_id = @seccion;
                IF @@ROWCOUNT = 0
                    INSERT INTO RUTINA_RESULTADO (rutina_id, revision, punto_id, seccion_id, estado, valor, comentario)
                    VALUES (@rutina, @revision, @punto, @seccion, @estado, @valor, @comentario);",
            conexion, transaccion))
        {
            void Valor(string nombre, object? valor) => comando.Parameters.AddWithValue(nombre, valor ?? DBNull.Value);
            Valor("@rutina", rutinaId);
            Valor("@revision", resultado.Revision);
            Valor("@punto", resultado.PuntoId);
            Valor("@seccion", resultado.SeccionId);
            Valor("@estado", resultado.Estado);
            Valor("@valor", resultado.Valor);
            Valor("@comentario", resultado.Comentario);
            comando.ExecuteNonQuery();
        }

        transaccion.Commit();
    }

    // Web del control diario: a quién se le ha revisado la taquilla en una revisión, en el momento
    public void GuardarTaquillas(DateTime fecha, int revision, string? taquillas, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        int rutinaId = RondaDelDia(fecha, usuarioId, conexion, transaccion);
        if (taquillas != null) CrearRevisionesHasta(rutinaId, revision, usuarioId, conexion, transaccion);
        CambiarTaquillas(rutinaId, revision, taquillas, conexion, transaccion);
        transaccion.Commit();
    }

    // La ronda de ese día, creándola si no la hay, y con la versión cambiada.
    // UPDLOCK + HOLDLOCK: si dos móviles crean la ronda del día a la vez, el segundo espera al primero
    private static int RondaDelDia(DateTime fecha, int usuarioId, SqlConnection conexion, SqlTransaction transaccion)
    {
        using var comando = new SqlCommand(@"
            DECLARE @id INT = (SELECT id FROM RUTINA WITH (UPDLOCK, HOLDLOCK) WHERE fecha = @fecha);
            IF @id IS NULL
            BEGIN
                INSERT INTO RUTINA (fecha, creado_por) VALUES (@fecha, @usuario);
                SET @id = CAST(SCOPE_IDENTITY() AS INT);
            END
            ELSE
                UPDATE RUTINA SET fecha = fecha WHERE id = @id;   -- solo para cambiar la versión
            SELECT @id;", conexion, transaccion);
        comando.Parameters.AddWithValue("@fecha", fecha.Date);
        comando.Parameters.AddWithValue("@usuario", usuarioId);
        return (int)comando.ExecuteScalar();
    }

    // Las revisiones que falten hasta esta, empezadas ahora
    private static void CrearRevisionesHasta(int rutinaId, int revision, int usuarioId,
        SqlConnection conexion, SqlTransaction transaccion)
    {
        using var comando = new SqlCommand(@"
            DECLARE @n INT = 1;
            WHILE @n <= @revision
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM RUTINA_REVISION WHERE rutina_id = @rutina AND numero = @n)
                    INSERT INTO RUTINA_REVISION (rutina_id, numero, hora, creado_por)
                    VALUES (@rutina, @n, CAST(SYSDATETIME() AS TIME(0)), @usuario);
                SET @n += 1;
            END", conexion, transaccion);
        comando.Parameters.AddWithValue("@rutina", rutinaId);
        comando.Parameters.AddWithValue("@revision", revision);
        comando.Parameters.AddWithValue("@usuario", usuarioId);
        comando.ExecuteNonQuery();
    }

    // Web del control diario: caja de herramientas, depósitos y observaciones por sección de un día, sin
    // tocar las casillas. Crea la ronda si no la hay y cambia su versión, como GuardarCasilla.
    public void GuardarObservacionesDia(Rutina rutina, IReadOnlyList<ObservacionRutina> observaciones, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        int rutinaId;
        using (var comando = new SqlCommand(@"
            DECLARE @id INT = (SELECT id FROM RUTINA WITH (UPDLOCK, HOLDLOCK) WHERE fecha = @fecha);
            IF @id IS NULL
            BEGIN
                INSERT INTO RUTINA (fecha, caja_operario, caja_estado, depositos, creado_por)
                VALUES (@fecha, @caja_operario, @caja_estado, @depositos, @usuario);
                SET @id = CAST(SCOPE_IDENTITY() AS INT);
            END
            ELSE
                UPDATE RUTINA SET caja_operario = @caja_operario, caja_estado = @caja_estado, depositos = @depositos
                WHERE id = @id;
            SELECT @id;", conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@fecha", rutina.Fecha.Date);
            comando.Parameters.AddWithValue("@caja_operario", (object?)rutina.CajaOperario ?? DBNull.Value);
            comando.Parameters.AddWithValue("@caja_estado", (object?)rutina.CajaEstado ?? DBNull.Value);
            comando.Parameters.AddWithValue("@depositos", (object?)rutina.Depositos ?? DBNull.Value);
            comando.Parameters.AddWithValue("@usuario", usuarioId);
            rutinaId = (int)comando.ExecuteScalar();
        }

        GuardarObservaciones(rutinaId, observaciones, conexion, transaccion);
        transaccion.Commit();
    }

    // Apunta en la casilla la incidencia que se ha abierto desde ella. false si la casilla ya no existe.
    public bool Vincular(int rutinaId, int revision, int puntoId, int seccionId, int noConformidadId)
    {
        const string sql = @"
            UPDATE RUTINA_RESULTADO SET no_conformidad_id = @nc
            WHERE rutina_id = @rutina AND revision = @revision AND punto_id = @punto AND seccion_id = @seccion;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@nc", noConformidadId);
        comando.Parameters.AddWithValue("@rutina", rutinaId);
        comando.Parameters.AddWithValue("@revision", revision);
        comando.Parameters.AddWithValue("@punto", puntoId);
        comando.Parameters.AddWithValue("@seccion", seccionId);
        return comando.ExecuteNonQuery() > 0;
    }
}
