using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Fotos de una casilla de frágiles: la misma lista que la ficha de calidad (Google Fotos, del ordenador,
// ver y quitar). Se guardan con "Guardar".
public class FormFotosCasilla : Form
{
    private readonly MantenimientoServicio servicio;
    private readonly int requisitoId;
    private readonly DateTime mes;
    private readonly ControlFotosNc fotos;
    private bool cambiado;

    public FormFotosCasilla(MantenimientoServicio servicio, int requisitoId, DateTime mes, string titulo)
    {
        this.servicio = servicio;
        this.requisitoId = requisitoId;
        this.mes = mes;

        Text = "Fotos";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(840, 420);
        MinimumSize = new Size(640, 400);
        MinimizeBox = false;
        BackColor = Color.White;
        Font = Tema.Fuente;
        Padding = new Padding(20, 16, 20, 16);

        fotos = new ControlFotosNc(id => servicio.ObtenerFoto(id)?.Contenido
            ?? throw new FileNotFoundException("Esta foto ya no existe."), alGuardar: "esta ventana")
        { Dock = DockStyle.Fill };
        fotos.Cambiado += (s, e) => cambiado = true;

        var lblTitulo = new Label
        {
            Text = titulo.ReplaceLineEndings(" "),
            Dock = DockStyle.Top,
            Height = 48,
            Font = Tema.FuenteNegrita,
            ForeColor = Tema.Texto,
            UseMnemonic = false
        };

        var botones = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 12, 0, 0)
        };
        var btnGuardar = Tema.BotonPrincipal("Guardar", 130);
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnGuardar.Click += (s, e) => Guardar();
        btnCancelar.Click += (s, e) => Close();
        botones.Controls.Add(btnGuardar);
        botones.Controls.Add(btnCancelar);
        CancelButton = btnCancelar;

        Controls.Add(fotos);
        Controls.Add(lblTitulo);
        Controls.Add(botones);

        Load += (s, e) => fotos.Cargar(() => servicio.ObtenerFotos(requisitoId, mes));
        FormClosing += (s, e) =>
        {
            if (cambiado && DialogResult != DialogResult.OK
                && !Mensajes.Confirmar(this, "Fotos sin guardar", "¿Cerrar sin guardar los cambios en las fotos?", aviso: true))
                e.Cancel = true;
        };
    }

    private void Guardar()
    {
        try
        {
            var nuevas = fotos.Nuevas.Select(r => new ArchivoNuevo(Path.GetFileName(r), File.ReadAllBytes(r))).ToList();
            servicio.GuardarFotos(requisitoId, mes, nuevas, fotos.Quitadas.ToList());
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "Fotos sin guardar", ex.Message);
            return;
        }
        catch (IOException ex)
        {
            Mensajes.Error(this, "No se pudo leer una de las fotos.", ex);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudieron guardar las fotos.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
