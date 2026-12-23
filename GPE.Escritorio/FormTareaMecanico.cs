using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Ventanita de una tarea de mecánicos: ponerla, cambiarla o borrarla y, cuando el mecánico la ha marcado
// hecha, revisarla (darla por hecha o devolvérsela diciendo qué falta).
public class FormTareaMecanico : Form
{
    private const int Ancho = 560;

    private readonly TareaMecanicoServicio servicio = new();
    private readonly TareaMecanico? tarea;   // null si es nueva
    private readonly CamposFormulario campos = new();

    private readonly TextBox txtTarea = new();
    private readonly ComboBox cmbMaquina = new();
    private readonly DateTimePicker fecha = new();
    private readonly TextBox txtDescripcion = new();

    public FormTareaMecanico(TareaMecanico? tarea, List<string> maquinas)
    {
        this.tarea = tarea;
        bool editable = tarea == null || tarea.Pendiente;

        Text = tarea == null ? "Nueva tarea" : "Tarea de mecánicos";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(30, 20, 30, 10) };

        if (tarea != null && !tarea.Pendiente)
            layout.Controls.Add(Recuadro(
                $"✔ {tarea.HechaPor} la marcó hecha el {tarea.HechaEn:dd/MM/yyyy HH:mm}."
                + (tarea.Comentario != null ? $"\nComentario: {tarea.Comentario}" : "")
                + (tarea.Revisada ? $"\nRevisada por {tarea.RevisadaPor} el {tarea.RevisadaEn:dd/MM/yyyy}." : ""),
                Tema.FaseHecha.Fondo, Tema.FaseHecha.Texto));
        else if (tarea?.MotivoDevolucion != null)
            layout.Controls.Add(Recuadro("Devuelta al mecánico: " + tarea.MotivoDevolucion, Tema.AvisoFondo, Tema.Aviso));

        txtTarea.Width = Ancho;
        txtTarea.MaxLength = TareaMecanicoServicio.LargoTarea;
        txtTarea.Text = tarea?.Tarea ?? "";
        txtTarea.ReadOnly = !editable;
        layout.Controls.Add(campos.Campo("Tarea", txtTarea));

        // Se puede elegir de la lista o escribir otra
        cmbMaquina.Width = Ancho;
        cmbMaquina.MaxLength = TareaMecanicoServicio.LargoMaquina;
        cmbMaquina.MaxDropDownItems = 15;
        cmbMaquina.Items.AddRange(maquinas.ToArray());
        cmbMaquina.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        cmbMaquina.AutoCompleteSource = AutoCompleteSource.ListItems;
        cmbMaquina.Text = tarea?.Maquina ?? "";
        cmbMaquina.Enabled = editable;
        layout.Controls.Add(campos.Campo("Máquina", cmbMaquina));

        // Sin marcar la casilla, no tiene fecha límite
        fecha.Format = DateTimePickerFormat.Short;
        fecha.ShowCheckBox = true;
        fecha.Value = tarea?.FechaLimite ?? DateTime.Today;
        fecha.Checked = tarea == null || tarea.FechaLimite != null;
        fecha.Enabled = editable;
        layout.Controls.Add(campos.Campo("Fecha límite", fecha));

        txtDescripcion.Width = Ancho;
        txtDescripcion.Height = 110;
        txtDescripcion.Multiline = true;
        txtDescripcion.ScrollBars = ScrollBars.Vertical;
        txtDescripcion.MaxLength = TareaMecanicoServicio.LargoDescripcion;
        txtDescripcion.Text = tarea?.Descripcion?.ReplaceLineEndings() ?? "";
        txtDescripcion.ReadOnly = !editable;
        layout.Controls.Add(campos.Campo("Descripción", txtDescripcion));

        if (tarea != null)
            layout.Controls.Add(new Label
            {
                Text = $"Puesta por {tarea.CreadaPor} el {tarea.CreadaEn:dd/MM/yyyy}.",
                AutoSize = true,
                ForeColor = Tema.Suave,
                Font = Tema.FuenteNota
            });

        if (tarea?.PorRevisar == true)
        {
            var btnRevisada = Tema.BotonPrincipal("Revisada: está hecha", 210);
            btnRevisada.Click += (s, e) => Hacer("No se ha podido guardar.", () => servicio.Revisar(tarea));
            var btnDevolver = Tema.BotonSecundario("No está hecha", 160);
            btnDevolver.Click += (s, e) => Devolver();
            var revision = Componentes.Acciones(btnRevisada, btnDevolver);
            revision.Margin = new Padding(0, 15, 0, 0);
            layout.Controls.Add(revision);
        }

        var botones = new List<Button>();
        if (editable)
        {
            var btnGuardar = Tema.BotonPrincipal("Guardar", 130);
            btnGuardar.Click += (s, e) => Guardar();
            botones.Add(btnGuardar);
        }
        var btnCerrar = Tema.BotonSecundario(editable ? "Cancelar" : "Cerrar", 130);
        btnCerrar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCerrar;
        botones.Add(btnCerrar);
        if (tarea != null)
        {
            var btnBorrar = Tema.BotonSecundario("Borrar", 110);
            btnBorrar.ForeColor = Tema.Error;
            btnBorrar.Click += (s, e) => Borrar();
            botones.Add(btnBorrar);
        }
        var acciones = Componentes.Acciones(botones.ToArray());
        acciones.Margin = new Padding(0, 15, 0, 20);
        layout.Controls.Add(acciones);

        Controls.Add(layout);
        // Que no salga nada seleccionado: a escribir la tarea o, si ya está hecha, en "Cerrar"
        Shown += (s, e) =>
        {
            ActiveControl = editable ? txtTarea : btnCerrar;
            cmbMaquina.SelectionLength = 0;
        };
    }

    private static Label Recuadro(string texto, Color fondo, Color color) => new()
    {
        Text = texto,
        UseMnemonic = false,
        AutoSize = true,
        MinimumSize = new Size(Ancho, 0),
        MaximumSize = new Size(Ancho, 0),
        BackColor = fondo,
        ForeColor = color,
        Font = Tema.FuenteNegrita,
        Padding = new Padding(12, 10, 12, 10),
        Margin = new Padding(0, 0, 0, 15)
    };

    private void Guardar()
    {
        campos.LimpiarErrores();
        if (txtTarea.Text.Trim() == "")
        {
            campos.MarcarError(txtTarea, "Escribe la tarea.");
            return;
        }
        var datos = new DatosTarea(txtTarea.Text, txtDescripcion.Text, cmbMaquina.Text,
            fecha.Checked ? fecha.Value.Date : null);
        Hacer("No se pudo guardar la tarea.", () =>
        {
            if (tarea == null) servicio.Crear(datos);
            else servicio.Cambiar(tarea, datos);
        });
    }

    private void Devolver()
    {
        if (FormTexto.Pedir(this, "No está hecha", "Qué falta o qué está mal (lo verá el mecánico):",
                largo: TareaMecanicoServicio.LargoComentario) is string motivo)
            Hacer("No se ha podido devolver.", () => servicio.Devolver(tarea!, motivo));
    }

    private void Borrar()
    {
        if (Mensajes.Confirmar(this, "Borrar tarea",
                $"¿Borrar la tarea «{tarea!.Tarea}»? Dejará de salir en el móvil.", aviso: true))
            Hacer("No se pudo borrar la tarea.", () => servicio.Borrar(tarea));
    }

    // Si sale bien cierra la ventana; si no, dice por qué y la deja abierta
    private void Hacer(string error, Action accion)
    {
        try
        {
            accion();
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Informacion(this, "No se ha guardado", ex.Message);
            return;
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, error, ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
