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

        if (!editable)
        {
            MontarRevision(layout, tarea!);
            Controls.Add(layout);
            return;
        }

        if (tarea?.MotivoDevolucion != null)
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
        layout.Controls.Add(campos.Campo("Máquina", cmbMaquina));

        // Sin marcar la casilla, no tiene fecha límite
        fecha.Format = DateTimePickerFormat.Short;
        fecha.ShowCheckBox = true;
        fecha.Value = tarea?.FechaLimite ?? DateTime.Today;
        fecha.Checked = tarea == null || tarea.FechaLimite != null;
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

        var botones = new List<Button>();
        var btnGuardar = Tema.BotonPrincipal("Guardar", 130);
        btnGuardar.Click += (s, e) => Guardar();
        botones.Add(btnGuardar);
        var btnCerrar = Tema.BotonSecundario("Cancelar", 130);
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
            ActiveControl = txtTarea;
            cmbMaquina.SelectionLength = 0;
        };
    }

    // Para revisarla (o verla ya revisada): sin casillas, como una ficha, con lo que ha dicho el mecánico y
    // los dos botones grandes. "No está hecha" abre debajo, en la misma ventana, dónde escribir qué falta.
    private void MontarRevision(TableLayoutPanel layout, TareaMecanico t)
    {
        BackColor = Color.White;
        layout.Padding = new Padding(32, 26, 32, 18);

        layout.Controls.Add(Texto(t.Maquina ?? "Sin máquina", Tema.FuenteNegrita, Tema.Acento, 0));
        layout.Controls.Add(Texto(t.Tarea, Tema.FuenteTituloVentana, Tema.Texto, 4));
        layout.Controls.Add(Texto(
            (t.FechaLimite != null ? $"Fecha límite {t.FechaLimite:dd/MM/yyyy}  ·  " : "")
                + $"Puesta por {t.CreadaPor} el {t.CreadaEn:dd/MM/yyyy}",
            Tema.FuentePequena, Tema.Suave, 4));
        if (t.Descripcion != null)
            layout.Controls.Add(Texto(t.Descripcion, Tema.Fuente, Tema.Texto, 16));

        var hecha = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            MinimumSize = new Size(Ancho, 0),
            BackColor = Tema.FaseHecha.Fondo,
            Padding = new Padding(18, 14, 18, 14),
            Margin = new Padding(0, 22, 0, 0)
        };
        hecha.Controls.Add(Texto($"✔  Hecha por {t.HechaPor}", Tema.FuenteDestacada, Tema.FaseHecha.Texto, 0, Ancho - 36));
        hecha.Controls.Add(Texto($"El {t.HechaEn:dd/MM/yyyy} a las {t.HechaEn:HH:mm}", Tema.FuentePequena, Tema.FaseHecha.Texto, 2, Ancho - 36));
        if (t.Comentario != null)
            hecha.Controls.Add(Texto($"«{t.Comentario}»", Tema.Fuente, Tema.Texto, 10, Ancho - 36));
        layout.Controls.Add(hecha);

        if (t.Revisada)
            layout.Controls.Add(Texto($"Revisada por {t.RevisadaPor} el {t.RevisadaEn:dd/MM/yyyy}.",
                Tema.FuentePequena, Tema.Suave, 8));

        var btnCerrar = Enlace("Cerrar", Tema.Suave);
        btnCerrar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCerrar;

        if (t.PorRevisar)
        {
            const int mitad = (Ancho - 12) / 2;
            var btnRevisada = Tema.BotonPrincipal("✔  Está hecha", mitad, Tema.Acento);
            btnRevisada.Height = 52;
            btnRevisada.Margin = new Padding(0);
            btnRevisada.Click += (s, e) => Hacer("No se ha podido guardar.", () => servicio.Revisar(t));
            var btnNo = Tema.BotonSecundario("✖  No está hecha", mitad);
            btnNo.Height = 52;
            btnNo.Margin = new Padding(12, 0, 0, 0);
            btnNo.ForeColor = Tema.Error;

            var decision = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 22, 0, 0) };
            decision.Controls.Add(btnRevisada);
            decision.Controls.Add(btnNo);
            layout.Controls.Add(decision);

            var motivo = new TextBox
            {
                Multiline = true,
                Width = Ancho,
                Height = 80,
                MaxLength = TareaMecanicoServicio.LargoComentario,
                Margin = new Padding(0, 6, 0, 0)
            };
            var btnDevolver = Tema.BotonPrincipal("Devolver al mecánico", 220, Tema.Error);
            btnDevolver.Margin = new Padding(0, 10, 0, 0);
            btnDevolver.Click += (s, e) =>
            {
                if (motivo.Text.Trim() == "") motivo.Focus();
                else Hacer("No se ha podido devolver.", () => servicio.Devolver(t, motivo.Text));
            };

            var falta = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Margin = new Padding(0, 18, 0, 0),
                Visible = false
            };
            falta.Controls.Add(Texto("¿Qué falta o qué está mal? Lo verá el mecánico.", Tema.FuentePequenaNegrita, Tema.Error, 0));
            falta.Controls.Add(motivo);
            falta.Controls.Add(btnDevolver);
            layout.Controls.Add(falta);

            btnNo.Click += (s, e) =>
            {
                falta.Visible = !falta.Visible;
                btnNo.BackColor = falta.Visible ? Tema.FondoError : Color.White;
                if (falta.Visible) motivo.Focus();
            };
        }

        var btnBorrar = Enlace("Borrar tarea", Tema.Error);
        btnBorrar.Click += (s, e) => Borrar();
        var pie = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, MinimumSize = new Size(Ancho, 0), Margin = new Padding(0, 18, 0, 0) };
        pie.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pie.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pie.Controls.Add(btnBorrar, 0, 0);
        pie.Controls.Add(btnCerrar, 1, 0);
        layout.Controls.Add(pie);

        Shown += (s, e) => ActiveControl = null;
    }

    private static Label Texto(string texto, Font fuente, Color color, int arriba, int ancho = Ancho) => new()
    {
        Text = texto,
        UseMnemonic = false,
        AutoSize = true,
        MaximumSize = new Size(ancho, 0),
        Font = fuente,
        ForeColor = color,
        BackColor = Color.Transparent,
        Margin = new Padding(0, arriba, 0, 0)
    };

    private static Button Enlace(string texto, Color color) => new()
    {
        Text = texto,
        AutoSize = true,
        FlatStyle = FlatStyle.Flat,
        FlatAppearance = { BorderSize = 0, MouseOverBackColor = Tema.CabeceraTabla },
        ForeColor = color,
        Cursor = Cursors.Hand,
        Margin = new Padding(0)
    };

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
