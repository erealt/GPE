using GPE.Datos;
using GPE.Logica;
using System.Data.Common;
using System.Diagnostics;

namespace GPE.Escritorio;

// Archivos de una devolución (RECIBO, FOTO o ABONO). Los cambios se guardan al momento.
// Como en las fotos de calidad: si Google Fotos está configurado, "Añadir" lo abre para elegir las fotos y
// "Del ordenador" elige archivos del disco (los PDF, por ejemplo). Si no, "Añadir" elige del disco.
public class ControlAdjuntos : UserControl
{

    private readonly DevolucionServicio servicio = new();
    private readonly int devolucionId;
    private readonly string tipo;

    private readonly ListView lista = new();
    private readonly Button btnAnadir;
    private readonly Button btnOrdenador = Tema.BotonSecundario("Del ordenador", 140);
    private readonly bool conGoogleFotos;
    private readonly Button btnVer = Tema.BotonSecundario("Ver", 90);
    private readonly Button btnQuitar = Tema.BotonSecundario("Quitar", 90);

    public int Cantidad => lista.Items.Count;

    // Se lanza cada vez que se recarga la lista (al abrir, añadir o quitar archivos)
    public event EventHandler? ArchivosCambiados;

    // En solo lectura solo se pueden ver los archivos, no añadir ni quitar
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(
        System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool SoloLectura
    {
        get => !btnAnadir.Visible;
        set
        {
            btnAnadir.Visible = btnQuitar.Visible = !value;
            btnOrdenador.Visible = !value && conGoogleFotos;
        }
    }

    // googleFotos: false para los documentos (el abono), que son PDF y no salen de Google Fotos
    public ControlAdjuntos(int devolucionId, string tipo, string textoAnadir, bool googleFotos = true)
    {
        this.devolucionId = devolucionId;
        this.tipo = tipo;
        conGoogleFotos = googleFotos && GoogleFotos.Configurada;

        btnAnadir = Tema.BotonSecundario("+  " + textoAnadir, 160);

        Height = 230;
        BackColor = Color.White;

        lista.Dock = DockStyle.Fill;
        lista.View = View.Details;
        lista.FullRowSelect = true;
        lista.MultiSelect = false;
        lista.HideSelection = false;
        lista.BorderStyle = BorderStyle.FixedSingle;
        lista.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        lista.Columns.Add("Archivo", 320);
        lista.Columns.Add("Tamaño", 90);
        lista.Columns.Add("Añadido por", 160);
        lista.Columns.Add("Fecha", 150);
        lista.SelectedIndexChanged += (s, e) => ActualizarBotones();
        lista.DoubleClick += (s, e) => Ver();

        var botones = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 50,
            Padding = new Padding(0, 10, 0, 0)
        };
        btnOrdenador.Visible = conGoogleFotos;
        foreach (var boton in new[] { btnAnadir, btnOrdenador, btnVer, btnQuitar })
        {
            boton.Height = 36;
            boton.Margin = new Padding(0, 0, 8, 0);
            botones.Controls.Add(boton);
        }

        btnAnadir.Click += (s, e) =>
        {
            if (conGoogleFotos) ElegirGoogleFotos();
            else Anadir();
        };
        btnOrdenador.Click += (s, e) => Anadir();
        btnVer.Click += (s, e) => Ver();
        btnQuitar.Click += (s, e) => Quitar();

        Controls.Add(lista);
        Controls.Add(botones);

        Load += (s, e) => Cargar();
    }

    private void Cargar()
    {
        lista.Items.Clear();
        try
        {
            foreach (var adjunto in servicio.ObtenerAdjuntos(devolucionId, tipo))
            {
                var item = new ListViewItem(new[]
                {
                    adjunto.NombreArchivo,
                    FormatoTamano(adjunto.TamanoBytes),
                    adjunto.Usuario,
                    adjunto.SubidoEn.ToString("dd/MM/yyyy HH:mm", Componentes.Es)
                }) { Tag = adjunto };
                lista.Items.Add(item);
            }
        }
        catch (DbException ex)
        {
            Error("No se pudieron cargar los archivos.", ex);
        }
        ActualizarBotones();
        ArchivosCambiados?.Invoke(this, EventArgs.Empty);
    }

    private void Anadir()
    {
        var extensiones = DevolucionServicio.Extensiones(tipo);
        using var dialogo = new OpenFileDialog
        {
            Title = btnAnadir.Text.TrimStart('+', ' '),
            Multiselect = true,
            Filter = $"Archivos permitidos|{string.Join(";", extensiones.Select(e => "*" + e))}"
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        Guardar(dialogo.FileNames);
    }

    private void ElegirGoogleFotos()
    {
        using var ventana = new FormGoogleFotos();
        if (ventana.ShowDialog(this) == DialogResult.OK && ventana.Rutas.Count > 0)
            Guardar(ventana.Rutas);
    }

    private void Guardar(IEnumerable<string> rutas)
    {
        try
        {
            servicio.AnadirAdjuntos(devolucionId, tipo, rutas);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "Archivo no válido", ex.Message);
            return;
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
        {
            Error("No se pudieron guardar los archivos.", ex);
            return;
        }
        Cargar();
    }

    private static readonly string[] ExtensionesImagen = { ".jpg", ".jpeg", ".png", ".bmp", ".gif" };

    private static bool EsImagen(AdjuntoInfo adjunto) =>
        ExtensionesImagen.Contains(Path.GetExtension(adjunto.NombreArchivo).ToLowerInvariant());

    // Las imágenes se ven en el visor de la app; el resto (PDF...) con el programa de Windows
    private void Ver()
    {
        if (Seleccionado() is not AdjuntoInfo adjunto) return;

        if (EsImagen(adjunto))
        {
            var imagenes = lista.Items.Cast<ListViewItem>()
                .Select(i => (AdjuntoInfo)i.Tag!)
                .Where(EsImagen)
                .ToList();

            using var visor = new FormVisorImagen(imagenes, imagenes.IndexOf(adjunto), servicio.ObtenerContenidoAdjunto);
            visor.ShowDialog(this);
            return;
        }

        // Se copia el archivo a la carpeta temporal y se abre con el programa de Windows
        try
        {
            string carpeta = Path.Combine(Path.GetTempPath(), "GPE");
            Directory.CreateDirectory(carpeta);
            string ruta = Path.Combine(carpeta, $"{adjunto.Id}_{adjunto.NombreArchivo}");
            File.WriteAllBytes(ruta, servicio.ObtenerContenidoAdjunto(adjunto.Id));
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is DbException or IOException or System.ComponentModel.Win32Exception)
        {
            Error("No se pudo abrir el archivo.", ex);
        }
    }

    private void Quitar()
    {
        if (Seleccionado() is not AdjuntoInfo adjunto) return;

        if (!Mensajes.Confirmar(this, "Quitar archivo", $"¿Quitar \"{adjunto.NombreArchivo}\"?"))
            return;

        try
        {
            servicio.EliminarAdjunto(adjunto.Id, tipo);
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "Sin permiso", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Error("No se pudo quitar el archivo.", ex);
            return;
        }
        Cargar();
    }

    private AdjuntoInfo? Seleccionado() =>
        lista.SelectedItems.Count > 0 ? lista.SelectedItems[0].Tag as AdjuntoInfo : null;

    private void ActualizarBotones()
    {
        btnVer.Enabled = btnQuitar.Enabled = Seleccionado() != null;
    }

    private void Error(string mensaje, Exception ex) => Mensajes.Error(this, mensaje, ex);

    private static string FormatoTamano(int bytes) =>
        bytes >= 1024 * 1024 ? $"{bytes / (1024.0 * 1024):0.0} MB" : $"{Math.Max(1, bytes / 1024)} KB";
}
