using GPE.Datos;

namespace GPE.Logica;

// El "Registro de roturas" de la pantalla de frágiles: fecha, placas B., placas A., moldes y tipo.
// Solo se apuntan los días en que se ha roto algo.
public class RoturasServicio
{
    public const int LargoTipo = 100;
    private const int CantidadMaxima = 9999;

    private readonly RoturasRepositorio repositorio = new();

    public List<RoturaFragil> Listar(DateTime desde, DateTime hasta) => repositorio.Listar(desde, hasta);

    public List<string> Tipos() => repositorio.Tipos();

    // "Placas B. 26 · Placas A. 6 · Moldes 12"
    public static string Totales(IReadOnlyCollection<RoturaFragil> roturas) => roturas.Count == 0
        ? "Sin roturas apuntadas"
        : $"Placas B. {roturas.Sum(r => r.PlacasB ?? 0)} · Placas A. {roturas.Sum(r => r.PlacasA ?? 0)} · Moldes {roturas.Sum(r => r.Moldes ?? 0)}";

    // Lo escrito en una casilla de cantidad; vacío = null
    public static int? Cantidad(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        if (!int.TryParse(texto.Trim(), out int n) || n < 1 || n > CantidadMaxima)
            throw new ReglaNegocioException($"Las cantidades van en números, de 1 a {CantidadMaxima}, o en blanco.");
        return n;
    }

    public void Guardar(RoturaFragil rotura)
    {
        int usuarioId = Usuario();
        if (rotura.Fecha.Date > DateTime.Today)
            throw new ReglaNegocioException("La fecha no puede ser posterior a hoy.");
        if (rotura.PlacasB == null && rotura.PlacasA == null && rotura.Moldes == null)
            throw new ReglaNegocioException("Escribe cuántas placas o moldes se han roto.");
        string? tipo = string.IsNullOrWhiteSpace(rotura.Tipo) ? null : rotura.Tipo.Trim().ToUpper();
        if (tipo?.Length > LargoTipo)
            throw new ReglaNegocioException($"El tipo no puede pasar de {LargoTipo} caracteres.");
        if (!repositorio.Guardar(rotura with { Tipo = tipo }, usuarioId))
            throw new ReglaNegocioException("Esa rotura ya no existe: puede que otra persona la haya borrado.");
    }

    public void Borrar(int id)
    {
        Usuario();
        repositorio.Borrar(id);
    }

    private static int Usuario() =>
        Sesion.UsuarioActual?.Id ?? throw new ReglaNegocioException("No hay ningún usuario elegido.");
}
