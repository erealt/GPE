using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GPE.Escritorio;

// Elegir fotos de Google Fotos (Google Photos Picker API) para la ficha de calidad.
// Google Fotos no tiene carpeta en el ordenador, así que: se abre en el navegador la ventana de Google para
// elegir, GPE espera a que se acabe de elegir y descarga las fotos a una carpeta temporal. Desde ahí se
// añaden como cualquier foto del disco y se guardan con la ficha.
//
// Permiso: la primera vez cada persona entra con su cuenta de Google en el navegador y acepta. El permiso
// (refresh token) se guarda cifrado para su usuario de Windows en %LOCALAPPDATA%\GPE\google-fotos.dat.
// Proyecto de Google Cloud: archivo google_fotos.txt junto al programa, con el id de cliente en la primera
// línea y el secreto en la segunda (cómo crearlo: README, apartado Google Fotos). Sin él no sale el botón.
public static class GoogleFotos
{
    private const string Alcance = "https://www.googleapis.com/auth/photospicker.mediaitems.readonly";
    private const string UrlAutorizar = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string UrlToken = "https://oauth2.googleapis.com/token";
    private const string UrlPicker = "https://photospicker.googleapis.com/v1";

    // Lado mayor de la foto descargada: Google la entrega en JPG (también las HEIC del iPhone) y sin pasar de 10 MB
    private const int LadoMaximo = 2560;

    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(2) };
    private static readonly string archivoPermiso =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GPE", "google-fotos.dat");
    private static readonly string carpetaDescargas = Path.Combine(Path.GetTempPath(), "GPE", "GoogleFotos");

    // La ventana de Google es de Edge con un perfil solo para GPE: así se puede cerrar al terminar
    private static readonly string perfilNavegador =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GPE", "navegador-fotos");
    private static Process? ventana;

    private static string? accesoToken;
    private static DateTime accesoCaduca;

    public static bool Configurada => LeerCliente() != null;

    // Abre Google Fotos para elegir y devuelve las rutas de las fotos descargadas (vacía si no se eligió nada).
    // estado: lo que se está haciendo, para enseñarlo mientras se espera.
    public static async Task<List<string>> ElegirAsync(Action<string> estado, CancellationToken cancelar)
    {
        var cliente = LeerCliente() ?? throw new GoogleFotosException(
            "Falta google_fotos.txt junto al programa (el proyecto de Google Cloud).");

        string token = await AccesoAsync(cliente, estado, cancelar);

        estado("Abriendo Google Fotos en el navegador...");
        using var sesion = await PedirAsync(HttpMethod.Post, $"{UrlPicker}/sessions", token, cancelar, "{}");
        string sesionId = sesion.RootElement.GetProperty("id").GetString()!;
        string pickerUri = sesion.RootElement.GetProperty("pickerUri").GetString()!;
        try
        {
            AbrirVentana(pickerUri.TrimEnd('/') + "/autoclose");
            estado("Elige las fotos en la ventana de Google Fotos que se ha abierto y pulsa \"Listo\".");

            if (!await EsperarEleccionAsync(sesion.RootElement, sesionId, token, cancelar))
                return new List<string>();
            await CerrarVentanaAsync();

            estado("Descargando las fotos...");
            return await DescargarAsync(sesionId, token, estado, cancelar);
        }
        finally
        {
            await CerrarVentanaAsync();
            // Las fotos elegidas dejan de estar a nuestro alcance; si falla da igual, caduca sola
            try { (await PedirAsync(HttpMethod.Delete, $"{UrlPicker}/sessions/{sesionId}", token, CancellationToken.None)).Dispose(); }
            catch (Exception ex) when (ex is HttpRequestException or GoogleFotosException or TaskCanceledException) { }
        }
    }

    // Esperar a que se pulse "Listo" en Google Fotos. false si se acaba el tiempo de la sesión.
    private static async Task<bool> EsperarEleccionAsync(JsonElement sesion, string sesionId, string token,
        CancellationToken cancelar)
    {
        TimeSpan intervalo = TimeSpan.FromSeconds(5);
        DateTime limite = DateTime.UtcNow.AddMinutes(30);
        LeerEspera(sesion, ref intervalo, ref limite);

        while (DateTime.UtcNow < limite)
        {
            await Task.Delay(intervalo, cancelar);
            using var actual = await PedirAsync(HttpMethod.Get, $"{UrlPicker}/sessions/{sesionId}", token, cancelar);
            if (actual.RootElement.TryGetProperty("mediaItemsSet", out var listo) && listo.GetBoolean())
                return true;
            LeerEspera(actual.RootElement, ref intervalo, ref limite);
        }
        return false;
    }

    // pollingConfig: cada cuánto preguntar y hasta cuándo ("5s", "1799.5s")
    private static void LeerEspera(JsonElement sesion, ref TimeSpan intervalo, ref DateTime limite)
    {
        if (!sesion.TryGetProperty("pollingConfig", out var config)) return;
        if (config.TryGetProperty("pollInterval", out var p) && Duracion(p.GetString()) is TimeSpan i && i > TimeSpan.Zero)
            intervalo = i;
        if (config.TryGetProperty("timeoutIn", out var t) && Duracion(t.GetString()) is TimeSpan d)
            limite = DateTime.UtcNow + d;
    }

    private static TimeSpan? Duracion(string? texto) =>
        texto != null && texto.EndsWith('s') &&
        double.TryParse(texto[..^1], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double segundos)
            ? TimeSpan.FromSeconds(segundos)
            : null;

    private static async Task<List<string>> DescargarAsync(string sesionId, string token, Action<string> estado,
        CancellationToken cancelar)
    {
        BorrarDescargasViejas();
        string carpeta = Path.Combine(carpetaDescargas, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(carpeta);

        var rutas = new List<string>();
        int videos = 0;
        string? pagina = null;
        do
        {
            string url = $"{UrlPicker}/mediaItems?sessionId={Uri.EscapeDataString(sesionId)}&pageSize=100" +
                         (pagina != null ? "&pageToken=" + Uri.EscapeDataString(pagina) : "");
            using var respuesta = await PedirAsync(HttpMethod.Get, url, token, cancelar);
            var raiz = respuesta.RootElement;

            if (raiz.TryGetProperty("mediaItems", out var elementos))
                foreach (var elemento in elementos.EnumerateArray())
                {
                    if (elemento.TryGetProperty("type", out var tipo) && tipo.GetString() == "VIDEO")
                    {
                        videos++;
                        continue;
                    }
                    var archivo = elemento.GetProperty("mediaFile");
                    string baseUrl = archivo.GetProperty("baseUrl").GetString()!;
                    string nombre = archivo.TryGetProperty("filename", out var n) ? n.GetString() ?? "foto" : "foto";
                    int ancho = 0, alto = 0;
                    if (archivo.TryGetProperty("mediaFileMetadata", out var meta))
                    {
                        if (meta.TryGetProperty("width", out var w)) w.TryGetInt32(out ancho);
                        if (meta.TryGetProperty("height", out var h)) h.TryGetInt32(out alto);
                    }

                    estado($"Descargando las fotos... ({rutas.Count + 1})");
                    rutas.Add(await DescargarFotoAsync(baseUrl, nombre, ancho, alto, carpeta, token, cancelar));
                }

            pagina = raiz.TryGetProperty("nextPageToken", out var siguiente) ? siguiente.GetString() : null;
        } while (!string.IsNullOrEmpty(pagina));

        if (videos > 0 && rutas.Count == 0)
            throw new GoogleFotosException("Solo se han elegido vídeos. En la ficha solo se pueden añadir fotos.");
        return rutas;
    }

    private static async Task<string> DescargarFotoAsync(string baseUrl, string nombre, int ancho, int alto,
        string carpeta, string token, CancellationToken cancelar)
    {
        // Con ancho y alto máximos Google la escala (sin agrandarla) y la da en un formato que se ve en GPE
        int w = ancho > 0 ? Math.Min(ancho, LadoMaximo) : LadoMaximo;
        int h = alto > 0 ? Math.Min(alto, LadoMaximo) : LadoMaximo;
        using var peticion = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}=w{w}-h{h}");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var respuesta = await http.SendAsync(peticion, cancelar);
        if (!respuesta.IsSuccessStatusCode)
            throw new GoogleFotosException($"Google Fotos no ha dejado descargar \"{nombre}\" ({(int)respuesta.StatusCode}).");

        string extension = respuesta.Content.Headers.ContentType?.MediaType switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/gif" => ".gif",
            "image/bmp" => ".bmp",
            var otro => throw new GoogleFotosException($"\"{nombre}\" ha llegado en un formato que GPE no admite ({otro}).")
        };

        string baseNombre = string.Concat(Path.GetFileNameWithoutExtension(nombre).Split(Path.GetInvalidFileNameChars()));
        if (baseNombre == "") baseNombre = "foto";
        string ruta = Path.Combine(carpeta, baseNombre + extension);
        for (int i = 2; File.Exists(ruta); i++)
            ruta = Path.Combine(carpeta, $"{baseNombre} ({i}){extension}");

        await using (var destino = File.Create(ruta))
            await respuesta.Content.CopyToAsync(destino, cancelar);
        return ruta;
    }

    // Las descargas de otros días ya se guardaron con su ficha (o se descartaron)
    private static void BorrarDescargasViejas()
    {
        try
        {
            if (!Directory.Exists(carpetaDescargas)) return;
            foreach (var carpeta in new DirectoryInfo(carpetaDescargas).GetDirectories())
                if (carpeta.CreationTime < DateTime.Now.AddDays(-2))
                    carpeta.Delete(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // Permiso de Google

    private record Cliente(string Id, string Secreto);

    private static Cliente? LeerCliente()
    {
        string ruta = Path.Combine(AppContext.BaseDirectory, "google_fotos.txt");
        if (!File.Exists(ruta)) return null;
        var lineas = File.ReadAllLines(ruta).Select(l => l.Trim()).Where(l => l != "").ToArray();
        return lineas.Length >= 2 ? new Cliente(lineas[0], lineas[1]) : null;
    }

    private static async Task<string> AccesoAsync(Cliente cliente, Action<string> estado, CancellationToken cancelar)
    {
        if (accesoToken != null && DateTime.UtcNow < accesoCaduca) return accesoToken;

        if (LeerPermiso() is string permiso)
        {
            using var respuesta = await TokenAsync(new()
            {
                ["client_id"] = cliente.Id,
                ["client_secret"] = cliente.Secreto,
                ["refresh_token"] = permiso,
                ["grant_type"] = "refresh_token"
            }, cancelar);
            if (respuesta != null) return GuardarAcceso(respuesta.RootElement);
            BorrarPermiso();   // retirado desde la cuenta de Google o caducado: se vuelve a pedir
        }

        estado("Entra con tu cuenta de Google en el navegador y da permiso a GPE para ver las fotos que elijas.");
        return await AutorizarAsync(cliente, cancelar);
    }

    // Primera vez: el navegador vuelve a http://127.0.0.1:puerto/ con el código (OAuth para aplicaciones de escritorio, con PKCE)
    private static async Task<string> AutorizarAsync(Cliente cliente, CancellationToken cancelar)
    {
        string verificador = Base64Url(RandomNumberGenerator.GetBytes(32));
        string reto = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verificador)));
        string estadoOauth = Base64Url(RandomNumberGenerator.GetBytes(16));

        using var escucha = Escuchar(out string redirect);

        AbrirVentana(UrlAutorizar +
            "?client_id=" + Uri.EscapeDataString(cliente.Id) +
            "&redirect_uri=" + Uri.EscapeDataString(redirect) +
            "&response_type=code" +
            "&scope=" + Uri.EscapeDataString(Alcance) +
            "&code_challenge=" + reto +
            "&code_challenge_method=S256" +
            "&access_type=offline&prompt=consent" +
            "&state=" + estadoOauth);

        HttpListenerContext contexto;
        using (cancelar.Register(() => { escucha.Stop(); _ = CerrarVentanaAsync(); }))
        {
            try { contexto = await escucha.GetContextAsync(); }
            catch (Exception) when (cancelar.IsCancellationRequested) { throw new OperationCanceledException(cancelar); }
        }

        string? codigo = contexto.Request.QueryString["code"];
        string? error = contexto.Request.QueryString["error"];
        bool valido = codigo != null && contexto.Request.QueryString["state"] == estadoOauth;
        await ResponderNavegadorAsync(contexto.Response, valido
            ? "Listo. Volviendo a GPE..."
            : "No se ha dado permiso a GPE.");
        await CerrarVentanaAsync();

        if (!valido)
            throw new GoogleFotosException(error == "access_denied"
                ? "No se ha dado permiso para ver las fotos de Google Fotos."
                : "Google no ha devuelto el permiso (" + (error ?? "respuesta no válida") + ").");

        using var respuesta = await TokenAsync(new()
        {
            ["client_id"] = cliente.Id,
            ["client_secret"] = cliente.Secreto,
            ["code"] = codigo!,
            ["code_verifier"] = verificador,
            ["grant_type"] = "authorization_code",
            ["redirect_uri"] = redirect
        }, cancelar) ?? throw new GoogleFotosException("Google no ha aceptado el permiso. Vuelve a intentarlo.");

        if (respuesta.RootElement.TryGetProperty("refresh_token", out var permiso) && permiso.GetString() is string p)
            GuardarPermiso(p);
        return GuardarAcceso(respuesta.RootElement);
    }

    private static string GuardarAcceso(JsonElement respuesta)
    {
        accesoToken = respuesta.GetProperty("access_token").GetString()!;
        int segundos = respuesta.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out int s) ? s : 3600;
        accesoCaduca = DateTime.UtcNow.AddSeconds(segundos - 60);
        return accesoToken;
    }

    // null si Google rechaza el permiso (400/401); otros fallos, excepción
    private static async Task<JsonDocument?> TokenAsync(Dictionary<string, string> datos, CancellationToken cancelar)
    {
        using var respuesta = await http.PostAsync(UrlToken, new FormUrlEncodedContent(datos), cancelar);
        if (respuesta.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized) return null;
        if (!respuesta.IsSuccessStatusCode)
            throw new GoogleFotosException($"Google no responde ({(int)respuesta.StatusCode}). Vuelve a intentarlo más tarde.");
        return JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync(cancelar));
    }

    private static string? LeerPermiso()
    {
        try
        {
            if (!File.Exists(archivoPermiso)) return null;
            byte[] datos = ProtectedData.Unprotect(File.ReadAllBytes(archivoPermiso), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(datos);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException) { return null; }
    }

    private static void GuardarPermiso(string permiso)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(archivoPermiso)!);
        File.WriteAllBytes(archivoPermiso,
            ProtectedData.Protect(Encoding.UTF8.GetBytes(permiso), null, DataProtectionScope.CurrentUser));
    }

    private static void BorrarPermiso()
    {
        accesoToken = null;
        try { File.Delete(archivoPermiso); } catch (IOException) { }
    }

    // Llamadas a la API

    private static async Task<JsonDocument> PedirAsync(HttpMethod metodo, string url, string token,
        CancellationToken cancelar, string? cuerpo = null)
    {
        using var peticion = new HttpRequestMessage(metodo, url);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (cuerpo != null) peticion.Content = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        using var respuesta = await http.SendAsync(peticion, cancelar);
        string texto = await respuesta.Content.ReadAsStringAsync(cancelar);
        if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
        {
            BorrarPermiso();
            throw new GoogleFotosException("Google ha retirado el permiso. Vuelve a pulsar el botón para darlo otra vez.");
        }
        if (!respuesta.IsSuccessStatusCode)
            throw new GoogleFotosException($"Google Fotos ha dado un error ({(int)respuesta.StatusCode}).\n\n{MensajeGoogle(texto)}");
        return JsonDocument.Parse(texto == "" ? "{}" : texto);
    }

    private static string MensajeGoogle(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("error").GetProperty("message").GetString() ?? json;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { return json; }
    }

    // Utilidades

    // Sin Edge se abre en el navegador de siempre (la pestaña hay que cerrarla a mano)
    private static void AbrirVentana(string url)
    {
        string? edge = new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }
            .Select(c => Path.Combine(Environment.GetFolderPath(c), "Microsoft", "Edge", "Application", "msedge.exe"))
            .FirstOrDefault(File.Exists);
        if (edge == null)
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return;
        }

        var inicio = new ProcessStartInfo(edge);
        inicio.ArgumentList.Add("--user-data-dir=" + perfilNavegador);
        inicio.ArgumentList.Add("--no-first-run");
        inicio.ArgumentList.Add("--no-default-browser-check");
        inicio.ArgumentList.Add("--window-size=1100,800");
        inicio.ArgumentList.Add("--app=" + url);
        ventana = Process.Start(inicio);
    }

    // Primero por las buenas, para que Edge guarde la sesión de Google
    private static async Task CerrarVentanaAsync()
    {
        using var proceso = Interlocked.Exchange(ref ventana, null);
        if (proceso == null) return;
        try
        {
            if (proceso.HasExited) return;
            proceso.CloseMainWindow();
            using var plazo = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            try { await proceso.WaitForExitAsync(plazo.Token); }
            catch (OperationCanceledException) { proceso.Kill(entireProcessTree: true); }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    private static async Task ResponderNavegadorAsync(HttpListenerResponse respuesta, string texto)
    {
        byte[] html = Encoding.UTF8.GetBytes(
            "<!doctype html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>GPE</title></head>" +
            "<body style=\"font-family:Segoe UI,sans-serif;padding:40px;font-size:18px\">" +
            WebUtility.HtmlEncode(texto) + "</body></html>");
        respuesta.ContentType = "text/html; charset=utf-8";
        respuesta.ContentLength64 = html.Length;
        await respuesta.OutputStream.WriteAsync(html);
        respuesta.Close();
    }

    // Sin ser administrador, en algunos Windows no se puede escuchar en 127.0.0.1 y sí en localhost (Google admite los dos)
    private static HttpListener Escuchar(out string redirect)
    {
        int puerto = PuertoLibre();
        foreach (string host in new[] { "127.0.0.1", "localhost" })
        {
            var escucha = new HttpListener();
            redirect = $"http://{host}:{puerto}/";
            escucha.Prefixes.Add(redirect);
            try
            {
                escucha.Start();
                return escucha;
            }
            catch (HttpListenerException) when (host != "localhost")
            {
                escucha.Close();
            }
        }
        throw new UnreachableException();
    }

    private static int PuertoLibre()
    {
        var escucha = new TcpListener(IPAddress.Loopback, 0);
        escucha.Start();
        int puerto = ((IPEndPoint)escucha.LocalEndpoint).Port;
        escucha.Stop();
        return puerto;
    }

    private static string Base64Url(byte[] datos) =>
        Convert.ToBase64String(datos).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

// Algo que no ha salido con Google Fotos, con el texto para el usuario
public class GoogleFotosException(string mensaje) : Exception(mensaje);
