namespace GPE.Datos;

// Subgrupos de la causa raíz y MC / PCC / BPM (30/11/2026): se pueden marcar varios y se guardan en la misma
// columna separados por "; " (con comas no: algunas opciones llevan comas, como "Organoléptico (color, sabor...)").
// Los registros de antes tienen uno solo: se leen igual.
public static class VariasOpciones
{
    public const string Separador = "; ";

    public static List<string> Separar(string? texto) =>
        (texto ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string? Unir(IEnumerable<string?> opciones)
    {
        var lista = opciones.Select(o => o?.Trim()).Where(o => !string.IsNullOrEmpty(o))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return lista.Count == 0 ? null : string.Join(Separador, lista);
    }
}
