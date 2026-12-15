using System.Text.RegularExpressions;
using GPE.Datos;

namespace GPE.Logica;

// Las zonas de mantenimiento y frágiles, ordenadas por planta para sus botones: "OBRADOR - PLANTA BAJA"
// sale como "Obrador" en el grupo "Planta baja". Las que no dicen planta van en "Otras zonas"; si ninguna
// la dice, todas en un grupo sin título. En la base se quedan con su nombre.
public static class ZonasPorPlanta
{
    private const string Otras = "Otras zonas";

    public static List<(string? Titulo, List<(MantZona Zona, string Nombre)> Zonas)> Agrupar(IEnumerable<MantZona> zonas)
    {
        var partes = zonas.Select(z =>
        {
            var planta = Regex.Match(z.Nombre, @"\s*-?\s*PLANTA\s+(BAJA|SUPERIOR)\s*$", RegexOptions.IgnoreCase);
            string nombre = planta.Success ? Regex.Replace(z.Nombre[..planta.Index], @"^ZONA\s+", "", RegexOptions.IgnoreCase) : z.Nombre;
            string titulo = planta.Success ? "Planta " + planta.Groups[1].Value.ToLower() : Otras;
            return (Titulo: titulo, Zona: z, Nombre: Legible(nombre));
        }).ToList();

        // Planta baja, planta superior y el resto al final; dentro, en el orden de la hoja
        var grupos = partes.GroupBy(p => p.Titulo)
            .OrderBy(g => g.Key == Otras ? 2 : g.Key.EndsWith("baja") ? 0 : 1)
            .Select(g => ((string?)g.Key, g.Select(p => (p.Zona, p.Nombre)).ToList()))
            .ToList();
        if (grupos is [(Otras, var todas)]) grupos = new() { (null, todas) };
        return grupos;
    }

    // Los nombres escritos en mayúsculas, con solo la primera (MMPP se queda)
    private static string Legible(string nombre)
    {
        if (nombre != nombre.ToUpper()) return nombre;
        string texto = string.Join(" ", nombre.Split(' ').Select(p => p == "MMPP" ? p : p.ToLower()));
        return char.ToUpper(texto[0]) + texto[1..];
    }
}