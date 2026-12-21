using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Editor de una plantilla, montado como se ve al rellenarla: una pestaña por apartado, una tarjeta por subgrupo y
// dentro sus casillas. El nombre, el registro, quién firma y las columnas están aparte, en "Datos y firmas".
public class FormAutocontrol : Form
{
    private readonly AutocontrolServicio servicio = new();
    private readonly AutoMaquina maquina;
    // Cómo se rellena: por columnas fijas o una columna por cada producto y lote
    private readonly bool porColumnas;

    private readonly TextBox txtNombre = new();
    private readonly TextBox txtRegistro = new();
    private readonly ListaEditable lstNombres = new("Nombres que se piden (máximo 4)", "+ Añadir nombre", "No se pide ningún nombre");
    private readonly ListaEditable lstColumnas = new("Columnas fijas", "+ Añadir columna", "Escribe al menos una");
    private readonly TextBox txtNota = new();
    private readonly CheckBox chkMecanicos = new() { Text = "Con el bloque de intervención de mecánicos", AutoSize = true };

    // La plantilla que se está montando
    private readonly List<string> apartados;
    private List<AutoPunto> casillas;
    private int apartado = 1;     // la pestaña que se ve, desde 1
    private int siguienteNuevo;   // ids negativos para las casillas que se añaden
    private bool hayCambios;

    private readonly Label lblTitulo = new() { AutoSize = true, Font = Tema.FuenteTituloVentana, ForeColor = Tema.Texto, UseMnemonic = false };
    private readonly Label lblSubtitulo = new() { AutoSize = true, ForeColor = Tema.Suave, UseMnemonic = false };
    private readonly Button btnDatos = Tema.BotonSecundario("Datos", 210);
    private readonly Panel panelDatos = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly TableLayoutPanel panelCasillas = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
    private readonly FlowLayoutPanel pestanas = new() { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
    private readonly FlowLayoutPanel tarjetas = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Margin = new Padding(0)
    };

    private string[] ColumnasFijas => porColumnas ? lstColumnas.Valores : [];

    // porColumnas null = el que ya tiene (con columnas fijas, por ellas; sin ellas, por producto y lote)
    public FormAutocontrol(AutoMaquina maquina, List<AutoPunto> puntos, bool? porColumnas = null)
    {
        this.maquina = maquina;
        this.porColumnas = porColumnas ?? maquina.Columnas.Length > 0;
        apartados = maquina.Apartados.ToList();
        casillas = puntos.ToList();
        siguienteNuevo = Math.Min(0, puntos.Select(p => p.Id).DefaultIfEmpty(0).Min()) - 1;

        Text = maquina.Id == 0 ? "Nuevo autocontrol" : $"Autocontrol · {maquina.Nombre}";
        Size = new Size(1100, 850);
        MinimumSize = new Size(900, 650);
        StartPosition = FormStartPosition.CenterParent;
        Componentes.AjustarAPantalla(this);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(30, 20, 30, 20) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(CrearCabecera(), 0, 0);

        var centro = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        panelDatos.Controls.Add(CrearDatos());
        panelCasillas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panelCasillas.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panelCasillas.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panelCasillas.Controls.Add(pestanas, 0, 0);
        panelCasillas.Controls.Add(tarjetas, 0, 1);
        centro.Controls.Add(panelDatos);
        centro.Controls.Add(panelCasillas);
        layout.Controls.Add(centro, 0, 1);

        var btnGuardar = Tema.BotonPrincipal("Guardar", 160, Tema.Acento);
        btnGuardar.Click += (s, e) => Guardar();
        var btnCancelar = Tema.BotonSecundario("Cancelar", 130);
        btnCancelar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCancelar;
        var acciones = Componentes.Acciones(btnGuardar, btnCancelar);
        acciones.Margin = new Padding(0, 15, 0, 0);
        layout.Controls.Add(acciones, 0, 2);
        Controls.Add(layout);

        txtNombre.Text = maquina.Nombre;
        txtRegistro.Text = maquina.Registro;
        lstNombres.Valores = maquina.Nombres;
        lstColumnas.Valores = maquina.Columnas;
        lstColumnas.Visible = this.porColumnas;
        txtNota.Text = maquina.Nota ?? "";
        chkMecanicos.Checked = maquina.Mecanicos;

        foreach (var caja in new[] { txtNombre, txtRegistro, txtNota })
            caja.TextChanged += (s, e) => hayCambios = true;
        chkMecanicos.CheckedChanged += (s, e) => hayCambios = true;
        lstNombres.Cambiada += () => hayCambios = true;
        lstColumnas.Cambiada += () => hayCambios = true;
        tarjetas.ClientSizeChanged += (s, e) => AjustarAnchos();
        Load += (s, e) => VerDatos(maquina.Id == 0);   // uno nuevo empieza por el nombre
        FormClosing += (s, e) =>
        {
            if (DialogResult != DialogResult.OK && hayCambios
                && !Mensajes.DescartarCambios(this, "Hay cambios sin guardar. ¿Salir sin guardarlos?"))
                e.Cancel = true;
        };
    }

    private Control CrearCabecera()
    {
        var cabecera = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 14) };
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var textos = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
        textos.Controls.Add(lblTitulo);
        textos.Controls.Add(lblSubtitulo);
        cabecera.Controls.Add(textos, 0, 0);
        btnDatos.Anchor = AnchorStyles.Right;
        btnDatos.Click += (s, e) => VerDatos(!panelDatos.Visible);
        cabecera.Controls.Add(btnDatos, 1, 0);
        return cabecera;
    }

    // Se ve una de las dos cosas: los datos de la plantilla o sus casillas
    private void VerDatos(bool datos)
    {
        panelDatos.Visible = datos;
        panelCasillas.Visible = !datos;
        btnDatos.Text = datos ? "Ir a las casillas →" : "Datos";
        lblTitulo.Text = txtNombre.Text.Trim() == "" ? "Nuevo autocontrol" : txtNombre.Text.Trim();
        lblSubtitulo.Text = (porColumnas ? "Por columnas fijas" : "Por producto y lote") + " · " + txtRegistro.Text.Trim();
        if (!datos) Pintar();
    }

    private Control CrearDatos()
    {
        var datos = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        for (int i = 0; i < 2; i++)
            datos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        datos.Controls.Add(Campo("Nombre del autocontrol", txtNombre), 0, 0);
        datos.Controls.Add(Campo("Registro", txtRegistro), 1, 0);
        var nota = Campo("Nota que se ve arriba (opcional)", txtNota, lineas: 2);
        datos.Controls.Add(nota, 0, 1);
        datos.SetColumnSpan(nota, 2);
        datos.Controls.Add(lstNombres, 0, 2);
        datos.Controls.Add(lstColumnas, 1, 2);
        datos.Controls.Add(chkMecanicos, 0, 3);
        datos.SetColumnSpan(chkMecanicos, 2);
        return datos;
    }

    private static Control Campo(string etiqueta, TextBox caja, int lineas = 1)
    {
        var campo = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Margin = new Padding(0, 0, 15, 8) };
        campo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        campo.Controls.Add(new Label { Text = etiqueta, AutoSize = true, ForeColor = Tema.Suave, Font = Tema.FuentePequena });
        if (lineas > 1)
        {
            caja.Multiline = true;
            caja.ScrollBars = ScrollBars.Vertical;
            caja.Height = lineas * 22 + 6;
        }
        caja.Dock = DockStyle.Top;
        campo.Controls.Add(caja);
        return campo;
    }

    // ---------- Las casillas, como se ven al rellenar ----------

    // Se vuelve a pintar después de terminar el clic: el botón pulsado es uno de los que se quitan
    private void Repintar()
    {
        hayCambios = true;
        BeginInvoke(Pintar);
    }

    private void Pintar()
    {
        apartado = Math.Clamp(apartado, 1, Math.Max(1, apartados.Count));
        int scroll = -tarjetas.AutoScrollPosition.Y;
        PintarPestanas();

        tarjetas.SuspendLayout();
        Vaciar(tarjetas);
        var grupos = DelApartado().GroupBy(p => p.Grupo.Trim()).ToList();
        foreach (var grupo in grupos)
            tarjetas.Controls.Add(Tarjeta(grupo.Key, grupo.ToList()));
        if (grupos.Count == 0)
            tarjetas.Controls.Add(new Label
            {
                Text = "Todavía no hay casillas. Empieza por «+ Añadir subgrupo».", AutoSize = true, ForeColor = Tema.Suave,
                Margin = new Padding(3, 0, 0, 12)
            });

        var abajo = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        abajo.Controls.Add(Boton("+ Añadir subgrupo", 200, AnadirSubgrupo));
        if (casillas.Count > 0)
        {
            var eliminar = Boton("Eliminar varias casillas", 230, EliminarVarias);
            eliminar.ForeColor = Tema.Error;
            abajo.Controls.Add(eliminar);
        }
        tarjetas.Controls.Add(abajo);
        AjustarAnchos();           // antes de colocarlas, para que la barra cuente con su altura
        tarjetas.ResumeLayout();
        tarjetas.PerformLayout();
        tarjetas.AutoScrollPosition = new Point(0, scroll);
    }

    // Con apartados, las suyas; sin ellos, todas
    private IEnumerable<AutoPunto> DelApartado() =>
        apartados.Count == 0 ? casillas : casillas.Where(p => Math.Clamp(p.Apartado, 1, apartados.Count) == apartado);

    private void PintarPestanas()
    {
        pestanas.SuspendLayout();
        Vaciar(pestanas);
        for (int i = 1; i <= apartados.Count; i++)
        {
            int n = i;
            var pestana = Boton(apartados[i - 1], 130, () => { apartado = n; BeginInvoke(Pintar); });
            pestana.AutoSize = true;
            if (n == apartado)
            {
                pestana.BackColor = Tema.Lila;
                pestana.ForeColor = Color.White;
            }
            pestanas.Controls.Add(pestana);
        }
        pestanas.Controls.Add(Boton("+ Apartado", 130, AnadirApartado));
        if (apartados.Count > 0)
        {
            pestanas.Controls.Add(Enlace("Cambiar nombre", Tema.Acento, RenombrarApartado));
            pestanas.Controls.Add(Enlace("Quitar apartado", Tema.Error, QuitarApartado));
        }
        pestanas.ResumeLayout();
    }

    // Un subgrupo: su nombre, sus casillas y el botón de añadir otra
    private Control Tarjeta(string grupo, List<AutoPunto> suyas) => new TarjetaSubgrupo(grupo,
        suyas.Select(p => new TarjetaSubgrupo.Casilla(p.Nombre, Detalle(p), Opciones(p),
            () => EditarCasilla(p), () => EliminarCasilla(p))).ToList(),
        () => RenombrarSubgrupo(grupo), () => AnadirCasilla(grupo));

    private static string[] Opciones(AutoPunto p) => p.Tipo switch
    {
        "OK" => ["OK", "NOK"],
        "SN" => ["Sí", "No"],
        _ => [AutocontrolServicio.Tipos.First(t => t.Codigo == p.Tipo).Nombre]
    };

    private string Detalle(AutoPunto p)
    {
        var partes = new List<string>();
        var nombres = ColumnasFijas;
        if (p.UnaVez)
            partes.Add("Una vez por turno");
        else if (nombres.Length > 0 && nombres.Where((_, i) => p.SaleEn(i + 1)).ToList() is var sale && sale.Count < nombres.Length)
            partes.Add("Solo en: " + string.Join(", ", sale));
        if (!string.IsNullOrWhiteSpace(p.Aviso)) partes.Add("Aviso: " + p.Aviso);
        return string.Join("  ·  ", partes);
    }

    private static Button Boton(string texto, int ancho, Action accion)
    {
        var boton = Tema.BotonSecundario(texto, ancho);
        boton.Margin = new Padding(0, 0, 8, 0);
        boton.UseMnemonic = false;
        boton.Click += (s, e) => accion();
        return boton;
    }

    // Botón pequeño sin borde, con letra de color
    private static Button Enlace(string texto, Color color, Action accion)
    {
        var boton = new Button
        {
            Text = texto, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = color, Cursor = Cursors.Hand,
            Anchor = AnchorStyles.Left, Margin = new Padding(6, 2, 0, 2), UseMnemonic = false
        };
        boton.FlatAppearance.BorderSize = 0;
        boton.Click += (s, e) => accion();
        return boton;
    }

    private static void Vaciar(Control panel)
    {
        foreach (var control in panel.Controls.Cast<Control>().ToList())
            control.Dispose();
    }

    private void AjustarAnchos()
    {
        int ancho = tarjetas.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4;
        if (ancho < 200) return;
        foreach (var tarjeta in tarjetas.Controls.OfType<TarjetaSubgrupo>())
            if (tarjeta.Width != ancho) tarjeta.Colocar(ancho);
    }

    // ---------- Apartados y subgrupos ----------

    private string? PedirApartado(string titulo, string actual)
    {
        string? nombre = FormTexto.Pedir(this, titulo, "Nombre del apartado", actual);
        if (nombre == null || nombre == actual) return null;
        if (!apartados.Contains(nombre, StringComparer.OrdinalIgnoreCase) || nombre.Equals(actual, StringComparison.OrdinalIgnoreCase))
            return nombre;
        Mensajes.Aviso(this, "Ya existe", "Ya hay un apartado con ese nombre.");
        return null;
    }

    // El primer apartado se queda con las casillas que ya hubiera
    private void AnadirApartado()
    {
        if (PedirApartado("Nuevo apartado", "") is not { } nombre) return;
        if (apartados.Count == 0)
            casillas = casillas.Select(p => p with { Apartado = 1 }).ToList();
        apartados.Add(nombre);
        apartado = apartados.Count;
        Repintar();
    }

    private void RenombrarApartado()
    {
        if (PedirApartado("Cambiar nombre del apartado", apartados[apartado - 1]) is not { } nombre) return;
        apartados[apartado - 1] = nombre;
        Repintar();
    }

    // Con un solo apartado sus casillas se quedan (todo seguido); si hay más, se van con él
    private void QuitarApartado()
    {
        int quitado = apartado;
        int suyas = DelApartado().Count();
        string pregunta = apartados.Count == 1
            ? "Se quita el apartado. Sus casillas se quedan, todo seguido."
            : $"Vas a quitar el apartado «{apartados[quitado - 1]}» y sus {suyas} casillas.";
        if (!Mensajes.Confirmar(this, "Quitar apartado", pregunta + "\n\n¿Seguro?", aviso: true)) return;
        if (apartados.Count > 1)
            casillas = casillas.Where(p => Math.Clamp(p.Apartado, 1, apartados.Count) != quitado)
                .Select(p => p.Apartado > quitado ? p with { Apartado = p.Apartado - 1 } : p).ToList();
        apartados.RemoveAt(quitado - 1);
        apartado = Math.Max(1, quitado - 1);
        Repintar();
    }

    private void AnadirSubgrupo()
    {
        if (FormTexto.Pedir(this, "Nuevo subgrupo", "Nombre del subgrupo (por ejemplo «MC0 Cuerpos extraños»)") is { } nombre)
            AnadirCasilla(nombre);   // un subgrupo existe en cuanto tiene una casilla
    }

    private void RenombrarSubgrupo(string grupo)
    {
        if (FormTexto.Pedir(this, "Cambiar nombre del subgrupo", "Nombre del subgrupo", grupo) is not { } nombre || nombre == grupo) return;
        var suyas = DelApartado().Where(p => p.Grupo.Trim() == grupo).Select(p => p.Id).ToHashSet();
        casillas = casillas.Select(p => suyas.Contains(p.Id) ? p with { Grupo = nombre } : p).ToList();
        Repintar();
    }

    // ---------- Casillas ----------

    private FormNuevaCasilla PantallaCasilla(int suApartado, string grupo, AutoPunto? editar)
    {
        string Nombre(int n) => apartados.Count == 0 ? "" : apartados[Math.Clamp(n, 1, apartados.Count) - 1];
        return new FormNuevaCasilla([.. apartados], ColumnasFijas, casillas.Select(p => (Nombre(p.Apartado), p.Grupo.Trim())).ToList(),
            Nombre(suApartado), grupo, editar);
    }

    private static AutoPunto ConLoElegido(AutoPunto p, FormNuevaCasilla pantalla) => p with
    {
        Apartado = pantalla.Apartado, Grupo = pantalla.Grupo, Nombre = pantalla.Casilla, Tipo = pantalla.TipoCodigo,
        UnaVez = pantalla.UnaVez, Aviso = pantalla.Aviso, SinColumnas = pantalla.SinColumnas
    };

    private void AnadirCasilla(string grupo)
    {
        using var pantalla = PantallaCasilla(apartado, grupo, null);
        if (pantalla.ShowDialog(this) != DialogResult.OK) return;
        casillas.Add(ConLoElegido(new AutoPunto { Id = siguienteNuevo-- }, pantalla));
        apartado = pantalla.Apartado;
        Repintar();
    }

    private void EditarCasilla(AutoPunto casilla)
    {
        using var pantalla = PantallaCasilla(casilla.Apartado, casilla.Grupo.Trim(), casilla);
        if (pantalla.ShowDialog(this) != DialogResult.OK) return;
        int donde = casillas.FindIndex(p => p.Id == casilla.Id);
        casillas[donde] = ConLoElegido(casilla, pantalla);
        apartado = pantalla.Apartado;
        Repintar();
    }

    private void EliminarCasilla(AutoPunto casilla)
    {
        if (!Mensajes.Confirmar(this, "Eliminar casilla", $"Vas a eliminar la casilla «{casilla.Nombre}».\n\n¿Seguro?", aviso: true)) return;
        casillas.RemoveAll(p => p.Id == casilla.Id);
        Repintar();
    }

    // La pantalla con la tabla entera, para quitar varias de una vez
    private void EliminarVarias()
    {
        var ordenadas = Ordenar(casillas);
        var filas = ordenadas.Select(p => (
            apartados.Count == 0 ? "" : apartados[Math.Clamp(p.Apartado, 1, apartados.Count) - 1],
            p.Grupo, p.Nombre, AutocontrolServicio.Tipos.First(t => t.Codigo == p.Tipo).Nombre)).ToList();
        using var pantalla = new FormEliminarCasillas(filas);
        if (pantalla.ShowDialog(this) != DialogResult.OK || pantalla.Marcadas.Count == 0) return;
        var fuera = pantalla.Marcadas.Select(i => ordenadas[i].Id).ToHashSet();
        casillas.RemoveAll(p => fuera.Contains(p.Id));
        Repintar();
    }

    // Por apartado y, dentro, por subgrupo (en el orden en que salen por primera vez), como se ven en la pantalla
    private static List<AutoPunto> Ordenar(List<AutoPunto> casillas) => casillas
        .Select((p, i) => (p, i))
        .OrderBy(t => t.p.Apartado)
        .ThenBy(t => casillas.FindIndex(o => o.Apartado == t.p.Apartado && o.Grupo.Trim() == t.p.Grupo.Trim()))
        .ThenBy(t => t.i)
        .Select(t => t.p)
        .ToList();

    private void Guardar()
    {
        if (porColumnas && lstColumnas.Valores.Length == 0)
        {
            VerDatos(true);
            Mensajes.Aviso(this, "No se ha guardado", "Se rellena por columnas fijas: escribe al menos una en «Columnas fijas».");
            return;
        }
        var editada = maquina with
        {
            Nombre = txtNombre.Text,
            Registro = txtRegistro.Text,
            Nombres = lstNombres.Valores,
            Apartados = [.. apartados],
            Columnas = ColumnasFijas,
            Nota = txtNota.Text,
            Mecanicos = chkMecanicos.Checked
        };
        try
        {
            servicio.Guardar(editada, Ordenar(casillas));
            DialogResult = DialogResult.OK;
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se ha guardado", ex.Message);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se ha podido guardar el autocontrol.", ex);
        }
    }
}
