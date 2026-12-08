-- Seis prioridades en las acciones (08/12/2026): Muy alta, Alta, Media-alta, Media-baja, Baja y Muy baja.
-- De las que ya hay, Media (una semana) pasa a Media-alta; Alta y Baja tienen el mismo plazo y no cambian.
-- Las fechas no se tocan. Va después de acciones_nc_avisos.sql. Se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\acciones_seis_prioridades.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts acciones_seis_prioridades

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID('CK_nc_accion_prioridad') IS NOT NULL
    ALTER TABLE NC_ACCION DROP CONSTRAINT CK_nc_accion_prioridad;

ALTER TABLE NC_ACCION ALTER COLUMN prioridad NVARCHAR(20) NULL;

-- El historial exige un usuario: el cambio queda a nombre del 1
EXEC sp_set_session_context @key = N'usuario_id', @value = 1;
UPDATE NC_ACCION SET prioridad = N'Media-alta' WHERE prioridad = N'Media';
EXEC sp_set_session_context @key = N'usuario_id', @value = NULL;

ALTER TABLE NC_ACCION ADD CONSTRAINT CK_nc_accion_prioridad CHECK (prioridad IN
    (N'Muy alta', N'Alta', N'Media-alta', N'Media-baja', N'Baja', N'Muy baja'));

COMMIT;
GO
