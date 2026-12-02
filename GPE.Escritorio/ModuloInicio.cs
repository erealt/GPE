using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Inicio: una tarjeta por módulo con un dato que se recalcula al entrar.
public class ModuloInicio : UserControl
{
    private readonly List<(Label Etiqueta, Func<string?> Calcular)> resumenes = new();

    public ModuloInicio(List<(string Nombre, string Descripcion, Func<string?> Resumen, Action Abrir)> modulos)
    {
        var (scroll, pila) = Componentes.Pagina();

        string nombre = Sesion.UsuarioActual?.Nombre.Split(' ')[0] ?? "";
        pila.Controls.Add(Componentes.Cabecera("INICIO", $"Hola, {nombre}"));

        var tarjetas = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            Margin = new Padding(0)
        };
        foreach (var modulo in modulos)
            tarjetas.Controls.Add(Tarjeta(modulo.Nombre, modulo.Descripcion, modulo.Resumen, modulo.Abrir));
        pila.Controls.Add(tarjetas);

        Controls.Add(scroll);

        VisibleChanged += (s, e) => { if (Visible) ActualizarResumenes(); };
    }

    private Control Tarjeta(string titulo, string descripcion, Func<string?> resumen, Action abrir)
    {
        var tarjeta = new TableLayoutPanel
        {
            Size = new Size(360, 190),
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.White,
            Padding = new Padding(25, 22, 25, 18),
            Margin = new Padding(0, 0, 20, 20),
            Cursor = Cursors.Hand
        };
        tarjeta.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tarjeta.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tarjeta.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblResumen = new Label
        {
            AutoSize = true,
            ForeColor = Tema.Acento,
            Font = Tema.FuenteNegrita,
            Margin = new Padding(0, 0, 0, 8)
        };
        resumenes.Add((lblResumen, resumen));

        tarjeta.Controls.Add(new Label
        {
            Text = titulo,
            AutoSize = true,
            Font = Tema.FuenteTituloTarjeta,
            ForeColor = Tema.Texto,
            Margin = new Padding(0, 0, 0, 6)
        });
        tarjeta.Controls.Add(new Label
        {
            Text = descripcion,
            Dock = DockStyle.Fill,
            ForeColor = Tema.Suave
        });
        tarjeta.Controls.Add(lblResumen);
        tarjeta.Controls.Add(new Label
        {
            Text = "Abrir  →",
            AutoSize = true,
            ForeColor = Tema.Texto,
            Font = Tema.FuenteOpcionElegida,
            Margin = new Padding(0)
        });

        // Toda la tarjeta se puede pulsar; al pasar el ratón se marca el borde en morado
        bool encima = false;
        tarjeta.Paint += (s, e) =>
        {
            using var borde = new Pen(encima ? Tema.Acento : Tema.Linea, encima ? 2 : 1);
            e.Graphics.DrawRectangle(borde, 0, 0, tarjeta.Width - 1, tarjeta.Height - 1);
        };
        foreach (Control control in new[] { tarjeta }.Concat(tarjeta.Controls.Cast<Control>()))
        {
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
