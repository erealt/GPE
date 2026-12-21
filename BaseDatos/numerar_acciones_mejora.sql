-- Las acciones de mejora pasan a numerarse en su propia serie (1, 2, 3...), 21/12/2026. Pone número, por
-- fecha, a las que ya existen sin él. Se puede ejecutar más de una vez. No lleva USE: en SSMS, elegir antes
-- la base GPE.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\numerar_acciones_mejora.sql

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;

-- El historial necesita saber quién hace el cambio
DECLARE @usuario INT = (SELECT id FROM USUARIO WHERE usuario = N'admin');
EXEC sp_set_session_context @key = N'usuario_id', @value = @usuario;

BEGIN TRANSACTION;

DECLARE @ultimo INT = (
    SELECT ISNULL(MAX(TRY_CAST(numero AS INT)), 0)
    FROM NO_CONFORMIDAD WITH (UPDLOCK, HOLDLOCK)
    WHERE tipo_registro = 'MEJORA');

WITH sin_numero AS (
    SELECT numero, ROW_NUMBER() OVER (ORDER BY fecha_detectado, id) AS orden
    FROM NO_CONFORMIDAD
    WHERE tipo_registro = 'MEJORA' AND numero IS NULL
)
UPDATE sin_numero SET numero = CAST(@ultimo + orden AS NVARCHAR(30));

COMMIT;

SELECT COUNT(*) AS mejoras, COUNT(numero) AS con_numero FROM NO_CONFORMIDAD WHERE tipo_registro = 'MEJORA';
