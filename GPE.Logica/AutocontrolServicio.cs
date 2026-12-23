using GPE.Datos;

namespace GPE.Logica;

// Autocontroles de las máquinas: cada uno se configura en el escritorio y en la tablet hay un parte por máquina,
// día y turno. Cada casilla se guarda al pulsarla.
public class AutocontrolServicio
{
    public static readonly string[] Turnos = ["Mañana", "Tarde", "Noche"];

    // Tipos de casilla, con el nombre que ve Calidad
    public static readonly (string Codigo, string Nombre)[] Tipos =
        [("OK", "OK / NOK"), ("SN", "Sí / No"), ("TXT", "Se escribe"), ("TR", "Teórico y real"), ("TR3", "Teórico y real (3 números)")];

    public const string UnaVezPorTurno = "Una vez por turno";
    public const int MaxNombres = 4;
    public const int LargoNombre = 100, LargoProducto = 200, LargoValor = 100, LargoIncidencias = 2000;

    private readonly AutocontrolRepositorio repositorio = new();

    public List<AutoMaquina> Maquinas() => repositorio.Maquinas();
    // También las quitadas, para consultar lo que se rellenó en ellas
    public List<AutoMaquina> MaquinasConQuitadas() => repositorio.Maquinas(conQuitadas: true);
    public List<AutoHecho> Hechos(DateTime desde, DateTime hasta, int maquinaId = 0) =>
        repositorio.Hechos(desde, hasta, maquinaId, UnaVezPorTurno);
    public List<AutoPunto> Puntos(int maquinaId, int parteId = 0) => repositorio.Puntos(maquinaId, parteId);
    public List<string> Productos() => repositorio.Productos();
    public AutoParte? Parte(int maquinaId, DateTime fecha, string turno) => repositorio.Parte(maquinaId, fecha, turno);
    public List<AutoLote> Lotes(int parteId) => repositorio.Lotes(parteId);
    public Dictionary<int, string> Resultados(int loteId) => repositorio.Resultados(loteId);

    public int CrearParte(int maquinaId, DateTime fecha, string turno)
    {
        if (fecha.Date > DateTime.Today)
            throw new ReglaNegocioException("La fecha no puede ser posterior a hoy.");
        if (!Turnos.Contains(turno))
            throw new ReglaNegocioException("Elige el turno.");
        return repositorio.CrearParte(maquinaId, fecha, turno, Usuario());
    }

    // nombre: la posición en los nombres que pide el autocontrol, desde 0
    public void CambiarNombre(int parteId, int nombre, string? texto)
    {
        if (nombre < 0 || nombre >= MaxNombres) throw new ArgumentOutOfRangeException(nameof(nombre));
        Cambiar(parteId, $"nombre{nombre + 1}", Limpio(texto, LargoNombre));
    }

    public void CambiarTexto(int parteId, DatoParte dato, string? texto)
    {
        var (columna, largo) = dato switch
        {
            DatoParte.Producto => ("producto", LargoProducto),
            DatoParte.Incidencias => ("incidencias", LargoIncidencias),
            DatoParte.MecPeriodo => ("mec_periodo", LargoNombre),
            DatoParte.MecVerifica => ("mec_verifica", LargoNombre),
            _ => throw new ArgumentOutOfRangeException(nameof(dato))
        };
        Cambiar(parteId, columna, Limpio(texto, largo));
    }

    public void CambiarVerificacion(int parteId, VerificacionMecanico punto, bool? correcto)
    {
        string columna = punto switch
        {
            VerificacionMecanico.ProductoProtegido => "mec_protegido",
            VerificacionMecanico.ProductosQuimicos => "mec_quimicos",
            VerificacionMecanico.Herramientas => "mec_herramientas",
            VerificacionMecanico.Piezas => "mec_piezas",
            VerificacionMecanico.Limpieza => "mec_limpieza",
            _ => throw new ArgumentOutOfRangeException(nameof(punto))
        };
        Cambiar(parteId, columna, correcto);
    }

    private void Cambiar(int parteId, string columna, object? valor)
    {
        Usuario();
        repositorio.CambiarDato(parteId, columna, valor);
    }

    public int AnadirLote(int parteId, string? producto, string? lote)
    {
        string nombre = Limpio(producto, LargoProducto)
            ?? throw new ReglaNegocioException("Escribe el producto.");
        if (nombre.Equals(UnaVezPorTurno, StringComparison.OrdinalIgnoreCase))
            throw new ReglaNegocioException("Ese nombre no vale como producto.");
        return repositorio.AnadirLote(parteId, nombre, Limpio(lote, LargoValor), Usuario());
    }

    public int ColumnaFija(int parteId, string nombre) => repositorio.ColumnaFija(parteId, nombre, Usuario());

    public void Marcar(int loteId, AutoPunto punto, string? valor)
    {
        string? limpio = Limpio(valor, LargoValor);
        if (limpio == "|") limpio = null;   // teórico y real, los dos en blanco (las de 3 números también llegan así)
        bool vale = limpio == null || punto.Tipo switch
        {
            "OK" => limpio is "OK" or "NOK",
            "SN" => limpio is "SI" or "NO",
            _ => true
        };
        if (!vale) throw new ReglaNegocioException("Ese valor no vale en esta casilla.");
        repositorio.Marcar(loteId, punto.Id, limpio, Usuario());
    }

    // ---------- Detector de metales ----------

    // Los de la hoja, en su orden
    public static readonly string[] MotivosDetector =
        ["Rutinaria 1-3 horas", "Arranque de línea", "Paro de línea", "Producción interrumpida",
         "Cambio de programa", "Avería del detector", "Verificación calidad"];

    public List<Detector> Detectores() => repositorio.Detectores();

    // El detector que se verifica desde una casilla: la del PCC2 (subgrupo "... Detector de metales") de una máquina
    // que se llama como un detector dado de alta, "Embolsadora (EMB 1)" con el detector "Embolsadora". null si no lo es
    public static Detector? DetectorDe(AutoMaquina maquina, AutoPunto punto, List<Detector> detectores) =>
        punto.AvisoSi != null && punto.Grupo.Contains("detector de metales", StringComparison.OrdinalIgnoreCase)
            ? detectores.FirstOrDefault(d => maquina.Nombre.StartsWith(d.Nombre, StringComparison.OrdinalIgnoreCase))
            : null;
    public List<VerificacionDetector> Verificaciones(DateTime fecha, int detectorId = 0) =>
        repositorio.Verificaciones(fecha, detectorId);

    public void AnadirVerificacion(VerificacionDetector v)
    {
        var momento = v.Fecha.Date + v.Hora;
        if (momento > DateTime.Now.AddMinutes(5))
            throw new ReglaNegocioException("La fecha y la hora no pueden ser posteriores a ahora.");
        var motivos = MotivosDetector.Where(v.Motivos.Contains).ToArray();
        if (motivos.Length == 0)
            throw new ReglaNegocioException("Marca el motivo.");
        repositorio.AnadirVerificacion(v with
        {
            Motivos = motivos,
            Observaciones = Limpio(v.Observaciones, 1000),
            Programa = Limpio(v.Programa, LargoNombre),
            Nombre = Limpio(v.Nombre, LargoNombre) ?? throw new ReglaNegocioException("Escribe tu nombre.")
        }, Usuario());
    }

    public void BorrarVerificacion(int id)
    {
        Usuario();
        repositorio.BorrarVerificacion(id);
    }

    // ---------- Configurador (escritorio, permiso Autocontroles) ----------

    public int Guardar(AutoMaquina maquina, IReadOnlyList<AutoPunto> puntos)
    {
        ExigirPermiso();
        string nombre = Limpio(maquina.Nombre, LargoNombre)
            ?? throw new ReglaNegocioException("Escribe el nombre del autocontrol.");
        if (repositorio.NombreUsado(nombre, maquina.Id))
            throw new ReglaNegocioException($"Ya hay (o hubo) un autocontrol llamado \"{nombre}\". Ponle otro nombre.");

        var limpia = maquina with
        {
            Nombre = nombre,
            Registro = Limpio(maquina.Registro, 30) ?? "",
            Apartados = Lista(maquina.Apartados, 6, "apartados", 500),
            Nombres = Lista(maquina.Nombres, MaxNombres, "nombres", 600),
            Columnas = Lista(maquina.Columnas, 12, "columnas", 500),
            Nota = Limpio(maquina.Nota, 1000)
        };
        if (limpia.Columnas.Contains(UnaVezPorTurno, StringComparer.OrdinalIgnoreCase))
            throw new ReglaNegocioException($"\"{UnaVezPorTurno}\" no vale como nombre de columna.");
        if (puntos.Count == 0)
            throw new ReglaNegocioException("Añade al menos una casilla.");

        int apartados = Math.Max(1, limpia.Apartados.Length);
        var casillas = puntos.Select((p, i) =>
        {
            string texto = Limpio(p.Nombre, 300)
                ?? throw new ReglaNegocioException($"Falta el texto de la casilla {i + 1}.");
            if (!Tipos.Any(t => t.Codigo == p.Tipo))
                throw new ReglaNegocioException($"Elige el tipo de la casilla \"{texto}\".");
            string? aviso = Limpio(p.Aviso, 300);
            // Las columnas en las que no sale: solo posiciones que existen; las de una vez por turno no usan columnas
            var sin = p.UnaVez || limpia.Columnas.Length == 0 ? new List<int>()
                : (p.SinColumnas ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(c => int.TryParse(c, out int n) ? n : 0)
                    .Where(n => n >= 1 && n <= limpia.Columnas.Length).Distinct().Order().ToList();
            if (limpia.Columnas.Length > 0 && sin.Count == limpia.Columnas.Length)
                throw new ReglaNegocioException($"La casilla \"{texto}\" tiene que salir al menos en una columna.");
            return p with
            {
                Nombre = texto,
                Grupo = Limpio(p.Grupo, 100) ?? throw new ReglaNegocioException($"Falta el subgrupo de \"{texto}\"."),
                Apartado = Math.Clamp(p.Apartado, 1, apartados),
                Aviso = aviso,
                SinColumnas = sin.Count == 0 ? null : string.Join(',', sin),
                // El aviso salta al marcar Sí o NOK; en las que se escriben se ve siempre
                AvisoSi = aviso == null ? null : p.Tipo == "SN" ? "SI" : p.Tipo == "OK" ? "NOK" : null
            };
        }).ToList();

        return repositorio.Guardar(limpia, casillas);
    }

    public void Retirar(int maquinaId)
    {
        ExigirPermiso();
        repositorio.Retirar(maquinaId);
    }

    private static string[] Lista(string[] valores, int maximo, string que, int largo)
    {
        var lista = valores.Select(v => v.Trim()).Where(v => v != "").ToArray();
        if (lista.Length > maximo)
            throw new ReglaNegocioException($"Como mucho {maximo} {que}.");
        if (lista.Any(v => v.Contains(';')))
            throw new ReglaNegocioException($"En los {que} no se puede usar \";\".");
        if (lista.Distinct(StringComparer.OrdinalIgnoreCase).Count() != lista.Length)
            throw new ReglaNegocioException($"Hay {que} repetidos.");
        if (string.Join(';', lista).Length > largo)
            throw new ReglaNegocioException($"Los {que} son demasiado largos.");
        return lista;
    }

    private static void ExigirPermiso()
    {
        Usuario();
        if (!Sesion.TieneRol(Rol.Autocontroles))
            throw new ReglaNegocioException("Para configurar los autocontroles hace falta el permiso Autocontroles.");
    }

    private static string? Limpio(string? texto, int largo)
    {
        string? limpio = string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
        if (limpio?.Length > largo)
            throw new ReglaNegocioException($"No puede pasar de {largo} caracteres.");
        return limpio;
    }

    private static int Usuario() =>
        Sesion.UsuarioActual?.Id ?? throw new ReglaNegocioException("No hay ningún usuario elegido.");
}

public enum DatoParte { Producto, Incidencias, MecPeriodo, MecVerifica }

public enum VerificacionMecanico { ProductoProtegido, ProductosQuimicos, Herramientas, Piezas, Limpieza }
