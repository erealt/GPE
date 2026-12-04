using GPE.Datos;

namespace GPE.Logica;

// Copias diarias en el servidor (GPE.Avisos --copia-diaria, tarea "GPE - Copia diaria"), por si un día la aplicación falla:
// - el Excel de calidad (incidencias y NC, y controles de agua) con su formato, en su carpeta compartida (GPE_COPIA_EXCEL)
// - el Excel del control de frágiles (CP-RG02), en la misma carpeta
// - el Excel del mantenimiento de instalaciones (MT-RG21), en la misma carpeta
// - el Excel de los chequeos diarios (rutina del supervisor de calidad), en la misma carpeta
// - el Excel del plan de análisis, uno por año ("PLAN DE ANALISIS 2027.xlsx"), que se va rehaciendo cada día
// - la copia de seguridad de la base de datos (.bak), en la carpeta de copias de SQL Server y, si se indica,
//   también en otra carpeta (GPE_COPIA_BASE)
// De cada una se guardan las últimas CopiasGuardadas (una por día) y las anteriores se borran.
public static class CopiaSemanalServicio
{
    public const int CopiasGuardadas = 15;

    private const string NombreExcel = "INCIDENCIAS Y NO CONFORMIDADES - CALIDAD (copia del ";
    private const string NombreFragiles = "CONTROL FRAGILES CP-RG02 (copia del ";
    private const string NombreMantenimiento = "MT-RG21 - MANTENIMIENTO DE INSTALACIONES (copia del ";
    private const string NombreChequeos = "CHEQUEOS DIARIOS (copia del ";
    private const string NombreBase = "GPE-diaria-";

    public static string Plantilla => Path.Combine(AppContext.BaseDirectory, "Plantilla", "MT-RG09.xlsx");
    public static string PlantillaFragiles => Path.Combine(AppContext.BaseDirectory, "Plantilla", "CP-RG02.xlsx");
    public static string PlantillaMantenimiento => Path.Combine(AppContext.BaseDirectory, "Plantilla", "MT-RG21.xlsx");
    public static string PlantillaChequeos => Path.Combine(AppContext.BaseDirectory, "Plantilla", "CHEQUEOS DIARIOS.xlsx");
    public static string PlantillaAnalisis => Path.Combine(AppContext.BaseDirectory, "Plantilla", "PLAN DE ANALISIS.xlsx");

    // Devuelve dónde ha dejado el Excel, cuántos registros lleva y cuántos controles de agua
    public static (string Ruta, int Registros, int ControlesAgua) CopiarExcel()
    {
        string carpeta = Carpeta("GPE_COPIA_EXCEL")
            ?? throw new InvalidOperationException("Falta la variable GPE_COPIA_EXCEL (carpeta de calidad donde se deja el Excel).");
        Directory.CreateDirectory(carpeta);

        // Se prepara fuera y se copia al final: en la carpeta de calidad nunca queda un Excel a medias
        string temporal = Path.Combine(Path.GetTempPath(), $"GPE-copia-{Guid.NewGuid():N}.xlsx");
        try
        {
            var (registros, agua) = ExcelCalidad.Generar(Plantilla, temporal);
            string ruta = Path.Combine(carpeta, $"{NombreExcel}{DateTime.Today:yyyy-MM-dd}).xlsx");
            File.Copy(temporal, ruta, overwrite: true);
            BorrarAntiguas(carpeta, NombreExcel + "*.xlsx");
            return (ruta, registros, agua);
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    // El control de frágiles en su Excel, con una hoja nueva por cada mes de la aplicación (ExcelFragiles).
    // Devuelve dónde lo ha dejado y los nombres de las hojas nuevas.
    public static (string Ruta, List<string> HojasNuevas) CopiarFragiles()
    {
        string carpeta = Carpeta("GPE_COPIA_EXCEL")
            ?? throw new InvalidOperationException("Falta la variable GPE_COPIA_EXCEL (carpeta de calidad donde se deja el Excel).");
        Directory.CreateDirectory(carpeta);

        string temporal = Path.Combine(Path.GetTempPath(), $"GPE-fragiles-{Guid.NewGuid():N}.xlsx");
        try
        {
            var hojas = ExcelFragiles.Generar(PlantillaFragiles, temporal);
            string ruta = Path.Combine(carpeta, $"{NombreFragiles}{DateTime.Today:yyyy-MM-dd}).xlsx");
            File.Copy(temporal, ruta, overwrite: true);
            BorrarAntiguas(carpeta, NombreFragiles + "*.xlsx");
            return (ruta, hojas);
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    // El mantenimiento de instalaciones en su Excel, una hoja por año (ExcelMantenimiento).
    // Devuelve dónde lo ha dejado y las hojas (años) escritas.
    public static (string Ruta, List<string> Hojas) CopiarMantenimiento()
    {
        string carpeta = Carpeta("GPE_COPIA_EXCEL")
            ?? throw new InvalidOperationException("Falta la variable GPE_COPIA_EXCEL (carpeta de calidad donde se deja el Excel).");
        Directory.CreateDirectory(carpeta);

        string temporal = Path.Combine(Path.GetTempPath(), $"GPE-mantenimiento-{Guid.NewGuid():N}.xlsx");
        try
        {
            var hojas = ExcelMantenimiento.Generar(PlantillaMantenimiento, temporal);
            string ruta = Path.Combine(carpeta, $"{NombreMantenimiento}{DateTime.Today:yyyy-MM-dd}).xlsx");
            File.Copy(temporal, ruta, overwrite: true);
            BorrarAntiguas(carpeta, NombreMantenimiento + "*.xlsx");
            return (ruta, hojas);
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    // Los chequeos diarios en su Excel, con una hoja nueva por cada día de la aplicación (ExcelChequeos).
    // Devuelve dónde lo ha dejado y los nombres de las hojas nuevas.
    public static (string Ruta, List<string> HojasNuevas) CopiarChequeos()
    {
        string carpeta = Carpeta("GPE_COPIA_EXCEL")
            ?? throw new InvalidOperationException("Falta la variable GPE_COPIA_EXCEL (carpeta de calidad donde se deja el Excel).");
        Directory.CreateDirectory(carpeta);

        string temporal = Path.Combine(Path.GetTempPath(), $"GPE-chequeos-{Guid.NewGuid():N}.xlsx");
        try
        {
            var hojas = ExcelChequeos.Generar(PlantillaChequeos, temporal);
            string ruta = Path.Combine(carpeta, $"{NombreChequeos}{DateTime.Today:yyyy-MM-dd}).xlsx");
            File.Copy(temporal, ruta, overwrite: true);
            BorrarAntiguas(carpeta, NombreChequeos + "*.xlsx");
            return (ruta, hojas);
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    // El plan de análisis del año en curso ("PLAN DE ANALISIS 2027.xlsx"), rehecho cada día con lo de ese año.
    // Si ya existe el del año anterior también se rehace, por si se apunta tarde un análisis de ese año
    // (en enero, uno de diciembre). Los de cada año se quedan: no se borran.
    // Devuelve cada Excel escrito con cuántos análisis lleva.
    public static List<(string Ruta, int Analisis)> CopiarAnalisis()
    {
        string carpeta = Carpeta("GPE_COPIA_EXCEL")
            ?? throw new InvalidOperationException("Falta la variable GPE_COPIA_EXCEL (carpeta de calidad donde se deja el Excel).");
        Directory.CreateDirectory(carpeta);

        var escritos = new List<(string, int)>();
        int esteAnio = DateTime.Today.Year;
        foreach (int anio in new[] { esteAnio - 1, esteAnio })
        {
            string ruta = Path.Combine(carpeta, $"PLAN DE ANALISIS {anio}.xlsx");
            if (anio < esteAnio && !File.Exists(ruta)) continue;

            string temporal = Path.Combine(Path.GetTempPath(), $"GPE-analisis-{Guid.NewGuid():N}.xlsx");
            try
            {
                int analisis = ExcelAnalisis.Generar(PlantillaAnalisis, temporal, anio);
                File.Copy(temporal, ruta, overwrite: true);
                escritos.Add((ruta, analisis));
            }
            finally
            {
                File.Delete(temporal);
            }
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
