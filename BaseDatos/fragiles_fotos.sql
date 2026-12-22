-- Fotos de una casilla del control de frágiles (CP-RG02), esté correcta o incorrecta.
-- Van unidas a la casilla (fila y mes), como la observación. Se ejecuta después de fragiles_cp_rg02.sql,
-- y se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\fragiles_fotos.sql

IF OBJECT_ID('FRAG_FOTO') IS NULL
BEGIN
    CREATE TABLE FRAG_FOTO (
        id INT IDENTITY(1,1) PRIMARY KEY,
        resultado_id INT NOT NULL,
        nombre_archivo NVARCHAR(260) NOT NULL,
        tamano_bytes INT NOT NULL,
        contenido VARBINARY(MAX) NOT NULL,
        usuario_id INT NOT NULL,
        subido_en DATETIME2 NOT NULL CONSTRAINT DF_frag_foto_subido DEFAULT SYSDATETIME(),
        CONSTRAINT FK_frag_foto_resultado FOREIGN KEY (resultado_id) REFERENCES FRAG_RESULTADO(id),
        CONSTRAINT FK_frag_foto_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id)
    );
    CREATE INDEX IX_frag_foto_resultado ON FRAG_FOTO (resultado_id);
END;
GO

-- Historial: como los demás, sin el contenido de la foto
CREATE OR ALTER TRIGGER TR_FRAG_FOTO_HISTORIAL ON FRAG_FOTO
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
    SELECT NULL, @usuario, 'FRAG_FOTO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.id, d.resultado_id, d.nombre_archivo, d.tamano_bytes, d.usuario_id, d.subido_en
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.id, i.resultado_id, i.nombre_archivo, i.tamano_bytes, i.usuario_id, i.subido_en
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END
GO
