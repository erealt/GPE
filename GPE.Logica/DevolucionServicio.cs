using GPE.Datos;

namespace GPE.Logica;

public class DevolucionServicio
{
    private readonly DevolucionRepositorio repositorio = new();

    // Consultas

    private static readonly int[] TodasLasFases =
    {
        Fase.SolicitudRecibida, Fase.RecogidaSolicitada, Fase.MercanciaRecibida,
        Fase.RevisadaAlmacen, Fase.AbonoRealizado
    };

    // Cada rol ve en la lista las devoluciones que esperan algo de él
    private static readonly Dictionary<string, int[]> FasesPorRol = new()
    {
        // Todas, para poder seguirlas (las del almacén se abren en solo consulta)
        [Rol.Devoluciones] = TodasLasFases,
        // Administración solo las consulta
        [Rol.Administracion] = TodasLasFases,
        // Las que tienen la recogida programada y las que ya han llegado sin revisar
        [Rol.Almacen] = new[] { Fase.RecogidaSolicitada, Fase.MercanciaRecibida },
    };

    // Lo que le toca hacer a cada rol, para el aviso al abrir GPE. La fase 2 no está: el almacén no
    // puede hacer nada hasta que llegue la mercancía (lo que no llega sale en el resumen de los viernes).
    private static readonly Dictionary<string, int[]> FasesPendientesPorRol = new()
    {
        [Rol.Devoluciones] = new[] { Fase.SolicitudRecibida, Fase.RevisadaAlmacen },
        [Rol.Almacen] = new[] { Fase.MercanciaRecibida },
    };

    public static bool EsPendienteDelUsuario(DevolucionFila devolucion) =>
        FasesPendientesPorRol.Any(p => p.Value.Contains(devolucion.Fase) && Sesion.TieneRol(p.Key));

    public static string TextoPendiente(int fase) => fase switch
    {
        Fase.SolicitudRecibida => "Solicitar la recogida",
        Fase.MercanciaRecibida => "Revisar la mercancía",
        _ => "Registrar el abono"
    };

    // Desde cuándo espera: desde la llegada o, si aún no ha llegado, desde la solicitud
    public static DateTime EsperaDesde(DevolucionFila devolucion) => devolucion.FechaLlegada ?? devolucion.FechaSolicitud;

    public static int DiasEsperando(DevolucionFila devolucion) => (DateTime.Today - EsperaDesde(devolucion).Date).Days;

    // Fases de todos los roles del usuario. Las cerradas las ve cualquiera (filtrando por "Cierre").
    public static HashSet<int> FasesVisibles()
    {
        var fases = Sesion.Roles.Where(FasesPorRol.ContainsKey).SelectMany(r => FasesPorRol[r]).ToHashSet();
        fases.Add(Fase.Cierre);
        return fases;
    }

    // Las visibles sin las cerradas, para la lista, el inicio y el aviso de pendientes
    public List<DevolucionFila> ObtenerDevolucionesEnCurso() =>
        repositorio.ObtenerDevoluciones(FasesVisibles().Where(f => f != Fase.Cierre));

    // Las cerradas son cada vez más: la lista solo las pide al buscarlas o filtrar por su estado
    // Las del almacén (las mismas que ve el rol Almacén en el escritorio), para la web
    public List<DevolucionFila> ObtenerDevolucionesAlmacen() =>
        repositorio.ObtenerDevoluciones(FasesPorRol[Rol.Almacen]);

    public List<DevolucionFila> ObtenerDevolucionesCerradas() =>
        repositorio.ObtenerDevoluciones(new[] { Fase.Cierre });

    public string ObtenerNombreEstadoCierre() => repositorio.ObtenerEstados()[Fase.Cierre - 1];

    public DevolucionFila? ObtenerDevolucion(int devolucionId) => repositorio.ObtenerDevolucion(devolucionId);

    public string? ObtenerObservacionesSolicitud(int devolucionId) =>
        repositorio.ObtenerObservacionesSolicitud(devolucionId);

    // Los estados vienen ordenados por fase (el primero es la fase 1)
    public List<string> ObtenerEstadosVisibles()
    {
        var fases = FasesVisibles();
        return repositorio.ObtenerEstados().Where((estado, i) => fases.Contains(i + 1)).ToList();
    }

    // Los clientes de TenDB con factura en los últimos 3 años (se copian a CLIENTE al abrir "Nueva devolución").
    // Si TenDB no responde, salen los que ya hay en GPE y aviso lleva el motivo.
    public List<Cliente> ObtenerClientes(out string? aviso)
    {
        aviso = null;
        try
        {
            return repositorio.SincronizarClientes(new TenDBRepositorio().Clientes());
        }
        catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException)
        {
            aviso = ex.Message;
            return repositorio.ObtenerClientes();
        }
    }

    public List<Producto> ObtenerProductos() => repositorio.ObtenerProductos();

    public List<Usuario> ObtenerUsuarios() => repositorio.ObtenerUsuarios();

    public RecogidaGuardada? ObtenerRecogida(int devolucionId) => repositorio.ObtenerRecogida(devolucionId);

    public List<string> ObtenerRoles(int usuarioId) => repositorio.ObtenerRoles(usuarioId);

    // Segunda comprobación de permisos: las pantallas ya no dejan hacerlo a otros roles.
    private static void ExigirRol(string rol, string accion)
    {
        if (!Sesion.TieneRol(rol))
            throw new ReglaNegocioException($"No tienes permiso para {accion}: hace falta el rol {rol}.");
    }

    // Recibo y fotos son del almacén; el documento del abono, de administración
    private static void ExigirRolAdjunto(string tipo) =>
        ExigirRol(tipo == TipoAdjunto.Abono ? Rol.Devoluciones : Rol.Almacen, "cambiar estos archivos");

    public List<EntradaHistorial> ObtenerHistorial(int devolucionId)
    {
        var nombres = repositorio.ObtenerNombresPorCampo();
        return HistorialFormateador.Agrupar(repositorio.ObtenerHistorial(devolucionId), nombres);
    }

    // Operaciones

    public int CrearDevolucion(DatosNuevaDevolucion datos)
    {
        ExigirRol(Rol.Devoluciones, "dar de alta devoluciones");
        Validar(datos);
        int id = repositorio.InsertarDevolucion(datos);
        AvisoServicio.EnviarPendientesEnSegundoPlano();
        return id;
    }

    // Almacén

    private const string MensajeOtroUsuario =
        "Otro usuario ya ha cambiado el estado de esta devolución. Cierra la pantalla y vuelve a abrirla.";

    public List<LineaSolicitada> ObtenerProductosSolicitados(int devolucionId) =>
        repositorio.ObtenerProductosSolicitados(devolucionId);

    public List<LineaRevision> ObtenerLineasRevision(int devolucionId) =>
        repositorio.ObtenerLineasRevision(devolucionId);

    public CabeceraRevision ObtenerCabeceraRevision(int devolucionId) =>
        repositorio.ObtenerCabeceraRevision(devolucionId);

    // Solo se reabre el último paso: 3 → 2 deshace la recepción, 4 → 3 la revisión y 6 → 4 el abono.
    public void Reabrir(int devolucionId, int faseActual, string motivo)
    {
        if (faseActual is not (Fase.MercanciaRecibida or Fase.RevisadaAlmacen or Fase.Cierre))
            throw new ReglaNegocioException("Este paso ya no se puede reabrir.");
        if (faseActual == Fase.Cierre)
            ExigirRol(Rol.Devoluciones, "reabrir el abono");
        else
            ExigirRol(Rol.Almacen, "reabrir este paso del almacén");

        motivo = motivo.Trim();
        if (motivo.Length < 5)
            throw new ReglaNegocioException("Explica el motivo para reabrir (al menos 5 caracteres).");
        if (motivo.Length > 500)
            throw new ReglaNegocioException("El motivo no puede superar los 500 caracteres.");

        if (!repositorio.Reabrir(devolucionId, faseActual, motivo))
            throw new ReglaNegocioException(MensajeOtroUsuario);
    }

    // Hace falta el recibo: el que se adjunta ahora o uno de una recepción deshecha
    public void MarcarRecibida(int devolucionId, IEnumerable<string> rutasRecibo)
    {
        ExigirRol(Rol.Almacen, "marcar la mercancía como recibida");
        MarcarRecibida(devolucionId, LeerArchivos(TipoAdjunto.Recibo, rutasRecibo));
    }

    // Desde la web: el recibo ya viene leído (foto hecha con el móvil)
    public void MarcarRecibida(int devolucionId, List<ArchivoNuevo> recibo)
    {
        ExigirRol(Rol.Almacen, "marcar la mercancía como recibida");
        ComprobarArchivos(TipoAdjunto.Recibo, recibo);
        if (recibo.Count == 0 && repositorio.ObtenerAdjuntos(devolucionId, TipoAdjunto.Recibo).Count == 0)
            throw new ReglaNegocioException("Adjunta el recibo de la agencia de transporte.");

        if (!repositorio.MarcarRecibida(devolucionId, DateTime.Today, recibo))
            throw new ReglaNegocioException(MensajeOtroUsuario);
    }

    // Comprueba que una línea de la revisión esté completa. Devuelve el error o null si está bien.
    public static string? ErrorLinea(int? productoId, string? lote, int? cantidad, bool? apto)
    {
        if (productoId == null) return "Elige el código del producto.";
        if (lote?.Length > 30) return "El lote no puede superar los 30 caracteres.";
        if (cantidad == null) return "Indica la cantidad.";
        if (cantidad <= 0) return "La cantidad debe ser mayor que 0.";
        if (apto == null) return "Indica si está bien para servir.";
        return null;
    }

    public void FinalizarRevision(DatosRevision datos)
    {
        ExigirRol(Rol.Almacen, "finalizar la revisión");
        if (string.IsNullOrWhiteSpace(datos.RevisadaPor))
            throw new ReglaNegocioException("Indica quién ha revisado la mercancía.");
        if (datos.RevisadaPor.Length > 100 || datos.Agencia?.Length > 100)
            throw new ReglaNegocioException("La agencia y quién revisa no pueden superar los 100 caracteres.");

        if (datos.Lineas.Count == 0)
            throw new ReglaNegocioException("Apunta al menos un producto de la mercancía recibida.");
        if (datos.Lineas.Any(l => ErrorLinea(l.ProductoId, l.Lote, l.Cantidad, l.Apto) != null))
            throw new ReglaNegocioException("Hay líneas de producto incompletas o con errores.");

        if (!repositorio.FinalizarRevision(datos))
            throw new ReglaNegocioException(MensajeOtroUsuario);
        AvisoServicio.EnviarPendientesEnSegundoPlano();
    }

    // Abono y cierre

    // "hoy", "1 día", "5 días"
    public static string TextoDias(int dias) => dias switch
    {
        0 => "hoy",
        1 => "1 día",
        _ => $"{dias} días"
    };

    public AbonoGuardado? ObtenerAbono(int devolucionId) => repositorio.ObtenerAbono(devolucionId);

    // Solo es un aviso: un mismo abono podría cubrir varias devoluciones
    public string? DevolucionConNumeroAbono(string numeroAbono, int devolucionId) =>
        repositorio.DevolucionConNumeroAbono(numeroAbono.Trim(), devolucionId);

    public void RegistrarAbono(DatosAbono datos, DateTime? fechaLlegada)
    {
        ExigirRol(Rol.Devoluciones, "registrar el abono");
        ValidarAbono(datos, fechaLlegada);

        if (datos.Resultado != ResultadoAbono.Ninguno
            && repositorio.ObtenerAdjuntos(datos.DevolucionId, TipoAdjunto.Abono).Count == 0)
            throw new ReglaNegocioException("Adjunta el documento del abono.");

        if (!repositorio.RegistrarAbono(datos, DateTime.Today))
            throw new ReglaNegocioException(MensajeOtroUsuario);
        AvisoServicio.EnviarPendientesEnSegundoPlano();
    }

    private static void ValidarAbono(DatosAbono datos, DateTime? fechaLlegada)
    {
        if (datos.Resultado is not (ResultadoAbono.Total or ResultadoAbono.Parcial or ResultadoAbono.Ninguno))
            throw new ReglaNegocioException("Indica si se abona todo, una parte o nada.");

        if (datos.Resultado != ResultadoAbono.Ninguno)
        {
            if (string.IsNullOrWhiteSpace(datos.Numero))
                throw new ReglaNegocioException("Indica el número del abono.");
            if (datos.Numero.Length > 30)
                throw new ReglaNegocioException("El número del abono no puede superar los 30 caracteres.");
            if (datos.Importe is not > 0)
                throw new ReglaNegocioException("El importe del abono debe ser mayor que 0.");
        }
        else if (datos.Numero != null || datos.Importe != null)
        {
            throw new ReglaNegocioException("Si no hay abono no se indica número ni importe.");
        }

        if (datos.Resultado != ResultadoAbono.Total && string.IsNullOrWhiteSpace(datos.Observaciones))
            throw new ReglaNegocioException(datos.Resultado == ResultadoAbono.Parcial
                ? "Explica en observaciones por qué el abono es parcial."
                : "Explica en observaciones por qué no se abona.");

        if (datos.Fecha.Date > DateTime.Today)
            throw new ReglaNegocioException("La fecha del abono no puede ser posterior a hoy.");
        if (fechaLlegada != null && datos.Fecha.Date < fechaLlegada.Value.Date)
            throw new ReglaNegocioException("La fecha del abono no puede ser anterior a la llegada de la mercancía.");
    }

    // Adjuntos

    public const int TamanoMaximoAdjunto = 10 * 1024 * 1024;   // 10 MB por archivo

    private static readonly Dictionary<string, string[]> ExtensionesPermitidas = new()
    {
        [TipoAdjunto.Foto] = new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif" },
        [TipoAdjunto.Abono] = new[] { ".pdf", ".jpg", ".jpeg", ".png" },
        [TipoAdjunto.Recibo] = new[] { ".pdf", ".jpg", ".jpeg", ".png" },
    };

    public static string[] Extensiones(string tipo) => ExtensionesPermitidas[tipo];

    public List<AdjuntoInfo> ObtenerAdjuntos(int devolucionId, string tipo) =>
        repositorio.ObtenerAdjuntos(devolucionId, tipo);

    public byte[] ObtenerContenidoAdjunto(int adjuntoId) => repositorio.ObtenerContenidoAdjunto(adjuntoId);

    public void EliminarAdjunto(int adjuntoId, string tipo)
    {
        ExigirRolAdjunto(tipo);
        repositorio.EliminarAdjunto(adjuntoId);
    }

    public void AnadirAdjuntos(int devolucionId, string tipo, IEnumerable<string> rutas)
    {
        ExigirRolAdjunto(tipo);
        var archivos = LeerArchivos(tipo, rutas);
        if (archivos.Count > 0)
            repositorio.InsertarAdjuntos(devolucionId, tipo, archivos);
    }

    // Desde la web: los archivos ya vienen leídos del móvil
    public void AnadirAdjuntos(int devolucionId, string tipo, List<ArchivoNuevo> archivos)
    {
        ExigirRolAdjunto(tipo);
        ComprobarArchivos(tipo, archivos);
        if (archivos.Count > 0)
            repositorio.InsertarAdjuntos(devolucionId, tipo, archivos);
    }

    // Un adjunto con su nombre, o null si ya no existe (para verlo desde la web)
    public (string Nombre, byte[] Contenido)? ObtenerAdjunto(int adjuntoId) => repositorio.ObtenerAdjunto(adjuntoId);

    // Tipo y tamaño de un archivo: el error o null si vale
    public static string? ErrorArchivo(string tipo, string nombre, long tamano)
    {
        if (!ExtensionesPermitidas[tipo].Contains(Path.GetExtension(nombre).ToLowerInvariant()))
            return $"\"{nombre}\" no es un tipo de archivo permitido.";
        if (tamano > TamanoMaximoAdjunto)
            return $"\"{nombre}\" ocupa más de 10 MB.";
        return null;
    }

    private static void ComprobarArchivos(string tipo, List<ArchivoNuevo> archivos)
    {
        foreach (var archivo in archivos)
            if (ErrorArchivo(tipo, archivo.NombreArchivo, archivo.Contenido.Length) is string error)
                throw new ReglaNegocioException(error);
    }

    // Comprueba el tipo y el tamaño de cada archivo y lo lee
    private static List<ArchivoNuevo> LeerArchivos(string tipo, IEnumerable<string> rutas)
    {
        var archivos = new List<ArchivoNuevo>();
        foreach (string ruta in rutas)
        {
            string nombre = Path.GetFileName(ruta);
            if (ErrorArchivo(tipo, nombre, new FileInfo(ruta).Length) is string error)
                throw new ReglaNegocioException(error);

            archivos.Add(new ArchivoNuevo(nombre, File.ReadAllBytes(ruta)));
        }
        return archivos;
    }

    // Recogida

    public void GuardarRecogida(DatosRecogida datos, DateTime fechaSolicitud)
    {
        ExigirRol(Rol.Devoluciones, "programar la recogida");
        ValidarRecogida(datos, fechaSolicitud);
        if (!repositorio.GuardarRecogida(datos))
            throw new ReglaNegocioException("La mercancía ya ha llegado: la recogida ya no se puede modificar.");
        AvisoServicio.EnviarPendientesEnSegundoPlano();
    }

    private static void ValidarRecogida(DatosRecogida datos, DateTime fechaSolicitud)
    {
        if (string.IsNullOrWhiteSpace(datos.Transportista))
            throw new ReglaNegocioException("El transportista es obligatorio.");

        if (datos.Transportista.Length > 100)
            throw new ReglaNegocioException("El nombre del transportista no puede superar los 100 caracteres.");

        if (string.IsNullOrWhiteSpace(datos.Direccion))
            throw new ReglaNegocioException("La dirección de recogida es obligatoria.");

        if (datos.Direccion.Length > 200)
            throw new ReglaNegocioException("La dirección no puede superar los 200 caracteres.");

        if (datos.FechaRegistro.Date < fechaSolicitud.Date || datos.FechaRegistro.Date > DateTime.Today)
            throw new ReglaNegocioException("La fecha de registro del transportista no puede ser anterior a la solicitud ni posterior a hoy.");

        if (datos.FechaRecogida.Date < fechaSolicitud.Date)
            throw new ReglaNegocioException("La fecha de recogida prevista no puede ser anterior a la de solicitud.");

        if (datos.TelefonoContacto != null && !TelefonoValido(datos.TelefonoContacto))
            throw new ReglaNegocioException("El teléfono de contacto no es válido.");
    }

    // Admite dígitos, espacios, guiones y "+" inicial, con al menos 9 dígitos
    public static bool TelefonoValido(string telefono) =>
        telefono.Length <= 30
        && telefono.Count(char.IsDigit) >= 9
        && telefono.Select((c, i) => char.IsDigit(c) || c == ' ' || c == '-' || (c == '+' && i == 0)).All(ok => ok);

    private static void Validar(DatosNuevaDevolucion datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Motivo))
            throw new ReglaNegocioException("El motivo de la devolución es obligatorio.");

        if (datos.Motivo.Length > 50)
            throw new ReglaNegocioException("El motivo no puede superar los 50 caracteres.");

        if (datos.Lineas.Any(l => l.Lote?.Length > 30))
            throw new ReglaNegocioException("El lote no puede superar los 30 caracteres.");

        // Los productos son opcionales: muchas veces no se sabe qué va a devolver el cliente
        if (datos.Lineas.Any(l => l.Cantidad <= 0))
            throw new ReglaNegocioException("Todas las cantidades deben ser mayores que 0.");

        if (datos.FechaSolicitud.Date > DateTime.Today)
            throw new ReglaNegocioException("La fecha de solicitud no puede ser posterior a hoy.");
    }
}