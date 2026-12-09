-- Varios capítulos de la norma en un registro (09/12/2026): "1.1 Política; 2.3 Análisis APPCC".
-- Se ensancha la columna; lo que ya hay no cambia. Se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\capitulo_norma_varios.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts capitulo_norma_varios

IF COL_LENGTH('NO_CONFORMIDAD', 'capitulo_norma') < 2000
    ALTER TABLE NO_CONFORMIDAD ALTER COLUMN capitulo_norma NVARCHAR(1000) NULL;
