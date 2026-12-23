-- Tareas de los mecánicos (23/12/2026): las ponen desde el escritorio quienes tengan el permiso "Tareas mecánicos",
-- el mecánico las marca hechas en el móvil (/tareas) y en el escritorio se revisan y se dan por hechas.
-- Se puede ejecutar más de una vez. No lleva USE: la base se elige con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\tareas_mecanicos.sql

IF NOT EXISTS (SELECT 1 FROM ROL WHERE nombre = N'Mecánico')
    INSERT INTO ROL (nombre) VALUES (N'Mecánico');
IF NOT EXISTS (SELECT 1 FROM ROL WHERE nombre = N'Tareas mecánicos')
    INSERT INTO ROL (nombre) VALUES (N'Tareas mecánicos');
GO

-- admin tiene todos los permisos; a los demás se les pone en la pantalla Usuarios
INSERT INTO USUARIO_ROL (usuario_id, rol_id, fabrica_id)
SELECT u.id, r.id, f.id
FROM USUARIO u
JOIN ROL r ON r.nombre = N'Tareas mecánicos'
CROSS JOIN (SELECT MIN(id) AS id FROM FABRICA) f
WHERE u.usuario = N'admin'
  AND NOT EXISTS (SELECT 1 FROM USUARIO_ROL ur WHERE ur.usuario_id = u.id AND ur.rol_id = r.id);
GO

-- Pendiente: hecha_en NULL. Por revisar: con hecha_en y sin revisada_en. Hecha: con revisada_en.
IF OBJECT_ID('MEC_TAREA') IS NULL
CREATE TABLE MEC_TAREA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    tarea NVARCHAR(200) NOT NULL,
    descripcion NVARCHAR(2000) NULL,
    maquina NVARCHAR(100) NULL,
    fecha_limite DATE NULL,
    creada_por INT NOT NULL,
    creada_en DATETIME2 NOT NULL CONSTRAINT DF_mec_tarea_creada DEFAULT SYSDATETIME(),
    hecha_por NVARCHAR(100) NULL,               -- el mecánico: lo escribe al marcarla (entran con un usuario común)
    hecha_en DATETIME2 NULL,
    comentario NVARCHAR(1000) NULL,             -- del mecánico
    revisada_por INT NULL,
    revisada_en DATETIME2 NULL,
    motivo_devolucion NVARCHAR(1000) NULL,      -- si al revisarla no estaba bien hecha y vuelve a pendiente
    version ROWVERSION NOT NULL,
    CONSTRAINT CK_mec_tarea_hecha CHECK (hecha_en IS NULL AND hecha_por IS NULL OR hecha_en IS NOT NULL AND hecha_por IS NOT NULL),
    CONSTRAINT CK_mec_tarea_revisada CHECK (revisada_en IS NULL OR hecha_en IS NOT NULL),
    CONSTRAINT FK_mec_tarea_creada FOREIGN KEY (creada_por) REFERENCES USUARIO(id),
    CONSTRAINT FK_mec_tarea_revisada FOREIGN KEY (revisada_por) REFERENCES USUARIO(id)
);
GO

-- Historial: igual que los de la rutina
CREATE OR ALTER TRIGGER TR_MEC_TAREA_HISTORIAL ON MEC_TAREA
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
    SELECT NULL, @usuario, 'MEC_TAREA', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.id, d.tarea, d.descripcion, d.maquina, d.fecha_limite, d.hecha_por, d.hecha_en, d.comentario,
                          d.revisada_por, d.revisada_en, d.motivo_devolucion
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.id, i.tarea, i.descripcion, i.maquina, i.fecha_limite, i.hecha_por, i.hecha_en, i.comentario,
                          i.revisada_por, i.revisada_en, i.motivo_devolucion
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END
GO
