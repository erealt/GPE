namespace GPE.Datos;

// Grupos de la hoja CAUSA RAIZ del Excel MT-RG09 (en el Excel son imágenes en inglés:
// People, Equipment, Economics, Processes, Food). La causa raíz de un registro es uno de ellos
// y, desde el 25/11/2026, uno de sus subgrupos (las frases de la hoja, en el mismo orden).
// El 26/11/2026 calidad dio los nombres exactos: "Personal" pasa a "Personas" y cambian los
// subgrupos de Equipos y Procesos. Lista fija: si calidad la cambia, se cambia aquí.
public static class CausasRaiz
{
    public static readonly string[] Todas = { "Personas", "Equipos", "Economía", "Procesos", "Alimentos" };

    private static readonly Dictionary<string, string[]> subgrupos = new()
    {
        ["Personas"] = new[]
        {
            "Falta de una cultura de inocuidad alimentaria",
            "Falta de supervisión gerencial",
            "Barrera lingüística",
            "Alta rotación de personal",
            "Falta de capacitación de los empleados en los procesos específicos",
            "Personal insuficiente"
        },
        ["Equipos"] = new[]
        {
            "Fallo del equipo",
            "Equipo insuficiente",
            "Uso inadecuado de los equipos",
            "Falta de mantenimiento preventivo de los equipos",
            "Reparaciones temporales no aptas",
            "Diseño deficiente de instalaciones",
            "Falta de limpieza"
        },
        ["Economía"] = new[]
        {
            "Falta de suministros necesarios para operar",
            "Otros incentivos económicos para adoptar buenas prácticas"
        },
        ["Procesos"] = new[]
        {
            "Procedimiento inadecuado para mitigar el peligro",
            "Falta de procedimiento para mitigar el peligro",
            "No se ha seguido"
        },
        ["Alimentos"] = new[]
        {
            "Las mmpp o auxiliares no han sido correctamente tratados comprometiendo la seguridad alimentaria"
        }
    };

    // Los subgrupos de un grupo (vacío si no hay grupo o no es de la lista)
    public static IReadOnlyList<string> Subgrupos(string? grupo) =>
        grupo != null && subgrupos.TryGetValue(grupo, out var lista) ? lista : Array.Empty<string>();

    // Desde el 02/12 se pueden marcar varios grupos, cada uno con sus subgrupos, y los subgrupos de todos
    // se guardan juntos: el grupo de cada uno se sabe por la lista (no se repite ninguno entre grupos).
    // null si no es de ninguno (uno guardado que ya no está en la lista)
    public static string? GrupoDe(string subgrupo) =>
        subgrupos.FirstOrDefault(g => g.Value.Contains(subgrupo, StringComparer.OrdinalIgnoreCase)).Key;

    // Texto para el PDF y las listas: "Personas: a; b / Equipos: c". Los subgrupos que no son de
    // ningún grupo marcado van con el primero
    public static string? Texto(string? grupos, string? subgruposMarcados)
    {
        var lista = VariasOpciones.Separar(grupos);
        if (lista.Count == 0) return null;
        var marcados = VariasOpciones.Separar(subgruposMarcados);
        var sueltos = marcados.Where(s => !lista.Contains(GrupoDe(s) ?? "", StringComparer.OrdinalIgnoreCase)).ToList();
        return string.Join(" / ", lista.Select((grupo, i) =>
        {
            var suyos = marcados.Where(s => string.Equals(GrupoDe(s), grupo, StringComparison.OrdinalIgnoreCase)).ToList();
            if (i == 0) suyos.AddRange(sueltos);
            return suyos.Count == 0 ? grupo : $"{grupo}: {VariasOpciones.Unir(suyos)}";
        }));
    }
}
