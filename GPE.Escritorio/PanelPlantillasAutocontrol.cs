using GPE.Datos;
using GPE.Logica;
using System.Data.Common;

namespace GPE.Escritorio;

// Pestaña "Plantillas": qué pide cada autocontrol. Crear, copiar, editar y quitar.
public class PanelPlantillasAutocontrol : UserControl
{
    private readonly AutocontrolServicio servicio = new();
    private readonly DataGridView grid = new();

    public PanelPlantillasAutocontrol()
    {
        Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label
        {
            Text = "Lo que se rellena en cada máquina desde la tablet. Doble clic en uno para cambiar lo que pide.",
            AutoSize = true, ForeColor = Tema.Suave, Margin = new Padding(3, 0, 0, 15)
        }, 0, 0);

        var botones = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 12) };
        botones.Controls.Add(Boton(Tema.BotonPrincipal("+ Nuevo", 130, Tema.Acento), () => Abrir(null, copia: false)));
        botones.Controls.Add(Boton(Tema.BotonSecundario("Editar", 120), () => ConElegido(m => Abrir(m, copia: false))));
        botones.Controls.Add(Boton(Tema.BotonSecundario("Copiar", 120), () => ConElegido(m => Abrir(m, copia: true))));
        botones.Controls.Add(Boton(Tema.BotonSecundario("Quitar", 120), () => ConElegido(Quitar)));
        layout.Controls.Add(botones, 0, 1);

        Componentes.EstiloTabla(grid, altoFila: 44);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.DefaultCellStyle.SelectionBackColor = Tema.AcentoSuave;
        grid.Columns.Add("nombre", "AUTOCONTROL");
        grid.Columns.Add("registro", "REGISTRO");
        grid.Columns.Add("columnas", "CÓMO SE RELLENA");
        grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ConElegido(m => Abrir(m, copia: false)); };
        layout.Controls.Add(grid, 0, 2);

        Controls.Add(layout);
        Load += (s, e) => Cargar();
        VisibleChanged += (s, e) => { if (Visible && Created) Cargar(); };
    }

    private static Button Boton(Button boton, Action accion)
    {
        boton.Margin = new Padding(0, 0, 10, 0);
        boton.Click += (s, e) => accion();
        return boton;
    }

    private void Cargar()
    {
        try
        {
            var maquinas = servicio.Maquinas();
            grid.Rows.Clear();
            foreach (var m in maquinas)
            {
                int i = grid.Rows.Add(m.Nombre, m.Registro,
                    m.Columnas.Length == 0 ? "Por producto y lote" : "Columnas fijas: " + string.Join(" · ", m.Columnas));
                grid.Rows[i].Tag = m;
            }
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se han podido leer los autocontroles.", ex);
        }
    }

    private void ConElegido(Action<AutoMaquina> accion)
    {
        if (grid.CurrentRow?.Tag is AutoMaquina m)
            accion(m);
    }

    // maquina null = uno nuevo; copia = uno nuevo con lo mismo que ese
    private void Abrir(AutoMaquina? maquina, bool copia)
    {
        try
        {
            // Un autocontrol nuevo empieza por decir cómo se rellena; los que ya existen lo llevan puesto
            bool? porColumnas = null;
            if (maquina == null)
            {
                using var elegir = new FormComoSeRellena();
                if (elegir.ShowDialog(FindForm()) != DialogResult.OK) return;
                porColumnas = elegir.PorColumnas;
            }
            var puntos = maquina == null ? new List<AutoPunto>() : servicio.Puntos(maquina.Id);
            var editada = maquina ?? new AutoMaquina(0, "", "RG.CTR.PRO.02", [], ["Nombre"], [], null, true);
            if (copia)
            {
                editada = editada with { Id = 0, Nombre = editada.Nombre + " (copia)" };
                // Con ids negativos son casillas nuevas, y se sigue sabiendo cuál se compara con cuál
                puntos = puntos.Select(p => p with { Id = -p.Id, ComparaCon = -p.ComparaCon }).ToList();
            }
            using var ventana = new FormAutocontrol(editada, puntos, porColumnas);
            if (ventana.ShowDialog(FindForm()) == DialogResult.OK)
                Cargar();
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se ha podido abrir el autocontrol.", ex);
        }
    }

    private void Quitar(AutoMaquina maquina)
    {
        if (!Mensajes.Confirmar(this, "Quitar autocontrol",
                $"¿Quitar \"{maquina.Nombre}\" de las tablets? Lo que ya se haya rellenado se guarda.", aviso: true))
            return;
        try
        {
            servicio.Retirar(maquina.Id);
            Cargar();
        }
        catch (ReglaNegocioException ex)
        {
            Mensajes.Aviso(this, "No se ha podido quitar", ex.Message);
        }
        catch (DbException ex)
        {
            Mensajes.ErrorBaseDatos(this, "No se ha podido quitar el autocontrol.", ex);
        }
    }
}
