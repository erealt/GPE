using System.Net;
using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using AndroidX.Core.App;

namespace GPE.App;

// Sigue preguntando al servidor por las acciones de quien ha entrado, aunque el móvil esté bloqueado
// o la app cerrada, y saca una notificación con sonido por cada acción nueva. A Calidad, además, por
// cada acción que un responsable marca hecha (30/11). A Limpieza, lo que le falta al final de la semana. Solo funciona dentro
// de la wifi de la empresa (el servidor no se ve desde fuera): fuera, espera a volver.
// Está declarado en AndroidManifest.xml.
[Register("com.gpe.app.ServicioAvisos")]
public class ServicioAvisos : Service
{
    private const string CanalServicio = "servicio";
    private const string CanalAcciones = "acciones";
    private const string CanalHechas = "hechas";
    private const string CanalLimpieza = "limpieza";
    private const string EtiquetaHechas = "hecha";   // las de acciones hechas van con esta etiqueta y el id del aviso
    private const int IdFija = 1;
    private const int IdLimpieza = 2;
    private const int CodigoLimpieza = int.MaxValue;   // al tocar; los de las acciones usan su id (y -id)
    private const int IdAcciones = 1000;   // la notificación de cada acción es IdAcciones + su id
    private static readonly TimeSpan CadaCuanto = TimeSpan.FromSeconds(30);
    private static readonly long[] Vibracion = { 0, 500, 250, 500 };
    public static readonly Android.Graphics.Color ColorGpe = Android.Graphics.Color.ParseColor("#5900F6");

    private static readonly HttpClient cliente = new(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private CancellationTokenSource? parar;
    private PowerManager.WakeLock? despierto;

    public static void Arrancar(Context contexto)
    {
        // Android puede no dejar arrancarlo en algún momento: se vuelve a intentar al abrir la app
        try { contexto.StartForegroundService(new Intent(contexto, typeof(ServicioAvisos))); }
        catch (Exception) { }
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, [GeneratedEnum] StartCommandFlags flags, int startId)
    {
        CrearCanales();

        // Android obliga a que un servicio así lleve una notificación fija
        var fija = new NotificationCompat.Builder(this, CanalServicio)
            .SetSmallIcon(Resource.Drawable.ic_aviso)
            .SetColor(ColorGpe)
            .SetContentTitle("GPE")
            .SetContentText("Atento a los avisos")
            .SetOngoing(true)
            .SetContentIntent(AbrirApp(null, 0))
            .Build()!;
        if (OperatingSystem.IsAndroidVersionAtLeast(34))
            StartForeground(IdFija, fija, ForegroundService.TypeSpecialUse);
        else
            StartForeground(IdFija, fija);

        if (parar == null)
        {
            // Que el móvil no se duerma del todo y deje de preguntar
            var energia = (PowerManager)GetSystemService(PowerService)!;
            despierto = energia.NewWakeLock(WakeLockFlags.Partial, "gpe:avisos");
            despierto?.Acquire();

            parar = new CancellationTokenSource();
            _ = Vigilar(parar.Token);
        }
        return StartCommandResult.Sticky;
    }

    public override void OnDestroy()
    {
        parar?.Cancel();
        parar = null;
        if (despierto?.IsHeld == true) despierto.Release();
        base.OnDestroy();
    }

    private async Task Vigilar(CancellationToken fin)
    {
        while (!fin.IsCancellationRequested)
        {
            bool seguir = true;
            try { seguir = await Mirar(); }
            catch (Exception) { }   // sin wifi, servidor apagado...: se vuelve a probar
            if (!seguir)
            {
                // Quien ha entrado no tiene nada que avisar (solo Almacén)
                StopForeground(StopForegroundFlags.Remove);
                StopSelf();
                return;
            }
            try { await Task.Delay(CadaCuanto, fin); }
            catch (TaskCanceledException) { }
        }
    }

    // false: dejar de preguntar
    private async Task<bool> Mirar()
    {
        string? cookie = Ajustes.Cookie(this);
        if (string.IsNullOrEmpty(cookie)) return true;   // aún no ha entrado: espera

        using var peticion = new HttpRequestMessage(HttpMethod.Get, Ajustes.Servidor(this) + "/acciones/avisos");
        peticion.Headers.Add("Cookie", cookie);
        using var respuesta = await cliente.SendAsync(peticion);
        if (respuesta.StatusCode == HttpStatusCode.Forbidden) return false;
        if (!respuesta.IsSuccessStatusCode) return true;   // sin sesión (ha salido) o fallo del servidor: espera

        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        string usuario = json.RootElement.GetProperty("usuario").GetString() ?? "";
        var gestor = NotificationManagerCompat.From(this);

        // Sus acciones nuevas (responsables). Se quitan al dejar de estar pendientes (hechas, borradas, pasadas a otro).
        Avisar(gestor, usuario, Lista(json.RootElement, "acciones"), "avisadas",
            (id, titulo, texto) => Notificar(gestor, CanalAcciones, null, IdAcciones + id, "Nueva acción · " + titulo, texto,
                                             AbrirApp("/acciones?accion=" + id, id)),
            id => gestor.Cancel(IdAcciones + id));

        // Calidad: acciones que un responsable ha marcado hechas. Se quitan al darlas por vistas en el escritorio.
        Avisar(gestor, usuario, Lista(json.RootElement, "hechas"), "hechas",
            (id, titulo, texto) => Notificar(gestor, CanalHechas, EtiquetaHechas, id, "Acción hecha · " + titulo, texto,
                                             AbrirApp(null, -id)),
            id => gestor.Cancel(EtiquetaHechas, id));

        // Limpieza: una notificación al día con lo que falta de la semana o del mes; se quita cuando ya no falta nada
        if (json.RootElement.TryGetProperty("limpieza", out var limpieza) && limpieza.ValueKind == JsonValueKind.Object)
        {
            string clave = usuario + "|" + limpieza.GetProperty("dia").GetString();
            if (Ajustes.LimpiezaAvisada(this) != clave)
            {
                Notificar(gestor, CanalLimpieza, null, IdLimpieza, limpieza.GetProperty("titulo").GetString() ?? "",
                          limpieza.GetProperty("texto").GetString() ?? "", AbrirApp("/limpieza", CodigoLimpieza));
                Ajustes.GuardarLimpiezaAvisada(this, clave);
            }
        }
        else
            gestor.Cancel(IdLimpieza);
        return true;
    }

    private static List<(int Id, string Titulo, string Texto)> Lista(JsonElement raiz, string nombre) =>
        raiz.TryGetProperty(nombre, out var lista)
            ? lista.EnumerateArray()
                .Select(a => (a.GetProperty("id").GetInt32(),
                              a.GetProperty("titulo").GetString() ?? "",
                              a.GetProperty("texto").GetString() ?? ""))
                .ToList()
            : new();

    // Avisa de las que no se habían avisado y quita la notificación de las que ya no vienen
    private void Avisar(NotificationManagerCompat gestor, string usuario, List<(int Id, string Titulo, string Texto)> lista,
                        string clave, Action<int, string, string> notificar, Action<int> quitar)
    {
        var (usuarioAntes, avisadas) = Ajustes.Avisadas(this, clave);
        var ahora = lista.Select(a => a.Id).ToHashSet();
        if (usuarioAntes != usuario)
        {
            // Primera vez de esta persona en este móvil: lo que ya había no se avisa, solo lo nuevo
            Ajustes.GuardarAvisadas(this, usuario, ahora, clave);
            return;
        }

        foreach (var a in lista.Where(a => !avisadas.Contains(a.Id)))
            notificar(a.Id, a.Titulo, a.Texto);
        foreach (int id in avisadas.Where(id => !ahora.Contains(id)))
            quitar(id);

        Ajustes.GuardarAvisadas(this, usuario, ahora, clave);
    }

    private void Notificar(NotificationManagerCompat gestor, string canal, string? etiqueta, int idNotificacion,
                           string titulo, string texto, PendingIntent alTocar)
    {
        var notificacion = new NotificationCompat.Builder(this, canal)
            .SetSmallIcon(Resource.Drawable.ic_aviso)
            .SetColor(ColorGpe)
            .SetContentTitle(titulo)
            .SetContentText(texto)
            .SetStyle(new NotificationCompat.BigTextStyle().BigText(texto))
            .SetPriority(NotificationCompat.PriorityHigh)
            .SetCategory(NotificationCompat.CategoryReminder)
            .SetVisibility(NotificationCompat.VisibilityPublic)   // se lee con el móvil bloqueado
            .SetVibrate(Vibracion)
            .SetAutoCancel(true)
            .SetContentIntent(alTocar)
            .Build()!;

        try { gestor.Notify(etiqueta, idNotificacion, notificacion); }
        catch (Java.Lang.SecurityException) { }   // sin permiso de notificaciones
    }

    // Al tocar la notificación se abre la app en esa página
    private PendingIntent AbrirApp(string? ruta, int codigo)
    {
        var intent = new Intent(this, typeof(MainActivity));
        intent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        if (ruta != null) intent.PutExtra(MainActivity.ExtraRuta, ruta);
        return PendingIntent.GetActivity(this, codigo, intent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
    }

    private void CrearCanales()
    {
        var gestor = (NotificationManager)GetSystemService(NotificationService)!;

        var servicio = new NotificationChannel(CanalServicio, "Aplicación en marcha", NotificationImportance.Min)
        {
            Description = "Notificación fija mientras la app está atenta a los avisos"
        };
        servicio.SetShowBadge(false);
        gestor.CreateNotificationChannel(servicio);

        var acciones = new NotificationChannel(CanalAcciones, "Acciones nuevas", NotificationImportance.High)
        {
            Description = "Cuando calidad te asigna una acción",
            LockscreenVisibility = NotificationVisibility.Public
        };
        acciones.EnableVibration(true);
        acciones.SetVibrationPattern(Vibracion);
        gestor.CreateNotificationChannel(acciones);

        var hechas = new NotificationChannel(CanalHechas, "Acciones hechas", NotificationImportance.High)
        {
            Description = "Para calidad: cuando un responsable marca hecha su acción",
            LockscreenVisibility = NotificationVisibility.Public
        };
        hechas.EnableVibration(true);
        hechas.SetVibrationPattern(Vibracion);
        gestor.CreateNotificationChannel(hechas);

        var limpieza = new NotificationChannel(CanalLimpieza, "Limpieza", NotificationImportance.High)
        {
            Description = "Al final de la semana o del mes, si falta algo de limpieza por hacer",
            LockscreenVisibility = NotificationVisibility.Public
        };
        limpieza.EnableVibration(true);
        limpieza.SetVibrationPattern(Vibracion);
        gestor.CreateNotificationChannel(limpieza);
    }
}

// Al encender el móvil vuelve a ponerse atento, sin tener que abrir la app
[BroadcastReceiver(Enabled = true, Exported = true)]
[IntentFilter(new[] { Intent.ActionBootCompleted })]
public class AlEncender : BroadcastReceiver
{
    public override void OnReceive(Context? contexto, Intent? intent)
    {
        if (contexto != null && intent?.Action == Intent.ActionBootCompleted && !string.IsNullOrEmpty(Ajustes.Cookie(contexto)))
            ServicioAvisos.Arrancar(contexto);
    }
}
