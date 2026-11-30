-- Varios MC / PCC / BPM y varios subgrupos de la causa raíz en un registro (30/11/2026): se guardan en la misma
-- columna separados por "; ", así que se ensanchan. Lo que ya hay no cambia.
-- Se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\nc_varias_opciones.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts nc_varias_opciones

IF COL_LENGTH('NO_CONFORMIDAD', 'mc_pcc_bpm') < 2000
    ALTER TABLE NO_CONFORMIDAD ALTER COLUMN mc_pcc_bpm NVARCHAR(1000) NULL;

IF COL_LENGTH('NO_CONFORMIDAD', 'causa_raiz_subgrupo') < 2000
    ALTER TABLE NO_CONFORMIDAD ALTER COLUMN causa_raiz_subgrupo NVARCHAR(1000) NULL;
