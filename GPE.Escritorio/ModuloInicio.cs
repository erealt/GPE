using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Inicio: una franja por área con sus módulos en cuadros pequeños, cada uno con un dato que se
// recalcula al entrar (lo que hace se lee al dejar el ratón encima).
public class ModuloInicio : UserControl
{
    // Por nombre de módulo. El que no esté en ninguna sale en "Otros".
    private static readonly (string Area, string[] Modulos)[] Areas =
    {
        ("Calidad", new[] { "No conformidades", "Acciones pendientes", "Rutina de calidad", "Incidencias de la rutina", "Análisis", "Simulador de alérgenos" }),
        ("Autocontroles", new[] { "Autocontrol", "Detector de metales" }),
        ("Controles", new[] { "Control de agua", "Frágiles", "Mantenimiento", "Tareas mecánicos" }),
        ("Proveedores", new[] { "Proveedores", "Productos", "Servicios" }),
        ("Logística y gestión", new[] { "Devoluciones", "DeCA", "Gestión de Usuarios" })
    };

    private readonly List<(Label Etiqueta, Func<string?> Calcular)> resumenes = new();
    private readonly ToolTip ayuda = new();

    public ModuloInicio(List<(string Nombre, string Descripcion, Func<string?> Resumen, Action Abrir)> modulos)
    {
        var (scroll, pila) = Componentes.Pagina();

        string nombre = Sesion.UsuarioActual?.Nombre.Split(' ')[0] ?? "";
        pila.Controls.Add(Componentes.Cabecera("INICIO", $"Hola, {nombre}"));

        // Se colocan a mano: con tablas anidadas el alto salía mal y aparecía una barra que sobraba
        var franjas = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        var filas = new List<(Label Area, List<Control> Cuadros)>();
        var otros = modulos.Where(m => !Areas.Any(a => a.Modulos.Contains(m.Nombre.Trim()))).ToList();
        var areas = Areas
            .Select(a => (a.Area, Suyos: a.Modulos.SelectMany(n => modulos.Where(m => m.Nombre.Trim() == n)).ToList()))
            .Append(("Otros", otros));

        // Un área sin módulos para este usuario no sale
        foreach (var (area, suyos) in areas.Where(a => a.Item2.Count > 0))
        {
            var rotulo = new Label { Text = area, AutoSize = true, Font = Tema.FuenteApartado, ForeColor = Tema.Acento };
            var cuadros = suyos.Select(m => Tarjeta(m.Nombre.Trim(), m.Descripcion, m.Resumen, m.Abrir)).ToList();
            franjas.Controls.Add(rotulo);
            franjas.Controls.AddRange(cuadros.ToArray());
            filas.Add((rotulo, cuadros));
        }

        void Colocar()
        {
            int sangria = franjas.LogicalToDeviceUnits(220);
            int y = 0;
            foreach (var (rotulo, cuadros) in filas)
            {
                int x = sangria;
                rotulo.Location = new Point(0, y + (cuadros[0].Height - rotulo.Height) / 2);
                foreach (var cuadro in cuadros)
                {
                    // Si no caben todos a lo ancho, siguen debajo
                    if (x > sangria && x + cuadro.Width > franjas.Width)
                    {
                        x = sangria;
                        y += cuadro.Height + cuadro.Margin.Bottom;
                    }
                    cuadro.Location = new Point(x, y);
                    x += cuadro.Width + cuadro.Margin.Right;
                }
                y += cuadros[0].Height + 2 * cuadros[0].Margin.Bottom;
            }
            franjas.Height = y;
        }
        franjas.SizeChanged += (s, e) => Colocar();
        franjas.Layout += (s, e) => Colocar();
        pila.Controls.Add(franjas);

        Controls.Add(scroll);

        VisibleChanged += (s, e) => { if (Visible) ActualizarResumenes(); };
    }

    private Control Tarjeta(string titulo, string descripcion, Func<string?> resumen, Action abrir)
    {
        var tarjeta = new TableLayoutPanel
        {
            Size = new Size(270, 82),
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.White,
            Padding = new Padding(18, 14, 18, 10),
            Margin = new Padding(0, 0, 12, 12)
        };
        tarjeta.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tarjeta.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var lblResumen = new Label
        {
            AutoSize = true,
            ForeColor = Tema.Acento,
            Font = Tema.FuentePequenaNegrita,
            Margin = new Padding(0, 4, 0, 0)
        };
        resumenes.Add((lblResumen, resumen));

        tarjeta.Controls.Add(new Label
        {
            Text = titulo,
            AutoSize = true,
            Font = Tema.FuenteDestacada,
            ForeColor = Tema.Texto,
            Margin = new Padding(0)
        });
        tarjeta.Controls.Add(lblResumen);

        // Toda la tarjeta se puede pulsar; al pasar el ratón se marca el borde en morado
        bool encima = false;
        tarjeta.Paint += (s, e) =>
        {
            using var borde = new Pen(encima ? Tema.Acento : Tema.Linea, encima ? 2 : 1);
            e.Graphics.DrawRectangle(borde, 0, 0, tarjeta.Width - 1, tarjeta.Height - 1);
        };
        foreach (Control control in new[] { tarjeta }.Concat(tarjeta.Controls.Cast<Control>()))
        {
            ayuda.SetToolTip(control, descripcion);
            control.Cursor = Cursors.Hand;
            control.Click += (s, e) => abrir();
            control.MouseEnter += (s, e) => { encima = true; tarjeta.Invalidate(); };
            control.MouseLeave += (s, e) =>
            {
                // Al pasar de la tarjeta a una de sus etiquetas también salta MouseLeave
                encima = tarjeta.ClientRectangle.Contains(tarjeta.PointToClient(Cursor.Position));
                tarjeta.Invalidate();
            };
        }

        return tarjeta;
    }

    private void ActualizarResumenes()
    {
        foreach (var (etiqueta, calcular) in resumenes)
        {
            etiqueta.Text = calcular() ?? "";
            etiqueta.Visible = etiqueta.Text != "";
        }
    }

    // Datos de cada tarjeta (null si no se pueden leer)

    public static string? ResumenDevoluciones()
    {
        try
        {
            var lista = new DevolucionServicio().ObtenerDevolucionesEnCurso();
            int enCurso = lista.Count;
            int pendientes = lista.Count(DevolucionServicio.EsPendienteDelUsuario);
            return $"{enCurso} en curso" + (pendientes > 0 ? $"  ·  ⚠ {pendientes} pendientes de ti" : "");
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenDeca()
    {
        try
        {
            var lista = new DecaServicio().ObtenerDecas();
            int esteMes = lista.Count(d => d.FechaCarga.Year == DateTime.Today.Year
                                        && d.FechaCarga.Month == DateTime.Today.Month);
            int sinPdf = lista.Count(d => !d.PdfAlDia);
            return $"{esteMes} este mes" + (sinPdf > 0 ? $"  ·  {sinPdf} con el PDF por generar" : "");
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenNoConformidades()
    {
        try
        {
            int abiertas = new NoConformidadServicio().ContarAbiertas();
            return $"{abiertas} {(abiertas == 1 ? "abierta" : "abiertas")}";
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenAccionesPendientes()
    {
        try
        {
            var lista = new AccionPendienteServicio().ObtenerTodas();
            int fuera = lista.Count(a => a.Fecha < DateTime.Today);
            return $"{lista.Count} {(lista.Count == 1 ? "pendiente" : "pendientes")}"
                + (fuera > 0 ? $"  ·  ⚠ {fuera} fuera de plazo" : "");
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenRutina()
    {
        try
        {
            return new RutinaServicio().ResumenHoy();
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenControlMensual(ControlMensual control)
    {
        try
        {
            return new MantenimientoServicio(control).ResumenMes();
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenTareasMecanicos()
    {
        try
        {
            var lista = new TareaMecanicoServicio().ObtenerTodas();
            int revisar = lista.Count(t => t.PorRevisar);
            return $"{lista.Count(t => t.Pendiente)} pendientes" + (revisar > 0 ? $"  ·  ⚠ {revisar} por revisar" : "");
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenAgua()
    {
        try
        {
            return new AguaServicio().ResumenHoy();
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenAnalisis()
    {
        try
        {
            return new AnalisisServicio().Resumen();
        }
        catch (DbException)
        {
            return null;
        }
    }

    public static string? ResumenProveedores()
    {
        try
        {
            return new ProveedorServicio().Resumen();
        }
        catch (DbException)
        {
            return null;
        }
    }
}
