-- Informes del laboratorio (PDF) importados en Análisis

IF OBJECT_ID('ANALISIS_INFORME') IS NULL
    CREATE TABLE ANALISIS_INFORME (
        id INT IDENTITY(1,1) PRIMARY KEY,
        numero_ensayo NVARCHAR(30) NOT NULL,          
        nombre_archivo NVARCHAR(260) NOT NULL,
        tamano_bytes INT NOT NULL,
        contenido VARBINARY(MAX) NOT NULL,
        usuario_id INT NOT NULL,
        subido_en DATETIME2 NOT NULL CONSTRAINT DF_analisis_informe_subido DEFAULT SYSDATETIME(),
        CONSTRAINT FK_analisis_informe_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id)
    );
GO

IF COL_LENGTH('ANALISIS', 'informe_id') IS NULL
    ALTER TABLE ANALISIS ADD informe_id INT NULL
        CONSTRAINT FK_analisis_informe REFERENCES ANALISIS_INFORME(id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_analisis_informe')
    CREATE INDEX IX_analisis_informe ON ANALISIS (informe_id);
GO

-- Historial: como los demás, sin el contenido del PDF
CREATE OR ALTER TRIGGER TR_ANALISIS_INFORME_HISTORIAL ON ANALISIS_INFORME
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
    SELECT NULL, @usuario, 'ANALISIS_INFORME', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.id, d.numero_ensayo, d.nombre_archivo, d.tamano_bytes, d.usuario_id, d.subido_en
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.id, i.numero_ensayo, i.nombre_archivo, i.tamano_bytes, i.usuario_id, i.subido_en
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END
GO
