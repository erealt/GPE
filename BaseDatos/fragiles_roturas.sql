-- "Registro de roturas" de la pantalla de frágiles: placas B., placas A., moldes rotos y tipo de molde, por día.
-- Se ejecuta después de fragiles_cp_rg02.sql, y se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\fragiles_roturas.sql

IF OBJECT_ID('FRAG_ROTURA') IS NULL
CREATE TABLE FRAG_ROTURA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    fecha DATE NOT NULL,
    placas_b INT NULL,
    placas_a INT NULL,
    moldes INT NULL,
    tipo NVARCHAR(100) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_frag_rotura_creado DEFAULT SYSDATETIME(),
    CONSTRAINT CK_frag_rotura_algo CHECK (placas_b IS NOT NULL OR placas_a IS NOT NULL OR moldes IS NOT NULL),
    CONSTRAINT FK_frag_rotura_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);
GO

-- Historial: igual que los de la rutina
CREATE OR ALTER TRIGGER TR_FRAG_ROTURA_HISTORIAL ON FRAG_ROTURA
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted) RETURN;

    DECLARE @usuario INT = CAST(SESSION_CONTEXT(N'usuario_id') AS INT);
    IF @usuario IS NULL
        THROW 50001, 'No se ha indicado el usuario que realiza el cambio (sp_set_session_context).', 1;

    INSERT INTO HISTORIAL_CAMBIOS
        (devolucion_id, usuario_id, tabla_afectada, registro_id, accion, valores_anteriores, valores_nuevos, transaccion_id)
    SELECT NULL, @usuario, 'FRAG_ROTURA', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END
GO
