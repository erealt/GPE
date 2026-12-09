using System.Globalization;
using System.Security.Cryptography;
using GPE.Datos;

namespace GPE.Logica;

// Correo a los proveedores cuyos certificados caducan (lo lanza GPE.Avisos con --certificados).
// Se escribe cuando falta un mes (30 días) para que caduque y después cada semana mientras la fecha del certificado no cambie.
// Cuando calidad pone la fecha nueva en la ficha del proveedor, dejan de salir solos.
// Cada correo lleva un código en el asunto ([CERT-4F7K2Q]) para saber, cuando conteste, de quién y de qué certificado es.
public static class CertificadoAvisoServicio
{
    public const int DiasEntreAvisos = 7;

    private static readonly CertificadoAvisoRepositorio repositorio = new();
    private static readonly CultureInfo Es = new("es-ES");

    // Sin la I, la O, el 0 y el 1: no se confunden si alguien lo copia a mano
    private const string Letras = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public record Resultado(int Enviados, List<string> SinCorreo, List<string> Fallos);

    // ¿Toca escribir hoy por este certificado? ultimoAviso: el último enviado con la fecha de caducidad actual
    public static bool Toca(DateTime hoy, DateTime caduca, DateTime? ultimoAviso)
    {
        if ((caduca.Date - hoy.Date).Days > ProveedorServicio.DiasAvisoCertificado) return false;
        if (ultimoAviso is not DateTime ultimo) return true;
        return (hoy.Date - ultimo.Date).Days >= DiasEntreAvisos;
    }

    // Envía lo que toque hoy. Con pruebaA, es una prueba: salen unos pocos correos solo a esa dirección, con
    // [PRUEBA] en el asunto, sin mirar si el proveedor tiene correo y sin apuntar nada (no cuentan para los plazos).
    public static Resultado Enviar(string? pruebaA = null, int maximoPrueba = 3)
    {
        if (!AvisoServicio.Configurado(out string remitente, out _))
            throw new InvalidOperationException("Falta configurar GPE_SMTP_USUARIO y GPE_SMTP_CLAVE.");

        DateTime hoy = DateTime.Today;
        var candidatos = repositorio.ObtenerHasta(hoy.AddDays(ProveedorServicio.DiasAvisoCertificado));
        var sinCorreo = new List<string>();
        var fallos = new List<string>();

        List<CertificadoParaAvisar> aEnviar;
        if (pruebaA != null)
        {
            // Uno que caduca pronto y el resto de los ya caducados más recientes
            aEnviar = candidatos.Where(c => c.Caduca.Date >= hoy).Take(1)
                .Concat(candidatos.Where(c => c.Caduca.Date < hoy).OrderByDescending(c => c.Caduca))
                .Take(maximoPrueba).ToList();
        }
        else
        {
            aEnviar = new();
            foreach (var c in candidatos.Where(c => Toca(hoy, c.Caduca, c.UltimoAviso)))
            {
                if (string.IsNullOrWhiteSpace(c.Email))
                    sinCorreo.Add($"{c.Numero} {c.Proveedor}: {c.Certificado}");
                else
                    aEnviar.Add(c);
            }
        }
        if (aEnviar.Count == 0) return new Resultado(0, sinCorreo, fallos);

        int enviados = 0;
        using var cliente = AvisoServicio.Conectar();
        foreach (var c in aEnviar)
        {
            string destinatario = pruebaA ?? c.Email!.Trim();
            int? avisoId = null;
            string codigo = "";
            try
            {
                // Un código nuevo; si ya existiera (casi imposible), se prueba con otro
                for (int intento = 0; intento < 5 && codigo == ""; intento++)
                {
                    string probado = NuevoCodigo();
                    if (pruebaA != null) { codigo = probado; break; }
                    avisoId = repositorio.Apuntar(c.CertificadoId, probado, c.Caduca, destinatario);
                    if (avisoId != null) codigo = probado;
                }
                if (codigo == "") throw new InvalidOperationException("No se pudo crear un código para el aviso.");

                var (asunto, cuerpo) = Redactar(c, codigo, hoy);
                if (pruebaA != null)
                {
                    asunto = "[PRUEBA] " + asunto;
                    cuerpo = $"PRUEBA: este correo iría a {(string.IsNullOrWhiteSpace(c.Email) ? "(el proveedor aún no tiene correo en GPE)" : c.Email)}." +
                             $"{Environment.NewLine}{Environment.NewLine}{cuerpo}";
                }
                cliente.Send(AvisoServicio.Mensaje(remitente, destinatario, asunto, cuerpo, "Eurochoc · Calidad"));
                enviados++;
            }
            catch (Exception ex)
            {
                if (avisoId is int id)
                    try { repositorio.Quitar(id); } catch (Exception) { /* queda apuntado: se reintentará en una semana */ }
                fallos.Add($"{c.Numero} {c.Proveedor} ({c.Certificado}): {AvisoServicio.DescribirError(ex)}");
            }
        }
        cliente.Disconnect(true);
        return new Resultado(enviados, sinCorreo, fallos);
    }

    private static string NuevoCodigo() =>
        "CERT-" + string.Concat(Enumerable.Range(0, 6).Select(_ => Letras[RandomNumberGenerator.GetInt32(Letras.Length)]));

    public static (string Asunto, string Cuerpo) Redactar(CertificadoParaAvisar c, string codigo, DateTime hoy)
    {
        string fecha = c.Caduca.ToString("dd/MM/yyyy", Es);
        bool caducado = c.Caduca.Date < hoy.Date;
        int dias = (c.Caduca.Date - hoy.Date).Days;

        string asunto = caducado
            ? $"Certificado {c.Certificado} caducado - Eurochoc [{codigo}]"
            : $"Certificado {c.Certificado} próximo a caducar - Eurochoc [{codigo}]";

        string situacion = caducado ? $"caducó el {fecha}"
            : dias == 0 ? $"caduca hoy, {fecha}"
            : $"caduca el {fecha}";

        string cuerpo = $"""
            Buenos días.

            Según nuestros registros, el certificado {c.Certificado} de {c.Proveedor} {situacion}.

            Les rogamos que nos envíen el certificado actualizado respondiendo a este correo y adjuntando el documento en PDF.
            Por favor, no cambien el asunto del correo: nos ayuda a saber a qué certificado corresponde.

            Si ya lo habían renovado y nos lo enviaron, o si ya no dispone de este certificado, indíquenoslo en la respuesta.

            Muchas gracias.
            Departamento de Calidad
            Eurochoc

            Referencia: {codigo}
            """;
        return (asunto, cuerpo);
    }
}
