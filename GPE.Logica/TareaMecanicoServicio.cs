using GPE.Datos;

namespace GPE.Logica;

// Tareas de los mecánicos: se ponen y revisan en el escritorio, y se marcan hechas en el móvil
public class TareaMecanicoServicio
{
    public const int LargoTarea = 200;
    public const int LargoDescripcion = 2000;
    public const int LargoMaquina = 100;
    public const int LargoNombre = 100;
    public const int LargoComentario = 1000;

    // La pestaña "Hechas" del móvil enseña las del último mes
    public const int DiasHechas = 30;

    private const string Cambiada =
        "Alguien ha cambiado esta tarea mientras tanto. Vuelve a abrirla para ver cómo está.";

    private readonly TareaMecanicoRepositorio repositorio = new();

    public List<TareaMecanico> ObtenerTodas() => repositorio.ObtenerTodas();
    public List<TareaMecanico> ObtenerPendientes() => repositorio.ObtenerPendientes();
    public List<TareaMecanico> ObtenerHechas() => repositorio.ObtenerHechas(DiasHechas);
    public List<TareaMecanico> ObtenerPorRevisar() => repositorio.ObtenerPorRevisar();
    public TareaMecanico? Obtener(int id) => repositorio.Obtener(id);
    public List<string> ObtenerMaquinas() => repositorio.ObtenerMaquinas();
    public List<string> ObtenerMecanicos() => repositorio.ObtenerMecanicos();

    public void Crear(DatosTarea datos)
    {
        var usuario = ExigirPermiso();
        repositorio.Crear(Comprobar(datos), usuario.Id);
    }

    public void Cambiar(TareaMecanico tarea, DatosTarea datos)
    {
        ExigirPermiso();
        if (!repositorio.Cambiar(tarea.Id, tarea.Version, Comprobar(datos)))
            throw new ReglaNegocioException(Cambiada);
    }

    public void Borrar(TareaMecanico tarea)
    {
        ExigirPermiso();
        if (!repositorio.Borrar(tarea.Id, tarea.Version))
            throw new ReglaNegocioException(Cambiada);
    }

    // Revisada y bien: queda hecha
    public void Revisar(TareaMecanico tarea)
    {
        var usuario = ExigirPermiso();
        if (!repositorio.Revisar(tarea.Id, tarea.Version, usuario.Id))
            throw new ReglaNegocioException(Cambiada);
    }

    public void Devolver(TareaMecanico tarea, string motivo)
    {
        ExigirPermiso();
        motivo = motivo.Trim();
        if (motivo == "") throw new ReglaNegocioException("Escribe qué falta, para que lo vea el mecánico.");
        if (!repositorio.Devolver(tarea.Id, tarea.Version, motivo))
            throw new ReglaNegocioException(Cambiada);
    }

    public void MarcarHecha(TareaMecanico tarea, string mecanico, string? comentario)
    {
        mecanico = mecanico.Trim();
        if (mecanico == "") throw new ReglaNegocioException("Pon tu nombre.");
        comentario = comentario?.Trim();
        if (!repositorio.MarcarHecha(tarea.Id, tarea.Version, mecanico, string.IsNullOrEmpty(comentario) ? null : comentario))
            throw new ReglaNegocioException(
                "Esta tarea ya no está como la veías: puede que la hayan cambiado. Se ha actualizado la lista, mírala otra vez.");
    }

    private static DatosTarea Comprobar(DatosTarea datos)
    {
        string tarea = datos.Tarea.Trim();
        if (tarea == "") throw new ReglaNegocioException("Escribe la tarea.");
        return datos with
        {
            Tarea = tarea,
            Descripcion = string.IsNullOrWhiteSpace(datos.Descripcion) ? null : datos.Descripcion.Trim(),
            Maquina = string.IsNullOrWhiteSpace(datos.Maquina) ? null : datos.Maquina.Trim()
        };
    }

    private static Usuario ExigirPermiso() =>
        Sesion.TieneRol(Rol.TareasMecanicos) && Sesion.UsuarioActual is { } usuario
            ? usuario
            : throw new ReglaNegocioException("No tienes el permiso \"Tareas mecánicos\".");
}
