using Android.Content;
using Android.Webkit;

namespace GPE.App;

// Lo que la app guarda en el móvil: la dirección del servidor y qué acciones ya ha avisado.
public static class Ajustes
{
    public const string ServidorPorDefecto = "http://192.168.2.249";

    private static ISharedPreferences Preferencias(Context contexto) =>
        contexto.GetSharedPreferences("gpe", FileCreationMode.Private)!;

    public static string Servidor(Context contexto) =>
        Preferencias(contexto).GetString("servidor", ServidorPorDefecto) ?? ServidorPorDefecto;

    public static void GuardarServidor(Context contexto, string servidor)
    {
        servidor = servidor.Trim().TrimEnd('/');
        if (!servidor.StartsWith("http://") && !servidor.StartsWith("https://"))
            servidor = "http://" + servidor;
        Preferencias(contexto).Edit()!.PutString("servidor", servidor)!.Apply();
    }

    // La sesión de la web (cookie), para que el servicio pregunte como la persona que ha entrado
    public static string? Cookie(Context contexto) => CookieManager.Instance?.GetCookie(Servidor(contexto));

    // Qué se ha avisado ya y a quién. Si entra otra persona se empieza de nuevo.
    // clave "avisadas": acciones nuevas del responsable; "hechas": acciones hechas, para Calidad.
    public static (string? Usuario, HashSet<int> Avisadas) Avisadas(Context contexto, string clave = "avisadas")
    {
        var preferencias = Preferencias(contexto);
        string? usuario = preferencias.GetString(clave + "_usuario", null);
        var ids = (preferencias.GetString(clave, "") ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => int.TryParse(t, out int id) ? id : 0)
            .Where(id => id > 0)
            .ToHashSet();
        return (usuario, ids);
    }

    // Limpieza: a quién y qué día se ha avisado ya ("ana|2026-12-03"), para avisar una sola vez al día
    public static string? LimpiezaAvisada(Context contexto) => Preferencias(contexto).GetString("limpieza", null);

    public static void GuardarLimpiezaAvisada(Context contexto, string valor) =>
        Preferencias(contexto).Edit()!.PutString("limpieza", valor)!.Apply();

    public static void GuardarAvisadas(Context contexto, string usuario, IEnumerable<int> ids, string clave = "avisadas") =>
        Preferencias(contexto).Edit()!
            .PutString(clave + "_usuario", usuario)!
            .PutString(clave, string.Join(",", ids))!
            .Apply();
}
