-- Lote del registro (30/11/2026): texto libre, en la parte de Registro, al lado de cliente y proveedor.
-- Se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\nc_lote.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts nc_lote

IF COL_LENGTH('NO_CONFORMIDAD', 'lote') IS NULL
    ALTER TABLE NO_CONFORMIDAD ADD lote NVARCHAR(100) NULL;
