using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Un autocontrol configurado. Apartados vacío = todo seguido; Columnas vacío = una columna por producto/lote.
public record AutoMaquina(int Id, string Nombre, string Registro, string[] Apartados, string[] Nombres,
    string[] Columnas, string? Nota, bool Mecanicos);

// Una casilla. Tipo: "OK" (OK/NOK), "SN" (sí/no), "TXT" (se escribe) o "TR" (teórico y real). 
// Aviso se enseña al marcar AvisoSi. ComparaCon: la casilla que tiene que coincidir.
public record AutoPunto
{
    public int Id { get; init; }   // en el configurador, negativo = todavía sin guardar
    public int Apartado { get; init; } = 1;
    public string Grupo { get; init; } = "";
    public string Nombre { get; init; } = "";
    public string Tipo { get; init; } = "OK";
    public bool UnaVez { get; init; }
    public string? Aviso { get; init; }
    public string? AvisoSi { get; init; }
    public int? ComparaCon { get; init; }
    // Posiciones de las columnas fijas en las que NO se rellena. null = en todas.
    public string? SinColumnas { get; init; }

    public bool SaleEn(int columna) =>
        string.IsNullOrEmpty(SinColumnas) || !SinColumnas.Split(',').Contains(columna.ToString());
}

// Una columna de la hoja: un producto/lote, un momento fijo o la de "una vez por turno"
public record AutoLote(int Id, string Producto, string? Lote);

// Un parte en la lista de los hechos. MaquinaId sirve para abrirlo aunque el autocontrol ya se haya quitado.
public record AutoHecho(int Id, int MaquinaId, string Maquina, DateTime Fecha, string Turno, string Quien,
    string Producto, int Nok, string Incidencias);

public record AutoParte
{
    public int Id { get; init; }
    public string?[] Nombres { get; init; } = new string?[4];
    public string? Producto { get; init; }
    public string? Incidencias { get; init; }
    public string? MecPeriodo { get; init; }
    public bool? MecProtegido { get; init; }
    public bool? MecQuimicos { get; init; }
    public bool? MecHerramientas { get; init; }
    public bool? MecPiezas { get; init; }
    public bool? MecLimpieza { get; init; }
    public string? MecVerifica { get; init; }
}

// Un detector de metales y los mm de sus testigos
public record Detector(int Id, string Nombre, decimal Ferrico, decimal NoFerrico, decimal Inox);

// Una fila del registro del detector. Ferrico, NoFerrico, Inox: true = OK
public record VerificacionDetector(int Id, int DetectorId, DateTime Fecha, TimeSpan Hora, string[] Motivos,
    bool Ferrico, bool NoFerrico, bool Inox, string? Observaciones, string? Programa, string Nombre,
    int? LoteId = null);   // el producto del autocontrol desde el que se apuntó

// Autocontroles de las máquinas
public class AutocontrolRepositorio
{
    public List<AutoMaquina> Maquinas(bool conQuitadas = false) => Leer(
        @"SELECT id, nombre, registro, apartados, nombres, columnas, nota, mecanicos
          FROM AUTO_MAQUINA WHERE activo = 1 OR @quitadas = 1 ORDER BY nombre;",
        l => new AutoMaquina(l.GetInt32(0), l.GetString(1), l.GetString(2), Lista(Texto(l, 3)), Lista(Texto(l, 4)),
            Lista(Texto(l, 5)), Texto(l, 6), l.GetBoolean(7)),
        ("@quitadas", conQuitadas));

    // Las casillas en uso y, con un parte, también las que ya se quitaron pero él tiene rellenadas
    public List<AutoPunto> Puntos(int maquinaId, int parteId = 0) => Leer(@"
        SELECT p.id, p.apartado, p.grupo, p.nombre, p.tipo, p.una_vez, p.aviso, p.aviso_si, p.compara_con, p.sin_columnas
        FROM AUTO_PUNTO p
        WHERE p.maquina_id = @maquina
          AND (p.activo = 1 OR EXISTS (SELECT 1 FROM AUTO_RESULTADO r JOIN AUTO_LOTE l ON l.id = r.lote_id
                                       WHERE r.punto_id = p.id AND l.parte_id = @parte))
        ORDER BY p.apartado, p.orden, p.id;",
        l => new AutoPunto
        {
            Id = l.GetInt32(0), Apartado = l.GetByte(1), Grupo = l.GetString(2), Nombre = l.GetString(3),
            Tipo = l.GetString(4), UnaVez = l.GetBoolean(5), Aviso = Texto(l, 6), AvisoSi = Texto(l, 7),
            ComparaCon = l.IsDBNull(8) ? null : l.GetInt32(8), SinColumnas = Texto(l, 9)
        },
        ("@maquina", maquinaId), ("@parte", parteId));

    public List<string> Productos() => Leer("SELECT DISTINCT nombre FROM PRODUCTO ORDER BY nombre;", l => l.GetString(0));

    public AutoParte? Parte(int maquinaId, DateTime fecha, string turno) => Leer(@"
        SELECT id, nombre1, nombre2, nombre3, nombre4, producto, incidencias, mec_periodo, mec_protegido,
               mec_quimicos, mec_herramientas, mec_piezas, mec_limpieza, mec_verifica
        FROM AUTO_PARTE WHERE maquina_id = @maquina AND fecha = @fecha AND turno = @turno;",
        l =>
        {
            bool? B(int i) => l.IsDBNull(i) ? null : l.GetBoolean(i);
            return new AutoParte
            {
                Id = l.GetInt32(0), Nombres = [Texto(l, 1), Texto(l, 2), Texto(l, 3), Texto(l, 4)], Producto = Texto(l, 5),
                Incidencias = Texto(l, 6), MecPeriodo = Texto(l, 7), MecProtegido = B(8), MecQuimicos = B(9),
                MecHerramientas = B(10), MecPiezas = B(11), MecLimpieza = B(12), MecVerifica = Texto(l, 13)
            };
        },
        ("@maquina", maquinaId), ("@fecha", fecha.Date), ("@turno", turno)).FirstOrDefault();

    public List<AutoLote> Lotes(int parteId) => Leer(
        "SELECT id, producto, lote FROM AUTO_LOTE WHERE parte_id = @id ORDER BY id;",
        l => new AutoLote(l.GetInt32(0), l.GetString(1), Texto(l, 2)), ("@id", parteId));

    // Casillas de una columna, por punto
    public Dictionary<int, string> Resultados(int loteId) => Leer(
        "SELECT punto_id, valor FROM AUTO_RESULTADO WHERE lote_id = @id;",
        l => (Punto: l.GetInt32(0), Valor: l.GetString(1)), ("@id", loteId))
        .ToDictionary(r => r.Punto, r => r.Valor);

    // Los partes de esas fechas, el más reciente primero. maquinaId 0 = todos los autocontroles.
    // Producto: el apuntado en el parte o, si las columnas son productos/lotes, los que tiene.
    public List<AutoHecho> Hechos(DateTime desde, DateTime hasta, int maquinaId, string unaVez) => Leer(@"
        SELECT p.id, m.id, m.nombre, p.fecha, p.turno,
               CONCAT_WS(', ', NULLIF(p.nombre1, ''), NULLIF(p.nombre2, ''), NULLIF(p.nombre3, ''), NULLIF(p.nombre4, '')),
               CASE WHEN m.columnas IS NOT NULL THEN p.producto ELSE
                    (SELECT STRING_AGG(CAST(CONCAT_WS(' ', l.producto, l.lote) AS NVARCHAR(MAX)), ', ')
                     FROM AUTO_LOTE l WHERE l.parte_id = p.id AND l.producto <> @unaVez) END,
               (SELECT COUNT(*) FROM AUTO_RESULTADO r JOIN AUTO_LOTE l ON l.id = r.lote_id
                WHERE l.parte_id = p.id AND r.valor = 'NOK'),
               p.incidencias
        FROM AUTO_PARTE p JOIN AUTO_MAQUINA m ON m.id = p.maquina_id
        WHERE p.fecha BETWEEN @desde AND @hasta AND (@maquina = 0 OR m.id = @maquina)
        ORDER BY p.fecha DESC, m.nombre, p.turno;",
        l => new AutoHecho(l.GetInt32(0), l.GetInt32(1), l.GetString(2), l.GetDateTime(3), l.GetString(4),
            Texto(l, 5) ?? "", Texto(l, 6) ?? "", l.GetInt32(7), Texto(l, 8) ?? ""),
        ("@desde", desde.Date), ("@hasta", hasta.Date), ("@maquina", maquinaId), ("@unaVez", unaVez));

    // El parte se crea al apuntar lo primero
    public int CrearParte(int maquinaId, DateTime fecha, string turno, int usuarioId) => Leer(@"
        INSERT INTO AUTO_PARTE (maquina_id, fecha, turno, creado_por)
        SELECT @maquina, @fecha, @turno, @usuario
        WHERE NOT EXISTS (SELECT 1 FROM AUTO_PARTE WITH (UPDLOCK, HOLDLOCK)
                          WHERE maquina_id = @maquina AND fecha = @fecha AND turno = @turno);
        SELECT id FROM AUTO_PARTE WHERE maquina_id = @maquina AND fecha = @fecha AND turno = @turno;",
        l => l.GetInt32(0),
        ("@maquina", maquinaId), ("@fecha", fecha.Date), ("@turno", turno), ("@usuario", usuarioId)).First();

    // Un solo dato de la cabecera, para que dos tablets no se pisen lo que escribe cada una.
    // La columna viene de la lista fija del servicio, nunca de lo que escriba nadie.
    public void CambiarDato(int parteId, string columna, object? valor) => Ejecutar(
        $"UPDATE AUTO_PARTE SET {columna} = @valor WHERE id = @id;", ("@id", parteId), ("@valor", valor));

    public int AnadirLote(int parteId, string producto, string? lote, int usuarioId) => Leer(
        @"INSERT INTO AUTO_LOTE (parte_id, producto, lote, creado_por) VALUES (@parte, @producto, @lote, @usuario);
          SELECT id FROM AUTO_LOTE WHERE id = SCOPE_IDENTITY();",
        l => l.GetInt32(0), ("@parte", parteId), ("@producto", producto), ("@lote", lote), ("@usuario", usuarioId)).First();

    // Las columnas fijas y la de "una vez por turno": una sola de cada nombre en el parte
    public int ColumnaFija(int parteId, string nombre, int usuarioId) => Leer(@"
        INSERT INTO AUTO_LOTE (parte_id, producto, creado_por)
        SELECT @parte, @nombre, @usuario
        WHERE NOT EXISTS (SELECT 1 FROM AUTO_LOTE WITH (UPDLOCK, HOLDLOCK) WHERE parte_id = @parte AND producto = @nombre);
        SELECT TOP 1 id FROM AUTO_LOTE WHERE parte_id = @parte AND producto = @nombre ORDER BY id;",
        l => l.GetInt32(0), ("@parte", parteId), ("@nombre", nombre), ("@usuario", usuarioId)).First();

    // valor null = dejar la casilla en blanco
    public void Marcar(int loteId, int puntoId, string? valor, int usuarioId) => Ejecutar(valor == null
        ? "DELETE FROM AUTO_RESULTADO WHERE lote_id = @lote AND punto_id = @punto;"
        : @"UPDATE AUTO_RESULTADO SET valor = @valor, creado_por = @usuario, creado_en = SYSDATETIME()
            WHERE lote_id = @lote AND punto_id = @punto;
            IF @@ROWCOUNT = 0
                INSERT INTO AUTO_RESULTADO (lote_id, punto_id, valor, creado_por) VALUES (@lote, @punto, @valor, @usuario);",
        ("@lote", loteId), ("@punto", puntoId), ("@valor", valor), ("@usuario", usuarioId));

    // ---------- Configurador ----------

    public int Guardar(AutoMaquina maquina, IReadOnlyList<AutoPunto> puntos)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        SqlCommand Orden(string sql, params (string, object?)[] parametros)
        {
            var comando = Comando(conexion, sql, parametros);
            comando.Transaction = transaccion;
            return comando;
        }

        (string, object?)[] datos =
        [
            ("@id", maquina.Id), ("@nombre", maquina.Nombre), ("@registro", maquina.Registro),
            ("@apartados", Unida(maquina.Apartados)), ("@nombres", Unida(maquina.Nombres)),
            ("@columnas", Unida(maquina.Columnas)), ("@nota", maquina.Nota), ("@mecanicos", maquina.Mecanicos)
        ];
        int id = maquina.Id;
        if (id == 0)
        {
            using var comando = Orden(@"INSERT INTO AUTO_MAQUINA (nombre, registro, apartados, nombres, columnas, nota, mecanicos)
                VALUES (@nombre, @registro, @apartados, @nombres, @columnas, @nota, @mecanicos);
                SELECT CAST(SCOPE_IDENTITY() AS INT);", datos);
            id = (int)comando.ExecuteScalar()!;
        }
        else
        {
            using var comando = Orden(@"UPDATE AUTO_MAQUINA SET nombre = @nombre, registro = @registro, apartados = @apartados,
                nombres = @nombres, columnas = @columnas, nota = @nota, mecanicos = @mecanicos WHERE id = @id;", datos);
            comando.ExecuteNonQuery();
        }

        // Lo que había en uso, y si se ha rellenado alguna vez
        var antes = new Dictionary<int, (string Grupo, string Nombre, string Tipo, bool UnaVez, bool Usada)>();
        using (var comando = Orden(@"SELECT p.id, p.grupo, p.nombre, p.tipo, p.una_vez,
                CAST(CASE WHEN EXISTS (SELECT 1 FROM AUTO_RESULTADO r WHERE r.punto_id = p.id) THEN 1 ELSE 0 END AS BIT)
            FROM AUTO_PUNTO p WHERE p.maquina_id = @id AND p.activo = 1;", ("@id", id)))
        using (var lector = comando.ExecuteReader())
            while (lector.Read())
                antes[lector.GetInt32(0)] = (lector.GetString(1), lector.GetString(2), lector.GetString(3),
                    lector.GetBoolean(4), lector.GetBoolean(5));

        void Retirar(int puntoId)
        {
            using var comando = Orden(antes[puntoId].Usada
                ? "UPDATE AUTO_PUNTO SET activo = 0 WHERE id = @id;"
                : "DELETE FROM AUTO_PUNTO WHERE id = @id;", ("@id", puntoId));
            comando.ExecuteNonQuery();
        }

        foreach (int quitada in antes.Keys.Except(puntos.Select(p => p.Id)).ToList())
            Retirar(quitada);

        var ids = new Dictionary<int, int>();   // id del configurador -> id guardado
        for (int i = 0; i < puntos.Count; i++)
        {
            var p = puntos[i];
            bool existe = antes.TryGetValue(p.Id, out var a);
            bool otra = existe && a.Usada && (a.Grupo, a.Nombre, a.Tipo, a.UnaVez) != (p.Grupo, p.Nombre, p.Tipo, p.UnaVez);
            if (otra) Retirar(p.Id);

            (string, object?)[] casilla =
            [
                ("@id", p.Id), ("@maquina", id), ("@apartado", p.Apartado), ("@grupo", p.Grupo), ("@nombre", p.Nombre),
                ("@tipo", p.Tipo), ("@unaVez", p.UnaVez), ("@aviso", p.Aviso), ("@avisoSi", p.AvisoSi), ("@sinColumnas", p.SinColumnas),
                ("@orden", (i + 1) * 10)
            ];
            if (existe && !otra)
            {
                using var comando = Orden(@"UPDATE AUTO_PUNTO SET apartado = @apartado, grupo = @grupo, nombre = @nombre,
                    tipo = @tipo, una_vez = @unaVez, aviso = @aviso, aviso_si = @avisoSi,
                    sin_columnas = @sinColumnas, orden = @orden WHERE id = @id;", casilla);
                comando.ExecuteNonQuery();
                ids[p.Id] = p.Id;
            }
            else
            {
                using var comando = Orden(@"INSERT INTO AUTO_PUNTO (maquina_id, apartado, grupo, nombre, tipo, una_vez, aviso, aviso_si, sin_columnas, orden)
                    VALUES (@maquina, @apartado, @grupo, @nombre, @tipo, @unaVez, @aviso, @avisoSi, @sinColumnas, @orden);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);", casilla);
                ids[p.Id] = (int)comando.ExecuteScalar()!;
            }
        }

        // Con todas guardadas ya se sabe el id de la casilla con la que se compara cada una
        foreach (var p in puntos)
        {
            using var comando = Orden("UPDATE AUTO_PUNTO SET compara_con = @otra WHERE id = @id;", ("@id", ids[p.Id]),
                ("@otra", p.ComparaCon is int o && ids.TryGetValue(o, out int nueva) ? nueva : null));
            comando.ExecuteNonQuery();
        }

        transaccion.Commit();
        return id;
    }

    // Deja de salir en las tablets; sus partes se guardan
    public void Retirar(int maquinaId) => Ejecutar("UPDATE AUTO_MAQUINA SET activo = 0 WHERE id = @id;", ("@id", maquinaId));

    public bool NombreUsado(string nombre, int menosId) => Leer(
        "SELECT id FROM AUTO_MAQUINA WHERE nombre = @nombre AND id <> @id;",
        l => l.GetInt32(0), ("@nombre", nombre), ("@id", menosId)).Count > 0;

    // ---------- Detector de metales ----------

    public List<Detector> Detectores() => Leer(
        "SELECT id, nombre, ferrico, no_ferrico, inox FROM DETECTOR WHERE activo = 1 ORDER BY orden, nombre;",
        l => new Detector(l.GetInt32(0), l.GetString(1), l.GetDecimal(2), l.GetDecimal(3), l.GetDecimal(4)));

    // Las de un día, por hora. detectorId 0 = todos los detectores
    public List<VerificacionDetector> Verificaciones(DateTime fecha, int detectorId) => Leer(@"
        SELECT v.id, v.detector_id, v.fecha, v.hora, v.motivos, v.ferrico, v.no_ferrico, v.inox,
               v.observaciones, v.programa, v.nombre, v.lote_id
        FROM DETECTOR_VERIFICACION v JOIN DETECTOR d ON d.id = v.detector_id
        WHERE v.fecha = @fecha AND (@detector = 0 OR v.detector_id = @detector)
        ORDER BY d.orden, v.hora, v.id;",
        l => new VerificacionDetector(l.GetInt32(0), l.GetInt32(1), l.GetDateTime(2), l.GetTimeSpan(3), Lista(l.GetString(4)),
            l.GetBoolean(5), l.GetBoolean(6), l.GetBoolean(7), Texto(l, 8), Texto(l, 9), l.GetString(10),
            l.IsDBNull(11) ? null : l.GetInt32(11)),
        ("@fecha", fecha.Date), ("@detector", detectorId));

    public void AnadirVerificacion(VerificacionDetector v, int usuarioId) => Ejecutar(@"
        INSERT INTO DETECTOR_VERIFICACION (detector_id, fecha, hora, motivos, ferrico, no_ferrico, inox,
                                           observaciones, programa, nombre, creado_por, lote_id)
        VALUES (@detector, @fecha, @hora, @motivos, @ferrico, @noFerrico, @inox, @observaciones, @programa, @nombre, @usuario, @lote);",
        ("@detector", v.DetectorId), ("@fecha", v.Fecha.Date), ("@hora", v.Hora), ("@motivos", Unida(v.Motivos)),
        ("@ferrico", v.Ferrico), ("@noFerrico", v.NoFerrico), ("@inox", v.Inox), ("@observaciones", v.Observaciones),
        ("@programa", v.Programa), ("@nombre", v.Nombre), ("@usuario", usuarioId), ("@lote", v.LoteId));

    public void BorrarVerificacion(int id) =>
        Ejecutar("DELETE FROM DETECTOR_VERIFICACION WHERE id = @id;", ("@id", id));

    private static string? Texto(SqlDataReader l, int i) => l.IsDBNull(i) ? null : l.GetString(i);

    private static string[] Lista(string? texto) =>
        texto?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    private static string? Unida(string[] lista) => lista.Length == 0 ? null : string.Join(';', lista);

    private static List<T> Leer<T>(string sql, Func<SqlDataReader, T> fila, params (string, object?)[] parametros)
    {
        using var conexion = Conexion.Abrir();
        using var comando = Comando(conexion, sql, parametros);
        using var lector = comando.ExecuteReader();
        var filas = new List<T>();
        while (lector.Read()) filas.Add(fila(lector));
        return filas;
    }

    private static void Ejecutar(string sql, params (string, object?)[] parametros)
    {
        using var conexion = Conexion.Abrir();
        using var comando = Comando(conexion, sql, parametros);
        comando.ExecuteNonQuery();
    }

    private static SqlCommand Comando(SqlConnection conexion, string sql, (string Nombre, object? Valor)[] parametros)
    {
        var comando = new SqlCommand(sql, conexion);
        foreach (var (nombre, valor) in parametros)
            comando.Parameters.AddWithValue(nombre, valor ?? DBNull.Value);
        return comando;
    }
}
