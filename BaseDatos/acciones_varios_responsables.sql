-- Varios responsables en una acción (02/12/2026): se guardan en NC_ACCION.responsable separados por ", "
-- (como los operarios causantes), así que se ensancha. Lo que ya hay no cambia.
-- El aviso de acción asignada pasa a apuntarse por persona: a cada responsable se le avisa una vez.
-- Se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\acciones_varios_responsables.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts acciones_varios_responsables

IF COL_LENGTH('NC_ACCION', 'responsable') < 2000
    ALTER TABLE NC_ACCION ALTER COLUMN responsable NVARCHAR(1000) NULL;
GO

-- NC_ACCION_AVISO: la clave pasa de (accion_id) a (accion_id, responsable)
IF NOT EXISTS (
    SELECT 1 FROM sys.key_constraints k
    JOIN sys.index_columns ic ON ic.object_id = k.parent_object_id AND ic.index_id = k.unique_index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE k.parent_object_id = OBJECT_ID('NC_ACCION_AVISO') AND k.type = 'PK' AND c.name = 'responsable')
BEGIN
    DECLARE @clave SYSNAME = (SELECT name FROM sys.key_constraints
                              WHERE parent_object_id = OBJECT_ID('NC_ACCION_AVISO') AND type = 'PK');
    IF @clave IS NOT NULL
        EXEC (N'ALTER TABLE NC_ACCION_AVISO DROP CONSTRAINT ' + @clave);
    ALTER TABLE NC_ACCION_AVISO ADD CONSTRAINT PK_nc_accion_aviso PRIMARY KEY (accion_id, responsable);
END;
GO
