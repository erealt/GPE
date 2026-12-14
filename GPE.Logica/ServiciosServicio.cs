using GPE.Datos;

namespace GPE.Logica;

// Empresas de servicios, productos de limpieza y transportes (hoja SERVICIOS del Excel CP-RG05)
public class ServiciosServicio
{
    private readonly ServiciosRepositorio repositorio = new();

    public List<EmpresaServicio> Empresas() => repositorio.Empresas();
    public List<ProductoLimpieza> Productos() => repositorio.Productos();
    public List<Transporte> Transportes() => repositorio.Transportes();
    public List<RevisionProveedores> Revisiones() => repositorio.Revisiones();

    public bool Guardar(EmpresaServicio x) => repositorio.Guardar(x);
    public bool Guardar(ProductoLimpieza x) => repositorio.Guardar(x);
    public bool Guardar(Transporte x) => repositorio.Guardar(x);
    public bool Guardar(RevisionProveedores x) => repositorio.Guardar(x);

    public const string Supervision = "Supervisión";
    public const string Acompanamiento = "Acompañamiento";

    // Sale de las cuatro preguntas, como en el esquema del Excel. Si no accede a planta no hay estado.
    public static string? Estado(EmpresaServicio x)
    {
        if (x.AccedePlanta != true) return null;
        if (x.Compromete == true || x.Quimicos == true) return Acompanamiento;
        return x.Habitual switch { true => Supervision, false => Acompanamiento, null => null };
    }

    // Suma de las tres notas con la primera tabla de la hoja LISTA: 1-3 A, 4-6 B, 7-9 C.
    // Si falta una nota o la suma no llega a 1, sin evaluación (el Excel da #N/A).
    public static string? Evaluacion(byte? a, byte? b, byte? c) => (a + b + c) switch
    {
        >= 7 => "C",
        >= 4 => "B",
        >= 1 => "A",
        _ => null
    };
}
