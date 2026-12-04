using GPE.Datos;

namespace GPE.Logica;

// Copias diarias en el servidor (GPE.Avisos --copia-diaria, tarea "GPE - Copia diaria"), por si un día la aplicación falla.
// En la carpeta compartida de calidad (GPE_COPIA_EXCEL), cada Excel con su formato y siempre con el mismo nombre (se
// sobrescribe cada día, porque cada uno lleva todo lo de la aplicación):
// - "INCIDENCIAS Y NO CONFORMIDADES - CALIDAD.xlsx": incidencias y NC, y controles de agua
// - "CONTROL FRAGILES CP-RG02.xlsx": el control de frágiles
// - "MT-RG21 - MANTENIMIENTO DE INSTALACIONES.xlsx": el mantenimiento de instalaciones
// - "CHEQUEOS DIARIOS.xlsx": la rutina del supervisor de calidad
// - "PLAN DE ANALISIS 2027.xlsx": el plan de análisis, uno por año
// Y la copia de seguridad de la base de datos (.bak), en la carpeta de copias de SQL Server y, si se indica, también
// en otra carpeta (GPE_COPIA_BASE): esa sí una por día, y se guardan las últimas CopiasGuardadas.
public static class CopiaSemanalServicio
{
    public const int CopiasGuardadas = 15;

    private const string NombreExcel = "INCIDENCIAS Y NO CONFORMIDADES - CALIDAD";
    private const string NombreFragiles = "CONTROL FRAGILES CP-RG02";
    private const string NombreMantenimiento = "MT-RG21 - MANTENIMIENTO DE INSTALACIONES";
    private const string NombreChequeos = "CHEQUEOS DIARIOS";
    private const string NombreBase = "GPE-diaria-";

    public static string Plantilla => Path.Combine(AppContext.BaseDirectory, "Plantilla", "MT-RG09.xlsx");
    public static string PlantillaFragiles => Path.Combine(AppContext.BaseDirectory, "Plantilla", "CP-RG02.xlsx");
    public static string PlantillaMantenimiento => Path.Combine(AppContext.BaseDirectory, "Plantilla", "MT-RG21.xlsx");
    public static string PlantillaChequeos => Path.Combine(AppContext.BaseDirectory, "Plantilla", "CHEQUEOS DIARIOS.xlsx");
    public static string PlantillaAnalisis => Path.Combine(AppContext.BaseDirectory, "Plantilla", "PLAN DE ANALISIS.xlsx");

    // Devuelve dónde ha dejado el Excel, cuántos registros lleva y cuántos controles de agua
    public static (string Ruta, int Registros, int ControlesAgua) CopiarExcel()
    {
        var (ruta, (registros, agua)) = Escribir(NombreExcel, temporal => ExcelCalidad.Generar(Plantilla, temporal));
        return (ruta, registros, agua);
    }

    // El control de frágiles en su Excel, con una hoja nueva por cada mes de la aplicación (ExcelFragiles).
    // Devuelve dónde lo ha dejado y los nombres de las hojas nuevas.
    public static (string Ruta, List<string> HojasNuevas) CopiarFragiles() =>
        Escribir(NombreFragiles, temporal => ExcelFragiles.Generar(PlantillaFragiles, temporal));

    // El mantenimiento de instalaciones en su Excel, una hoja por año (ExcelMantenimiento).
    // Devuelve dónde lo ha dejado y las hojas (años) escritas.
    public static (string Ruta, List<string> Hojas) CopiarMantenimiento() =>
        Escribir(NombreMantenimiento, temporal => ExcelMantenimiento.Generar(PlantillaMantenimiento, temporal));

    // Los chequeos diarios en su Excel, con una hoja nueva por cada día de la aplicación (ExcelChequeos).
    // Devuelve dónde lo ha dejado y los nombres de las hojas nuevas.
    public static (string Ruta, List<string> HojasNuevas) CopiarChequeos() =>
        Escribir(NombreChequeos, temporal => ExcelChequeos.Generar(PlantillaChequeos, temporal));

    // El plan de análisis del año en curso ("PLAN DE ANALISIS 2027.xlsx"), rehecho cada día con lo de ese año.
    // Si ya existe el del año anterior también se rehace, por si se apunta tarde un análisis de ese año
    // (en enero, uno de diciembre). Los de cada año se quedan: no se borran.
    // Devuelve cada Excel escrito con cuántos análisis lleva.
    public static List<(string Ruta, int Analisis)> CopiarAnalisis()
    {
        string carpeta = CarpetaExcel();
        var escritos = new List<(string, int)>();
        int esteAnio = DateTime.Today.Year;
        foreach (int anio in new[] { esteAnio - 1, esteAnio })
        {
            string nombre = $"PLAN DE ANALISIS {anio}";
            if (anio < esteAnio && !File.Exists(Path.Combine(carpeta, nombre + ".xlsx"))) continue;
            escritos.Add(Escribir(nombre, temporal => ExcelAnalisis.Generar(PlantillaAnalisis, temporal, anio)));
        }
        return escritos;
    }

    // Devuelve dónde ha dejado la copia (o las dos copias)
    public static List<string> CopiarBaseDatos()
    {
        string ruta = new CopiaSeguridadRepositorio().HacerCopia(NombreBase);
        var rutas = new List<string> { ruta };
        BorrarAntiguas(Path.GetDirectoryName(ruta)!, NombreBase + "*.bak");

        string? otra = Carpeta("GPE_COPIA_BASE");
        if (otra != null)
        {
            Directory.CreateDirectory(otra);
            string copia = Path.Combine(otra, Path.GetFileName(ruta));
            File.Copy(ruta, copia, overwrite: true);
            BorrarAntiguas(otra, NombreBase + "*.bak");
            rutas.Add(copia);
        }
        return rutas;
    }

    // Prepara el Excel fuera y al final lo pone en la carpeta de calidad con su nombre (sobrescribe el del día
    // anterior): allí nunca queda un Excel a medias. Si alguien lo tiene abierto, falla y queda el de ayer.
    // Borra también las copias con fecha de cuando se guardaba una por día ("... (copia del 2026-12-04).xlsx").
    private static (string Ruta, T Resultado) Escribir<T>(string nombre, Func<string, T> generar)
    {
        string carpeta = CarpetaExcel();
        string temporal = Path.Combine(Path.GetTempPath(), $"GPE-{Guid.NewGuid():N}.xlsx");
        try
        {
            T resultado = generar(temporal);
            string ruta = Path.Combine(carpeta, nombre + ".xlsx");
            File.Copy(temporal, ruta, overwrite: true);
            foreach (string vieja in Directory.GetFiles(carpeta, nombre + " (copia del *).xlsx"))
                File.Delete(vieja);
            return (ruta, resultado);
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    private static string CarpetaExcel()
    {
        string carpeta = Carpeta("GPE_COPIA_EXCEL")
            ?? throw new InvalidOperationException("Falta la variable GPE_COPIA_EXCEL (carpeta de calidad donde se deja el Excel).");
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    private static string? Carpeta(string variable)
    {
        string? valor = Environment.GetEnvironmentVariable(variable)?.Trim();
        return string.IsNullOrEmpty(valor) ? null : valor;
    }

    // Llevan la fecha en el nombre (aaaa-mm-dd): por orden de nombre, las últimas son las más recientes
    private static void BorrarAntiguas(string carpeta, string patron)
    {
        foreach (string archivo in Directory.GetFiles(carpeta, patron).OrderByDescending(Path.GetFileName).Skip(CopiasGuardadas))
            File.Delete(archivo);
    }
}
