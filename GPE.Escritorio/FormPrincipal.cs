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

        if (devoluciones != null) PrepararAvisoPendientes(devoluciones);
        if (Sesion.VeCalidad) PrepararAvisoCertificados();
        if (Sesion.VeCalidad) PrepararAvisoAccionesHechas();
        if (Sesion.VeCalidad) PrepararAvisoMantenimiento();
    }

    // Mantenimiento de instalaciones y frágiles: un mes después de la última inspección (hecha el 2/12, el 2/1) a
    // quien ve Calidad le sale un recuadro abajo a la derecha cada vez que abre GPE, hasta que se haga la siguiente.
    // Si tocan los dos, un solo recuadro con los dos textos. Como el de certificados: si hay otra ventana abierta, se espera.
    private bool avisoMantenimientoPendiente;

    private void PrepararAvisoMantenimiento()
    {
        avisoMantenimientoPendiente = true;
        Shown += (s, e) => BeginInvoke(MostrarAvisoMantenimiento);
        Activated += (s, e) => { if (avisoMantenimientoPendiente) BeginInvoke(MostrarAvisoMantenimiento); };
    }

    private void MostrarAvisoMantenimiento()
    {
        if (!avisoMantenimientoPendiente
            || Application.OpenForms.Cast<Form>().Any(f => f != this && f != avisoAcciones)) return;
        avisoMantenimientoPendiente = false;

        var tocan = new List<(ControlMensual Control, string Texto)>();
        try
        {
            foreach (var control in ControlMensual.Todos)
                if (new MantenimientoServicio(control).AvisoInspeccion() is string texto)
                    tocan.Add((control, texto));
        }
        catch (DbException)
        {
            return;
        }
        if (tocan.Count == 0) return;

        // "Ver" abre el primero que toca
        var aviso = new FormAvisoEsquina(tocan.Count == 1 ? tocan[0].Control.Titulo : "Revisiones mensuales",
            string.Join("\n\n", tocan.Select(t => t.Texto)), seQuitaSolo: false);
        aviso.VerPulsado += (s, e) => Mostrar(modulos.First(m => m.Nombre == tocan[0].Control.NombreModulo));
        aviso.MostrarEn(this);
    }

    // Acciones de NC que los trabajadores marcan hechas desde la web: a quien ve Calidad le sale un
    // recuadro abajo a la derecha que no se quita solo, hasta que pulsa "Ver" o la ✕. Se mira al abrir
    // GPE y después cada minuto. Si hay otra ventana abierta (una ficha, por ejemplo), espera.
    private const int SegundosComprobarAcciones = 60;
    private readonly AccionHechaWebServicio accionesHechas = new();
    private FormAvisoEsquina? avisoAcciones;
    private List<AccionHechaWeb> accionesEnAviso = new();

    private void PrepararAvisoAccionesHechas()
    {
        var temporizador = new System.Windows.Forms.Timer { Interval = SegundosComprobarAcciones * 1000 };
        temporizador.Tick += (s, e) => MostrarAvisoAccionesHechas();
        Shown += (s, e) =>
        {
            temporizador.Start();
            BeginInvoke(MostrarAvisoAccionesHechas);
        };
        Activated += (s, e) => { if (avisoAcciones == null) BeginInvoke(MostrarAvisoAccionesHechas); };
        FormClosed += (s, e) => temporizador.Dispose();
    }

    private void MostrarAvisoAccionesHechas()
    {
        if (Sesion.UsuarioActual is not { } usuario || WindowState == FormWindowState.Minimized) return;
        // Otra ventana abierta que no sea este aviso: se espera a la próxima vez
        if (Application.OpenForms.Cast<Form>().Any(f => f != this && f != avisoAcciones)) return;

        List<AccionHechaWeb> sinVer;
        try
        {
            sinVer = accionesHechas.ObtenerSinVer(usuario.Id);
        }
        catch (DbException)
        {
            return;
        }

        // Si ya está a la vista con las mismas, se deja como está
        if (sinVer.Select(a => a.Id).SequenceEqual(accionesEnAviso.Select(a => a.Id)) && avisoAcciones != null) return;

        avisoAcciones?.Close();
        avisoAcciones = null;
        accionesEnAviso = sinVer;
        if (sinVer.Count == 0) return;

        var (titulo, texto) = AccionHechaWebServicio.TextoAviso(sinVer);
        var aviso = new FormAvisoEsquina(titulo, texto, seQuitaSolo: false, icono: "✔");
        aviso.VerPulsado += (s, e) => VerAccionesHechas(sinVer);
        aviso.CerrarPulsado += (s, e) => MarcarAccionesVistas(sinVer);
        aviso.FormClosed += (s, e) => { if (avisoAcciones == aviso) avisoAcciones = null; };
        avisoAcciones = aviso;
        aviso.MostrarEn(this);
    }

    private void MarcarAccionesVistas(List<AccionHechaWeb> avisos)
    {
        accionesEnAviso = new();
        try
        {
            accionesHechas.MarcarVistos(Sesion.UsuarioActual!.Id, avisos.Select(a => a.Id));
        }
        catch (DbException)
        {
            // Si no se ha podido apuntar, volverá a salir la próxima vez
        }
    }

    private void VerAccionesHechas(List<AccionHechaWeb> avisos)
    {
        MarcarAccionesVistas(avisos);

        int? ficha = avisos.Count == 1
            ? avisos[0].NoConformidadId
            : FormAvisoAccionesHechas.Elegir(this, avisos);
        if (ficha == null) return;

        var moduloNc = modulos.First(m => m.Nombre == "No conformidades");
        Mostrar(moduloNc);
        ((ModuloNoConformidades)moduloNc.Contenido!).AbrirFicha(ficha.Value);
    }

    // Certificados de proveedores caducados o que caducan en 30 días: a quien ve Calidad le sale un recuadro pequeño
    // abajo a la derecha cada vez que abre GPE. También se ven en la pantalla Proveedores.
    // Si hay otra ventana abierta (el aviso de devoluciones, por ejemplo), se espera.
    private bool avisoCertificadosPendiente;

    private void PrepararAvisoCertificados()
    {
        avisoCertificadosPendiente = true;
        avisoNovedadesPendiente = true;
        Shown += (s, e) => MostrarAvisoCertificados();
        Activated += (s, e) =>
        {
            if (avisoCertificadosPendiente) BeginInvoke(MostrarAvisoCertificados);
            else if (avisoNovedadesPendiente) BeginInvoke(MostrarAvisoNovedades);
        };
    }

    // Proveedores y productos nuevos de TenDB que aún no están en GPE: recuadro igual que el de certificados,
    // que sale después de él (los dos irían en la misma esquina)
    private bool avisoNovedadesPendiente;

    private void MostrarAvisoNovedades()
    {
        if (!avisoNovedadesPendiente || avisoCertificadosPendiente
            || Application.OpenForms.Cast<Form>().Any(f => f != this && f != avisoAcciones)) return;
        avisoNovedadesPendiente = false;

        var novedades = new ProveedorServicio().ObtenerNovedadesTenDB();
        if (novedades is not { HayNovedades: true }) return;

        var aviso = new FormAvisoEsquina("Novedades en TenDB", novedades.Resumen() + " sin añadir a GPE.");
        aviso.VerPulsado += (s, e) =>
        {
            var moduloProveedores = modulos.First(m => m.Nombre == "Proveedores");
            Mostrar(moduloProveedores);
            if (FormAvisoNovedadesTenDB.Elegir(this, novedades) is int id)
                ((ModuloProveedores)moduloProveedores.Contenido!).AbrirProveedor(id);
        };
        aviso.MostrarEn(this);
    }

    private void MostrarAvisoCertificados()
    {
        if (!avisoCertificadosPendiente
            || Application.OpenForms.Cast<Form>().Any(f => f != this && f != avisoAcciones)) return;
        avisoCertificadosPendiente = false;

        List<CertificadoPorCaducar> certificados;
        try
        {
            certificados = new ProveedorServicio().ObtenerCertificadosPorCaducar();
        }
        catch (DbException)
        {
            BeginInvoke(MostrarAvisoNovedades);
            return;
        }
        if (certificados.Count == 0)
        {
            BeginInvoke(MostrarAvisoNovedades);
            return;
        }

        var aviso = new FormAvisoEsquina("Certificados de proveedores", FormAvisoCertificados.Resumen(certificados) + ".");
        // Cuando este recuadro se cierra (solo o a mano), toca el de novedades
        aviso.FormClosed += (s, e) => BeginInvoke(MostrarAvisoNovedades);
        aviso.VerPulsado += (s, e) =>
        {
            var moduloProveedores = modulos.First(m => m.Nombre == "Proveedores");
            Mostrar(moduloProveedores);
            ((ModuloProveedores)moduloProveedores.Contenido!).VerCertificados();
        };
        aviso.MostrarEn(this);
    }

    // Devoluciones se crea al arrancar para que el aviso de pendientes funcione sin entrar en el módulo
    private void PrepararAvisoPendientes(ModuloDevoluciones devoluciones)
    {
        var moduloDevoluciones = modulos.First(m => m.Contenido == devoluciones);
        devoluciones.Visible = false;
        zonaModulo.Controls.Add(devoluciones);

        devoluciones.PideMostrarse += () => Mostrar(moduloDevoluciones);
        Shown += (s, e) => devoluciones.MostrarAvisoPendientes();
        // Al volver de otra ventana, se muestra el aviso que se había saltado
        Activated += (s, e) => { if (devoluciones.AvisoPendiente) BeginInvoke(devoluciones.MostrarAvisoPendientes); };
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
        }

        if (Sesion.VeDeca)
            lista.Add(new Modulo("DeCA",
                "Documento de control del transporte, con su PDF y su código QR.",
                ModuloInicio.ResumenDeca,
                () => new ModuloDeca()));

        if (Sesion.VeUsuarios)
            lista.Add(new Modulo(" Gestión de Usuarios",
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
        foreach (var modulo in modulos)
            menu.Controls.Add(modulo.Boton = BotonMenu(modulo));

        lateral.Controls.Add(menu);
        lateral.Controls.Add(logo);
        return lateral;
    }

    private Button BotonMenu(Modulo modulo)
    {
        var boton = new Button
        {
            Text = modulo.Nombre,
            Size = new Size(219, 46),
            Margin = new Padding(0, 0, 0, 2),
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0, MouseOverBackColor = Tema.CabeceraTabla },
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(20, 0, 0, 0),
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

        barra.Controls.Add(lblFecha);
        barra.Controls.Add(lblNombre);
        barra.Controls.Add(lblUsuario);
        barra.Controls.Add(marcoSalir);
        return barra;
    }
}
