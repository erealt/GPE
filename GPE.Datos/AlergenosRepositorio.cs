using Microsoft.Data.SqlClient;

namespace GPE.Datos;

// Alérgenos de una materia prima tal como están escritos en la ficha del producto de un proveedor
public record AlergenosMateria(string Codigo, string? Alergenos, string? Posibles);

// Datos de GPE para el simulador de alérgenos: las fichas de proveedor y los alérgenos de cada línea (ALERGENO_LINEA)
public class AlergenosRepositorio
{
    public List<AlergenosMateria> MateriasPrimas()
    {
        const string sql = @"
            SELECT LTRIM(RTRIM(codigo)), alergenos, posibles_alergenos
            FROM PROVEEDOR_PRODUCTO
            WHERE baja = 0 AND codigo IS NOT NULL;";

        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand(sql, conexion);
        using var lector = comando.ExecuteReader();

        var materias = new List<AlergenosMateria>();
        while (lector.Read())
            materias.Add(new AlergenosMateria(lector.GetString(0),
                lector.IsDBNull(1) ? null : lector.GetString(1),
                lector.IsDBNull(2) ? null : lector.GetString(2)));
        return materias;
    }

    public ILookup<int, string> DeLineas()
    {
        using var conexion = Conexion.Abrir();
        using var comando = new SqlCommand("SELECT seccion, alergeno FROM ALERGENO_LINEA;", conexion);
        using var lector = comando.ExecuteReader();

        var filas = new List<(int Linea, string Alergeno)>();
        while (lector.Read())
            filas.Add((lector.GetInt32(0), lector.GetString(1)));
        return filas.ToLookup(f => f.Linea, f => f.Alergeno);
    }

    // Sustituye todos los alérgenos de la línea por los marcados
    public void GuardarLinea(int linea, IReadOnlyCollection<string> alergenos)
    {
        using var conexion = Conexion.Abrir();
        using var transaccion = conexion.BeginTransaction();

        using (var borrar = new SqlCommand("DELETE FROM ALERGENO_LINEA WHERE seccion = @linea;", conexion, transaccion))
        {
            borrar.Parameters.AddWithValue("@linea", linea);
            borrar.ExecuteNonQuery();
        }

        foreach (string alergeno in alergenos)
        {
            using var alta = new SqlCommand(
                "INSERT INTO ALERGENO_LINEA (seccion, alergeno) VALUES (@linea, @alergeno);", conexion, transaccion);
            alta.Parameters.AddWithValue("@linea", linea);
            alta.Parameters.AddWithValue("@alergeno", alergeno);
            alta.ExecuteNonQuery();
        }

        transaccion.Commit();
    }
}
