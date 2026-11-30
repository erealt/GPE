namespace GPE.Datos;

// Columna LIMPIEZA_ZONA.hoja: cada hoja del Excel RG-LP-01 es una pestaña
public static class HojaLimpieza
{
    public const string General = "GENERAL";
    public const string ObradorL12 = "OBRADOR_L12";
    public const string LineasL34 = "LINEAS_L34";
    public const string Maquinas = "MAQUINAS";     // registros RG-LP-ENV01... de limpieza de máquinas

    public static readonly string[] Todas = { General, ObradorL12, LineasL34, Maquinas };

    public static string Nombre(string hoja) => hoja switch
    {
        General => "General",
        ObradorL12 => "Obrador L1 y L2",
        LineasL34 => "Línea 3 y Línea 4",
        Maquinas => "Máquinas",
        _ => hoja
    };
}

// Cabecera dentro de una hoja ("COMUNES PLANTA BAJA"). En la hoja Máquinas, cada máquina, con el código de
// su registro (RG-LP-ENV01) y el texto de "SISTEMATICA Y FRECUENCIA" del Excel.
public record LimpiezaZona(int Id, string Hoja, string Nombre, string? Codigo = null, string? Sistematica = null);

// Fila de la hoja. La frecuencia viene tal cual del Excel (DIARIO, SEMANAL, D-B, S-F...).
public record LimpiezaElemento(int Id, int ZonaId, string Nombre, string Frecuencia);

// Zonas y elementos activos, en el orden de la hoja
public record PlantillaLimpieza(List<LimpiezaZona> Zonas, List<LimpiezaElemento> Elementos);

// Columna LIMPIEZA_HECHA.estado: lo que se marca en cada casilla, con la letra de la hoja
public static class EstadoLimpieza
{
    public const string Limpieza = "X";
    public const string Parada = "P";      // la máquina o la zona estaba parada
    public const string Revisado = "R";

    public static readonly string[] Todos = { Limpieza, Parada, Revisado };

    public static string Nombre(string estado) => estado switch
    {
        Limpieza => "Limpieza",
        Parada => "Parada",
        Revisado => "Revisado",
        _ => estado
    };
}

// Casilla marcada: ese día ese elemento tiene X, P o R
public record LimpiezaHecha(int ElementoId, DateTime Fecha, string Estado, string HechaPor);

// Lo de un mes: las casillas marcadas y el texto de INCIDENCIAS de cada elemento
public record LimpiezaMes(List<LimpiezaHecha> Hechas, Dictionary<int, string> Incidencias);
