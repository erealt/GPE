-- Los avisos de las acciones de calidad ya no van por correo (van por la app y la web).
-- Quita la tabla NC_ACCION_AVISO y la columna CALIDAD_LISTA.email. USUARIO.email y AVISO_RESUMEN se quedan:
-- son los de las devoluciones. Se puede ejecutar más de una vez.
IF OBJECT_ID('NC_ACCION_AVISO') IS NOT NULL
    DROP TABLE NC_ACCION_AVISO;

IF COL_LENGTH('CALIDAD_LISTA', 'email') IS NOT NULL
    ALTER TABLE CALIDAD_LISTA DROP COLUMN email;

-- Los resúmenes diarios de acciones ya enviados no sirven para nada
DELETE FROM AVISO_RESUMEN WHERE tipo = 'ACCIONES_NC';

SELECT 'NC_ACCION_AVISO' AS tabla, CASE WHEN OBJECT_ID('NC_ACCION_AVISO') IS NULL THEN 'quitada' ELSE 'sigue' END AS estado
UNION ALL
SELECT 'CALIDAD_LISTA.email', CASE WHEN COL_LENGTH('CALIDAD_LISTA', 'email') IS NULL THEN 'quitada' ELSE 'sigue' END;
