using GPE.Datos;
using GPE.Logica;

namespace GPE.Escritorio;

// Panel de una casilla de frágiles: correcto o incorrecto, sus fotos y la observación (columna OBSERVACIONES de la hoja),
// como el panel de la casilla de la rutina con su comentario. No guarda nada: el módulo lee lo elegido.
public class PanelCasillaMensual : PanelEmergente
{
    // Estado elegido (null si no se pulsó ninguno); Quitar: se pulsó "Quitar"; PideIncidencia: abrir o ver la incidencia
    public string? Estado { get; private set; }
    public bool Quitar { get; private set; }
    public bool PideIncidencia { get; private set; }
    public bool PideFotos { get; private set; }
    public bool CambioObservacion { get; private set; }
    public string? Observacion { get; private set; }

    public PanelCasillaMensual(string titulo, string? estadoActual, string? observacion, int fotos, string? incidencia)
    {
        var pila = Rejilla();
        AnadirAncho(pila, Titulo(titulo));

        // Desde el móvil llegan saltos "\n"; el cuadro de texto de Windows necesita "\r\n"
        string inicial = observacion?.ReplaceLineEndings("\r\n") ?? "";
        var txtObservacion = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = MantenimientoServicio.LargoObservacion,
            Size = new Size(AnchoDoble, 80),
            Margin = new Padding(0, 0, 0, 10),
            PlaceholderText = "Observaciones (opcional)",
            Text = inicial,
            BackColor = observacion != null ? Tema.AcentoSuave : Color.White
        };
        AnadirAncho(pila, txtObservacion);
        // Se queda con lo escrito al cerrar el panel, salvo con Esc
        FormClosing += (s, e) =>
        {
            if (!Cancelado && txtObservacion.Text != inicial) CambioObservacion = true;
            Observacion = txtObservacion.Text;
        };

        foreach (string estado in MantenimientoServicio.Estados)
        {
            var (fondo, colorTexto) = Tema.ColorEstadoCasilla(estado);
            bool elegido = estado == estadoActual;
            string texto = $"{(elegido ? "● " : "")}{(estado == EstadoCasilla.NoCorrecto ? "✗" : "✓")}   {MantenimientoServicio.NombreEstado(estado)}";
            var boton = BotonGrande(texto, fondo, colorTexto, elegido);
            string elegida = estado;
            boton.Click += (s, e) => { Estado = elegida; Close(); };
            pila.Controls.Add(boton);
        }

        var quitar = Tema.BotonSecundario("Quitar", AnchoDoble);
        quitar.Height = 44;
        quitar.Margin = new Padding(0, 4, 0, 0);
        quitar.Enabled = estadoActual != null;
        quitar.Click += (s, e) => { Quitar = true; Close(); };
        AnadirAncho(pila, quitar);

        var guardar = Tema.BotonSecundario("Guardar observación", AnchoDoble);
        guardar.Height = 44;
        guardar.Margin = new Padding(0, 4, 0, 0);
        guardar.Click += (s, e) => Close();
        AnadirAncho(pila, guardar);

        // Como la observación, solo en una casilla marcada
        var btnFotos = Tema.BotonSecundario(fotos == 0 ? "Añadir fotos" : $"Fotos ({fotos})", AnchoDoble);
        btnFotos.Height = 44;
        btnFotos.Margin = new Padding(0, 4, 0, 0);
        btnFotos.Enabled = estadoActual != null;
        btnFotos.Click += (s, e) => { PideFotos = true; Close(); };
        AnadirAncho(pila, btnFotos);

        if (incidencia != null)
        {
            var btnIncidencia = Tema.BotonSecundario(incidencia, AnchoDoble);
            btnIncidencia.Height = 44;
            btnIncidencia.Margin = new Padding(0, 10, 0, 0);
            btnIncidencia.ForeColor = Tema.Error;
            btnIncidencia.Click += (s, e) => { PideIncidencia = true; Close(); };
            AnadirAncho(pila, btnIncidencia);
        }

        Controls.Add(pila);
    }
}
