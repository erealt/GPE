using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Un certificado que caduca pronto (o ya ha caducado), con su proveedor y el último correo que se le envió por esta fecha
public record CertificadoParaAvisar(
    int CertificadoId,
    int ProveedorId,
    int? Numero,
    string Proveedor,
    string? Email,
    string Certificado,
    DateTime Caduca,
    DateTime? UltimoAviso);

// Correos de aviso de certificados enviados a los proveedores (tabla PROVEEDOR_CERTIFICADO_AVISO)
public class CertificadoAvisoRepositorio
{
    // Certificados de proveedores activos que caducan hasta esa fecha, con la fecha del último aviso enviado por su
    // fecha de caducidad actual (si se pone una fecha nueva, los avisos anteriores ya no cuentan)
    public List<CertificadoParaAvisar> ObtenerHasta(DateTime hasta)
    {
        const string sql = @"
            SELECT c.id, c.proveedor_id, p.numero, p.nombre, p.email, c.nombre, c.caduca,
                   (SELECT MAX(a.enviado_en) FROM PROVEEDOR_CERTIFICADO_AVISO a
                    WHERE a.certificado_id = c.id AND a.caduca = c.caduca)
            FROM PROVEEDOR_CERTIFICADO c
            JOIN PROVEEDOR p ON p.id = c.proveedor_id
            WHERE p.baja = 0 AND c.caduca <= @hasta
            ORDER BY c.caduca, p.nombre, c.nombre;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.Add("@hasta", System.Data.SqlDbType.Date).Value = hasta.Date;
        using var lector = comando.ExecuteReader();
        var certificados = new List<CertificadoParaAvisar>();
        while (lector.Read())
            certificados.Add(new CertificadoParaAvisar(
                CertificadoId: lector.GetInt32(0),
                ProveedorId: lector.GetInt32(1),
                Numero: lector.IsDBNull(2) ? null : lector.GetInt32(2),
                Proveedor: lector.GetString(3),
                Email: lector.IsDBNull(4) ? null : lector.GetString(4),
                Certificado: lector.GetString(5),
                Caduca: lector.GetDateTime(6),
                UltimoAviso: lector.IsDBNull(7) ? null : lector.GetDateTime(7)));
        return certificados;
    }

    // Apunta el aviso antes de enviarlo (si se enviara primero y fallara el apunte, se repetiría cada día).
    // null si el código ya existe: quien llama prueba con otro.
    public int? Apuntar(int certificadoId, string codigo, DateTime caduca, string destinatario)
    {
        const string sql = @"
            INSERT INTO PROVEEDOR_CERTIFICADO_AVISO (certificado_id, codigo, caduca, destinatario)
            VALUES (@certificado, @codigo, @caduca, @destinatario);
            SELECT CAST(SCOPE_IDENTITY() AS INT);";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@certificado", certificadoId);
        comando.Parameters.AddWithValue("@codigo", codigo);
        comando.Parameters.Add("@caduca", System.Data.SqlDbType.Date).Value = caduca.Date;
        comando.Parameters.AddWithValue("@destinatario", destinatario);
        try
        {
            return (int)comando.ExecuteScalar();
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return null;
        }
    }

    // El envío ha fallado: se quita el apunte para que se vuelva a intentar en la siguiente vuelta
    public void Quitar(int avisoId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("DELETE FROM PROVEEDOR_CERTIFICADO_AVISO WHERE id = @id;", conexion);
        comando.Parameters.AddWithValue("@id", avisoId);
        comando.ExecuteNonQuery();
    }
}
