using GPE.Datos;

namespace GPE.Logica;

// Estado de un registro. No se guarda: se calcula como la columna "Estado" del Excel.
public static class EstadoRegistro
{
    public const string Abierta = "Abierta";
    public const string Cerrada = "Cerrada";
}

// Fases de un registro: no se guardan, salen de lo rellenado y se completan en cualquier orden.
public static class FaseCalidad
{
    public const string Registro = "Registro";
    public const string AccionInmediata = "Acción inmediata";
    public const string Analisis = "Análisis";
    public const string Correccion = "Corrección";
    public const string Acciones = "Acciones";   // las de una acción de mejora
    public const string Cierre = "Cierre";
}

// Opcional: la fase se puede rellenar, pero este tipo de registro no la necesita
public record EstadoFase(string Fase, bool Hecha, bool Opcional = false);

public class NoConformidadServicio
{
    private readonly NoConformidadRepositorio repositorio = new();

    // Consultas

    public List<NoConformidad> ObtenerRegistros() => repositorio.ObtenerRegistros();

    public NoConformidad? ObtenerRegistro(int id) => repositorio.ObtenerRegistro(id);

    // Las NC, incidencias y mejoras enlazadas a un proveedor (para su ficha)
    public List<NoConformidad> ObtenerDeProveedor(int proveedorId) => repositorio.ObtenerDeProveedor(proveedorId);

    // De esas, las detectadas en los últimos 12 meses
    public static int DelUltimoAno(IEnumerable<NoConformidad> registros) =>
        registros.Count(nc => nc.FechaDetectado.Date > DateTime.Today.AddYears(-1));

    public List<AccionNc> ObtenerAcciones(int id) => repositorio.ObtenerAcciones(id);

    public Dictionary<string, List<OpcionLista>> ObtenerListas() => repositorio.ObtenerListas();

    public List<string> ObtenerClientes() => repositorio.ObtenerClientes();

    // Los proveedores se eligen de la lista de la pantalla Proveedores: los mismos en los dos sitios
    public List<ProveedorDeLista> ObtenerProveedores() => new ProveedorRepositorio().ObtenerLista();

    // Informe en PDF del registro tal como está guardado, y el nombre de archivo que se propone
    public (byte[] Pdf, string NombreArchivo) Informe(int id)
    {
        var nc = repositorio.ObtenerRegistro(id)
            ?? throw new ReglaNegocioException("Este registro ya no existe: puede que otro usuario lo haya borrado.");
        var acciones = repositorio.ObtenerAcciones(id);
        string? origen = nc.Origen == null ? null
            : repositorio.ObtenerListas().GetValueOrDefault(ListaCalidad.Origen)?.FirstOrDefault(o => o.Valor == nc.Origen)?.ToString();

        string nombre = NoConformidadPdf.TituloRegistro(nc);
        foreach (char c in Path.GetInvalidFileNameChars()) nombre = nombre.Replace(c, '-');
        return (NoConformidadPdf.Crear(nc, acciones, origen), nombre + ".pdf");
    }

    // Numeración

    // Serie en la que se numera un registro:
    //   incidencias          1, 2, 3...
    //   NC                   558, 559... (la serie sigue, no empieza cada año)
    //   acciones de mejora   sin número
    // Hasta el 26/11 las NC de auditoría iban aparte según la sección (AC-2026-1, AI-20/04/26-1). La
    // sección ya no se pide y ahora todas van en la serie normal; las antiguas conservan su número.
    public static SerieNumero? Serie(NoConformidad nc) => nc.TipoRegistro switch
    {
        TipoRegistro.Incidencia => new SerieNumero(TipoRegistro.Incidencia, ""),
        TipoRegistro.NoConformidad => new SerieNumero(TipoRegistro.NoConformidad, ""),
        _ => null
    };

    // Conserva su número mientras siga en la misma serie; si no tiene o cambia de serie, toca uno nuevo.
    private static bool Renumerar(NoConformidad? anterior, SerieNumero? serie) =>
        serie != null && (anterior?.Numero == null || Serie(anterior) != serie);

    // Número que se enseña antes de guardar (null: no lleva). El definitivo se calcula al guardar.
    public string? NumeroPrevisto(NoConformidad nc, NoConformidad? anterior)
    {
        var serie = Serie(Normalizar(nc));
        if (serie == null) return null;
        return Renumerar(anterior, serie) ? repositorio.SiguienteNumero(serie) : anterior!.Numero;
    }

    // Cerrada si tiene fecha fin. Sin plazos: la fecha prevista ya no se pide (25/11).
    public static string Estado(DateTime? fechaFin) =>
        fechaFin != null ? EstadoRegistro.Cerrada : EstadoRegistro.Abierta;

    public static string Estado(NoConformidad nc) => Estado(nc.FechaFin);

    public static bool Abierta(NoConformidad nc) => nc.FechaFin == null;

    // Para el inicio: cuántos registros hay abiertos
    public int ContarAbiertas() => repositorio.ContarAbiertas();

    // Fases

    // Todos los tipos tienen las cinco fases, pero solo la NC las necesita todas: a la incidencia
    // le basta la acción inmediata, y a la acción de mejora, sus acciones.
    public static List<EstadoFase> Fases(NoConformidad nc, IEnumerable<AccionNc> acciones)
    {
        var lista = acciones.ToList();
        var correctoras = lista.Where(a => a.Clase == ClaseAccion.Correctora).ToList();
        bool esIncidencia = nc.TipoRegistro == TipoRegistro.Incidencia;
        bool esMejora = nc.TipoRegistro == TipoRegistro.Mejora;

        return new()
        {
            new(FaseCalidad.Registro, !string.IsNullOrWhiteSpace(nc.Problema)),
            new(FaseCalidad.AccionInmediata, lista.Any(a => a.Clase == ClaseAccion.Inmediata), esMejora),
            new(FaseCalidad.Analisis, (!esIncidencia && !esMejora && (nc.PorQues?.Any(p => !p.Vacio) ?? false)) || nc.CausaRaiz != null
                || !string.IsNullOrWhiteSpace(nc.DescripcionCausa)
                || !string.IsNullOrWhiteSpace(nc.AnalisisCausaRaiz), esIncidencia || esMejora),
            new(esMejora ? FaseCalidad.Acciones : FaseCalidad.Correccion,
                correctoras.Count > 0 && correctoras.All(a => a.Hecha), esIncidencia),
            new(FaseCalidad.Cierre, nc.FechaFin != null)
        };
    }

    // Origen (26/11): las NC y las acciones de mejora eligen entre estos cuatro (I Interna,
    // R Reclamación de cliente, A Auditoría, P Proveedor); las incidencias ya no llevan origen.
    // Los demás de la lista (OBRADOR, ALMACEN...) solo se ven en los registros antiguos que los tienen.
    public static readonly string[] Origenes = { "I", "R", "A", "P" };

    public static bool LlevaOrigen(string tipoRegistro) => tipoRegistro != TipoRegistro.Incidencia;

    // Validación

    // Quita espacios, deja en null lo vacío y borra los campos que no son de este tipo
    public static NoConformidad Normalizar(NoConformidad nc)
    {
        static string? Limpio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        bool esNc = nc.TipoRegistro == TipoRegistro.NoConformidad;
        bool esIncidencia = nc.TipoRegistro == TipoRegistro.Incidencia;

        return nc with
        {
            Numero = Limpio(nc.Numero),
            Origen = Limpio(nc.Origen),
            Seccion = Limpio(nc.Seccion),
            Tipo = esNc ? Limpio(nc.Tipo) : null,
            Problema = nc.Problema.Trim(),
            DescripcionCausa = Limpio(nc.DescripcionCausa),
            Cliente = Limpio(nc.Cliente),
            Proveedor = Limpio(nc.Proveedor),
            Lote = Limpio(nc.Lote),
            // El parámetro y su MC: de las incidencias y, desde el 26/11, también de las NC
            // Puede haber varios MC y varios subgrupos (30/11), unidos con VariasOpciones
            // Varios parámetros desde el 02/12, cada opción con el suyo delante si hay más de uno
            McPccBpm = esIncidencia || esNc
                ? ParametrosIncidencia.Unir(ParametrosIncidencia.Repartir(nc.Parametro, nc.McPccBpm))
                : null,
            Parametro = esIncidencia || esNc ? VariasOpciones.Unir(VariasOpciones.Separar(nc.Parametro)) : null,
            Operario = esIncidencia || esNc ? UnirOperarios(Operarios(nc.Operario)) : null,
            CapituloNorma = Limpio(nc.CapituloNorma),
            AnalisisCausaRaiz = Limpio(nc.AnalisisCausaRaiz),
            // Siempre los 5, para que al guardar se borren los que se hayan vaciado.
            // Solo las NC llevan los 5 porqués (25/11): en los demás se guardan vacíos.
            PorQues = Enumerable.Range(0, NoConformidad.NumeroPorQues)
                .Select(i => esNc && nc.PorQues?.ElementAtOrDefault(i) is PorQue p
                    ? new PorQue(Limpio(p.Pregunta), Limpio(p.Respuesta))
                    : new PorQue(null, null))
                .ToList(),
            // Varios grupos desde el 02/12 (Personas; Equipos), con los subgrupos de todos en su columna
            CausaRaiz = VariasOpciones.Unir(VariasOpciones.Separar(nc.CausaRaiz)),
            // Los subgrupos solo con algún grupo
            CausaRaizSubgrupo = Limpio(nc.CausaRaiz) == null ? null : VariasOpciones.Unir(VariasOpciones.Separar(nc.CausaRaizSubgrupo)),
            // Solo cuenta en las NC de un proveedor de la lista (para su nota de reclamaciones)
            SeguridadAlimentaria = esNc && nc.ProveedorId != null ? nc.SeguridadAlimentaria : null
        };
    }

    // Errores de un registro ya normalizado; el campo es el nameof de la propiedad, para ponerlo bajo su control.
    public static List<(string Campo, string Mensaje)> Errores(NoConformidad nc)
    {
        var errores = new List<(string, string)>();
        void Error(string campo, string mensaje) => errores.Add((campo, mensaje));

        bool esNc = nc.TipoRegistro == TipoRegistro.NoConformidad;

        if (!TipoRegistro.Todos.Contains(nc.TipoRegistro))
            Error(nameof(nc.TipoRegistro), "Elige si es una no conformidad, una incidencia o una acción de mejora.");

        if (nc.FechaDetectado.Date > DateTime.Today)
            Error(nameof(nc.FechaDetectado), "La fecha de detección no puede ser futura.");

        if (esNc && nc.Origen == null)
            Error(nameof(nc.Origen), "Elige el origen de la no conformidad.");
        // La sección y el tipo de no conformidad ya no se piden (26/11); las antiguas conservan los suyos

        // Origen R = reclamación de cliente, P = proveedor (en una incidencia el origen no se ve: no cuenta)
        bool llevaOrigen = LlevaOrigen(nc.TipoRegistro);
        if (llevaOrigen && nc.Origen == "R" && nc.Cliente == null)
            Error(nameof(nc.Cliente), "En una reclamación de cliente, indica el cliente.");
        // Una NC antigua puede tener el proveedor escrito a mano (sin enlazar): se deja guardar así
        if (llevaOrigen && nc.Origen == "P" && nc.ProveedorId == null && nc.Proveedor == null)
            Error(nameof(nc.Proveedor), "Si el origen es un proveedor, elige cuál.");
        // Hace falta para la nota de reclamaciones del proveedor
        if (esNc && nc.ProveedorId != null && nc.SeguridadAlimentaria == null)
            Error(nameof(nc.SeguridadAlimentaria), "Indica si afecta a la seguridad alimentaria.");

        if (nc.Operario?.Length > LargoOperarios)
            Error(nameof(nc.Operario), $"Son demasiados operarios: caben {LargoOperarios} letras en total.");

        if (nc.McPccBpm?.Length > LargoVariasOpciones)
            Error(nameof(nc.McPccBpm), "Son demasiados MC / PCC / BPM marcados.");
        if (nc.CausaRaizSubgrupo?.Length > LargoVariasOpciones)
            Error(nameof(nc.CausaRaizSubgrupo), "Son demasiados subgrupos marcados.");

        if (nc.Lote?.Length > LargoLote)
            Error(nameof(nc.Lote), $"El lote es demasiado largo: caben {LargoLote} letras.");

        if (nc.Problema == "")
            Error(nameof(nc.Problema), "Describe el problema detectado.");

        if (nc.FechaPrevista?.Date < nc.FechaDetectado.Date)
            Error(nameof(nc.FechaPrevista), "La fecha prevista no puede ser anterior a la detección.");
        if (nc.FechaFin?.Date < nc.FechaDetectado.Date)
            Error(nameof(nc.FechaFin), "La fecha fin no puede ser anterior a la detección.");
        else if (nc.FechaFin?.Date > DateTime.Today)
            Error(nameof(nc.FechaFin), "La fecha fin no puede ser futura.");

        if (nc.CosteEconomico < 0)
            Error(nameof(nc.CosteEconomico), "El coste no puede ser negativo.");
        if (nc.HorasManoObra < 0)
            Error(nameof(nc.HorasManoObra), "Las horas no pueden ser negativas.");

        return errores;
    }

    public static AccionNc NormalizarAccion(AccionNc accion)
    {
        static string? Limpio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        return accion with
        {
            Accion = accion.Accion.Trim(),
            Fecha = accion.Fecha?.Date,
            Responsable = ResponsablesAccion.Unir(ResponsablesAccion.Separar(accion.Responsable)),
            Observaciones = Limpio(accion.Observaciones),
            // Los seguimientos no llevan prioridad
            Prioridad = accion.Clase == ClaseAccion.Seguimiento ? null : Limpio(accion.Prioridad)
        };
    }

    // Error de una acción ya normalizada (null si está bien). Un seguimiento nuevo necesita fecha;
    // los antiguos (nc_seguimientos.sql) pueden no tenerla.
    public static string? ErrorAccion(AccionNc accion, DateTime fechaDetectado)
    {
        bool esSeguimiento = accion.Clase == ClaseAccion.Seguimiento;
        if (accion.Accion == "")
            return esSeguimiento ? "Describe lo que se ha comprobado." : "Describe la acción.";
        if (esSeguimiento && accion.Fecha == null && accion.Id == 0)
            return "Pon la fecha de la comprobación.";
        if (accion.Fecha < fechaDetectado.Date)
            return "La fecha no puede ser anterior a la detección.";
        return null;
    }

    // Guardado

    private const string MensajeBorrado = "Este registro ya no existe: puede que otro usuario lo haya borrado.";
    private const string MensajeModificado =
        "Otro usuario ha guardado cambios en este registro mientras lo tenías abierto. " +
        "Para no borrar sus cambios, los tuyos no se han guardado.\n\n" +
        "Copia lo que hayas escrito, cierra la ficha y vuelve a abrirla para ver lo último.";

    // Fotos

    public static readonly string[] ExtensionesFoto = { ".jpg", ".jpeg", ".png", ".bmp", ".gif" };
    // Operarios causantes (25/11): puede haber varios, en la misma columna separados por comas
    public const string SeparadorOperarios = ", ";
    public const int LargoOperarios = 150;   // NO_CONFORMIDAD.operario
    public const int LargoLote = 100;        // NO_CONFORMIDAD.lote
    public const int LargoVariasOpciones = 1000;   // NO_CONFORMIDAD.mc_pcc_bpm y causa_raiz_subgrupo (nc_varias_opciones.sql)

    public static List<string> Operarios(string? texto) =>
        (texto ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string? UnirOperarios(IEnumerable<string> operarios)
    {
        var lista = operarios.Select(o => o.Trim()).Where(o => o != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return lista.Count == 0 ? null : string.Join(SeparadorOperarios, lista);
    }

    public const int TamanoMaximoFoto = 10 * 1024 * 1024;   // como los adjuntos de las devoluciones

    public static bool EsFoto(string ruta) => ExtensionesFoto.Contains(Path.GetExtension(ruta).ToLowerInvariant());

    public List<AdjuntoInfo> ObtenerFotos(int noConformidadId) => repositorio.ObtenerFotos(noConformidadId);

    public byte[] ObtenerContenidoFoto(int fotoId) => repositorio.ObtenerContenidoFoto(fotoId);

    // Error de una foto del disco que se va a añadir (null si se puede)
    public static string? ErrorFoto(string ruta) => ErrorFoto(Path.GetFileName(ruta), () => new FileInfo(ruta).Length);

    // Lo mismo para una foto subida desde la web (nombre y tamaño)
    public static string? ErrorFoto(string nombre, long tamano) => ErrorFoto(nombre, () => tamano);

    private static string? ErrorFoto(string nombre, Func<long> tamano)
    {
        if (Path.GetExtension(nombre).Equals(".heic", StringComparison.OrdinalIgnoreCase))
            return $"\"{nombre}\" es una foto de iPhone en formato HEIC, que no se puede ver en GPE. " +
                   "En el iPhone, en Ajustes > Cámara > Formatos, elige \"Más compatible\" y las fotos saldrán en JPG.";
        if (!EsFoto(nombre))
            return $"\"{nombre}\" no es una foto (se admiten {string.Join(", ", ExtensionesFoto)}).";
        if (tamano() > TamanoMaximoFoto)
            return $"\"{nombre}\" ocupa más de 10 MB.";
        return null;
    }

    private static List<ArchivoNuevo> LeerFotos(IEnumerable<string>? rutas)
    {
        var fotos = new List<ArchivoNuevo>();
        foreach (string ruta in rutas ?? Enumerable.Empty<string>())
        {
            if (ErrorFoto(ruta) is string error) throw new ReglaNegocioException(error);
            fotos.Add(new ArchivoNuevo(Path.GetFileName(ruta), File.ReadAllBytes(ruta)));
        }
        return fotos;
    }

    // Crea o guarda el registro con sus acciones y fotos y devuelve su id. El número se calcula aquí.
    // fotosNuevas: rutas en el disco; fotosQuitadas: ids de NC_FOTO.
    public int Guardar(NoConformidad nc, IEnumerable<AccionNc> acciones,
        IEnumerable<string>? fotosNuevas = null, IEnumerable<int>? fotosQuitadas = null) =>
        Guardar(nc, acciones, () => LeerFotos(fotosNuevas), fotosQuitadas);

    // Desde la web: las fotos ya vienen leídas
    public int Guardar(NoConformidad nc, IEnumerable<AccionNc> acciones, IReadOnlyList<ArchivoNuevo> fotosNuevas) =>
        Guardar(nc, acciones, () =>
        {
            foreach (var foto in fotosNuevas)
                if (ErrorFoto(foto.NombreArchivo, foto.Contenido.LongLength) is string error)
                    throw new ReglaNegocioException(error);
            return fotosNuevas.ToList();
        }, null);

    private int Guardar(NoConformidad nc, IEnumerable<AccionNc> acciones,
        Func<List<ArchivoNuevo>> leerFotos, IEnumerable<int>? fotosQuitadas)
    {
        nc = Normalizar(nc);
        var lista = acciones.Select(NormalizarAccion).ToList();

        var errores = Errores(nc);
        if (errores.Count > 0)
            throw new ReglaNegocioException(errores[0].Mensaje);
        foreach (var accion in lista)
            if (ErrorAccion(accion, nc.FechaDetectado) is string error)
                throw new ReglaNegocioException(error);

        if (Sesion.UsuarioActual is not Usuario usuario)
            throw new ReglaNegocioException("No hay ningún usuario elegido.");
        var fotos = leerFotos();
        var quitadas = fotosQuitadas?.ToList();

        var serie = Serie(nc);

        if (nc.Id == 0)
        {
            int id = repositorio.Insertar(nc with { Numero = null }, lista, serie, usuario.Id, fotos);
            AvisoServicio.EnviarAsignacionesEnSegundoPlano();   // a los responsables nuevos de las acciones
            return id;
        }

        // Se mira el número guardado, no el que trae la pantalla
        var anterior = repositorio.ObtenerRegistro(nc.Id)
            ?? throw new ReglaNegocioException(MensajeBorrado);
        nc = nc with { Numero = serie == null ? null : anterior.Numero };

        if (!repositorio.Actualizar(nc, lista, Renumerar(anterior, serie) ? serie : null, usuario.Id, fotos, quitadas))
            throw new ReglaNegocioException(
                repositorio.ObtenerRegistro(nc.Id) == null ? MensajeBorrado : MensajeModificado);
        AvisoServicio.EnviarAsignacionesEnSegundoPlano();
        return nc.Id;
    }

    // Fichas abiertas

    // La pantalla renueva el bloqueo cada minuto; si pasan estos segundos sin renovarlo, caduca.
    public const int SegundosRenovarBloqueo = 60;
    private const int CaducidadBloqueo = 180;

    // Identifica este GPE abierto: el mismo usuario puede tener GPE en dos equipos
    private static readonly Guid EsteGpe = Guid.NewGuid();

    // Bloquea la ficha para este GPE (o lo renueva). null si se puede editar; si no, quién la tiene.
    public BloqueoNc? Bloquear(int noConformidadId)
    {
        if (Sesion.UsuarioActual is not Usuario usuario)
            throw new ReglaNegocioException("No hay ningún usuario elegido.");
        return repositorio.Bloquear(noConformidadId, usuario.Id, EsteGpe, Environment.MachineName, CaducidadBloqueo);
    }

    public void Desbloquear(int noConformidadId) => repositorio.Desbloquear(noConformidadId, EsteGpe);

    // "María tiene abierta esta ficha desde las 10:42 en PC-CALIDAD."
    public static string DescribirBloqueo(BloqueoNc bloqueo)
    {
        string quien = bloqueo.MismoUsuario ? "Tú mismo tienes" : bloqueo.Usuario + " tiene";
        string cuando = bloqueo.Desde.Date == DateTime.Today
            ? $"desde las {bloqueo.Desde:HH:mm}"
            : $"desde el {bloqueo.Desde:dd/MM/yyyy} a las {bloqueo.Desde:HH:mm}";
        return $"{quien} abierta esta ficha {cuando} en el equipo {bloqueo.Equipo}.";
    }
}
