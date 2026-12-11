namespace GPE.Datos;

// Clasificación de las incidencias (26/11/2026, nombres que dio calidad): primero el parámetro
// (De almacén, De obrador...) y, dentro de él, una de sus opciones (MC, PCC, buenas prácticas...).
// El parámetro se guarda en NO_CONFORMIDAD.parametro y la opción en mc_pcc_bpm.
// Las incidencias de antes tienen los valores de la hoja LISTAS (CALIDAD_LISTA): se siguen viendo tal cual.
// Lista fija: si calidad la cambia, se cambia aquí.
public static class ParametrosIncidencia
{
    private const string Mc00 = "MC00 - Cuerpos extraños en mmpp y m.auxiliares";
    private const string Mc03 = "MC03 - Formulación/trazabilidad";
    private const string Mc08 = "MC08 - Reprocesados";
    private const string Mc09 = "MC09 - Etiquetado y peso neto";
    private const string Mc10 = "MC10 - Alérgeno en superficies de contacto";
    private const string Mc11 = "MC11 - Alérgeno";
    private const string Mc12 = "MC12 - Integridad de útiles y recipientes";
    private const string Pcc2 = "PCC 2 - Metales";
    private const string Autocontrol = "Autocontrol";
    private const string Bpm = "Buenas prácticas de manipulación";
    private const string Embalaje = "Embalaje/Paletizado";
    private const string Orden = "Orden en el puesto de trabajo";
    private const string Organoleptico = "Organoléptico (color, sabor, aspecto, textura, etc.)";
    private const string ParametroEquipo = "Parámetro de equipo (Tª, velocidad, vibración, etc.)";
    private const string Partes = "Partes/Especificaciones de fabricación";

    private static readonly (string Parametro, string[] Opciones)[] lista =
    {
        ("De almacén", new[]
        {
            "MC01 - Estado cisterna", "MC02 - Tª almacén frío", Mc03, Mc08, Mc09, Mc11, Mc12,
            Bpm, Embalaje, "FIFO", Partes
        }),
        ("De obrador", new[]
        {
            Mc00, Mc03, "MC04 - Filtros ATC SOLICH", "MC05 - Imán molino NEZSCH",
            "MC06 - Filtros AWEMA, atemperadoras, depósitos", "MC07 - Cuchillas cortadoras",
            "MC08 - Mermas/Reprocesados", Mc10, Mc11, Mc12, "MC13 - Dosificación lecitina de soja",
            "PCC 1 - Aditivos", Pcc2, Autocontrol, Bpm, Orden, Organoleptico, ParametroEquipo, Partes
        }),
        ("Envoltura y envasado", new[]
        {
            Mc00, Mc03, Mc08, Mc09, Mc10, Mc11, Mc12, Pcc2, Autocontrol, Bpm, Embalaje,
            "Integridad envase", Orden, Organoleptico, ParametroEquipo, Partes
        }),
        ("Limpieza", new[] { Mc10, Mc11, Mc12, Bpm }),
        ("Mantenimiento", new[]
        {
            Mc12, Bpm, "Fallos en el equipo", "Falta de mantenimiento", "Utensilios fuera de su sitio"
        }),
        ("Higiene", new[] { "Comida/Bebida", "Guantes", "Manos/Uñas", "Maquillaje/Joyas/Pestañas", "Ropa" ,"Estado caja herramientas"}),
        ("Instalaciones", Array.Empty<string>()),   // de momento sin opciones (02/12/2026)
        ("Vestuarios", new[] { "Enseres personales fuera de su sitio", "Limpieza vestuario", "Orden taquilla" }),
        ("Administración", Array.Empty<string>()),   // sin opciones: calidad no ha dado ninguna
        ("Otros", new[] { "Insectocaptores/Trampas", "Botiquín" })
    };

    // Salen por orden alfabético, con "Otros" siempre al final
    public static readonly string[] Todos = lista.Select(p => p.Parametro)
        .OrderBy(p => p == "Otros")
        .ThenBy(p => p, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("es-ES"), true))
        .ToArray();

    // Las opciones de un parámetro (vacío si no hay parámetro o no es de la lista)
    public static IReadOnlyList<string> Opciones(string? parametro) =>
        lista.FirstOrDefault(p => p.Parametro == parametro).Opciones ?? Array.Empty<string>();

    // Varios parámetros (02/12/2026): parametro guarda los marcados ("Limpieza; Mantenimiento") y, como hay
    // opciones que están en varios (MC12, Buenas prácticas...), con más de uno cada opción de mc_pcc_bpm
    // lleva delante su parámetro: "Limpieza: MC12 - ...; Mantenimiento: Fallos en el equipo".
    // Con uno solo se guarda como antes, sin nada delante.
    private const string SeparadorParametro = ": ";

    // Las opciones marcadas de cada parámetro marcado, en el orden de los parámetros. Las que no llevan
    // parámetro delante (registros de antes, propuestas de la rutina) van al primero que las tiene en su
    // lista o, si no, al primero. Sin ningún parámetro marcado, todas van a uno con Parametro null
    public static List<(string? Parametro, List<string> Opciones)> Repartir(string? parametros, string? opciones)
    {
        var marcados = VariasOpciones.Separar(parametros);
        var reparto = marcados.Select(p => ((string?)p, new List<string>())).ToList();
        if (reparto.Count == 0) reparto.Add((null, new List<string>()));
        foreach (string item in VariasOpciones.Separar(opciones))
        {
            var (parametro, opcion) = Partir(item);
            int i = parametro == null ? -1
                : marcados.FindIndex(p => string.Equals(p, parametro, StringComparison.OrdinalIgnoreCase));
            if (i < 0) i = marcados.FindIndex(p => Opciones(p).Contains(opcion, StringComparer.OrdinalIgnoreCase));
            if (i < 0) i = 0;
            if (!reparto[i].Item2.Contains(opcion, StringComparer.OrdinalIgnoreCase)) reparto[i].Item2.Add(opcion);
        }
        return reparto;
    }

    // Al revés que Repartir: lo que se guarda en mc_pcc_bpm
    public static string? Unir(IEnumerable<(string? Parametro, List<string> Opciones)> reparto)
    {
        var conOpciones = reparto.ToList();
        bool varios = conOpciones.Count(r => r.Parametro != null) > 1;
        return VariasOpciones.Unir(conOpciones.SelectMany(r => r.Opciones.Select(o =>
            varios && r.Parametro != null ? r.Parametro + SeparadorParametro + o : o)));
    }

    // La opción sin el parámetro de delante (para contarlas en el análisis)
    public static string Opcion(string item) => Partir(item).Opcion;

    private static (string? Parametro, string Opcion) Partir(string item)
    {
        int corte = item.IndexOf(SeparadorParametro, StringComparison.Ordinal);
        if (corte > 0)
        {
            string parametro = item[..corte];
            // Solo si lo de delante es un parámetro de la lista
            if (Todos.Contains(parametro, StringComparer.OrdinalIgnoreCase))
                return (parametro, item[(corte + SeparadorParametro.Length)..].Trim());
        }
        return (null, item);
    }
}
