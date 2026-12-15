using GPE.Datos;
using GPE.Logica;

namespace GPE.Escritorio;

// Los tres filtros que comparten la lista de no conformidades y su gráfica: capítulo de la norma,
// operarios causantes y causa raíz. Los valores salen de los propios registros.
public class FiltrosNc
{
    private const string Todos = "Todos";

    public ComboBox Capitulo { get; } = Crear(260);
    public ComboBox Operario { get; } = Crear(180);
    public ComboBox Causa { get; } = Crear(180);

    private bool cargando;

    public event Action? Cambiado;

    public FiltrosNc()
    {
        foreach (var combo in new[] { Capitulo, Operario, Causa })
            combo.SelectedIndexChanged += (s, e) =>
            {
                if (!cargando) Cambiado?.Invoke();
            };
    }

    private static ComboBox Crear(int ancho) => new()
    {
        Width = ancho,
        DropDownStyle = ComboBoxStyle.DropDownList,
        MaxDropDownItems = 20,
        DropDownWidth = 420
    };

    public IEnumerable<Control> Campos() => new[]
    {
        Componentes.CampoFiltro("Capítulo norma", Capitulo),
        Componentes.CampoFiltro("Operario", Operario),
        Componentes.CampoFiltro("Causa raíz", Causa)
    };

    // Puede haber varios capítulos en un registro (09/12): cuenta en cada uno
    private static List<string> DeCapitulo(NoConformidad nc) => VariasOpciones.Separar(nc.CapituloNorma);

    // Con el nombre que ve quien mira (Antonio Raúl, completo); el filtro compara con ese mismo texto
    private static List<string> DeOperario(NoConformidad nc) =>
        NoConformidadServicio.Operarios(nc.Operario).Select(NombresOperario.De).ToList();

    private static List<string> DeCausa(NoConformidad nc) => VariasOpciones.Separar(nc.CausaRaiz);

    // Rellena las listas con lo que hay en los registros; lo elegido se mantiene si sigue existiendo
    public void Cargar(IEnumerable<NoConformidad> registros)
    {
        // Cada desplegable ofrece solo lo que existe con los otros dos filtros ya puestos
        var lista = registros.ToList();
        cargando = true;
        Llenar(Capitulo, lista.Where(nc => Coincide(Operario, DeOperario(nc)) && Coincide(Causa, DeCausa(nc))).SelectMany(DeCapitulo));
        Llenar(Operario, lista.Where(nc => Coincide(Capitulo, DeCapitulo(nc)) && Coincide(Causa, DeCausa(nc))).SelectMany(DeOperario));
        Llenar(Causa, lista.Where(nc => Coincide(Capitulo, DeCapitulo(nc)) && Coincide(Operario, DeOperario(nc))).SelectMany(DeCausa));
        cargando = false;
    }

    private static void Llenar(ComboBox combo, IEnumerable<string> valores)
    {
        string? antes = combo.SelectedIndex > 0 ? combo.Text : null;
        // Lo elegido se mantiene en la lista aunque ya no haya nada, para poder quitarlo
        var ordenados = valores.Concat(antes == null ? [] : [antes])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(v => v, StringComparer.Create(Componentes.Es, true))
            .ToList();

        combo.BeginUpdate();
        combo.Items.Clear();
        combo.Items.Add(Todos);
        combo.Items.AddRange(ordenados.Cast<object>().ToArray());
        int i = antes == null ? -1 : combo.FindStringExact(antes);
        combo.SelectedIndex = i > 0 ? i : 0;
        combo.EndUpdate();
    }

    public bool Cumple(NoConformidad nc) =>
        Coincide(Capitulo, DeCapitulo(nc)) && Coincide(Operario, DeOperario(nc)) && Coincide(Causa, DeCausa(nc));

    private static bool Coincide(ComboBox combo, List<string> valores) =>
        combo.SelectedIndex <= 0 || valores.Contains(combo.Text, StringComparer.OrdinalIgnoreCase);

    // Sin lanzar Cambiado: quien llama rehace su lista una sola vez
    public void Limpiar()
    {
        cargando = true;
        Capitulo.SelectedIndex = Math.Min(0, Capitulo.Items.Count - 1);
        Operario.SelectedIndex = Math.Min(0, Operario.Items.Count - 1);
        Causa.SelectedIndex = Math.Min(0, Causa.Items.Count - 1);
        cargando = false;
    }
}
