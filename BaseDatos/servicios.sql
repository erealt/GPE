USE GPE;
GO

-- Hoja SERVICIOS del Excel CP-RG05: empresas de servicios, productos de limpieza y transportes.
-- El estado de un servicio y la evaluación no se guardan: se calculan en la aplicación.
-- Los datos del Excel se cargan solo si la tabla está vacía, así que se puede ejecutar más de una vez.
-- Con sqlcmd, usar -I -f 65001 (por las tildes).
IF OBJECT_ID('SERVICIO') IS NULL
CREATE TABLE SERVICIO (
    id INT IDENTITY PRIMARY KEY,
    proveedor NVARCHAR(200) NOT NULL,
    funcion NVARCHAR(300) NULL,
    accede_planta BIT NULL,        -- pregunta 1
    compromete BIT NULL,           -- pregunta 2
    quimicos BIT NULL,             -- pregunta 3
    habitual BIT NULL,             -- pregunta 4
    incidencias NVARCHAR(500) NULL,
    revision DATE NULL,
    baja BIT NOT NULL DEFAULT 0,
    version ROWVERSION
);

IF OBJECT_ID('PRODUCTO_LIMPIEZA') IS NULL
CREATE TABLE PRODUCTO_LIMPIEZA (
    id INT IDENTITY PRIMARY KEY,
    proveedor NVARCHAR(200) NULL,
    producto NVARCHAR(200) NOT NULL,
    ficha_tecnica SMALLINT NULL,   -- año
    ficha_seguridad NVARCHAR(50) NULL,
    impacto TINYINT NULL,
    estatus TINYINT NULL,
    incidencias TINYINT NULL,
    revision DATE NULL,
    baja BIT NOT NULL DEFAULT 0,
    version ROWVERSION
);

IF OBJECT_ID('TRANSPORTE') IS NULL
CREATE TABLE TRANSPORTE (
    id INT IDENTITY PRIMARY KEY,
    agencia NVARCHAR(200) NOT NULL,
    estatus TINYINT NULL,
    impacto TINYINT NULL,
    reclamaciones TINYINT NULL,
    medidas NVARCHAR(500) NULL,
    revision DATE NULL,
    baja BIT NOT NULL DEFAULT 0,
    version ROWVERSION
);
GO

CREATE OR ALTER TRIGGER TR_SERVICIO_HISTORIAL ON SERVICIO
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
    SELECT NULL, @usuario, 'SERVICIO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE JSON_MODIFY((SELECT d.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES), '$.version', NULL) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE JSON_MODIFY((SELECT i.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES), '$.version', NULL) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END;
GO

CREATE OR ALTER TRIGGER TR_PRODUCTO_LIMPIEZA_HISTORIAL ON PRODUCTO_LIMPIEZA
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
    SELECT NULL, @usuario, 'PRODUCTO_LIMPIEZA', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE JSON_MODIFY((SELECT d.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES), '$.version', NULL) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE JSON_MODIFY((SELECT i.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES), '$.version', NULL) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END;
GO

CREATE OR ALTER TRIGGER TR_TRANSPORTE_HISTORIAL ON TRANSPORTE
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
    SELECT NULL, @usuario, 'TRANSPORTE', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE JSON_MODIFY((SELECT d.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES), '$.version', NULL) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE JSON_MODIFY((SELECT i.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES), '$.version', NULL) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END;
GO

IF NOT EXISTS (SELECT 1 FROM SERVICIO)
BEGIN
    DECLARE @usuario INT = (SELECT TOP 1 id FROM USUARIO ORDER BY id);
    EXEC sp_set_session_context @key = N'usuario_id', @value = @usuario;   -- lo pide el trigger de historial
    INSERT INTO SERVICIO (proveedor, funcion, accede_planta, compromete, quimicos, habitual, incidencias, revision)
    VALUES
    (N'DELVER', N'Mantenimiento LINEA 3', 1, 1, 1, 1, N'NO', '20250524'),
    (N'DESINFECCIONES MANCHA', N'Tratamiento DDD', 1, 0, 0, 1, N'NO', '20250524'),
    (N'ECOACTRINS', N'Recogida de residuos', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'ELECTRICIDAD CLEMENTE', N'Instalaciones electricas', 1, 0, 0, 1, N'NO', '20250524'),
    (N'FRACOR', N'Mantenimiento de maquinaria', 1, 1, 1, 1, N'NO', '20250524'),
    (N'FRATERNIDAD', N'Prevención de riesgos laborales', 1, 0, 0, 1, N'NO', '20250524'),
    (N'INSTALACIONES RIBERIA', N'Mantenimiento de los sistemas de refrigeración', 1, 0, 0, 1, N'NO', '20250524'),
    (N'JUAN FITO', N'Tratamiento de agua de los depósitos contra incendios. Insectocaptores', 1, 0, 1, 1, N'NO', '20250524'),
    (N'PROEXTIN', N'Mantenimiento de extintores y sistema de alarma', 1, 0, 0, 1, N'NO', '20250524'),
    (N'TRADE CONTRACT', N'Mantenimiento de equipos', 1, 1, 1, 1, N'NO', '20250524'),
    (N'TRANSPORTES CARRERAS', N'Transporte producto terminado', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'TRANSPORTES GLS', N'Transporte producto terminado', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'TRANSPORTES INTEGRA2', N'Transporte producto terminado', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'TRANSPORTES REDUR', N'Transporte producto terminado', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'TRANSPORTES SIMON', N'Transporte producto terminado', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'TRANSPORTES ONTIME', N'Transporte producto terminado', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'TRANSPORTES TIPSA', N'Transporte producto terminado', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'LABORATORIO- ENCARNACION SORIA', N'Toma de muestras de superficies', 1, 1, 1, 1, N'NO', '20250524'),
    (N'BAÑÓN', N'Suministros de limpieza', 0, NULL, NULL, NULL, N'NO', '20250524'),
    (N'CUARTERO', N'Suministros de limpieza', 0, NULL, NULL, NULL, N'NO', '20250524');
END;
GO

IF NOT EXISTS (SELECT 1 FROM PRODUCTO_LIMPIEZA)
BEGIN
    DECLARE @usuario INT = (SELECT TOP 1 id FROM USUARIO ORDER BY id);
    EXEC sp_set_session_context @key = N'usuario_id', @value = @usuario;   -- lo pide el trigger de historial
    INSERT INTO PRODUCTO_LIMPIEZA (proveedor, producto, ficha_tecnica, ficha_seguridad, impacto, estatus, incidencias, revision)
    VALUES
    (N'BAÑON/CUARTERO', N'HIGIDEX', 2021, N'OK', 3, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'CLOROGEL', 2021, N'OK', 3, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'PROMI 1200', 2022, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'PONSLIMS', 2022, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'ECOLAB NODSAN', 2023, N'OK', 3, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'ECOLAB AQUANTA', 2023, N'OK', 3, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'ECOLAB HOROLITH', 2015, N'OK', 3, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'AURORA GOTAS', 2017, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'HICRUX', 2022, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'BACTOL PLUS', 2022, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'DERMASEP', 2024, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'G3 DESINCRUSTANTE', 2024, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'LEJIA', 2023, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'BACTERY KOL', 2022, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'CDI VALLES', 2022, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'WURTH DESATASCADOR', 2024, N'OK', 1, 1, 0, '20250524'),
    (N'BAÑON/CUARTERO', N'GEL SANITARIO QUERAY', 2024, N'OK', 1, 1, 0, '20250524');
END;
GO

IF NOT EXISTS (SELECT 1 FROM TRANSPORTE)
BEGIN
    DECLARE @usuario INT = (SELECT TOP 1 id FROM USUARIO ORDER BY id);
    EXEC sp_set_session_context @key = N'usuario_id', @value = @usuario;   -- lo pide el trigger de historial
    INSERT INTO TRANSPORTE (agencia, estatus, impacto, reclamaciones, medidas, revision)
    VALUES
    (N'CARRERAS', 1, 3, 1, N'Registro de temperatura mensual', '20250524'),
    (N'GLS', 3, 1, 1, NULL, '20250524'),
    (N'INTEGRA 2', 3, 1, 1, N'Registro de temperatura mensual', '20250524'),
    (N'ONTIME', 3, 1, 1, NULL, '20250524'),
    (N'POLLO ROCK', 3, 1, 1, NULL, '20250524'),
    (N'REDUR', 3, 1, 1, NULL, '20250524'),
    (N'SIMON', 3, 2, 1, NULL, '20250524'),
    (N'TIPSA', 3, 1, 1, NULL, '20250524');
END;
GO