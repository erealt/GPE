using System.Data.Common;
using System.Drawing.Drawing2D;
using GPE.Datos;
using GPE.Logica;

namespace GPE.Escritorio;

// Ventana principal. Para añadir un módulo, una entrada más en CrearModulos.
public class FormPrincipal : Form
{
    // Un módulo de la aplicación: su opción del menú y, la primera vez que se elige, su contenido
    private class Modulo(string nombre, string descripcion, Func<string?> resumen, Func<Control> crear)
    {
        public string Nombre { get; } = nombre;
        public string Descripcion { get; } = descripcion;   // la frase de su tarjeta en el inicio
        public Func<string?> Resumen { get; } = resumen;     // dato del momento para la tarjeta
        public Func<Control> Crear { get; } = crear;
        public Control? Contenido { get; set; }              // null hasta que se abre por primera vez
        public Button? Boton { get; set; }
    }

    private readonly Panel zonaModulo = new() { Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel menu = new();
    private Control menuLateral = null!;
    private Control barraSuperior = null!;
    private readonly List<Modulo> modulos;
    // null si el usuario no ve las devoluciones (rol Calidad)
    private readonly ModuloDevoluciones? devoluciones = Sesion.VeDevoluciones ? new() : null;
    private Modulo? actual;

    public FormPrincipal()
    {
        Text = "GPE";
        Icon = Tema.Icono;
        Size = new Size(1400, 800);
        MinimumSize = new Size(1350, 650);
        StartPosition = FormStartPosition.CenterScreen;
        // Se abre ocupando toda la pantalla; al restaurarla se queda con el tamaño de arriba
        WindowState = FormWindowState.Maximized;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        modulos = CrearModulos();

        Controls.Add(zonaModulo);
        Controls.Add(barraSuperior = CrearBarraSuperior());
        Controls.Add(menuLateral = CrearMenuLateral());

        Mostrar(modulos[0]);

        if (devoluciones != null) PrepararModuloDevoluciones(devoluciones);
        PrepararNotificaciones();
    }

    // Notificaciones: la campana de la barra superior las guarda todas, repartidas por apartados, hasta que se
    // resuelven (o, las acciones hechas desde la web, hasta que se ven). Se leen al abrir GPE y cada minuto; al abrir
    // GPE y cuando aparece alguna nueva sale además un recuadro debajo de ella, que se quita solo.
    private const int SegundosRefrescarNotificaciones = 60;
    private readonly BotonCampana campana = new();
    private readonly AccionHechaWebServicio accionesHechas = new();
    private List<SeccionNotificaciones> seccionesNotificaciones = new();
    private HashSet<string> notificacionesConocidas = new();
    private int nuevasSinAvisar;
    private bool refrescandoNotificaciones;
    private FormAvisoEsquina? avisoNotificaciones;

    private void PrepararNotificaciones()
    {
        campana.Click += (s, e) => AbrirCampana();

        var temporizador = new System.Windows.Forms.Timer { Interval = SegundosRefrescarNotificaciones * 1000 };
        temporizador.Tick += (s, e) => _ = RefrescarNotificaciones();
        Shown += (s, e) =>
        {
            temporizador.Start();
            _ = RefrescarNotificaciones();
        };
        // Si el recuadro tuvo que esperar a que se cerrara otra ventana, sale al volver aquí
        Activated += (s, e) => { if (nuevasSinAvisar > 0) BeginInvoke(MostrarAvisoNotificaciones); };
        FormClosed += (s, e) => temporizador.Dispose();
    }

    private async Task RefrescarNotificaciones()
    {
        if (refrescandoNotificaciones) return;
        refrescandoNotificaciones = true;
        try
        {
            var secciones = await Task.Run(RecopilarNotificaciones);
            if (IsDisposed) return;

            seccionesNotificaciones = secciones;
            var todas = secciones.SelectMany(s => s.Items).Select(n => n.Clave).ToHashSet();
            campana.Cantidad = todas.Count;

            int nuevas = secciones.Where(s => s.EnEsquina).SelectMany(s => s.Items)
                .Count(n => !notificacionesConocidas.Contains(n.Clave));
            notificacionesConocidas = todas;
            if (nuevas > 0)
            {
                nuevasSinAvisar += nuevas;
                MostrarAvisoNotificaciones();
            }
        }
        finally
        {
            refrescandoNotificaciones = false;
        }
    }

    private void MostrarAvisoNotificaciones()
    {
        if (nuevasSinAvisar == 0 || WindowState == FormWindowState.Minimized
            || Application.OpenForms.Cast<Form>().Any(f => f != this && f != avisoNotificaciones)) return;

        int total = seccionesNotificaciones.SelectMany(s => s.Items).Count();
        nuevasSinAvisar = 0;
        avisoNotificaciones?.Close();

        var aviso = new FormAvisoEsquina("Notificaciones",
            total == 1 ? "Tienes 1 notificación sin resolver.\nPulsa la campana para verla."
                       : $"Tienes {total} notificaciones sin resolver.\nPulsa la campana para verlas.",
            icono: "🔔");
        aviso.VerPulsado += (s, e) => AbrirCampana();
        aviso.FormClosed += (s, e) => { if (avisoNotificaciones == aviso) avisoNotificaciones = null; };
        avisoNotificaciones = aviso;
        aviso.MostrarBajo(this, campana);
    }

    private void AbrirCampana()
    {
        if (FormNotificaciones.AcabaDeCerrarse) return;
        avisoNotificaciones?.Close();
        nuevasSinAvisar = 0;
        new FormNotificaciones(seccionesNotificaciones).MostrarBajo(campana);
    }

    // Se lee en segundo plano: TenDB puede tardar. Si una fuente falla, su apartado sale vacío y se sigue.
    private List<SeccionNotificaciones> RecopilarNotificaciones()
    {
        var secciones = new List<SeccionNotificaciones>();
        if (devoluciones != null) secciones.Add(SeccionDevoluciones());
        if (Sesion.VeCalidad)
        {
            secciones.Add(SeccionAccionesHechas());
            secciones.Add(SeccionCertificados());
            secciones.AddRange(SeccionesAnuales());
            secciones.Add(SeccionServicios());
            secciones.Add(SeccionNovedadesTenDB());
            secciones.Add(SeccionMantenimiento());
        }
        if (Sesion.VeTareasMecanicos) secciones.Add(SeccionTareasMecanicos());
        return SinLasVistas(secciones);
    }

    // Las que los mecánicos han marcado hechas y nadie ha revisado todavía. La clave lleva la hora en que se
    // marcó: si se devuelve y la vuelven a hacer, avisa otra vez.
    private SeccionNotificaciones SeccionTareasMecanicos()
    {
        var items = new List<Notificacion>();
        try
        {
            foreach (var t in new TareaMecanicoServicio().ObtenerPorRevisar())
                items.Add(new Notificacion($"tarea-{t.Id}-{t.HechaEn:yyyyMMddHHmmss}",
                    $"{t.HechaPor} ha hecho una tarea: revísala",
                    t.Maquina == null ? t.Tarea : $"{t.Maquina} · {t.Tarea}",
                    Abre(() =>
                    {
                        var modulo = modulos.First(m => m.Nombre == "Tareas mecánicos");
                        Mostrar(modulo);
                        ((ModuloTareasMecanicos)modulo.Contenido!).Abrir(t.Id);
                    })));
        }
        catch (DbException)
        {
        }
        return new SeccionNotificaciones("Tareas de mecánicos por revisar", "🔧", items);
    }

    // Los apartados sin "visto" propio: se quitan las que el usuario ya dio por vistas y se les pone el enlace
    // "Todo leído", que las apunta
    private List<SeccionNotificaciones> SinLasVistas(List<SeccionNotificaciones> secciones)
    {
        if (Sesion.UsuarioActual is not { } usuario) return secciones;
        var vistas = NotificacionesVistas.De(usuario.Id);

        return secciones.Select(s =>
        {
            if (s.MarcarTodas != null) return s;
            var pendientes = s.Items.Where(n => !vistas.Contains(n.Clave)).ToList();
            var claves = pendientes.Select(n => n.Clave).ToList();
            return s with
            {
                Items = pendientes,
                MarcarTodas = pendientes.Count == 0 ? null : Abre(() => NotificacionesVistas.Marcar(usuario.Id, claves))
            };
        }).ToList();
    }

    // Lo que se pulsa en una notificación se ejecuta y después se vuelven a leer, porque suele resolverla
    private Action Abre(Action accion) => () =>
    {
        accion();
        _ = RefrescarNotificaciones();
    };

    private void IrAModulo(string nombre) => Mostrar(modulos.First(m => m.Nombre == nombre));

    private void AbrirProveedorEnModulo(int proveedorId)
    {
        var modulo = modulos.First(m => m.Nombre == "Proveedores");
        Mostrar(modulo);
        ((ModuloProveedores)modulo.Contenido!).AbrirProveedor(proveedorId);
    }

    private SeccionNotificaciones SeccionDevoluciones()
    {
        var items = new List<Notificacion>();
        try
        {
            foreach (var d in new DevolucionServicio().ObtenerDevolucionesEnCurso().Where(DevolucionServicio.EsPendienteDelUsuario))
                items.Add(new Notificacion($"devolucion-{d.Id}-{d.Fase}", d.Numero ?? "Devolución",
                    DevolucionServicio.TextoPendiente(d.Fase), Abre(() => IrAModulo("Devoluciones"))));
        }
        catch (DbException)
        {
        }
        return new SeccionNotificaciones("Devoluciones", "↩", items);
    }

    private SeccionNotificaciones SeccionAccionesHechas()
    {
        var items = new List<Notificacion>();
        Action? marcarTodas = null;
        try
        {
            if (Sesion.UsuarioActual is { } usuario)
            {
                var sinVer = accionesHechas.ObtenerSinVer(usuario.Id);
                foreach (var a in sinVer)
                    items.Add(new Notificacion($"accion-{a.Id}", $"{a.Persona} ha hecho su {a.NombreClase}", a.Registro,
                        Abre(() =>
                        {
                            MarcarAccionesVistas(usuario.Id, new[] { a.Id });
                            var modulo = modulos.First(m => m.Nombre == "No conformidades");
                            Mostrar(modulo);
                            ((ModuloNoConformidades)modulo.Contenido!).AbrirFicha(a.NoConformidadId);
                        })));
                marcarTodas = Abre(() => MarcarAccionesVistas(usuario.Id, sinVer.Select(a => a.Id)));
            }
        }
        catch (DbException)
        {
        }
        return new SeccionNotificaciones("Acciones hechas", "✔", items, marcarTodas);
    }

    private void MarcarAccionesVistas(int usuarioId, IEnumerable<int> avisos)
    {
        try
        {
            accionesHechas.MarcarVistos(usuarioId, avisos);
        }
        catch (DbException)
        {
            // Si no se ha podido apuntar, volverá a salir
        }
    }

    private SeccionNotificaciones SeccionCertificados()
    {
        var items = new List<Notificacion>();
        try
        {
            foreach (var c in new ProveedorServicio().ObtenerCertificadosPorCaducar().OrderBy(c => c.Certificado.Caduca))
                items.Add(new Notificacion(
                    $"certificado-{c.Certificado.ProveedorId}-{c.Certificado.Nombre}-{c.Certificado.Caduca:yyyyMMdd}",
                    c.NombreProveedor,
                    $"{c.Certificado.Nombre}: {ProveedorServicio.TextoCaducidad(c.Certificado)}",
                    Abre(() => AbrirProveedorEnModulo(c.Certificado.ProveedorId))));
        }
        catch (DbException)
        {
        }
        return new SeccionNotificaciones("Certificados de proveedores", "📄", items);
    }

    // Lo que se repite cada año, con las fechas de la ficha: el ensayo de trazabilidad (ver FechaAvisoEnsayo)
    // y la revisión de proveedores y de productos, que avisa 30 días antes. Solo los activos.
    private List<SeccionNotificaciones> SeccionesAnuales()
    {
        var ensayos = new List<Notificacion>();
        var proveedores = new List<Notificacion>();
        var productos = new List<Notificacion>();
        try
        {
            foreach (var (p, susProductos) in new ProveedorServicio().ObtenerProveedores()
                         .Where(x => !x.Proveedor.Baja).OrderBy(x => x.Proveedor.Nombre))
            {
                Action abrir = Abre(() => AbrirProveedorEnModulo(p.Id));

                string? evaluacion = ProveedorServicio.Evaluacion(p);
                if (ProveedorServicio.FechaAvisoEnsayo(p) is DateTime aviso && aviso <= DateTime.Today)
                    ensayos.Add(new Notificacion($"ensayo-{p.Id}-{aviso:yyyyMMdd}", p.Nombre,
                        (evaluacion != null ? $"Evaluación {evaluacion}. " : "")
                            + (p.EnsayoFecha != null ? $"Último ensayo: {p.EnsayoFecha:dd/MM/yyyy}." : "Sin ensayo apuntado."),
                        abrir));

                if (ProveedorServicio.TocaRevisar(p.FechaRevision))
                    proveedores.Add(new Notificacion($"revision-{p.Id}-{p.FechaRevision:yyyyMMdd}", p.Nombre,
                        $"Última revisión: {p.FechaRevision:dd/MM/yyyy}. Toca el {p.FechaRevision!.Value.AddYears(1):dd/MM/yyyy}.",
                        abrir));

                // Los productos, juntos por proveedor: de uno en uno serían cientos de líneas
                var sinRevisar = susProductos.Where(x => !x.Baja && ProveedorServicio.TocaRevisar(x.FechaRevision)).ToList();
                if (sinRevisar.Count > 0)
                {
                    var masAntigua = sinRevisar.Min(x => x.FechaRevision);
                    productos.Add(new Notificacion($"revision-productos-{p.Id}-{sinRevisar.Count}-{masAntigua:yyyyMMdd}",
                        p.Nombre,
                        (sinRevisar.Count == 1 ? "1 producto" : $"{sinRevisar.Count} productos")
                            + $" por revisar. El más antiguo, revisado el {masAntigua:dd/MM/yyyy}.", abrir));
                }
            }
        }
        catch (DbException)
        {
        }
        return new()
        {
            new SeccionNotificaciones("Ensayos de trazabilidad", "🔎", ensayos),
            new SeccionNotificaciones("Revisión de proveedores", "🏭", proveedores),
            new SeccionNotificaciones("Revisión de productos", "📦", productos)
        };
    }

    // Revisiones de la pantalla Servicios, con el mismo margen que las de proveedores: una línea por pestaña
    private SeccionNotificaciones SeccionServicios()
    {
        var items = new List<Notificacion>();

        void Anadir(int pestana, string nombre, IEnumerable<DateTime?> revisiones)
        {
            var tocan = revisiones.Where(ProveedorServicio.TocaRevisar).ToList();
            if (tocan.Count == 0) return;
            var masAntigua = tocan.Min();
            items.Add(new Notificacion($"revision-servicios-{pestana}-{tocan.Count}-{masAntigua:yyyyMMdd}", nombre,
                $"{tocan.Count} por revisar. La revisión más antigua es del {masAntigua:dd/MM/yyyy}.",
                Abre(() =>
                {
                    var modulo = modulos.First(m => m.Nombre == "Servicios");
                    Mostrar(modulo);
                    ((ModuloServicios)modulo.Contenido!).Elegir(pestana);
                })));
        }

        try
        {
            var servicio = new ServiciosServicio();
            Anadir(ModuloServicios.PestanaServicios, "Servicios", servicio.Empresas().Where(x => !x.Baja).Select(x => x.Revision));
            Anadir(ModuloServicios.PestanaLimpieza, "Productos de limpieza", servicio.Productos().Where(x => !x.Baja).Select(x => x.Revision));
            Anadir(ModuloServicios.PestanaTransportes, "Transportes", servicio.Transportes().Where(x => !x.Baja).Select(x => x.Revision));
        }
        catch (DbException)
        {
        }
        return new SeccionNotificaciones("Revisión de servicios", "🧹", items);
    }

    private SeccionNotificaciones SeccionNovedadesTenDB()
    {
        var items = new List<Notificacion>();
        if (new ProveedorServicio().ObtenerNovedadesTenDB() is { } novedades)
        {
            foreach (var p in novedades.Proveedores)
                items.Add(new Notificacion($"tendb-proveedor-{p.Codigo}", $"Proveedor nuevo: {p.Nombre}",
                    $"Nº {p.Codigo}, alta del {p.FechaAlta:dd/MM/yyyy}. Se añade con «+ Nuevo proveedor».",
                    Abre(() => IrAModulo("Proveedores"))));
            foreach (var x in novedades.Productos)
                items.Add(new Notificacion($"tendb-producto-{x.NumeroProveedor}-{x.Codigo}",
                    $"Producto nuevo: {x.Codigo}  ·  {x.Descripcion}", $"Pedido a {x.NombreProveedor}. Falta añadirlo a su ficha.",
                    Abre(() => AbrirProveedorEnModulo(x.ProveedorId))));
        }
        return new SeccionNotificaciones("Novedades en TenDB", "🆕", items);
    }

    // Mantenimiento de instalaciones y frágiles: un mes después de la última inspección (hecha el 2/12, el 2/1)
    private SeccionNotificaciones SeccionMantenimiento()
    {
        var items = new List<Notificacion>();
        try
        {
            foreach (var control in ControlMensual.Todos)
                if (new MantenimientoServicio(control).AvisoInspeccion() is string texto)
                    items.Add(new Notificacion($"mantenimiento-{control.NombreModulo}-{texto}", control.Titulo,
                        texto.Replace("\r", "").Replace("\n", " "), Abre(() => IrAModulo(control.NombreModulo))));
        }
        catch (DbException)
        {
        }
        return new SeccionNotificaciones("Revisiones mensuales", "🔧", items);
    }

    // Devoluciones se crea al arrancar; la lista se carga la primera vez que se ve
    private void PrepararModuloDevoluciones(ModuloDevoluciones devoluciones)
    {
        devoluciones.Visible = false;
        zonaModulo.Controls.Add(devoluciones);
    }

    private List<Modulo> CrearModulos()
    {
        var lista = new List<Modulo>();

        lista.Add(new Modulo("Inicio", "", () => null,
            () => new ModuloInicio(lista.Skip(1).Select(m => (m.Nombre, m.Descripcion, m.Resumen,
                (Action)(() => Mostrar(m)))).ToList())));

        if (devoluciones != null)
            lista.Add(new Modulo("Devoluciones",
                "Seguimiento de las devoluciones de clientes, de la solicitud al abono.",
                ModuloInicio.ResumenDevoluciones,
                () => devoluciones) { Contenido = devoluciones });

        if (Sesion.VeCalidad)
        {
            lista.Add(new Modulo("No conformidades",
                "Incidencias, no conformidades y acciones de mejora de calidad.",
                ModuloInicio.ResumenNoConformidades,
                () => new ModuloNoConformidades()));

            lista.Add(new Modulo("Acciones pendientes",
                "Las acciones sin hacer de todos los responsables: filtrar por responsable y cambiarlo.",
                ModuloInicio.ResumenAccionesPendientes,
                () => new ModuloAccionesPendientes()));

            // Antonio Raúl no usa la rutina: ve la lista de lo que calidad ha puesto en NO, por días
            if (Sesion.EsAntonioRaul)
                lista.Add(new Modulo("Incidencias de la rutina",
                    "Lo que calidad ha puesto en NO en la rutina, por días, con su incidencia, máquina y operario.",
                    () => null,
                    () => new ModuloIncidenciasRutina()));
            else
                lista.Add(new Modulo("Rutina de calidad",
                    "Chequeos diarios y PCC del supervisor de calidad al recorrer la fábrica.",
                    ModuloInicio.ResumenRutina,
                    () => new ModuloRutinaCalidad()));

            foreach (var control in ControlMensual.Todos)
                lista.Add(new Modulo(control.NombreModulo,
                    control.Descripcion,
                    () => ModuloInicio.ResumenControlMensual(control),
                    () => new ModuloMantenimiento(control)));

            lista.Add(new Modulo("Control de agua",
                "Cloro y organolépticos de los puntos de agua (MT-RG09).",
                ModuloInicio.ResumenAgua,
                () => new ModuloControlAgua()));

            lista.Add(new Modulo("Análisis",
                "Plan de análisis de producto y materias primas: parámetros, fechas y resultados.",
                ModuloInicio.ResumenAnalisis,
                () => new ModuloAnalisis()));

            lista.Add(new Modulo("Proveedores",
                "Evaluación de proveedores y riesgo de fraude de sus productos (CP-RG05).",
                ModuloInicio.ResumenProveedores,
                () => new ModuloProveedores()));

            lista.Add(new Modulo("Productos",
                "Los productos de todos los proveedores, con su muestreo y riesgo de fraude.",
                () => null,
                () => new ModuloProductos()));

            lista.Add(new Modulo("Simulador de alérgenos",
                "Qué alérgenos lleva cada producto, según sus materias primas y la línea donde se fabrica.",
                () => null,
                () => new ModuloSimuladorAlergenos()));

            lista.Add(new Modulo("Servicios",
                "Empresas de servicios, productos de limpieza y transportes (CP-RG05).",
                () => null,
                () => new ModuloServicios()));
        }

        if (Sesion.VeAutocontroles)
        {
            lista.Add(new Modulo("Autocontrol",
                "Lo que se rellena en cada máquina desde la tablet: casillas, apartados y columnas.",
                () => null,
                () => new ModuloAutocontroles()));

            lista.Add(new Modulo("Detector de metales",
                "Las verificaciones del detector de metales apuntadas en las tablets (MT-RG01).",
                () => null,
                () => new PanelDetectorMetales()));
        }

        if (Sesion.VeTareasMecanicos)
            lista.Add(new Modulo("Tareas mecánicos",
                "Poner tareas a los mecánicos y revisar las que marcan hechas.",
                ModuloInicio.ResumenTareasMecanicos,
                () => new ModuloTareasMecanicos()));

        if (Sesion.VeDeca)
            lista.Add(new Modulo("DeCA",
                "Documento de control del transporte, con su PDF y su código QR.",
                ModuloInicio.ResumenDeca,
                () => new ModuloDeca()));

        if (Sesion.VeUsuarios)
            lista.Add(new Modulo("Gestión de Usuarios",
                "Altas, bajas, contraseñas y permisos de quien entra en el programa y en la web.",
                () => null,
                () => new ModuloUsuarios()));

        // Inicio siempre primero; el resto por orden alfabético (sin contar espacios ni tildes)
        var ordenados = lista.Skip(1)
            .OrderBy(m => m.Nombre.Trim(), StringComparer.Create(System.Globalization.CultureInfo.CurrentCulture, true))
            .ToList();
        lista.RemoveRange(1, lista.Count - 1);
        lista.AddRange(ordenados);

        return lista;
    }

    private void Mostrar(Modulo modulo)
    {
        if (modulo.Contenido == null)
        {
            modulo.Contenido = modulo.Crear();
            modulo.Contenido.Dock = DockStyle.Fill;
            zonaModulo.Controls.Add(modulo.Contenido);
        }

        // Los módulos no se cierran al cambiar: así se conservan los filtros y la posición
        foreach (var m in modulos)
            if (m.Contenido != null) m.Contenido.Visible = m == modulo;

        actual = modulo;
        Text = modulo == modulos[0] ? "GPE" : "GPE - " + modulo.Nombre;
        MarcarElegido();
    }

    // Pantalla completa (sin menú, barra ni bordes) para tablas grandes; al salir queda todo como estaba.
    private (bool Menu, FormWindowState Estado)? antesDePantallaCompleta;

    public void PantallaCompleta(bool activar)
    {
        if (activar == (antesDePantallaCompleta != null)) return;

        SuspendLayout();
        if (activar)
        {
            antesDePantallaCompleta = (menuLateral.Visible, WindowState);
            menuLateral.Visible = barraSuperior.Visible = false;
            // Sin bordes y vuelta a maximizar, para que Windows la extienda sobre la barra de tareas
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else if (antesDePantallaCompleta is (var menu, var estado))
        {
            menuLateral.Visible = menu;
            barraSuperior.Visible = true;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = estado;
            antesDePantallaCompleta = null;
        }
        ResumeLayout();
    }

    // Menú lateral

    private Control CrearMenuLateral()
    {
        var lateral = new Panel
        {
            Dock = DockStyle.Left,
            Width = 220,
            BackColor = Color.White
        };
        // Línea a la derecha que lo separa del contenido
        lateral.Paint += (s, e) =>
        {
            using var linea = new Pen(Tema.Linea);
            e.Graphics.DrawLine(linea, lateral.Width - 1, 0, lateral.Width - 1, lateral.Height);
        };

        var logo = new Label
        {
            Text = "GPE",
            Dock = DockStyle.Top,
            Height = 60,
            Padding = new Padding(24, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Tema.FuenteLogo,
            ForeColor = Tema.Acento
        };

        menu.Dock = DockStyle.Fill;
        menu.FlowDirection = FlowDirection.TopDown;
        menu.WrapContents = false;
        menu.Padding = new Padding(0, 15, 0, 0);

        // Inicio primero; después, por orden alfabético, los módulos sueltos y los submenús (por el nombre del grupo)
        var entradas = new List<(string Clave, Control Control)>();
        foreach (var modulo in modulos.Skip(1).Where(m => !GrupoDe.ContainsKey(m.Nombre)))
            entradas.Add((modulo.Nombre, modulo.Boton = BotonMenu(modulo)));

        foreach (var porGrupo in modulos.Where(m => GrupoDe.ContainsKey(m.Nombre)).GroupBy(m => GrupoDe[m.Nombre]))
        {
            var hijos = porGrupo.ToList();
            if (hijos.Count == 1)
            {
                entradas.Add((hijos[0].Nombre, hijos[0].Boton = BotonMenu(hijos[0])));
                continue;
            }
            entradas.Add((porGrupo.Key, CrearSubmenu(porGrupo.Key, hijos)));
        }

        menu.Controls.Add(modulos[0].Boton = BotonMenu(modulos[0]));
        var comparador = StringComparer.Create(System.Globalization.CultureInfo.CurrentCulture, true);
        foreach (var (_, control) in entradas.OrderBy(e => e.Clave.Trim(), comparador))
            menu.Controls.Add(control);

        lateral.Controls.Add(menu);
        lateral.Controls.Add(logo);
        return lateral;
    }

    // Submenús del menú lateral: nombre del módulo → grupo. Un módulo que no está aquí va suelto.
    private static readonly Dictionary<string, string> GrupoDe = new()
    {
        ["No conformidades"] = "Calidad",
        ["Acciones pendientes"] = "Calidad",
        ["Rutina de calidad"] = "Calidad",
        ["Incidencias de la rutina"] = "Calidad",
        ["Análisis"] = "Calidad",
        ["Mantenimiento"] = "Controles",
        ["Frágiles"] = "Controles",
        ["Tareas mecánicos"] = "Controles",
        ["Autocontrol"] = "Autocontroles",
        ["Detector de metales"] = "Autocontroles",
        ["Control de agua"] = "Controles",
        ["Proveedores"] = "Proveedores",
        ["Productos"] = "Proveedores",
        ["Servicios"] = "Proveedores"
    };

    private class Submenu(List<Modulo> hijos, Button cabecera, Panel lista)
    {
        public List<Modulo> Hijos { get; } = hijos;
        public Button Cabecera { get; } = cabecera;
        public Panel Lista { get; } = lista;
    }

    private readonly List<Submenu> submenus = new();

    // Una cabecera que despliega o pliega sus opciones; se abre sola cuando se entra en una de ellas
    private Control CrearSubmenu(string nombre, List<Modulo> hijos)
    {
        var contenedor = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        var cabecera = new Button
        {
            Text = nombre,
            Size = new Size(219, 46),
            Margin = new Padding(0, 0, 0, 2),
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0, MouseOverBackColor = Tema.CabeceraTabla },
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(20, 0, 0, 0),
            Cursor = Cursors.Hand,
            BackColor = Color.White
        };

        var lista = new Panel { AutoSize = true, Margin = new Padding(0), Visible = false };
        var opciones = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        foreach (var hijo in hijos)
            opciones.Controls.Add(hijo.Boton = BotonMenu(hijo, sangria: 38));
        lista.Controls.Add(opciones);

        // La flecha, a la derecha de la cabecera
        cabecera.Paint += (s, e) =>
        {
            var zona = new Rectangle(cabecera.Width - 40, 0, 30, cabecera.Height);
            TextRenderer.DrawText(e.Graphics, lista.Visible ? "▾" : "▸", cabecera.Font, zona, cabecera.ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        cabecera.Click += (s, e) =>
        {
            lista.Visible = !lista.Visible;
            cabecera.Invalidate();
        };

        contenedor.Controls.Add(cabecera);
        contenedor.Controls.Add(lista);
        submenus.Add(new Submenu(hijos, cabecera, lista));
        return contenedor;
    }

    private Button BotonMenu(Modulo modulo, int sangria = 20)
    {
        var boton = new Button
        {
            Text = modulo.Nombre,
            Size = new Size(219, sangria > 20 ? 40 : 46),
            Margin = new Padding(0, 0, 0, 2),
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0, MouseOverBackColor = Tema.CabeceraTabla },
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(sangria, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        boton.Click += (s, e) => Mostrar(modulo);

        // Franja morada a la izquierda de la opción elegida (los colores los pone MarcarElegido)
        boton.Paint += (s, e) =>
        {
            if (modulo != actual) return;
            using var franja = new SolidBrush(Tema.Acento);
            e.Graphics.FillRectangle(franja, 0, 0, 4, boton.Height);
        };
        return boton;
    }

    private void MarcarElegido()
    {
        foreach (var m in modulos)
        {
            if (m.Boton is not Button boton) continue;
            bool elegido = m == actual;
            boton.BackColor = elegido ? Tema.AcentoSuave : Color.White;
            boton.FlatAppearance.MouseOverBackColor = elegido ? Tema.AcentoSuave : Tema.CabeceraTabla;
            boton.ForeColor = elegido ? Tema.Acento : Tema.Texto;
            boton.Font = elegido ? Tema.FuenteMenuElegido : Tema.FuenteMenu;
        }

        foreach (var sub in submenus)
        {
            bool dentro = sub.Hijos.Contains(actual!);
            if (dentro) sub.Lista.Visible = true;
            sub.Cabecera.ForeColor = dentro ? Tema.Acento : Tema.Texto;
            sub.Cabecera.Font = dentro ? Tema.FuenteMenuElegido : Tema.FuenteMenu;
            sub.Cabecera.Invalidate();
        }
    }

    // Barra superior

    // Se pulsó "Salir": Program vuelve a pedir el usuario en vez de cerrar la aplicación
    public bool CambiarUsuario { get; private set; }

    private Panel CrearBarraSuperior()
    {
        var barra = new Panel
        {
            Dock = DockStyle.Top,
            Height = 60,
            BackColor = Color.White,
            Padding = new Padding(0, 0, 30, 0)
        };

        // ☰ oculta o muestra el menú lateral
        var btnMenu = new Button
        {
            Text = "☰",
            Dock = DockStyle.Left,
            Width = 60,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0, MouseOverBackColor = Tema.CabeceraTabla },
            Font = Tema.FuenteIcono,
            ForeColor = Tema.Texto,
            Cursor = Cursors.Hand
        };
        var ayuda = new ToolTip();
        ayuda.SetToolTip(btnMenu, "Ocultar el menú");
        btnMenu.Click += (s, e) =>
        {
            menuLateral.Visible = !menuLateral.Visible;
            ayuda.SetToolTip(btnMenu, menuLateral.Visible ? "Ocultar el menú" : "Mostrar el menú");
        };
        barra.Controls.Add(btnMenu);

        var lblFecha = new Label
        {
            Dock = DockStyle.Right,
            Width = 220,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Tema.Suave,
            Text = DateTime.Now.ToString("d 'de' MMMM 'de' yyyy", Componentes.Es)
        };

        // Iniciales dentro de un círculo (se dibujan a mano en Paint)
        string iniciales = Sesion.UsuarioActual?.Iniciales ?? "";
        var lblUsuario = new Label
        {
            Dock = DockStyle.Right,
            Width = 50,
            Font = Tema.FuenteNegrita
        };
        lblUsuario.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int lado = 34;
            var circulo = new Rectangle((lblUsuario.Width - lado) / 2, (lblUsuario.Height - lado) / 2, lado, lado);
            using var relleno = new SolidBrush(Tema.AcentoSuave);
            e.Graphics.FillEllipse(relleno, circulo);
            TextRenderer.DrawText(e.Graphics, iniciales, lblUsuario.Font, circulo, Tema.Acento,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        var lblNombre = new Label
        {
            Dock = DockStyle.Right,
            AutoSize = false,
            Width = 200,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Tema.Texto,
            Text = Sesion.UsuarioActual?.Nombre ?? ""
        };

        // Cierra la sesión y vuelve a la pantalla de entrar
        var btnSalir = Tema.BotonSecundario("Salir", 90);
        btnSalir.Dock = DockStyle.Fill;
        btnSalir.Click += (s, e) =>
        {
            CambiarUsuario = true;
            Close();
        };
        var marcoSalir = new Panel { Dock = DockStyle.Right, Width = 90 + 15, Padding = new Padding(15, 13, 0, 13) };
        marcoSalir.Controls.Add(btnSalir);

        barra.Controls.Add(campana);
        barra.Controls.Add(lblFecha);
        barra.Controls.Add(lblNombre);
        barra.Controls.Add(lblUsuario);
        barra.Controls.Add(marcoSalir);
        return barra;
    }
}
