namespace GPE.Datos;

// Una acción puede tener varios responsables (02/12/2026): van en NC_ACCION.responsable separados por ", ",
// como los operarios causantes. Las de antes tienen uno solo: se leen igual.
// Cada responsable ve la acción en el móvil y recibe los correos; si uno la marca hecha, queda hecha para todos.
public static class ResponsablesAccion
{
    public const string Separador = ", ";

    public static List<string> Separar(string? texto) =>
        (texto ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string? Unir(IEnumerable<string?> personas)
    {
        var lista = personas.Select(p => p?.Trim()).Where(p => !string.IsNullOrEmpty(p))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return lista.Count == 0 ? null : string.Join(Separador, lista!);
    }

    public static bool Incluye(string? texto, string persona) =>
        Separar(texto).Contains(persona.Trim(), StringComparer.OrdinalIgnoreCase);

    // SQL: cada responsable de la acción "a", uno por fila (columna nombre). Para CROSS APPLY.
    internal const string CadaUno = @"(
            SELECT DISTINCT LTRIM(RTRIM(value)) AS nombre FROM STRING_SPLIT(a.responsable, N',')
            WHERE LTRIM(RTRIM(value)) <> N'')";

    // SQL: la acción "a" es de @persona (uno de sus responsables)
    internal const string EsDePersona =
        "EXISTS (SELECT 1 FROM STRING_SPLIT(a.responsable, N',') r WHERE LTRIM(RTRIM(r.value)) = @persona)";
}
