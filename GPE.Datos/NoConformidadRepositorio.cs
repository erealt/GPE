using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Incidencias, NC y acciones de mejora (NO_CONFORMIDAD, NC_ACCION y CALIDAD_LISTA).
public class NoConformidadRepositorio
{
    // Lectura

    // En el mismo orden que el record NoConformidad. El proveedor: el nombre de la lista de proveedores
    // si está enlazado, y si no, lo que se escribió a mano (NC antiguas).
    private const string SqlRegistros = @"
            SELECT n.id, n.tipo_registro, n.numero, n.fecha_detectado, n.origen, n.seccion, n.tipo,
                   n.problema, n.descripcion_causa,
                   n.fecha_prevista, n.fecha_fin, n.cliente, COALESCE(p.nombre, n.proveedor) AS proveedor,
                   n.mc_pcc_bpm, n.parametro, n.operario,
                   n.capitulo_norma, n.analisis_causa_raiz,
                   n.coste_economico, n.horas_mano_obra,
                   n.porque_pregunta_1, n.porque_respuesta_1, n.porque_pregunta_2, n.porque_respuesta_2,
                   n.porque_pregunta_3, n.porque_respuesta_3, n.porque_pregunta_4, n.porque_respuesta_4,
                   n.porque_pregunta_5, n.porque_respuesta_5,
                   n.causa_raiz, n.version, n.proveedor_id, n.seguridad_alimentaria, n.causa_raiz_subgrupo, n.lote
            FROM NO_CONFORMIDAD n
            LEFT JOIN PROVEEDOR p ON p.id = n.proveedor_id";

    // Columnas de los 5 porqués, en orden: pregunta_1, respuesta_1, pregunta_2...
    private static readonly string[] ColumnasPorQue = Enumerable.Range(1, NoConformidad.NumeroPorQues)
        .SelectMany(n => new[] { $"porque_pregunta_{n}", $"porque_respuesta_{n}" }).ToArray();

    public List<NoConformidad> ObtenerRegistros() =>
        LeerRegistros(SqlRegistros + " ORDER BY n.fecha_detectado DESC, n.id DESC;", null);

    // Los registros enlazados a un proveedor de la lista, los más recientes primero
    public List<NoConformidad> ObtenerDeProveedor(int proveedorId) =>
        LeerRegistros(SqlRegistros + " WHERE n.proveedor_id = @id ORDER BY n.fecha_detectado DESC, n.id DESC;", proveedorId);

    // Un registro con sus datos actuales, o null si ya no existe
    public NoConformidad? ObtenerRegistro(int id) =>
        LeerRegistros(SqlRegistros + " WHERE n.id = @id;", id).FirstOrDefault();

    private static List<NoConformidad> LeerRegistros(string sql, int? id)
    {
        var lista = new List<NoConformidad>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        if (id != null)
            comando.Parameters.AddWithValue("@id", id);

        using var lector = comando.ExecuteReader();
        while (lector.Read())
        {
            string? Texto(int i) => lector.IsDBNull(i) ? null : lector.GetString(i);
            DateTime? Fecha(int i) => lector.IsDBNull(i) ? null : lector.GetDateTime(i);
            decimal? Numero(int i) => lector.IsDBNull(i) ? null : lector.GetDecimal(i);

            lista.Add(new NoConformidad(
                Id: lector.GetInt32(0),
                TipoRegistro: lector.GetString(1),
                Numero: Texto(2),
                FechaDetectado: lector.GetDateTime(3),
                Origen: Texto(4),
                Seccion: Texto(5),
                Tipo: Texto(6),
                Problema: lector.GetString(7),
                DescripcionCausa: Texto(8),
                FechaPrevista: Fecha(9),
                FechaFin: Fecha(10),
                Cliente: Texto(11),
                Proveedor: Texto(12),
                McPccBpm: Texto(13),
                Parametro: Texto(14),
                Operario: Texto(15),
                CapituloNorma: Texto(16),
                AnalisisCausaRaiz: Texto(17),
                CosteEconomico: Numero(18),
                HorasManoObra: Numero(19),
                PorQues: Enumerable.Range(0, NoConformidad.NumeroPorQues)
                    .Select(i => new PorQue(Texto(20 + 2 * i), Texto(21 + 2 * i))).ToList(),
                CausaRaiz: Texto(30),
                Version: (byte[])lector[31],
                ProveedorId: lector.IsDBNull(32) ? null : lector.GetInt32(32),
                SeguridadAlimentaria: lector.IsDBNull(33) ? null : lector.GetBoolean(33),
                CausaRaizSubgrupo: Texto(34),
                Lote: Texto(35)));
        }

        return lista;
    }

    // Cuántos siguen abiertos, sin leerlos enteros
    public int ContarAbiertas()
    {
        const string sql = "SELECT COUNT(*) FROM NO_CONFORMIDAD WHERE fecha_fin IS NULL;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        return (int)comando.ExecuteScalar()!;
    }

    // Las acciones de todos los registros de una vez (copia semanal en Excel), por registro y en su orden
    public Dictionary<int, List<AccionNc>> ObtenerAccionesDeTodos()
    {
        const string sql = @"
            SELECT no_conformidad_id, id, clase, accion, fecha, responsable, observaciones, hecha, prioridad
            FROM NC_ACCION
            ORDER BY no_conformidad_id, clase, orden, id;";

        var acciones = new Dictionary<int, List<AccionNc>>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
        {
            int registro = lector.GetInt32(0);
            if (!acciones.TryGetValue(registro, out var lista))
                acciones[registro] = lista = new List<AccionNc>();
            lista.Add(new AccionNc(
                Id: lector.GetInt32(1),
                Clase: lector.GetString(2),
                Accion: lector.GetString(3),
                Fecha: lector.IsDBNull(4) ? null : lector.GetDateTime(4),
                Responsable: lector.IsDBNull(5) ? null : lector.GetString(5),
                Observaciones: lector.IsDBNull(6) ? null : lector.GetString(6),
                Hecha: lector.GetBoolean(7),
                Prioridad: lector.IsDBNull(8) ? null : lector.GetString(8)));
        }

        return acciones;
    }

    // Acciones inmediatas, correctoras y seguimientos de un registro, en su orden
    public List<AccionNc> ObtenerAcciones(int noConformidadId)
    {
        const string sql = @"
            SELECT id, clase, accion, fecha, responsable, observaciones, hecha, prioridad
            FROM NC_ACCION
            WHERE no_conformidad_id = @id
            ORDER BY clase, orden, id;";

        var acciones = new List<AccionNc>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@id", noConformidadId);

        using var lector = comando.ExecuteReader();
        while (lector.Read())
        {
            acciones.Add(new AccionNc(
                Id: lector.GetInt32(0),
                Clase: lector.GetString(1),
                Accion: lector.GetString(2),
                Fecha: lector.IsDBNull(3) ? null : lector.GetDateTime(3),
                Responsable: lector.IsDBNull(4) ? null : lector.GetString(4),
                Observaciones: lector.IsDBNull(5) ? null : lector.GetString(5),
                Hecha: lector.GetBoolean(6),
                Prioridad: lector.IsDBNull(7) ? null : lector.GetString(7)));
        }

        return acciones;
    }

    // Opciones activas de todos los desplegables, agrupadas por lista y en su orden.
    // Los operarios, por nombre (25/11): así se encuentran antes en la lista.
    // Valor y nombre completo (descripcion) de una lista, también los desactivados: lo guardado con ellos sigue saliendo
    public List<(string Valor, string Completo)> ObtenerNombresCompletos(string lista)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(
            "SELECT valor, descripcion FROM CALIDAD_LISTA WHERE lista = @lista AND descripcion IS NOT NULL;", conexion);
        comando.Parameters.AddWithValue("@lista", lista);
        using var lector = comando.ExecuteReader();
        var nombres = new List<(string, string)>();
        while (lector.Read())
            nombres.Add((lector.GetString(0), lector.GetString(1)));
        return nombres;
    }

    public Dictionary<string, List<OpcionLista>> ObtenerListas()
    {
        const string sql = @"
            SELECT lista, valor, descripcion FROM CALIDAD_LISTA
            WHERE activo = 1
            ORDER BY lista, CASE WHEN lista = N'OPERARIO' THEN 0 ELSE orden END, valor;";

        var listas = new Dictionary<string, List<OpcionLista>>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);

        using var lector = comando.ExecuteReader();
        while (lector.Read())
        {
            string lista = lector.GetString(0);
            if (!listas.TryGetValue(lista, out var opciones))
                listas[lista] = opciones = new List<OpcionLista>();
            opciones.Add(new OpcionLista(lector.GetString(1), lector.IsDBNull(2) ? null : lector.GetString(2)));
        }

        return listas;
    }

    // Nombres ya usados, para sugerirlos al escribir. Los clientes incluyen los de devoluciones.
    // (Los proveedores no: se eligen de la lista de proveedores, ProveedorRepositorio.ObtenerLista.)
    public List<string> ObtenerClientes() => LeerNombres(@"
            SELECT nombre FROM CLIENTE
            UNION SELECT cliente FROM NO_CONFORMIDAD WHERE cliente IS NOT NULL;");

    private static List<string> LeerNombres(string sql)
    {
        var nombres = new List<string>();

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);

        using var lector = comando.ExecuteReader();
        while (lector.Read())
            nombres.Add(lector.GetString(0));

        return nombres;
    }

    // Número que tocaría ahora, solo para mostrarlo: el definitivo se calcula al guardar.
    public string SiguienteNumero(SerieNumero serie)
    {
        using var conexion = Conexion.Abrir();
        return SiguienteNumero(serie, conexion, null);
    }

    // Prefijo + (mayor de la serie + 1); los de otro formato (LC25-06...) no cuentan.
    // UPDLOCK/HOLDLOCK: quien numere a la vez en la misma serie espera.
    private static string SiguienteNumero(SerieNumero serie, SqlConnection conexion, SqlTransaction? transaccion)
    {
        const string sql = @"
            SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(numero, LEN(@prefijo) + 1, 30) AS INT)), 0) + 1
            FROM NO_CONFORMIDAD WITH (UPDLOCK, HOLDLOCK)
            WHERE tipo_registro = @tipo AND numero LIKE @prefijo + '%';";

        using var comando = new SqlCommand(sql, conexion, transaccion);
        comando.Parameters.AddWithValue("@tipo", serie.TipoRegistro);
        comando.Parameters.AddWithValue("@prefijo", serie.Prefijo);
        return serie.Prefijo + (int)comando.ExecuteScalar();
    }

    // Escritura

    // Crea el registro numerándolo en su serie (sin serie, sin número), con sus acciones. Devuelve el id.
    public int Insertar(NoConformidad nc, IReadOnlyList<AccionNc> acciones, SerieNumero? serie, int usuarioId,
        IReadOnlyList<ArchivoNuevo>? fotosNuevas = null)
    {
        const string sql = @"
            INSERT INTO NO_CONFORMIDAD
                (tipo_registro, numero, fecha_detectado, origen, seccion, tipo,
                 problema, descripcion_causa,
                 fecha_prevista, fecha_fin, cliente, proveedor, proveedor_id, seguridad_alimentaria,
                 mc_pcc_bpm, parametro, operario,
                 capitulo_norma, analisis_causa_raiz,
                 coste_economico, horas_mano_obra,
                 porque_pregunta_1, porque_respuesta_1, porque_pregunta_2, porque_respuesta_2,
                 porque_pregunta_3, porque_respuesta_3, porque_pregunta_4, porque_respuesta_4,
                 porque_pregunta_5, porque_respuesta_5,
                 causa_raiz, causa_raiz_subgrupo, lote, creado_por)
            VALUES
                (@tipo_registro, @numero, @fecha_detectado, @origen, @seccion, @tipo,
                 @problema, @descripcion_causa,
                 @fecha_prevista, @fecha_fin, @cliente,
                 CASE WHEN @proveedor_id IS NULL THEN @proveedor END, @proveedor_id, @seguridad_alimentaria,
                 @mc_pcc_bpm, @parametro, @operario,
                 @capitulo_norma, @analisis_causa_raiz,
                 @coste_economico, @horas_mano_obra,
                 @porque_pregunta_1, @porque_respuesta_1, @porque_pregunta_2, @porque_respuesta_2,
                 @porque_pregunta_3, @porque_respuesta_3, @porque_pregunta_4, @porque_respuesta_4,
                 @porque_pregunta_5, @porque_respuesta_5,
                 @causa_raiz, @causa_raiz_subgrupo, @lote, @usuario);

            -- Como en DEVOLUCION: con trigger no se puede usar OUTPUT INSERTED.id
            SELECT CAST(SCOPE_IDENTITY() AS INT);";

        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        if (serie != null)
            nc = nc with { Numero = SiguienteNumero(serie, conexion, transaccion) };

        int id;
        using (var comando = new SqlCommand(sql, conexion, transaccion))
        {
            AnadirParametros(comando, nc);
            comando.Parameters.AddWithValue("@usuario", usuarioId);
            id = (int)comando.ExecuteScalar();
        }
        GuardarAcciones(id, acciones, conexion, transaccion);
        GuardarFotos(id, fotosNuevas, null, usuarioId, conexion, transaccion);

        transaccion.Commit();
        return id;
    }

    // Guarda la cabecera y sus acciones (con serie, le da número nuevo). false si otro lo ha
    // borrado o guardado mientras tanto; la versión de la cabecera cubre también las acciones.
    public bool Actualizar(NoConformidad nc, IReadOnlyList<AccionNc> acciones, SerieNumero? numerarEn,
        int usuarioId, IReadOnlyList<ArchivoNuevo>? fotosNuevas = null, IReadOnlyList<int>? fotosQuitadas = null)
    {
        const string sql = @"
            UPDATE NO_CONFORMIDAD SET
                tipo_registro = @tipo_registro, numero = @numero, fecha_detectado = @fecha_detectado,
                origen = @origen, seccion = @seccion, tipo = @tipo,
                problema = @problema, descripcion_causa = @descripcion_causa,
                fecha_prevista = @fecha_prevista, fecha_fin = @fecha_fin,
                cliente = @cliente, proveedor_id = @proveedor_id, seguridad_alimentaria = @seguridad_alimentaria,
                -- Enlazada a la lista: se guarda el nombre escrito a mano que tuviera antes (historia de las NC antiguas)
                proveedor = CASE WHEN @proveedor_id IS NULL THEN @proveedor ELSE proveedor END,
                mc_pcc_bpm = @mc_pcc_bpm, parametro = @parametro, operario = @operario,
                capitulo_norma = @capitulo_norma, analisis_causa_raiz = @analisis_causa_raiz,
                coste_economico = @coste_economico, horas_mano_obra = @horas_mano_obra,
                porque_pregunta_1 = @porque_pregunta_1, porque_respuesta_1 = @porque_respuesta_1,
                porque_pregunta_2 = @porque_pregunta_2, porque_respuesta_2 = @porque_respuesta_2,
                porque_pregunta_3 = @porque_pregunta_3, porque_respuesta_3 = @porque_respuesta_3,
                porque_pregunta_4 = @porque_pregunta_4, porque_respuesta_4 = @porque_respuesta_4,
                porque_pregunta_5 = @porque_pregunta_5, porque_respuesta_5 = @porque_respuesta_5,
                causa_raiz = @causa_raiz, causa_raiz_subgrupo = @causa_raiz_subgrupo, lote = @lote
            WHERE id = @id AND version = @version;";

        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        if (numerarEn != null)
            nc = nc with { Numero = SiguienteNumero(numerarEn, conexion, transaccion) };

        int filas;
        using (var comando = new SqlCommand(sql, conexion, transaccion))
        {
            AnadirParametros(comando, nc);
            comando.Parameters.AddWithValue("@id", nc.Id);
            comando.Parameters.Add("@version", System.Data.SqlDbType.Timestamp).Value =
                (object?)nc.Version ?? DBNull.Value;
            filas = comando.ExecuteNonQuery();
        }
        if (filas == 0) return false;
        GuardarAcciones(nc.Id, acciones, conexion, transaccion);
        GuardarFotos(nc.Id, fotosNuevas, fotosQuitadas, usuarioId, conexion, transaccion);

        transaccion.Commit();
        return true;
    }

    // Fotos (NC_FOTO). Se guardan con el resto de la ficha, en la misma transacción: así el correo
    // de las acciones nuevas, que sale después de guardar, ya las lleva.

    public List<AdjuntoInfo> ObtenerFotos(int noConformidadId)
    {
        // Sin el contenido: solo hace falta al abrir una foto
        const string sql = @"
            SELECT f.id, f.nombre_archivo, f.tamano_bytes, f.subido_en, u.nombre
            FROM NC_FOTO f
            JOIN USUARIO u ON u.id = f.usuario_id
            WHERE f.no_conformidad_id = @nc
            ORDER BY f.subido_en, f.id;";

        var fotos = new List<AdjuntoInfo>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@nc", noConformidadId);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            fotos.Add(new AdjuntoInfo(lector.GetInt32(0), lector.GetString(1), lector.GetInt32(2),
                lector.GetDateTime(3), lector.GetString(4)));
        return fotos;
    }

    public byte[] ObtenerContenidoFoto(int fotoId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("SELECT contenido FROM NC_FOTO WHERE id = @id;", conexion);
        comando.Parameters.AddWithValue("@id", fotoId);
        return (byte[])comando.ExecuteScalar()!;
    }

    private static void GuardarFotos(int noConformidadId, IReadOnlyList<ArchivoNuevo>? nuevas, IReadOnlyList<int>? quitadas,
        int usuarioId, SqlConnection conexion, SqlTransaction transaccion)
    {
        foreach (int id in quitadas ?? Array.Empty<int>())
        {
            using var borrar = new SqlCommand(
                "DELETE FROM NC_FOTO WHERE id = @id AND no_conformidad_id = @nc;", conexion, transaccion);
            borrar.Parameters.AddWithValue("@id", id);
            borrar.Parameters.AddWithValue("@nc", noConformidadId);
            borrar.ExecuteNonQuery();
        }

        const string sqlInsertar = @"
            INSERT INTO NC_FOTO (no_conformidad_id, nombre_archivo, tamano_bytes, contenido, usuario_id)
            VALUES (@nc, @nombre, @tamano, @contenido, @usuario);";
        foreach (var foto in nuevas ?? Array.Empty<ArchivoNuevo>())
        {
            using var insertar = new SqlCommand(sqlInsertar, conexion, transaccion);
            insertar.Parameters.AddWithValue("@nc", noConformidadId);
            insertar.Parameters.AddWithValue("@nombre", foto.NombreArchivo);
            insertar.Parameters.AddWithValue("@tamano", foto.Contenido.Length);
            insertar.Parameters.Add("@contenido", System.Data.SqlDbType.VarBinary, -1).Value = foto.Contenido;
            insertar.Parameters.AddWithValue("@usuario", usuarioId);
            insertar.ExecuteNonQuery();
        }
    }

    // Deja en NC_ACCION justo estas acciones, en el orden de la lista.
    private static void GuardarAcciones(int noConformidadId, IReadOnlyList<AccionNc> acciones,
        SqlConnection conexion, SqlTransaction transaccion)
    {
        var guardadas = new List<int>();
        using (var consulta = new SqlCommand(
            "SELECT id FROM NC_ACCION WHERE no_conformidad_id = @nc;", conexion, transaccion))
        {
            consulta.Parameters.AddWithValue("@nc", noConformidadId);
            using var lector = consulta.ExecuteReader();
            while (lector.Read())
                guardadas.Add(lector.GetInt32(0));
        }

        foreach (int id in guardadas.Except(acciones.Select(a => a.Id)))
        {
            using var borrar = new SqlCommand("DELETE FROM NC_ACCION WHERE id = @id;", conexion, transaccion);
            borrar.Parameters.AddWithValue("@id", id);
            borrar.ExecuteNonQuery();
        }

        const string sqlInsertar = @"
            INSERT INTO NC_ACCION (no_conformidad_id, clase, orden, accion, fecha, responsable, observaciones, hecha, prioridad)
            VALUES (@nc, @clase, @orden, @accion, @fecha, @responsable, @observaciones, @hecha, @prioridad);";
        const string sqlActualizar = @"
            UPDATE NC_ACCION SET
                clase = @clase, orden = @orden, accion = @accion, fecha = @fecha,
                responsable = @responsable, observaciones = @observaciones, hecha = @hecha, prioridad = @prioridad
            WHERE id = @id AND no_conformidad_id = @nc;";

        // El orden se cuenta por separado en cada clase (inmediatas 1, 2...; correctoras 1, 2...)
        foreach (var grupo in acciones.GroupBy(a => a.Clase))
        {
            int orden = 0;
            foreach (var accion in grupo)
            {
                bool nueva = accion.Id == 0 || !guardadas.Contains(accion.Id);
                using var comando = new SqlCommand(nueva ? sqlInsertar : sqlActualizar, conexion, transaccion);
                void Valor(string nombre, object? valor) =>
                    comando.Parameters.AddWithValue(nombre, valor ?? DBNull.Value);

                Valor("@nc", noConformidadId);
                Valor("@clase", accion.Clase);
                Valor("@orden", ++orden);
                Valor("@accion", accion.Accion);
                Valor("@fecha", accion.Fecha?.Date);
                Valor("@responsable", accion.Responsable);
                Valor("@observaciones", accion.Observaciones);
                Valor("@hecha", accion.Hecha);
                Valor("@prioridad", accion.Prioridad);
                if (!nueva) Valor("@id", accion.Id);
                comando.ExecuteNonQuery();
            }
        }
    }

    private static void AnadirParametros(SqlCommand comando, NoConformidad nc)
    {
        void Valor(string nombre, object? valor) =>
            comando.Parameters.AddWithValue(nombre, valor ?? DBNull.Value);

        Valor("@tipo_registro", nc.TipoRegistro);
        Valor("@numero", nc.Numero);
        Valor("@fecha_detectado", nc.FechaDetectado.Date);
        Valor("@origen", nc.Origen);
        Valor("@seccion", nc.Seccion);
        Valor("@tipo", nc.Tipo);
        Valor("@problema", nc.Problema);
        Valor("@descripcion_causa", nc.DescripcionCausa);
        Valor("@fecha_prevista", nc.FechaPrevista?.Date);
        Valor("@fecha_fin", nc.FechaFin?.Date);
        Valor("@cliente", nc.Cliente);
        Valor("@proveedor", nc.Proveedor);
        comando.Parameters.Add("@proveedor_id", System.Data.SqlDbType.Int).Value = (object?)nc.ProveedorId ?? DBNull.Value;
        comando.Parameters.Add("@seguridad_alimentaria", System.Data.SqlDbType.Bit).Value = (object?)nc.SeguridadAlimentaria ?? DBNull.Value;
        Valor("@mc_pcc_bpm", nc.McPccBpm);
        Valor("@parametro", nc.Parametro);
        Valor("@operario", nc.Operario);
        Valor("@capitulo_norma", nc.CapituloNorma);
        Valor("@analisis_causa_raiz", nc.AnalisisCausaRaiz);
        Valor("@coste_economico", nc.CosteEconomico);
        Valor("@horas_mano_obra", nc.HorasManoObra);
        for (int i = 0; i < NoConformidad.NumeroPorQues; i++)
        {
            var porQue = nc.PorQues?.ElementAtOrDefault(i);
            Valor("@" + ColumnasPorQue[2 * i], porQue?.Pregunta);
            Valor("@" + ColumnasPorQue[2 * i + 1], porQue?.Respuesta);
        }
        Valor("@causa_raiz", nc.CausaRaiz);
        Valor("@causa_raiz_subgrupo", nc.CausaRaizSubgrupo);
        Valor("@lote", nc.Lote);
    }

    // Bloqueos (quién tiene abierta cada ficha)

    // Bloquea la ficha para este GPE o lo renueva (se queda la de otro si ha caducado). null si es suya; si no, quién la tiene.
    // HOLDLOCK: si dos la abren a la vez, el segundo espera y ve el bloqueo del primero.
    public BloqueoNc? Bloquear(int noConformidadId, int usuarioId, Guid sesion, string equipo, int caducidadSegundos)
    {
        const string sql = @"
            MERGE NC_BLOQUEO WITH (HOLDLOCK) AS b
            USING (SELECT @nc AS no_conformidad_id) AS s ON b.no_conformidad_id = s.no_conformidad_id
            WHEN MATCHED AND (b.sesion = @sesion
                              OR b.ultimo_aviso < DATEADD(SECOND, -@caducidad, SYSDATETIME())) THEN
                UPDATE SET usuario_id = @usuario, sesion = @sesion, equipo = @equipo,
                           abierta_desde = CASE WHEN b.sesion = @sesion THEN b.abierta_desde ELSE SYSDATETIME() END,
                           ultimo_aviso = SYSDATETIME()
            WHEN NOT MATCHED THEN
                INSERT (no_conformidad_id, usuario_id, sesion, equipo, abierta_desde, ultimo_aviso)
                VALUES (@nc, @usuario, @sesion, @equipo, SYSDATETIME(), SYSDATETIME());

            SELECT b.sesion, u.nombre, b.equipo, b.abierta_desde, b.usuario_id
            FROM NC_BLOQUEO b
            JOIN USUARIO u ON u.id = b.usuario_id
            WHERE b.no_conformidad_id = @nc;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@nc", noConformidadId);
        comando.Parameters.AddWithValue("@usuario", usuarioId);
        comando.Parameters.AddWithValue("@sesion", sesion);
        comando.Parameters.AddWithValue("@equipo", equipo);
        comando.Parameters.AddWithValue("@caducidad", caducidadSegundos);

        using var lector = comando.ExecuteReader();
        if (!lector.Read() || lector.GetGuid(0) == sesion)
            return null;

        return new BloqueoNc(
            Usuario: lector.GetString(1),
            Equipo: lector.GetString(2),
            Desde: lector.GetDateTime(3),
            MismoUsuario: lector.GetInt32(4) == usuarioId);
    }

    // Quita el bloqueo al cerrar la ficha, si sigue siendo de este GPE
    public void Desbloquear(int noConformidadId, Guid sesion)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(
            "DELETE FROM NC_BLOQUEO WHERE no_conformidad_id = @nc AND sesion = @sesion;", conexion);
        comando.Parameters.AddWithValue("@nc", noConformidadId);
        comando.Parameters.AddWithValue("@sesion", sesion);
        comando.ExecuteNonQuery();
    }
}
