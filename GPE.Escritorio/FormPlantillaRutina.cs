using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Qué puntos se revisan en cada máquina o sección (las casillas grises de la hoja):
// se elige la máquina a la izquierda y se marcan sus puntos a la derecha.
public class FormPlantillaRutina : Form
{
    private const int AltoCasilla = 36;

    private readonly RutinaServicio servicio = new();
    private PlantillaRutina plantilla = new(new(), new(), new());
    private readonly HashSet<(int PuntoId, int SeccionId)> aplica = new();
    private bool hayCambios;
    private bool mostrando;   // poniendo las marcas de una máquina: no es un cambio
    private string plantaElegida = Planta.Baja;
    private readonly Dictionary<string, RadioButton> pestanas = new();
    private readonly ListBox lstMaquinas = new();
    private readonly Label lblMaquina = new();
    private readonly FlowLayoutPanel panelPuntos = new();
    private readonly Button btnEliminar = Tema.BotonSecundario("Eliminar máquina", 190);
    private readonly Button btnTodos = Tema.BotonSecundario("Marcar todos", 150);
    private readonly Button btnNinguno = Tema.BotonSecundario("Quitar todos", 150);
    private readonly CheckBox chkOtrosPuntos = new()
    {
        Text = "Ver también los puntos de otras plantas",
        AutoSize = true,
        Margin = new Padding(10, 10, 0, 0)
    };

    // Se ha añadido o eliminado alguna máquina, o añadido algún punto (ya está en la base aunque se cancele la plantilla)
    public bool HayNuevos { get; private set; }

    private RutinaSeccion? Maquina => (lstMaquinas.SelectedItem as Opcion)?.Seccion;

    private sealed record Opcion(RutinaSeccion Seccion)
    {
        public override string ToString() => Seccion.Nombre;
    }

    public FormPlantillaRutina()
    {
        Text = "Plantilla de la rutina de calidad";
        Size = new Size(1200, 800);
        MinimumSize = new Size(900, 500);
        StartPosition = FormStartPosition.CenterParent;
        Componentes.AjustarAPantalla(this);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(30, 20, 30, 20)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var fila = CrearPestanasPlanta();
        layout.Controls.Add(fila, 0, 0);
        layout.SetColumnSpan(fila, 2);
        layout.Controls.Add(CrearListaMaquinas(), 0, 1);
        layout.Controls.Add(CrearPanelPuntos(), 1, 1);

        var btnGuardar = Tema.BotonPrincipal("Guardar plantilla", 180, Tema.Acento);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;
        var acciones = Componentes.Acciones(btnGuardar, btnCancelar);
        acciones.Margin = new Padding(0, 15, 0, 0);
        layout.Controls.Add(acciones, 0, 2);
        layout.SetColumnSpan(acciones, 2);

        Controls.Add(layout);
        Load += (s, e) => Cargar();
        FormClosing += (s, e) =>
        {
            if (DialogResult != DialogResult.OK && hayCambios
                && !Mensajes.DescartarCambios(this, "Hay cambios sin guardar. ¿Salir sin guardarlos?"))
                e.Cancel = true;
        };
    }

    // Las mismas pestañas que en la rutina
    private Control CrearPestanasPlanta()
    {
        var fila = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 14) };
        foreach (string planta in Planta.Todas)
        {
            var boton = new RadioButton
            {
                Text = Planta.Nombre(planta),
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(220, 44),
                Margin = new Padding(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                Checked = planta == plantaElegida
            };
            boton.CheckedChanged += (s, e) =>
            {
                ModuloRutinaCalidad.PintarPestana(boton);
                if (!boton.Checked) return;
                plantaElegida = planta;
                Montar();
            };
            ModuloRutinaCalidad.PintarPestana(boton);
            pestanas.Add(planta, boton);
            fila.Controls.Add(boton);
        }
        return fila;
    }

    private Control CrearListaMaquinas()
    {
        var columna = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0, 0, 20, 0)
        };
        columna.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        columna.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        columna.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        columna.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        columna.Controls.Add(Paso("1. Elige una máquina"), 0, 0);

        lstMaquinas.Dock = DockStyle.Fill;
        lstMaquinas.IntegralHeight = false;
        lstMaquinas.BorderStyle = BorderStyle.FixedSingle;
        lstMaquinas.DrawMode = DrawMode.OwnerDrawFixed;
        lstMaquinas.ItemHeight = 38;
        lstMaquinas.DrawItem += (s, e) =>
        {
            if (e.Index < 0) return;
            bool elegida = (e.State & DrawItemState.Selected) != 0;
            using (var relleno = new SolidBrush(elegida ? Tema.AcentoSuave : Color.White))
                e.Graphics.FillRectangle(relleno, e.Bounds);
            var texto = e.Bounds;
            texto.Inflate(-10, 0);
            TextRenderer.DrawText(e.Graphics, lstMaquinas.Items[e.Index].ToString(),
                elegida ? Tema.FuenteNegrita : Tema.Fuente, texto, elegida ? Tema.Acento : Tema.Texto,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        lstMaquinas.SelectedIndexChanged += (s, e) => MostrarMaquina();
        columna.Controls.Add(lstMaquinas, 0, 1);

        var btnMaquina = Tema.BotonSecundario("+ Añadir máquina", 200);
        btnMaquina.Dock = DockStyle.Fill;
        btnMaquina.Margin = new Padding(0, 10, 0, 0);
        btnMaquina.Click += (s, e) => Anadir(esMaquina: true);
        columna.Controls.Add(btnMaquina, 0, 2);
        return columna;
    }

    private Control CrearPanelPuntos()
    {
        var columna = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = new Padding(0)
        };
        columna.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        columna.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        columna.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        columna.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        columna.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var cabecera = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
        lblMaquina.AutoSize = true;
        lblMaquina.Font = Tema.FuenteTituloTarjeta;
        lblMaquina.ForeColor = Tema.Texto;
        lblMaquina.Margin = new Padding(0, 4, 24, 0);
        btnEliminar.ForeColor = Tema.Error;
        btnEliminar.Click += (s, e) => Eliminar();
        cabecera.Controls.Add(lblMaquina);
        cabecera.Controls.Add(btnEliminar);
        columna.Controls.Add(cabecera, 0, 0);

        columna.Controls.Add(Paso("2. Marca lo que se revisa en ella"), 0, 1);

        panelPuntos.Dock = DockStyle.Fill;
        panelPuntos.AutoScroll = true;
        panelPuntos.BackColor = Color.White;
        panelPuntos.BorderStyle = BorderStyle.FixedSingle;
        panelPuntos.Padding = new Padding(14, 8, 0, 8);
        panelPuntos.Margin = new Padding(0);
        columna.Controls.Add(panelPuntos, 0, 2);

        btnTodos.Click += (s, e) => MarcarTodos(true);
        btnNinguno.Click += (s, e) => MarcarTodos(false);
        var btnPunto = Tema.BotonSecundario("+ Añadir punto de control", 250);
        btnPunto.Click += (s, e) => Anadir(esMaquina: false);
        chkOtrosPuntos.CheckedChanged += (s, e) => Montar();
        var debajo = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
        debajo.Controls.AddRange(new Control[] { btnTodos, btnNinguno, btnPunto, chkOtrosPuntos });
        columna.Controls.Add(debajo, 0, 3);
        return columna;
    }

    private static Label Paso(string texto) => new()
    {
        Text = texto,
        AutoSize = true,
        ForeColor = Tema.Suave,
        Margin = new Padding(0, 0, 0, 6)
    };

    private List<RutinaSeccion> SeccionesDe(string planta) =>
        plantilla.Secciones.Where(s => s.Planta == planta).ToList();

    private void Cargar()
    {
        try
        {
            plantilla = servicio.ObtenerPlantilla();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo cargar la plantilla.", ex);
            return;
        }
        aplica.UnionWith(plantilla.Aplica);
        Montar();
    }

    // Las máquinas de la pestaña y sus puntos. elegida: la máquina que queda elegida (si no, la de antes).
    private void Montar(int? elegida = null)
    {
        elegida ??= Maquina?.Id;
        var secciones = SeccionesDe(plantaElegida);
        MontarPuntos(secciones);

        lstMaquinas.BeginUpdate();
        lstMaquinas.Items.Clear();
        foreach (var seccion in secciones) lstMaquinas.Items.Add(new Opcion(seccion));
        lstMaquinas.EndUpdate();

        int i = secciones.FindIndex(s => s.Id == elegida);
        if (secciones.Count > 0) lstMaquinas.SelectedIndex = Math.Max(i, 0);
        else MostrarMaquina();
    }

    // Salen los puntos que se revisan en alguna máquina de esta planta y los que no se revisan
    // en ninguna (recién añadidos). Se decide al montar la pestaña: si se quita una marca,
    // la casilla sigue ahí hasta cambiar de pestaña.
    private void MontarPuntos(List<RutinaSeccion> secciones)
    {
        var puntos = chkOtrosPuntos.Checked
            ? plantilla.Puntos
            : plantilla.Puntos.Where(p => secciones.Any(s => aplica.Contains((p.Id, s.Id)))
                                       || !aplica.Any(a => a.PuntoId == p.Id)).ToList();

        panelPuntos.SuspendLayout();
        foreach (var control in panelPuntos.Controls.Cast<Control>().ToList()) control.Dispose();
        foreach (var punto in puntos)
        {
            var casilla = new CheckBox
            {
                Text = punto.Nombre,
                Tag = punto,
                AutoSize = false,
                Size = new Size(380, AltoCasilla),
                Margin = new Padding(0, 0, 10, 0),
                Cursor = Cursors.Hand
            };
            casilla.CheckedChanged += (s, e) =>
            {
                if (mostrando || Maquina is not { } maquina) return;
                if (casilla.Checked) aplica.Add((punto.Id, maquina.Id));
                else aplica.Remove((punto.Id, maquina.Id));
                hayCambios = true;
            };
            panelPuntos.Controls.Add(casilla);
        }
        panelPuntos.ResumeLayout();
    }

    private IEnumerable<CheckBox> Casillas => panelPuntos.Controls.OfType<CheckBox>();

    private void MostrarMaquina()
    {
        var maquina = Maquina;
        lblMaquina.Text = maquina?.Nombre.Replace("&", "&&")
            ?? $"No hay máquinas en {Planta.Nombre(plantaElegida)}";
        btnEliminar.Visible = maquina != null;
        btnTodos.Enabled = btnNinguno.Enabled = panelPuntos.Enabled = maquina != null;

        mostrando = true;
        foreach (var casilla in Casillas)
            casilla.Checked = maquina != null && aplica.Contains((((RutinaPunto)casilla.Tag!).Id, maquina.Id));
        mostrando = false;
    }

    // Solo los puntos que se están viendo
    private void MarcarTodos(bool marcar)
    {
        foreach (var casilla in Casillas) casilla.Checked = marcar;
    }

    // Las máquinas y puntos nuevos se guardan al momento; lo marcado sin guardar se mantiene
    private void Anadir(bool esMaquina)
    {
        using (var ventana = new FormNuevoRutina(esMaquina, plantaElegida))
            if (ventana.ShowDialog(this) != DialogResult.OK) return;
        HayNuevos = true;

        PlantillaRutina nueva;
        try
        {
            nueva = servicio.ObtenerPlantilla();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "Se ha añadido, pero no se pudo recargar la plantilla.", ex);
            return;
        }
        var maquinaNueva = nueva.Secciones.FirstOrDefault(n => !plantilla.Secciones.Any(s => s.Id == n.Id));
        // Una máquina eliminada que vuelve trae las marcas que tenía
        if (maquinaNueva != null) aplica.UnionWith(nueva.Aplica.Where(a => a.SeccionId == maquinaNueva.Id));
        plantilla = plantilla with { Secciones = nueva.Secciones, Puntos = nueva.Puntos };

        // Que se vea lo añadido: la máquina, elegida y en la pestaña de su planta
        if (maquinaNueva != null && maquinaNueva.Planta != plantaElegida && pestanas.ContainsKey(maquinaNueva.Planta))
            pestanas[maquinaNueva.Planta].Checked = true;
        Montar(maquinaNueva?.Id);
        if (!esMaquina && Casillas.LastOrDefault() is { } ultima)
            panelPuntos.ScrollControlIntoView(ultima);
    }

    // Como al añadir, se guarda al momento
    private void Eliminar()
    {
        if (Maquina is not { } seccion) return;
        if (!Mensajes.Confirmar(this, "Eliminar máquina",
                $"¿Eliminar {seccion.Nombre} de la plantilla?\n\n" +
                "Lo marcado en días anteriores no se pierde. Si la vuelves a añadir con el mismo nombre, vuelve como estaba.",
                aviso: true))
            return;
        try
        {
            servicio.EliminarSeccion(seccion.Id);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo eliminar la máquina.", ex);
            return;
        }
        HayNuevos = true;
        plantilla = plantilla with { Secciones = plantilla.Secciones.Where(s => s.Id != seccion.Id).ToList() };
        Montar();
    }

    private void Guardar()
    {
        // Las de puntos o secciones desactivados no salen en la pantalla: se quedan como estaban
        var casillas = aplica.Concat(plantilla.Aplica.Where(a =>
                !plantilla.Puntos.Any(p => p.Id == a.PuntoId) || !plantilla.Secciones.Any(s => s.Id == a.SeccionId)))
            .ToHashSet();
        try
        {
            servicio.GuardarPlantilla(casillas);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se pudo guardar la plantilla.", ex);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
