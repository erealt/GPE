using System.Globalization;
using System.Text;
using GPE.Datos;

namespace GPE.Logica;

// Materia prima de un producto. SinDatos: ninguna ficha de proveedor dice sus alérgenos y no es de las que
// no llevan (aceite de girasol, azúcar...).
// Texto: lo que está escrito en la ficha, para ver lo que no se ha sabido interpretar.
public record MateriaSimulada(string Codigo, string Descripcion, List<string> Contiene, List<string> Puede,
    string? TextoContiene, string? TextoPuede, bool SinDatos);

public record AlergenoSimulado(string Nombre, bool Contiene, List<string> Motivos);

public record ResultadoAlergenos(List<AlergenoSimulado> Alergenos, List<MateriaSimulada> Materias);

// Simulador de alérgenos: los de las materias primas de la receta más los de la línea donde se fabrica.
// Es una orientación: no sustituye a la etiqueta que valida calidad.
public record Fabrica(int Almacen, string Nombre)
{
    public override string ToString() => Nombre;
}

public class SimuladorAlergenos
{
    private const string FrutosSinConcretar = "Frutos de cáscara (sin concretar)";

    // Alérgenos que se pueden marcar en una línea, con las palabras con que se escriben en las fichas.
    // Los frutos de cáscara van de uno en uno porque en la etiqueta hay que nombrarlos.
    private static readonly (string Nombre, string[] Palabras)[] Conocidos =
    {
        ("Gluten", new[] { "gluten", "trigo", "cereales", "cebada", "centeno", "avena", "espelta" }),
        ("Crustáceos", new[] { "crustaceo" }),
        ("Huevo", new[] { "huevo" }),
        ("Pescado", new[] { "pescado" }),
        ("Cacahuete", new[] { "cacahuete" }),
        ("Soja", new[] { "soja" }),
        ("Leche", new[] { "leche", "lacteo", "lactosa" }),
        ("Almendra", new[] { "almendra" }),
        ("Avellana", new[] { "avellana" }),
        ("Nuez", new[] { "nuez", "nueces" }),
        ("Anacardo", new[] { "anacardo" }),
        ("Pacana", new[] { "pacana" }),
        ("Nuez de Brasil", new[] { "nuez de brasil", "nueces de brasil" }),
        ("Pistacho", new[] { "pistacho" }),
        ("Macadamia", new[] { "macadamia" }),
        ("Apio", new[] { "apio" }),
        ("Mostaza", new[] { "mostaza" }),
        ("Sésamo", new[] { "sesamo" }),
        ("Sulfitos", new[] { "sulfito" }),
        ("Altramuces", new[] { "altramu" }),
        ("Moluscos", new[] { "molusco" })
    };

    private static readonly string[] Frutos =
        { "Almendra", "Avellana", "Nuez", "Anacardo", "Pacana", "Nuez de Brasil", "Pistacho", "Macadamia" };

    private static readonly string[] FrutosEnGeneral = { "cascara", "frutos secos", "f.secos" };

    // Ingredientes que no llevan ninguno de los 14, por cómo empieza su nombre. Es una lista cerrada a propósito:
    // que un nombre no diga ningún alérgeno no basta (barquillo, nata o praliné los llevan sin decirlo).
    private static readonly string[] SinAlergenos =
    {
        "azucar", "dextrosa", "glucosa", "agua", "sal",
        "aceite girasol", "aceite de girasol", "aceite oliva", "aceite de oliva", "aceite coco", "aceite de coco",
        "aceite palma", "aceite de palma", "grasa coco", "grasa de coco", "grasa palma", "grasa de palma",
        "manteca de cacao", "manteca cacao", "pasta de cacao", "pasta cacao",
        "cacao alcalino", "cacao en polvo", "cacao polvo", "cacao natural"
    };

    // Aunque empiece como los de arriba, con una de estas palabras no se da por bueno ("azúcar con nata")
    private static readonly string[] Sospechosas =
        { "lact", "nata", "mantequilla", "suero", "galleta", "barquillo", "malta", "praline", "mazapan", "turron", "albumina", "chocolate" };

    public static bool NoLlevaPorSuNombre(string nombre)
    {
        string limpio = " " + Normalizar(nombre).Trim() + " ";
        return SinAlergenos.Any(s => limpio.StartsWith(" " + s + " ", StringComparison.Ordinal))
            && !Sospechosas.Any(s => limpio.Contains(" " + s, StringComparison.Ordinal))
            && Reconocer(nombre).Count == 0;
    }

    public static IEnumerable<string> Lista => Conocidos.Select(a => a.Nombre);

    // Las dos fábricas, por el almacén de entrada de la receta; la primera es la que sale al abrir
    public static readonly IReadOnlyList<Fabrica> Fabricas = new[] { new Fabrica(1, "Central"), new Fabrica(2, "Aparadoras") };

    private readonly RecetasTenDB datos;
    private readonly Dictionary<int, RecetaTenDB> porId;
    private readonly Dictionary<int, RecetaTenDB> porProducto;
    private readonly ILookup<string, AlergenosMateria> fichas;

    // Productos que se pueden simular en cada fábrica: cada uno con su receta (la marcada por defecto o, si no,
    // la última). Las sub-recetas se desglosan aunque sean de la otra fábrica.
    public List<RecetaTenDB> Productos { get; }
    public List<LineaTenDB> Lineas { get; }

    public SimuladorAlergenos() : this(new TenDBRepositorio().Recetas(), new AlergenosRepositorio().MateriasPrimas()) { }

    public SimuladorAlergenos(RecetasTenDB datos, List<AlergenosMateria> materias)
    {
        this.datos = datos;
        porId = datos.Recetas.ToDictionary(r => r.Id);
        porProducto = datos.Recetas.Where(r => r.Activa)
            .GroupBy(r => r.Producto)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Almacen == Fabricas[0].Almacen)
                .ThenByDescending(r => r.PorDefecto).ThenByDescending(r => r.Id).First());
        fichas = materias.ToLookup(m => m.Codigo, StringComparer.OrdinalIgnoreCase);

        Productos = datos.Recetas.Where(r => r.Activa)
            .GroupBy(r => (r.Producto, r.Almacen))
            .Select(g => g.OrderByDescending(r => r.PorDefecto).ThenByDescending(r => r.Id).First())
            .Where(r => datos.Ingredientes[r.Id].Any())
            .OrderBy(r => r.Descripcion, StringComparer.CurrentCultureIgnoreCase).ToList();

        // Solo las líneas que aparecen en alguna receta; primero las que se llaman "LINEA..."
        var usadas = Productos.Select(r => r.Linea).ToHashSet();
        Lineas = datos.Lineas.Where(l => usadas.Contains(l.Numero))
            .OrderBy(l => l.Nombre.StartsWith("LINEA", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(l => l.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public ResultadoAlergenos Simular(RecetaTenDB producto, LineaTenDB? linea, IEnumerable<string> deLaLinea)
    {
        var materias = new Dictionary<string, MateriaSimulada>(StringComparer.OrdinalIgnoreCase);
        Desglosar(producto, new HashSet<int>(), materias);
        var lista = materias.Values.OrderBy(m => m.Descripcion, StringComparer.CurrentCultureIgnoreCase).ToList();

        var contiene = new Dictionary<string, List<string>>();
        var puede = new Dictionary<string, List<string>>();
        void Anotar(Dictionary<string, List<string>> donde, string alergeno, string motivo)
        {
            if (!donde.TryGetValue(alergeno, out var motivos)) donde[alergeno] = motivos = new List<string>();
            motivos.Add(motivo);
        }

        foreach (var m in lista)
        {
            foreach (string a in m.Contiene) Anotar(contiene, a, m.Descripcion);
            foreach (string a in m.Puede) Anotar(puede, a, "trazas en " + m.Descripcion);
        }
        if (linea != null)
            foreach (string a in deLaLinea) Anotar(puede, a, "se fabrica en " + linea.Nombre);

        var orden = Lista.Append(FrutosSinConcretar).ToList();
        var alergenos = contiene.Keys.Union(puede.Keys)
            .OrderBy(a => contiene.ContainsKey(a) ? 0 : 1)
            .ThenBy(a => orden.IndexOf(a))
            .Select(a => new AlergenoSimulado(a, contiene.ContainsKey(a),
                contiene.TryGetValue(a, out var motivos) ? motivos : puede[a]))
            .ToList();

        return new ResultadoAlergenos(alergenos, lista);
    }

    // Baja por la receta hasta las materias primas. Un ingrediente se desglosa en su sub-receta solo si ninguna
    // ficha de proveedor dice sus alérgenos. "abiertas" evita dar vueltas: hay recetas que se llevan a sí mismas.
    private void Desglosar(RecetaTenDB receta, HashSet<int> abiertas, Dictionary<string, MateriaSimulada> materias)
    {
        abiertas.Add(receta.Id);
        foreach (var x in datos.Ingredientes[receta.Id])
        {
            var suyas = fichas[x.Codigo]
                .Where(f => !string.IsNullOrWhiteSpace(f.Alergenos) || !string.IsNullOrWhiteSpace(f.Posibles))
                .ToList();

            if (suyas.Count == 0)
            {
                var sub = x.Receta > 0 ? porId.GetValueOrDefault(x.Receta) : porProducto.GetValueOrDefault(x.Producto);
                if (sub != null && !abiertas.Contains(sub.Id) && datos.Ingredientes[sub.Id].Any(i => i.Producto != x.Producto))
                {
                    Desglosar(sub, abiertas, materias);
                    continue;
                }
            }

            string? Juntar(Func<AlergenosMateria, string?> campo)
            {
                var textos = suyas.Select(campo).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!.Trim()).Distinct().ToList();
                return textos.Count == 0 ? null : string.Join(" / ", textos);
            }

            string? contiene = Juntar(f => f.Alergenos), puede = Juntar(f => f.Posibles);
            materias[x.Codigo] = suyas.Count == 0 && NoLlevaPorSuNombre(x.Descripcion)
                ? new MateriaSimulada(x.Codigo, x.Descripcion, new List<string>(), new List<string>(), "No lleva", null, false)
                : new MateriaSimulada(x.Codigo, x.Descripcion, Reconocer(contiene), Reconocer(puede),
                    contiene, puede, suyas.Count == 0);
        }
        abiertas.Remove(receta.Id);
    }

    // Alérgenos que se nombran en un texto libre ("GLUTEN, SOJA Y LACTEOS", "FRUTOS SECOS (AVELLANAS)", "NO"...)
    public static List<string> Reconocer(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return new List<string>();
        string limpio = Normalizar(texto);

        // "Nuez de Brasil" y "nuez de macadamia" no son además "Nuez", ni "nuez moscada" es un fruto de cáscara
        string sinOtrasNueces = limpio.Replace("nuez moscada", "").Replace("nuez de brasil", "")
            .Replace("nueces de brasil", "").Replace("nuez de macadamia", "").Replace("nueces de macadamia", "");

        var encontrados = Conocidos
            .Where(a => a.Palabras.Any((a.Nombre == "Nuez" ? sinOtrasNueces : limpio).Contains))
            .Select(a => a.Nombre)
            .ToList();

        if (FrutosEnGeneral.Any(limpio.Contains) && !encontrados.Any(Frutos.Contains))
            encontrados.Add(FrutosSinConcretar);
        return encontrados;
    }

    // Minúsculas y sin tildes
    private static string Normalizar(string texto) =>
        new string(texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray()).ToLowerInvariant();
}
