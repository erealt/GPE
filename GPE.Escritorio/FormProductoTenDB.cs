using System.Data.Common;
using GPE.Datos;
using GPE.Logica;

namespace GPE.Escritorio;

// Ficha de un producto de TenDB que no está en ningún proveedor: solo se consulta
public class FormProductoTenDB : Form
{
    public FormProductoTenDB(ProductoTerminadoTenDB producto, string origen)
    {
        Text = $"Producto {producto.Codigo} - {producto.Descripcion}";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(900, 550);
        Componentes.AjustarAPantalla(this, 0.75);
        BackColor = Tema.Fondo;
        Font = Tema.Fuente;
        KeyPreview = true;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        var (scroll, pila) = Componentes.Pagina();
        pila.Controls.Add(Componentes.Cabecera("PRODUCTOS", producto.Descripcion, origen));

        var tarjeta = Componentes.Tarjeta("Datos del producto", "Vienen de TenDB y se cambian allí.");
        var rejilla = Componentes.Rejilla(4);
        foreach (var (etiqueta, valor) in new[]
        {
            ("Código", producto.Codigo),
            ("Familia", producto.Familia),
            ("Alta", producto.FechaAlta == null ? CamposProveedor.SinNota : Componentes.Fecha(producto.FechaAlta)),
            ("Origen", origen)
        })
            rejilla.Controls.Add(CamposProveedor.DatoTexto(etiqueta, new Label { Text = valor }));
        tarjeta.Controls.Add(rejilla);
        pila.Controls.Add(tarjeta);
        pila.Controls.Add(TarjetaAnalisis(producto));

        var btnCerrar = Tema.BotonSecundario("Cerrar", 140);
        btnCerrar.Click += (s, e) => Close();
        pila.Controls.Add(Componentes.Acciones(btnCerrar));

        Controls.Add(scroll);
    }

    private static Control TarjetaAnalisis(ProductoTerminadoTenDB producto)
    {
        List<Analisis> analisis;
        try
        {
            analisis = new AnalisisServicio().ObtenerDeProductoPropio(producto.Codigo, producto.Descripcion);
        }
        catch (DbException ex)
        {
            return Componentes.Tarjeta("Análisis de Eurochoc", "No se pudieron leer sus análisis: " + ex.Message);
        }
        return analisis.Count > 0
            ? FormProductoProveedor.TarjetaAnalisis(analisis)
            : Componentes.Tarjeta("Análisis de Eurochoc", "Todavía no tiene análisis. Se apuntan en Análisis.");
    }
}
