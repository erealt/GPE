using GPE.Datos;

namespace GPE.Logica;

// Plan de análisis de calidad (Excel PLAN DE ANALISIS 2026, hoja MICRO & FYQ)
public class AnalisisServicio
{
    private readonly AnalisisRepositorio repositorio = new();

    public List<Analisis> ObtenerTodos() => repositorio.ObtenerTodos();

    public List<Analisis> ObtenerDeProducto(int proveedorProductoId) => repositorio.ObtenerDeProducto(proveedorProductoId);

    public List<Analisis> ObtenerDeProductoPropio(string codigo, string descripcion) =>
        repositorio.ObtenerDeProductoPropio(codigo, descripcion);

    public List<ProductoAnalizable> ObtenerProductosAnalizables() => repositorio.ObtenerProductosAnalizables();

    // Los de los proveedores y, detrás, los de TenDB que no están en ninguno (Id 0: el análisis no queda
    // enlazado a un proveedor). error: null, o por qué faltan estos últimos.
    public List<ProductoAnalizable> ObtenerProductosConTenDB(out string? error)
    {
        var todos = repositorio.ObtenerProductosAnalizables();
        var codigos = todos.Select(x => x.Codigo?.Trim()).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        error = null;
        try
        {
            todos.AddRange(new ProveedorServicio().ProductosTerminadosTenDB()
                .Where(t => !codigos.Contains(t.Codigo))
                .Select(t => new ProductoAnalizable(0, t.Codigo, t.Descripcion, t.Origen, false, "PRODUCTO FINAL")));
        }
        catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException)
        {
            error = "No se pudo leer TenDB: faltan los de fabricación propia.";
        }
        return todos;
    }

    // "12 análisis", para la tarjeta del inicio
    public string Resumen()
    {
        int total = repositorio.Contar();
        return total == 0 ? "Sin análisis apuntados" : $"{total} análisis";
    }

    // Largos de las columnas de ANALISIS
    public const int LargoDescripcion = 300;
    public const int LargoLote = 300;
    public const int LargoTotales = 500;
    public const int LargoDetalle = 100;
    public const int LargoResultado = 500;

    private static string? Limpio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    // Quita espacios y deja en null lo vacío
    public static Analisis Normalizar(Analisis a) => a with
    {
        Descripcion = a.Descripcion?.Trim() ?? "",
        Lote = Limpio(a.Lote),
        Caducidad = a.Caducidad?.Date,
        AnalisisTotales = Limpio(a.AnalisisTotales),
        Parametro = Limpio(a.Parametro),
        ParametroDetalle = Limpio(a.ParametroDetalle),
        FechaAnalisis = a.FechaAnalisis?.Date,
        Resultado = Limpio(a.Resultado),
                ProveedorProductoId = a.ProveedorProductoId,
        ProductoCodigo = Limpio(a.ProductoCodigo)
    };

    private const string MensajeModificado =
        "Otra persona ha cambiado o borrado este análisis mientras lo tenías abierto. " +
        "Para no borrar sus cambios, los tuyos no se han guardado.\n\n" +
        "Apunta lo que hayas escrito y vuelve a abrirlo para ver lo último.";

    public bool InformeImportado(string numeroEnsayo) => repositorio.InformeImportado(numeroEnsayo);

    public (string Nombre, byte[] Contenido)? ObtenerInforme(int informeId) => repositorio.ObtenerInforme(informeId);

    // Un informe del laboratorio: el PDF y una fila por ensayo. Devuelve el id de la primera.
    public int GuardarInforme(string numeroEnsayo, string nombreArchivo, byte[] contenido, IReadOnlyCollection<Analisis> filas)
    {
        if (Sesion.UsuarioActual is not Usuario usuario)
            throw new ReglaNegocioException("No hay ningún usuario elegido.");
        if (filas.Count == 0)
            throw new ReglaNegocioException("Marca al menos un ensayo.");
        if (repositorio.InformeImportado(numeroEnsayo))
            throw new ReglaNegocioException($"El informe {numeroEnsayo} ya está importado.");

        var limpias = filas.Select(Normalizar).ToList();
        limpias.ForEach(Comprobar);
        return repositorio.InsertarInforme(numeroEnsayo, nombreArchivo, contenido, limpias, usuario.Id);
    }

    private static void Comprobar(Analisis analisis)
    {
        if (!ListasAnalisis.Tipos.Contains(analisis.Tipo))
            throw new ReglaNegocioException("Elige el tipo: PRODUCTO, MMPP o ENVUELTA.");
        if (analisis.Descripcion == "")
            throw new ReglaNegocioException("Escribe la descripción.");
        if (analisis.FechaAnalisis > DateTime.Today)
            throw new ReglaNegocioException("La fecha del análisis no puede ser de un día que todavía no ha llegado.");
    }

    // Nuevo (Id 0) o corregido. Devuelve el análisis tal como se ha guardado (con su id).
    public Analisis Guardar(Analisis analisis)
    {
        if (Sesion.UsuarioActual is not Usuario usuario)
            throw new ReglaNegocioException("No hay ningún usuario elegido.");

        analisis = Normalizar(analisis);
        Comprobar(analisis);

        if (analisis.Id == 0)
            return analisis with { Id = repositorio.Insertar(analisis, usuario.Id) };
        if (!repositorio.Actualizar(analisis))
            throw new ReglaNegocioException(MensajeModificado);
        return analisis;
    }

    public void Borrar(Analisis analisis)
    {
        if (!repositorio.Borrar(analisis))
            throw new ReglaNegocioException(MensajeModificado);
    }
}
