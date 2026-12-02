-- Varios grupos de la causa raíz en un registro (02/12/2026): "Personas; Equipos", con los subgrupos de
-- cada uno en causa_raiz_subgrupo. Se ensancha la columna (los cinco grupos juntos no caben en 30).
-- Lo que ya hay no cambia. Se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\causa_raiz_varias.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts causa_raiz_varias

IF COL_LENGTH('NO_CONFORMIDAD', 'causa_raiz') < 400
    ALTER TABLE NO_CONFORMIDAD ALTER COLUMN causa_raiz NVARCHAR(200) NULL;
