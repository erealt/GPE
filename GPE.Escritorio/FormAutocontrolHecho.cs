using GPE.Datos;
using GPE.Logica;

namespace GPE.Escritorio;

// Un autocontrol rellenado, para consultarlo: arriba quién lo hizo, las casillas bajo su apartado y su título,
// los productos o momentos en columnas y lo que está mal en rojo. Solo se mira.
public class FormAutocontrolHecho : Form
{
    private enum Ver { Todo, Nok }

    private static readonly Color VerdeFondo = Color.FromArgb(226, 244, 231);
    private static readonly Color Verde = Color.FromArgb(28, 120, 62);

    private readonly DataGridView grid = new();
    private readonly List<(DataGridViewRow Fila, DataGridViewRow? Apartado, DataGridViewRow Grupo, int Nok, int Falta)> casillas = [];

    public FormAutocontrolHecho(AutoMaquina maquina, AutoHecho hecho, AutoParte parte)
    {
        var servicio = new AutocontrolServicio();
        Text = $"{maquina.Nombre} · {hecho.Fecha:dd/MM/yyyy} · {hecho.Turno}";
        Size = new Size(1200, 850);
        StartPosition = FormStartPosition.CenterParent;
        Componentes.AjustarAPantalla(this);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(30, 20, 30, 20)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(CrearCabecera(maquina, hecho, parte), 0, 0);
        layout.Controls.Add(ConfigurarGrid(servicio, maquina, parte, hecho.Fecha), 0, 2);
        layout.Controls.Add(CrearFiltro(), 0, 1);
        layout.Controls.Add(CrearPie(maquina, parte), 0, 3);

        var btnCerrar = Tema.BotonSecundario("Cerrar", 130);
        btnCerrar.DialogResult = DialogResult.Cancel;
        CancelButton = btnCerrar;
        layout.Controls.Add(Componentes.Acciones(btnCerrar), 0, 4);
        Controls.Add(layout);

        Shown += (s, e) => grid.ClearSelection();
    }

    private static Control CrearCabecera(AutoMaquina maquina, AutoHecho hecho, AutoParte parte)
    {
        var cabecera = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 0, 0, 10)
        };
        cabecera.Controls.Add(new Label
        {
            Text = maquina.Nombre, AutoSize = true, Font = Tema.FuenteTituloVentana, ForeColor = Tema.Texto
        });
        cabecera.Controls.Add(new Label
        {
            Text = $"{hecho.Fecha:dddd d 'de' MMMM 'de' yyyy} · Turno de {hecho.Turno.ToLower()} · {maquina.Registro}",
            AutoSize = true, ForeColor = Tema.Suave, Margin = new Padding(4, 0, 0, 10)
        });

        // Una tarjeta por cada nombre que pide la hoja (y el producto, si las columnas son momentos)
        var datos = maquina.Nombres.Select((n, i) => (n, parte.Nombres[i])).ToList();
        if (!string.IsNullOrEmpty(parte.Producto)) datos.Add(("Producto / lote", parte.Producto));
        var tarjetas = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(1120, 0), Margin = new Padding(0) };
        foreach (var (etiqueta, valor) in datos)
        {
            var tarjeta = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Color.White,
                Padding = new Padding(12, 8, 18, 8), Margin = new Padding(0, 0, 10, 6), MinimumSize = new Size(180, 0)
            };
            tarjeta.Controls.Add(new Label
            {
                Text = etiqueta, AutoSize = true, ForeColor = Tema.Suave, Font = Tema.FuentePequena, Margin = new Padding(0)
            });
            tarjeta.Controls.Add(new Label
            {
                Text = string.IsNullOrEmpty(valor) ? "Sin apuntar" : valor, AutoSize = true,
                Font = Tema.FuenteOpcionElegida, ForeColor = string.IsNullOrEmpty(valor) ? Tema.Suave : Tema.Texto,
                Margin = new Padding(0, 2, 0, 0)
            });
            tarjetas.Controls.Add(tarjeta);
        }
        cabecera.Controls.Add(tarjetas);
        return cabecera;
    }

    // "Todo" y "En NOK", con cuántas hay en NOK
    private Control CrearFiltro()
    {
        var fila = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        int nok = casillas.Sum(c => c.Nok);
        foreach (var (ver, texto) in new[]
                 {
                     (Ver.Todo, "Todo"),
                     (Ver.Nok, nok == 0 ? "✓ Nada en NOK" : $"✗ En NOK ({nok})")
                 })
        {
            var boton = new RadioButton
            {
                Text = texto, Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter, Size = new Size(200, 40),
                Margin = new Padding(0, 0, 6, 0), Cursor = Cursors.Hand, Checked = ver == Ver.Todo,
                Enabled = ver == Ver.Todo || nok > 0
            };
            boton.CheckedChanged += (s, e) =>
            {
                ModuloRutinaCalidad.PintarPestana(boton);
                if (boton.Checked) Filtrar(ver);
            };
            ModuloRutinaCalidad.PintarPestana(boton);
            fila.Controls.Add(boton);
        }
        return fila;
    }

    private void Filtrar(Ver ver)
    {
        grid.CurrentCell = null;   // no se puede ocultar la fila en la que se está
        foreach (var c in casillas)
            c.Fila.Visible = ver == Ver.Todo || c.Nok > 0;
        // Los títulos solo salen si les queda alguna casilla debajo
        foreach (var titulo in casillas.GroupBy(c => c.Grupo))
            titulo.Key.Visible = titulo.Any(c => c.Fila.Visible);
        foreach (var titulo in casillas.Where(c => c.Apartado != null).GroupBy(c => c.Apartado!))
            titulo.Key.Visible = titulo.Any(c => c.Fila.Visible);
    }

    private Control ConfigurarGrid(AutocontrolServicio servicio, AutoMaquina maquina, AutoParte parte, DateTime fecha)
    {
        var lotes = servicio.Lotes(parte.Id);
        var puntos = servicio.Puntos(maquina.Id, parte.Id);
        var detectores = servicio.Detectores();

        // Las columnas: "una vez por turno" primero; luego los momentos fijos o los productos que se apuntaron
        var columnas = new List<(string Titulo, AutoLote? Lote, bool UnaVez)>();
        var unaVez = lotes.FirstOrDefault(l => l.Producto == AutocontrolServicio.UnaVezPorTurno);
        if (unaVez != null || puntos.Any(p => p.UnaVez))
            columnas.Add((AutocontrolServicio.UnaVezPorTurno, unaVez, true));
        if (maquina.Columnas.Length > 0)
            columnas.AddRange(maquina.Columnas.Select(c => (c, lotes.FirstOrDefault(l => l.Producto == c), false)));
        // Los demás que tenga: productos, o momentos que la plantilla ya no tiene
        foreach (var lote in lotes.Where(l => l != unaVez && columnas.All(c => c.Lote?.Id != l.Id)).ToList())
            columnas.Add(($"{lote.Producto} {lote.Lote}".Trim(), lote, false));

        Componentes.EstiloTabla(grid, altoFila: 34);
        Componentes.CabeceraGris(grid);
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("casilla", "QUÉ SE COMPRUEBA");
        foreach (var (titulo, _, _) in columnas)
            grid.Columns.Add($"l{grid.Columns.Count}", titulo.ToUpper());
        for (int i = 0; i < grid.Columns.Count; i++)
        {
            grid.Columns[i].FillWeight = i == 0 ? 260 : 100;
            grid.Columns[i].MinimumWidth = 150;
            grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            if (i == 0) continue;
            grid.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns[i].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        DataGridViewRow Titulo(string texto, Color fondo, Color color, Font fuente)
        {
            var fila = grid.Rows[grid.Rows.Add(texto)];
            fila.DefaultCellStyle.BackColor = fila.DefaultCellStyle.SelectionBackColor = fondo;
            fila.DefaultCellStyle.ForeColor = fila.DefaultCellStyle.SelectionForeColor = color;
            fila.DefaultCellStyle.Font = fuente;
            return fila;
        }

        var valores = columnas.Select(c => c.Lote == null ? new() : servicio.Resultados(c.Lote.Id)).ToList();
        DataGridViewRow? apartado = null, grupo = null;
        int numero = 0;
        string? nombreGrupo = null;
        foreach (var punto in puntos)
        {
            if (maquina.Apartados.Length > 1 && punto.Apartado != numero)
            {
                numero = punto.Apartado;
                apartado = Titulo(maquina.Apartados[Math.Clamp(numero - 1, 0, maquina.Apartados.Length - 1)].ToUpper(),
                    Tema.Lila, Color.White, Tema.FuenteOpcionElegida);
                nombreGrupo = null;
            }
            if (punto.Grupo != nombreGrupo)
            {
                nombreGrupo = punto.Grupo;
                grupo = Titulo(nombreGrupo, Tema.AcentoSuave, Tema.Acento, Tema.FuenteOpcionElegida);
            }

            var fila = grid.Rows[grid.Rows.Add(punto.Nombre)];
            fila.Cells[0].Style.Padding = new Padding(16, 0, 0, 0);
            int nok = 0;
            bool marcada = false, toca = false;
            for (int i = 0; i < columnas.Count; i++)
            {
                // Las de una vez por turno solo van en su columna; las demás, en el resto
                bool suya = columnas[i].UnaVez == punto.UnaVez;
                var celda = fila.Cells[i + 1];
                // Una columna fija en la que esta casilla no se rellena: en gris, como en la hoja
                int posicion = columnas[i].UnaVez ? 0 : Array.IndexOf(maquina.Columnas, columnas[i].Titulo) + 1;
                if (suya && posicion > 0 && !punto.SaleEn(posicion) && !valores[i].ContainsKey(punto.Id))
                {
                    celda.Style.BackColor = Tema.FondoNoRevisa;
                    continue;
                }
                toca |= suya;
                if (!valores[i].TryGetValue(punto.Id, out string? valor))
                {
                    if (suya) Pintar(celda, "—", Color.White, Tema.Suave);
                    continue;
                }
                marcada = true;
                if (valor == "NOK") nok++;
                switch (punto.Tipo)
                {
                    case "OK" when valor == "OK": Pintar(celda, "✓ OK", VerdeFondo, Verde); break;
                    case "OK" when valor == "NOK": Pintar(celda, "✗ NOK", Tema.FondoError, Tema.Error); break;
                    case "SN":
                        bool avisa = valor == punto.AvisoSi;
                        Pintar(celda, valor == "SI" ? "Sí" : "No",
                            avisa ? Tema.AvisoFondo : Color.White, avisa ? Tema.Aviso : Tema.Texto);
                        // La del detector de metales es un enlace a lo que se apuntó en él ese día
                        if (avisa && AutocontrolServicio.DetectorDe(maquina, punto, detectores) is { } detector)
                        {
                            celda.Value = $"{celda.Value} · Ver detector ›";
                            celda.Style.Font = new Font(Tema.Fuente, FontStyle.Underline);
                            celda.Tag = (detector, columnas[i].Lote!.Id);
                        }
                        break;
                    case "TR" or "TR3" when valor.Split('|') is [var teorico, var real]:
                        celda.Value = $"Teórico {teorico}  ·  Real {real}";
                        break;
                    default: celda.Value = valor; break;
                }
            }
            casillas.Add((fila, apartado, grupo!, nok, toca && !marcada ? 1 : 0));
        }

        (Detector Detector, int Lote)? DetectorEn(int columna, int fila) =>
            columna >= 0 && fila >= 0 ? grid[columna, fila].Tag as (Detector, int)? : null;
        grid.CellMouseEnter += (s, e) => grid.Cursor = DetectorEn(e.ColumnIndex, e.RowIndex) != null ? Cursors.Hand : Cursors.Default;
        grid.CellClick += (s, e) =>
        {
            if (DetectorEn(e.ColumnIndex, e.RowIndex) is { } d) VerDetector(fecha, d.Detector, d.Lote);
        };
        return grid;
    }

    private void VerDetector(DateTime fecha, Detector detector, int lote)
    {
        using var ventana = new Form
        {
            Text = $"Detector de metales · {detector.Nombre} · {fecha:dd/MM/yyyy}", Size = new Size(1150, 340),
            StartPosition = FormStartPosition.CenterParent, BackColor = Tema.Fondo, Font = Tema.Fuente, KeyPreview = true
        };
        Componentes.AjustarAPantalla(ventana);
        ventana.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) ventana.Close(); };
        var panel = new PanelDetectorMetales(fecha, detector.Id, lote);
        ventana.Controls.Add(panel);
        // El alto, según las verificaciones que salgan (sin pasarse de la pantalla), y otra vez centrada
        ventana.Shown += (s, e) =>
        {
            int antes = ventana.Height;
            int maximo = Screen.FromControl(ventana).WorkingArea.Height - (ventana.Height - ventana.ClientSize.Height) - 40;
            ventana.ClientSize = new Size(ventana.ClientSize.Width, Math.Min(panel.AltoNecesario, maximo));
            ventana.Top = Math.Max(Screen.FromControl(ventana).WorkingArea.Top, ventana.Top - (ventana.Height - antes) / 2);
        };
        ventana.ShowDialog(this);
    }

    private static void Pintar(DataGridViewCell celda, string texto, Color fondo, Color color)
    {
        celda.Value = texto;
        celda.Style.BackColor = celda.Style.SelectionBackColor = fondo;
        celda.Style.ForeColor = celda.Style.SelectionForeColor = color;
    }

    // Las incidencias y, si la hoja la tiene, la revisión tras los mecánicos
    private static Control CrearPie(AutoMaquina maquina, AutoParte parte)
    {
        var lineas = new List<string>
        {
            string.IsNullOrWhiteSpace(parte.Incidencias) ? "Sin incidencias apuntadas." : $"Incidencias: {parte.Incidencias}"
        };
        if (maquina.Mecanicos)
        {
            (string, bool?)[] mecanico =
            [
                ("Protegido", parte.MecProtegido), ("Químicos", parte.MecQuimicos), ("Herramientas", parte.MecHerramientas),
                ("Piezas", parte.MecPiezas), ("Limpieza", parte.MecLimpieza)
            ];
            if (mecanico.Any(m => m.Item2 != null) || parte.MecPeriodo != null || parte.MecVerifica != null)
                lineas.Add($"Mecánicos ({parte.MecPeriodo ?? "sin periodo"}): "
                    + string.Join(", ", mecanico.Select(m => $"{m.Item1} {(m.Item2 == null ? "—" : m.Item2.Value ? "OK" : "NOK")}"))
                    + $". Verifica: {parte.MecVerifica ?? "—"}");
        }
        bool hayIncidencias = !string.IsNullOrWhiteSpace(parte.Incidencias);
        // El ancho máximo hace que los textos largos pasen de línea
        return new Label
        {
            Text = string.Join("\n", lineas), AutoSize = true, MaximumSize = new Size(1100, 0), Padding = new Padding(12, 8, 12, 8),
            BackColor = hayIncidencias ? Tema.AvisoFondo : Color.White, ForeColor = Tema.Texto,
            Margin = new Padding(0, 10, 0, 10)
        };
    }
}
