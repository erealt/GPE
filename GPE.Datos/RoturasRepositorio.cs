using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Registro de roturas de frágiles (tabla FRAG_ROTURA)
public class RoturasRepositorio
{
    // Las de [desde, hasta), de la más nueva a la más antigua
    public List<RoturaFragil> Listar(DateTime desde, DateTime hasta)
    {
        var roturas = new List<RoturaFragil>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(@"
            SELECT id, fecha, placas_b, placas_a, moldes, tipo FROM FRAG_ROTURA
            WHERE fecha >= @desde AND fecha < @hasta
            ORDER BY fecha DESC, id DESC;", conexion);
        comando.Parameters.AddWithValue("@desde", desde.Date);
        comando.Parameters.AddWithValue("@hasta", hasta.Date);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            roturas.Add(new RoturaFragil(lector.GetInt32(0), lector.GetDateTime(1),
                lector.IsDBNull(2) ? null : lector.GetInt32(2), lector.IsDBNull(3) ? null : lector.GetInt32(3),
                lector.IsDBNull(4) ? null : lector.GetInt32(4), lector.IsDBNull(5) ? null : lector.GetString(5)));
        return roturas;
    }

    // Los tipos ya apuntados, para proponerlos al escribir
    public List<string> Tipos()
    {
        var tipos = new List<string>();
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(
            "SELECT DISTINCT tipo FROM FRAG_ROTURA WHERE tipo IS NOT NULL ORDER BY tipo;", conexion);
        using var lector = comando.ExecuteReader();
        while (lector.Read())
            tipos.Add(lector.GetString(0));
        return tipos;
    }

    // Id 0 = nueva. false si la que se cambia ya no existe.
    public bool Guardar(RoturaFragil rotura, int usuarioId)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(rotura.Id == 0
            ? @"INSERT INTO FRAG_ROTURA (fecha, placas_b, placas_a, moldes, tipo, creado_por)
                VALUES (@fecha, @placasB, @placasA, @moldes, @tipo, @usuario);"
            : @"UPDATE FRAG_ROTURA SET fecha = @fecha, placas_b = @placasB, placas_a = @placasA, moldes = @moldes,
                    tipo = @tipo, creado_por = @usuario, creado_en = SYSDATETIME()
                WHERE id = @id;", conexion);
        comando.Parameters.AddWithValue("@id", rotura.Id);
        comando.Parameters.AddWithValue("@fecha", rotura.Fecha.Date);
        comando.Parameters.AddWithValue("@placasB", (object?)rotura.PlacasB ?? DBNull.Value);
        comando.Parameters.AddWithValue("@placasA", (object?)rotura.PlacasA ?? DBNull.Value);
        comando.Parameters.AddWithValue("@moldes", (object?)rotura.Moldes ?? DBNull.Value);
        comando.Parameters.AddWithValue("@tipo", (object?)rotura.Tipo ?? DBNull.Value);
        comando.Parameters.AddWithValue("@usuario", usuarioId);
        return comando.ExecuteNonQuery() > 0;
    }

    public void Borrar(int id)
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("DELETE FROM FRAG_ROTURA WHERE id = @id;", conexion);
        comando.Parameters.AddWithValue("@id", id);
        comando.ExecuteNonQuery();
    }
}
