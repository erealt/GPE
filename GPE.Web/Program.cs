using GPE.Logica;
using GPE.Web;
using GPE.Web.Components;
using GPE.Datos;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using System.Data.Common;
using System.Globalization;
using System.Security.Claims;

// Fechas y números como en España (1.234,50), igual que en el escritorio
CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("es-ES");
CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("es-ES");

var builder = WebApplication.CreateBuilder(args);

// Al hacer una foto el móvil deja la página en segundo plano y puede cortar la conexión: el
// servidor guarda la sesión de la página 15 minutos (en vez de 3) para que al volver siga todo igual.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(opciones => opciones.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(15));
builder.Services.AddSingleton<UsuarioWeb>();

// Web de los trabajadores (/acciones), control diario de calidad (/control) y almacén (/almacen): entran con su usuario y
// contraseña del escritorio y la sesión se queda abierta en el móvil 90 días desde la última vez que
// la usan. El DeCA no pide nada.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opciones =>
    {
        opciones.Cookie.Name = "GPE.Web";   // distinto del de TRABAJADOR_WEB: esas sesiones ya no valen
        opciones.Cookie.SameSite = SameSiteMode.Strict;
        opciones.LoginPath = "/acciones/entrar";
        opciones.ExpireTimeSpan = TimeSpan.FromDays(90);
        opciones.SlidingExpiration = true;
        // Como la sesión dura tanto, en cada petición se mira si el usuario sigue de alta y con qué
        // permisos: lo que cambia admin en la pantalla Usuarios del escritorio vale también aquí.
        opciones.Events.OnValidatePrincipal = ComprobarUsuario;
    });
builder.Services.AddCascadingAuthenticationState();

// La cookie de la sesión va cifrada con unas claves. Si no se guardan en un sitio fijo, al actualizar la web
// (se para el grupo de IIS) salen otras y todos los móviles tienen que volver a entrar (30/11).
// En el servidor, instalar-servidor.ps1 pone GPE_CLAVES_WEB (C:\GPE\ClavesWeb); en desarrollo no hace falta.
var carpetaClaves = Environment.GetEnvironmentVariable("GPE_CLAVES_WEB");
if (!string.IsNullOrWhiteSpace(carpetaClaves))
{
    builder.Services.AddDataProtection()
        .SetApplicationName("GPE.Web")
        .PersistKeysToFileSystem(new DirectoryInfo(carpetaClaves))
        .ProtectKeysWithDpapi(protectToLocalMachine: true);
}

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAuthentication();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// PDF y QR ya generados (los genera el botón del formulario). Se abren en el navegador para
// verlos o imprimirlos; al guardarlos conservan su nombre.
app.MapGet("/deca/{id:int}/pdf", (int id, HttpContext http) => Archivo(id, http, DecaServicio.NombreArchivoPdf, "application/pdf"));
app.MapGet("/deca/{id:int}/qr", (int id, HttpContext http) => Archivo(id, http, DecaServicio.NombreArchivoQr, "image/png"));

// Entrar y salir no pueden ser de Blazor: la cookie de la sesión solo se puede poner en una
// petición normal. Sin antiforgery: la cookie es SameSite=Strict y aquí no se cambia ningún dato.
app.MapPost("/acciones/iniciar-sesion", async (HttpContext http) =>
{
    var formulario = await http.Request.ReadFormAsync();
    string usuario = formulario["usuario"].ToString();
    string volver = Volver(formulario["volver"].ToString());
    string conVolver = volver == "/acciones" ? "" : "&volver=" + Uri.EscapeDataString(volver);

    Usuario? encontrado;
    List<string> roles = new();
    List<string> ocultas = new();
    try
    {
        encontrado = new LoginServicio().Entrar(usuario, formulario["clave"].ToString());
        if (encontrado != null)
        {
            roles = new DevolucionServicio().ObtenerRoles(encontrado.Id);
            ocultas = new UsuarioServicio().ObtenerPantallasOcultas(encontrado.Id);
        }
    }
    catch (DbException)
    {
        return Results.Redirect("/acciones/entrar?error=bd" + conVolver);
    }
    if (encontrado == null)
        return Results.Redirect("/acciones/entrar?error=clave&usuario=" + Uri.EscapeDataString(usuario.Trim()) + conVolver);

    var principal = CrearPrincipal(encontrado.Id, encontrado.Nombre, roles, ocultas);

    // Transporte o sin rol: no hay ninguna página para ellos en la web
    if (!TrabajadorActual.VeAlgo(principal))
        return Results.Redirect("/acciones/entrar?error=sinweb&usuario=" + Uri.EscapeDataString(usuario.Trim()) + conVolver);

    await http.SignInAsync(principal, new AuthenticationProperties { IsPersistent = true });

    // Si iba a una página que no le toca, a la suya
    return Results.Redirect(TrabajadorActual.PuedeVer(principal, volver) ? volver : TrabajadorActual.Inicio(principal));
}).DisableAntiforgery();

// Recibo y fotos de una devolución, para verlos desde la web del almacén
app.MapGet("/almacen/archivo/{id:int}", (int id, HttpContext http) =>
{
    if (!TrabajadorActual.VeAlmacen(http.User)) return Results.Redirect("/acciones/entrar?volver=%2Falmacen");

    var archivo = new DevolucionServicio().ObtenerAdjunto(id);
    if (archivo == null) return Results.NotFound("Este archivo ya no existe.");

    var (nombre, contenido) = archivo.Value;
    string tipo = Path.GetExtension(nombre).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp",
        _ => "image/jpeg"
    };
    // Sin nombre: uno con tildes no vale en la cabecera, y así se abre en el navegador
    return Results.File(contenido, tipo);
});

// Para la app de Android (26/11): sus acciones pendientes, para avisar de las nuevas con el móvil
// bloqueado. La app pregunta cada poco con la misma sesión (cookie) con la que se entró en la web.
// A Calidad (30/11) también las acciones que los responsables han marcado hechas y que no ha visto
// en el escritorio, como el recuadro de la esquina.
// Sin sesión: 401 (la app espera a que entre). Con sesión pero sin nada que avisar (solo Almacén,
// solo Limpieza): 403 (la app deja de preguntar).
app.MapGet("/acciones/avisos", (HttpContext http) =>
{
    if (!TrabajadorActual.HaEntrado(http.User))
        return Results.Unauthorized();
    bool veAcciones = TrabajadorActual.VeAcciones(http.User);
    bool veHechas = TrabajadorActual.VeAccionesHechas(http.User);
    if (!veAcciones && !veHechas)
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    try
    {
        string persona = TrabajadorActual.Nombre(http.User)!;
        var pendientes = veAcciones ? new TrabajadorWebServicio().ObtenerPendientes(persona) : [];
        var hechas = veHechas ? new AccionHechaWebServicio().ObtenerSinVer(TrabajadorActual.Usuario(http.User)!.Id) : [];
        return Results.Json(new
        {
            usuario = persona,
            acciones = pendientes.Select(a => new
            {
                id = a.Id,
                titulo = $"{TipoRegistro.Nombre(a.TipoRegistro)} {a.NumeroNc}".Trim()
                         + (a.Prioridad == null ? "" : $" · Prioridad {a.Prioridad.ToLowerInvariant()}"),
                texto = a.Accion
            }),
            hechas = hechas.Select(h => new
            {
                id = h.Id,
                titulo = h.Registro,
                texto = $"{h.Persona} ha hecho su {h.NombreClase}: {h.Accion}"
                        + (string.IsNullOrWhiteSpace(h.Comentario) ? "" : $"\nComentario: {h.Comentario}")
            })
        });
    }
    catch (DbException)
    {
        return Results.StatusCode(503);
    }
});

app.MapGet("/acciones/salir", async (HttpContext http, string? volver) =>
{
    await http.SignOutAsync();
    volver = Volver(volver);
    return Results.Redirect("/acciones/entrar" + (volver == "/acciones" ? "" : "?volver=" + Uri.EscapeDataString(volver)));
});

// Fotos de una casilla de frágiles
app.MapGet("/fragiles/foto/{id:int}", (int id, HttpContext http) =>
{
    if (!TrabajadorActual.HaEntrado(http.User) || !TrabajadorActual.VeControl(http.User, ControlMensual.Fragiles.NombreModulo))
        return Results.Unauthorized();

    var foto = new MantenimientoServicio(ControlMensual.Fragiles).ObtenerFoto(id);
    if (foto == null)
        return Results.NotFound("Esta foto ya no existe.");

    string tipo = Path.GetExtension(foto.NombreArchivo).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp",
        _ => "image/jpeg"
    };
    http.Response.Headers.CacheControl = "private, max-age=3600";
    return Results.File(foto.Contenido, tipo);
});

// Fotos de la ficha, para verlas desde "Mis acciones". Solo las de fichas en las que tiene alguna acción.
app.MapGet("/acciones/foto/{id:int}", (int id, HttpContext http) =>
{
    if (!TrabajadorActual.VeAcciones(http.User))
        return Results.Unauthorized();

    var foto = new TrabajadorWebServicio().ObtenerFoto(id, TrabajadorActual.Nombre(http.User)!);
    if (foto == null)
        return Results.NotFound("Esta foto no existe o no es de una de tus acciones.");

    string nombre = foto.Value.NombreArchivo;
    string tipo = Path.GetExtension(nombre).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".heic" => "image/heic",
        ".bmp" => "image/bmp",
        _ => "image/jpeg"
    };
    http.Response.Headers.CacheControl = "private, max-age=3600";
    return Results.File(foto.Value.Contenido, tipo);
});

app.Run();

static ClaimsPrincipal CrearPrincipal(int id, string nombre, IEnumerable<string> roles, IEnumerable<string> ocultas) =>
    new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, nombre),
         .. roles.Select(r => new Claim(ClaimTypes.Role, r)),
         .. ocultas.Select(p => new Claim(TrabajadorActual.PantallaOculta, p))],
        CookieAuthenticationDefaults.AuthenticationScheme));

static async Task ComprobarUsuario(CookieValidatePrincipalContext contexto)
{
    if (contexto.Principal is not { } principal || TrabajadorActual.Usuario(principal) is not { } usuario) return;

    UsuarioFicha? ahora;
    try
    {
        ahora = new UsuarioServicio().ObtenerSiActivo(usuario.Id);
    }
    catch (DbException)
    {
        return;   // sin base de datos no se cierra la sesión; la página ya dirá que no hay conexión
    }

    var nuevo = ahora == null ? null : CrearPrincipal(ahora.Id, ahora.Nombre, ahora.Roles, ahora.PantallasOcultas);
    if (nuevo == null || !TrabajadorActual.VeAlgo(nuevo))
    {
        contexto.RejectPrincipal();
        await contexto.HttpContext.SignOutAsync();
        return;
    }
    if (ahora!.Nombre == usuario.Nombre && ahora.Roles.ToHashSet().SetEquals(TrabajadorActual.Roles(principal))
        && ahora.PantallasOcultas.ToHashSet().SetEquals(principal.FindAll(TrabajadorActual.PantallaOculta).Select(c => c.Value))) return;
    contexto.ReplacePrincipal(nuevo);
    contexto.ShouldRenew = true;
}

// Página a la que se vuelve después de entrar: solo las de la web con login (nunca otra dirección)
static string Volver(string? volver) => volver is "/control" or "/agua" or "/mantenimiento" or "/fragiles" or "/pendientes" or "/almacen" ? volver : "/acciones";

static IResult Archivo(int id, HttpContext http, Func<GPE.Datos.DecaGuardado, string?> nombre, string tipo)
{
    var deca = new DecaServicio().ObtenerDeca(id);
    if (deca == null) return Results.NotFound("Este DeCA no existe.");

    string? archivo = nombre(deca);
    string ruta = Path.Combine(DecaServicio.CarpetaPdf, archivo ?? "");
    if (archivo == null || !File.Exists(ruta))
        return Results.NotFound("Todavía no se ha generado. Pulsa \"Generar PDF y QR\" en el DeCA.");

    http.Response.Headers.ContentDisposition = $"inline; filename=\"{Path.GetFileName(ruta)}\"";
    return Results.File(ruta, tipo);
}
