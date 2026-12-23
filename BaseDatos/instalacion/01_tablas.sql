-- GPE: todas las tablas, índices y triggers de la base de datos

SET NOCOUNT ON;
GO

/* ============================================================
   1) Base: usuarios, devoluciones y su historial
   ============================================================ */

CREATE TABLE FABRICA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL UNIQUE
);
 
-- LOTE aún no se usa: hoy DEVOLUCION_PRODUCTO.lote es texto libre.
CREATE TABLE ROL (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(50) NOT NULL UNIQUE
);
 
CREATE TABLE USUARIO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL,
    email NVARCHAR(150) NOT NULL UNIQUE,
    -- Para entrar en el programa de escritorio y en la web de los trabajadores. Pueden quedar vacíos: quien no
    -- los tenga no entra (por ejemplo, quien solo usa la web del DeCA). La clave va cifrada (PBKDF2).
    usuario NVARCHAR(50) NULL,
    clave NVARCHAR(200) NULL,
    activo BIT NOT NULL CONSTRAINT DF_usuario_activo DEFAULT 1
);
 
CREATE TABLE CLIENTE (
    id INT IDENTITY(1,1) PRIMARY KEY,
    codigo NVARCHAR(20) NOT NULL CONSTRAINT UQ_cliente_codigo UNIQUE,
    nombre NVARCHAR(100) NOT NULL
);
 
CREATE TABLE PRODUCTO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    codigo NVARCHAR(30) NOT NULL UNIQUE,
    nombre NVARCHAR(100) NOT NULL,
    formato NVARCHAR(50) NULL   -- presentación, p. ej. "Caja 12 × 500 g"
);
 
CREATE TABLE USUARIO_ROL (
    usuario_id INT NOT NULL,
    rol_id INT NOT NULL,
    fabrica_id INT NOT NULL,
    CONSTRAINT PK_usuario_rol PRIMARY KEY (usuario_id, rol_id, fabrica_id),
    CONSTRAINT FK_usuario_rol_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id),
    CONSTRAINT FK_usuario_rol_rol     FOREIGN KEY (rol_id)     REFERENCES ROL(id),
    CONSTRAINT FK_usuario_rol_fabrica FOREIGN KEY (fabrica_id) REFERENCES FABRICA(id)
);
 
-- Pantallas que un usuario no ve aunque sus roles se las den
CREATE TABLE USUARIO_PANTALLA_OCULTA (
    usuario_id INT NOT NULL,
    pantalla NVARCHAR(50) NOT NULL,
    CONSTRAINT PK_usuario_pantalla PRIMARY KEY (usuario_id, pantalla),
    CONSTRAINT FK_usuario_pantalla_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id) ON DELETE CASCADE
);

CREATE TABLE LOTE (
    id INT IDENTITY(1,1) PRIMARY KEY,
    producto_id INT NOT NULL,
    fabrica_id INT NOT NULL,
    codigo NVARCHAR(20) NOT NULL,
    caducidad DATE NOT NULL,
    CONSTRAINT FK_lote_producto FOREIGN KEY (producto_id) REFERENCES PRODUCTO(id),
    CONSTRAINT FK_lote_fabrica  FOREIGN KEY (fabrica_id)  REFERENCES FABRICA(id),
    CONSTRAINT UQ_lote_producto_codigo UNIQUE (producto_id, codigo)
);
 
-- Devoluciones
 
-- Estados del proceso; "fase" (1-6) alimenta la barra de progreso
CREATE TABLE ESTADO_DEVOLUCION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(60) NOT NULL UNIQUE,
    fase INT NOT NULL UNIQUE,
    rol_responsable_id INT NULL,
    CONSTRAINT FK_estado_rol FOREIGN KEY (rol_responsable_id) REFERENCES ROL(id)
);
 
-- Cabecera de la devolución
CREATE TABLE DEVOLUCION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    -- DEV-2026-001...; desde la 1000 lleva todas las cifras para no repetir números.
    numero AS ('DEV-' + CAST(YEAR(fecha_solicitud) AS NVARCHAR(4)) + '-'
               + CASE WHEN id < 1000 THEN RIGHT('000' + CAST(id AS NVARCHAR(10)), 3)
                      ELSE CAST(id AS NVARCHAR(10)) END) PERSISTED
               CONSTRAINT UQ_devolucion_numero UNIQUE,
    fabrica_id INT NOT NULL,
    cliente_id INT NOT NULL,
    estado_id INT NOT NULL,
    motivo NVARCHAR(50) NOT NULL,
    observaciones NVARCHAR(MAX) NULL,
    fecha_solicitud DATE NOT NULL,
    fecha_recogida DATE NULL,                    -- fecha de recogida prevista
    fecha_llegada DATE NULL,
    -- Revisión del almacén
    revisada_por NVARCHAR(100) NULL,             -- quién revisó la mercancía (puede no ser usuario de GPE)
    agencia NVARCHAR(100) NULL,                  -- agencia que trajo la mercancía
    observaciones_revision NVARCHAR(MAX) NULL,   -- observaciones generales del almacén
    motivo_reapertura NVARCHAR(500) NULL,        -- motivo de la última vez que se volvió a un paso anterior
    -- Abono y cierre (se rellenan juntos al registrar el abono)
    resultado_abono NVARCHAR(10) NULL,           -- TOTAL, PARCIAL o NINGUNO
    numero_abono NVARCHAR(30) NULL,              -- nº del abono / factura rectificativa
    fecha_abono DATE NULL,
    importe_abono DECIMAL(10,2) NULL,
    observaciones_abono NVARCHAR(MAX) NULL,
    fecha_cierre DATE NULL,
    CONSTRAINT CK_devolucion_resultado_abono CHECK (resultado_abono IN ('TOTAL', 'PARCIAL', 'NINGUNO')),
    CONSTRAINT CK_devolucion_importe_abono CHECK (importe_abono >= 0),
    CONSTRAINT FK_devolucion_fabrica FOREIGN KEY (fabrica_id) REFERENCES FABRICA(id),
    CONSTRAINT FK_devolucion_cliente FOREIGN KEY (cliente_id) REFERENCES CLIENTE(id),
    CONSTRAINT FK_devolucion_estado  FOREIGN KEY (estado_id)  REFERENCES ESTADO_DEVOLUCION(id)
);
 
-- Productos que el cliente dijo que iba a devolver (opcional; el lote es texto libre)
CREATE TABLE DEVOLUCION_PRODUCTO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    devolucion_id INT NOT NULL,
    producto_id INT NOT NULL,
    lote NVARCHAR(30) NULL,
    cantidad_esperada INT NOT NULL CHECK (cantidad_esperada > 0),
    CONSTRAINT FK_devprod_devolucion FOREIGN KEY (devolucion_id)
        REFERENCES DEVOLUCION(id) ON DELETE CASCADE,
    CONSTRAINT FK_devprod_producto FOREIGN KEY (producto_id) REFERENCES PRODUCTO(id)
);

-- Revisión del almacén. Si parte de un producto está bien y parte no, van en dos líneas.
CREATE TABLE REVISION_LINEA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    devolucion_id INT NOT NULL,
    producto_id INT NOT NULL,
    lote NVARCHAR(30) NULL,
    caducidad DATE NULL,
    cantidad INT NOT NULL CONSTRAINT CK_revlinea_cantidad CHECK (cantidad > 0),
    apto BIT NOT NULL,   -- 1 = está bien para servir
    CONSTRAINT FK_revlinea_devolucion FOREIGN KEY (devolucion_id)
        REFERENCES DEVOLUCION(id) ON DELETE CASCADE,
    CONSTRAINT FK_revlinea_producto FOREIGN KEY (producto_id) REFERENCES PRODUCTO(id)
);

CREATE INDEX IX_revlinea_devolucion ON REVISION_LINEA (devolucion_id);
GO

-- Transportistas que pueden hacer las recogidas
CREATE TABLE TRANSPORTISTA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL UNIQUE,
    telefono NVARCHAR(30) NULL,
    activo BIT NOT NULL CONSTRAINT DF_transportista_activo DEFAULT 1
);
 
-- Recogida acordada para una devolución
CREATE TABLE RECOGIDA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    devolucion_id INT NOT NULL,
    transportista_id INT NOT NULL,
    fecha_recogida DATE NOT NULL,                -- fecha de recogida prevista
    direccion NVARCHAR(200) NOT NULL,
    telefono_contacto NVARCHAR(30) NULL,
    observaciones NVARCHAR(MAX) NULL,
    -- Cuándo se registró el transportista (se rellena sola al crear la recogida)
    creada_en DATETIME2 NOT NULL CONSTRAINT DF_recogida_creada DEFAULT SYSDATETIME(),
    CONSTRAINT FK_recogida_devolucion FOREIGN KEY (devolucion_id)
        REFERENCES DEVOLUCION(id) ON DELETE CASCADE,
    CONSTRAINT FK_recogida_transportista FOREIGN KEY (transportista_id)
        REFERENCES TRANSPORTISTA(id)
);

-- Archivos de una devolución: recibo de la agencia, fotos de la revisión y documento del abono
CREATE TABLE ADJUNTO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    devolucion_id INT NOT NULL,
    tipo NVARCHAR(10) NOT NULL,
    nombre_archivo NVARCHAR(260) NOT NULL,
    tamano_bytes INT NOT NULL,
    contenido VARBINARY(MAX) NOT NULL,
    usuario_id INT NOT NULL,
    subido_en DATETIME2 NOT NULL CONSTRAINT DF_adjunto_subido DEFAULT SYSDATETIME(),
    CONSTRAINT CK_adjunto_tipo CHECK (tipo IN ('FOTO', 'ABONO', 'RECIBO')),
    CONSTRAINT FK_adjunto_devolucion FOREIGN KEY (devolucion_id)
        REFERENCES DEVOLUCION(id) ON DELETE CASCADE,
    CONSTRAINT FK_adjunto_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id)
);

CREATE INDEX IX_adjunto_devolucion ON ADJUNTO (devolucion_id, tipo);
GO

-- Avisos pendientes: se apuntan con el cambio y se envían después; si el correo falla, se reintenta.
CREATE TABLE AVISO_CORREO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    devolucion_id INT NOT NULL,
    tipo NVARCHAR(30) NOT NULL,
    destinatario NVARCHAR(150) NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_aviso_creado DEFAULT SYSDATETIME(),
    enviado_en DATETIME2 NULL,
    intentos INT NOT NULL CONSTRAINT DF_aviso_intentos DEFAULT 0,
    ultimo_error NVARCHAR(1000) NULL,
    bloqueado_hasta DATETIME2 NULL,   -- mientras un ordenador lo está enviando
    CONSTRAINT CK_aviso_tipo CHECK (tipo IN ('NUEVA_DEVOLUCION', 'RECOGIDA_SOLICITADA', 'REVISION_FINALIZADA', 'ABONO_REGISTRADO')),
    CONSTRAINT FK_aviso_devolucion FOREIGN KEY (devolucion_id)
        REFERENCES DEVOLUCION(id) ON DELETE CASCADE
);

CREATE INDEX IX_aviso_pendiente ON AVISO_CORREO (enviado_en, id);

-- Resúmenes ya enviados, para no repetirlos si la tarea se ejecuta dos veces el mismo día
CREATE TABLE AVISO_RESUMEN (
    fecha DATE NOT NULL,
    tipo NVARCHAR(30) NOT NULL,
    destinatario NVARCHAR(150) NOT NULL,
    enviado_en DATETIME2 NOT NULL CONSTRAINT DF_resumen_enviado DEFAULT SYSDATETIME(),
    CONSTRAINT PK_aviso_resumen PRIMARY KEY (fecha, tipo, destinatario)
);
GO

-- Historial de cambios

-- Quién modificó qué y cuándo. Lo rellenan los triggers de abajo.
CREATE TABLE HISTORIAL_CAMBIOS (
    id INT IDENTITY(1,1) PRIMARY KEY,

    devolucion_id INT NULL,
    usuario_id INT NOT NULL,

    tabla_afectada NVARCHAR(100) NOT NULL,
    registro_id INT NOT NULL,
    accion NVARCHAR(20) NOT NULL,

    -- Los cambios de un mismo "Guardar" comparten id y salen juntos en el historial.
    transaccion_id BIGINT NULL,

    fecha DATETIME2 NOT NULL
        CONSTRAINT DF_historial_fecha DEFAULT SYSDATETIME(),

    valores_anteriores NVARCHAR(MAX) NULL,
    valores_nuevos NVARCHAR(MAX) NULL,

    CONSTRAINT FK_historial_usuario
        FOREIGN KEY (usuario_id) REFERENCES USUARIO(id),

    -- Sin FK a propósito: el historial se conserva aunque se borre la devolución.

    CONSTRAINT CK_historial_accion
        CHECK (accion IN ('INSERT', 'UPDATE', 'DELETE'))
);

CREATE INDEX IX_historial_devolucion ON HISTORIAL_CAMBIOS (devolucion_id, fecha);
GO

-- Para cambiar datos a mano desde SSMS, antes: EXEC sp_set_session_context @key = N'usuario_id', @value = <id>;
-- Los UPDATE que no cambian nada no se registran.

CREATE OR ALTER TRIGGER TR_DEVOLUCION_HISTORIAL ON DEVOLUCION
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
    SELECT c.registro_id, @usuario, 'DEVOLUCION', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO

CREATE OR ALTER TRIGGER TR_DEVOLUCION_PRODUCTO_HISTORIAL ON DEVOLUCION_PRODUCTO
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
    SELECT c.devolucion_id, @usuario, 'DEVOLUCION_PRODUCTO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        COALESCE(i.devolucion_id, d.devolucion_id) AS devolucion_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END;
GO

CREATE OR ALTER TRIGGER TR_REVISION_LINEA_HISTORIAL ON REVISION_LINEA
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
    SELECT c.devolucion_id, @usuario, 'REVISION_LINEA', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        COALESCE(i.devolucion_id, d.devolucion_id) AS devolucion_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END;
GO

CREATE OR ALTER TRIGGER TR_RECOGIDA_HISTORIAL ON RECOGIDA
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
    SELECT c.devolucion_id, @usuario, 'RECOGIDA', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        COALESCE(i.devolucion_id, d.devolucion_id) AS devolucion_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END;
GO

-- Sin "d.*", para no copiar el contenido del archivo al historial.
CREATE OR ALTER TRIGGER TR_ADJUNTO_HISTORIAL ON ADJUNTO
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
    SELECT c.devolucion_id, @usuario, 'ADJUNTO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        COALESCE(i.devolucion_id, d.devolucion_id) AS devolucion_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.id, d.devolucion_id, d.tipo, d.nombre_archivo, d.tamano_bytes
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.id, i.devolucion_id, i.tipo, i.nombre_archivo, i.tamano_bytes
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END;
GO

-- No puede haber dos con el mismo usuario (los que no tienen usuario pueden ser varios). Un índice único filtrado
-- obligaría a ejecutar con QUOTED_IDENTIFIER ON todos los scripts que tocan USUARIO.
CREATE OR ALTER TRIGGER TR_usuario_usuario_unico ON USUARIO
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF UPDATE(usuario) AND EXISTS (
        SELECT 1 FROM USUARIO u
        JOIN (SELECT DISTINCT usuario FROM inserted WHERE usuario IS NOT NULL) i ON i.usuario = u.usuario
        GROUP BY u.usuario HAVING COUNT(*) > 1)
    BEGIN
        RAISERROR(N'Ya hay otro usuario con ese nombre de usuario.', 16, 1);
        ROLLBACK TRANSACTION;
    END
END;
GO

/* ============================================================
   2) DeCA (documento de control del transporte)
   ============================================================ */

-- Un documento por envío: remitente, destinatario, transporte y mercancía; el peso y
-- las cajas van por palet en DECA_PALET. Remitente, destinatario y transportista se
-- escriben a mano; la aplicación sugiere los ya usados en otros DeCA (no hay catálogo aparte).
CREATE TABLE DECA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    -- Columna calculada: DECA-2026-001, DECA-2026-002... (como el número de devolución)
    numero AS ('DECA-' + CAST(YEAR(fecha_carga) AS NVARCHAR(4)) + '-'
               + CASE WHEN id < 1000 THEN RIGHT('000' + CAST(id AS NVARCHAR(10)), 3)
                      ELSE CAST(id AS NVARCHAR(10)) END) PERSISTED
               CONSTRAINT UQ_deca_numero UNIQUE,
    -- Parte aleatoria del nombre del PDF publicado, para que no se pueda adivinar
    -- la dirección de otros documentos probando números
    codigo_publico UNIQUEIDENTIFIER NOT NULL
        CONSTRAINT DF_deca_codigo_publico DEFAULT NEWID()
        CONSTRAINT UQ_deca_codigo_publico UNIQUE,
    -- Remitente
    remitente_nombre NVARCHAR(150) NOT NULL,
    remitente_nif NVARCHAR(20) NOT NULL,
    remitente_direccion NVARCHAR(200) NOT NULL,
    remitente_cp NVARCHAR(10) NOT NULL,
    remitente_poblacion NVARCHAR(100) NOT NULL,
    remitente_provincia NVARCHAR(100) NULL,
    remitente_pais NVARCHAR(60) NOT NULL CONSTRAINT DF_deca_remitente_pais DEFAULT N'España',
    remitente_telefono NVARCHAR(30) NULL,
    -- Destinatario
    destinatario_nombre NVARCHAR(150) NOT NULL,
    destinatario_nif NVARCHAR(20) NOT NULL,
    destinatario_direccion NVARCHAR(200) NOT NULL,
    destinatario_cp NVARCHAR(10) NOT NULL,
    destinatario_poblacion NVARCHAR(100) NOT NULL,
    destinatario_provincia NVARCHAR(100) NULL,
    destinatario_pais NVARCHAR(60) NOT NULL CONSTRAINT DF_deca_destinatario_pais DEFAULT N'España',
    destinatario_telefono NVARCHAR(30) NULL,
    -- Cargador contractual: quien contrata el transporte con el transportista (Orden FOM/2861/2012).
    -- Si es el remitente o el destinatario no se repiten sus datos; con OTRO van en cargador_*.
    cargador_tipo NVARCHAR(12) NOT NULL
        CONSTRAINT DF_deca_cargador_tipo DEFAULT N'REMITENTE'
        CONSTRAINT CK_deca_cargador_tipo CHECK (cargador_tipo IN (N'REMITENTE', N'DESTINATARIO', N'OTRO')),
    cargador_nombre NVARCHAR(150) NULL,
    cargador_nif NVARCHAR(20) NULL,
    cargador_direccion NVARCHAR(200) NULL,
    cargador_cp NVARCHAR(10) NULL,
    cargador_poblacion NVARCHAR(100) NULL,
    cargador_provincia NVARCHAR(100) NULL,
    cargador_pais NVARCHAR(60) NULL,
    cargador_telefono NVARCHAR(30) NULL,
    -- Transporte (el catálogo TRANSPORTISTA de las recogidas no tiene NIF, por eso es texto)
    fecha_carga DATE NOT NULL,
    transportista_nombre NVARCHAR(150) NOT NULL,   -- transportista efectivo
    transportista_nif NVARCHAR(20) NOT NULL,
    matricula NVARCHAR(20) NOT NULL,
    matricula_remolque NVARCHAR(20) NULL,   -- solo en conjuntos articulados
    -- Origen y destino, si no son las direcciones del remitente y del destinatario
    lugar_carga NVARCHAR(250) NULL,
    lugar_descarga NVARCHAR(250) NULL,
    mercancia NVARCHAR(250) NOT NULL,   -- naturaleza de la mercancía
    observaciones NVARCHAR(MAX) NULL,
    -- PDF publicado (nombre del archivo en la carpeta de publicación); NULL si aún no se ha generado
    archivo_pdf NVARCHAR(260) NULL,
    pdf_generado_en DATETIME2 NULL,
    -- Quién lo creó y quién lo cambió por última vez
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_deca_creado DEFAULT SYSDATETIME(),
    modificado_por INT NULL,
    modificado_en DATETIME2 NULL,
    CONSTRAINT FK_deca_creado_por     FOREIGN KEY (creado_por)       REFERENCES USUARIO(id),
    CONSTRAINT FK_deca_modificado_por FOREIGN KEY (modificado_por)   REFERENCES USUARIO(id),
    CONSTRAINT CK_deca_cargador_otro CHECK (cargador_tipo <> N'OTRO' OR
        (cargador_nombre IS NOT NULL AND cargador_nif IS NOT NULL AND cargador_direccion IS NOT NULL
         AND cargador_cp IS NOT NULL AND cargador_poblacion IS NOT NULL AND cargador_pais IS NOT NULL))
);

-- Palets de la carga: peso y cajas de cada uno. "orden" es el nº de palet (1, 2, 3...)
CREATE TABLE DECA_PALET (
    id INT IDENTITY(1,1) PRIMARY KEY,
    deca_id INT NOT NULL,
    orden INT NOT NULL,
    peso_kg DECIMAL(10,2) NOT NULL CONSTRAINT CK_deca_palet_peso CHECK (peso_kg > 0),
    num_cajas INT NOT NULL CONSTRAINT CK_deca_palet_cajas CHECK (num_cajas > 0),
    CONSTRAINT FK_deca_palet_deca FOREIGN KEY (deca_id) REFERENCES DECA(id) ON DELETE CASCADE,
    CONSTRAINT UQ_deca_palet_orden UNIQUE (deca_id, orden)
);
GO

/* ============================================================
   3) Proveedores (Excel CP-RG05). Va antes que las NC porque estas apuntan a PROVEEDOR.
   ============================================================ */

-- Las notas (A/B/C, muestreo, riesgos y actuación) no se guardan: las calcula ProveedorServicio como el Excel.
-- En el Excel cada fila es un proveedor con uno de sus productos: aquí el proveedor va una vez y sus productos aparte.
CREATE TABLE PROVEEDOR (
    id INT IDENTITY(1,1) PRIMARY KEY,
    numero INT NULL,                              -- Nº del Excel
    nombre NVARCHAR(200) NOT NULL,
    fecha_alta DATE NULL,
    baja BIT NOT NULL CONSTRAINT DF_proveedor_baja DEFAULT 0,
    tipo NVARCHAR(30) NULL,                       -- MMPP, PROD. ACABADO, CONT. DIRECTO, CONT. INDIRECTO, DISTRIBUIDOR
    fecha_revision DATE NULL,
    impacto TINYINT NULL,
    estatus TINYINT NULL,
    reclamaciones TINYINT NULL,                   -- ya no se usa: la nota de reclamaciones sale de las NC (seguridad_alimentaria)
    -- Texto: en el Excel se mezclan fechas y explicaciones ("BRC: 12/04/27", "Pendiente de recertificación"...).
    -- La aplicación avisa solo con los certificados de PROVEEDOR_CERTIFICADO.
    certificados NVARCHAR(500) NULL,
    -- Ensayo de trazabilidad y auditoría: una fecha, o "No aplica" con su motivo
    ensayo_fecha DATE NULL,
    ensayo_no_aplica BIT NOT NULL CONSTRAINT DF_proveedor_ensayo_no_aplica DEFAULT 0,
    ensayo_motivo NVARCHAR(500) NULL,
    ensayo_aviso DATE NULL,                     -- "Avisar el"; vacía = al año del último ensayo
    auditoria_fecha DATE NULL,
    auditoria_no_aplica BIT NOT NULL CONSTRAINT DF_proveedor_auditoria_no_aplica DEFAULT 0,
    auditoria_motivo NVARCHAR(500) NULL,
    rfa_anio SMALLINT NULL,
    -- Al pasar el Excel: los datos que eran distintos según la fila, para que calidad decida cuál es el bueno
    revisar NVARCHAR(MAX) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_proveedor_creado DEFAULT SYSDATETIME(),
    version ROWVERSION NOT NULL,
    CONSTRAINT CK_proveedor_impacto CHECK (impacto BETWEEN 1 AND 3),
    CONSTRAINT CK_proveedor_estatus CHECK (estatus BETWEEN 0 AND 3),
    CONSTRAINT CK_proveedor_reclamaciones CHECK (reclamaciones BETWEEN 0 AND 2),
    -- Con fecha no puede estar "No aplica", y el motivo solo va con "No aplica"
    CONSTRAINT CK_proveedor_ensayo CHECK (
        (ensayo_no_aplica = 0 OR ensayo_fecha IS NULL) AND (ensayo_no_aplica = 1 OR ensayo_motivo IS NULL)),
    CONSTRAINT CK_proveedor_auditoria CHECK (
        (auditoria_no_aplica = 0 OR auditoria_fecha IS NULL) AND (auditoria_no_aplica = 1 OR auditoria_motivo IS NULL)),
    CONSTRAINT CK_proveedor_rfa CHECK (rfa_anio BETWEEN 1990 AND 2100),
    CONSTRAINT FK_proveedor_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);

-- Columnas O-AY de la hoja, sin las calculadas. Se llama así porque PRODUCTO ya es el de las devoluciones.
CREATE TABLE PROVEEDOR_PRODUCTO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    proveedor_id INT NOT NULL,
    codigo NVARCHAR(30) NULL,                     -- sin UNIQUE: el mismo código puede venir de dos proveedores
    descripcion NVARCHAR(300) NULL,
    tipo_producto NVARCHAR(30) NULL,              -- MMPP, M. C. DIRECTO, M. C. INDIRECTO, PRODUCTO FINAL
    fecha_alta DATE NULL,
    baja BIT NOT NULL CONSTRAINT DF_proveedor_producto_baja DEFAULT 0,
    alergenos NVARCHAR(300) NULL,
    posibles_alergenos NVARCHAR(300) NULL,
    fecha_revision DATE NULL,
    -- Texto: año, fecha o "BOP 01/22"
    ficha_tecnica NVARCHAR(50) NULL,
    analisis_quimicos NVARCHAR(500) NULL,         -- o declaración de conformidad
    analisis_micro NVARCHAR(500) NULL,            -- o ensayo de migración
    analisis_alergenos NVARCHAR(500) NULL,        -- o formaldehído
    eurochoc_fecha DATE NULL,
    eurochoc_alcance NVARCHAR(500) NULL,
    eurochoc_resultado NVARCHAR(1000) NULL,
    -- IMPACTO DEL PRODUCTO: su propio número (ya no hay "igual que el proveedor").
    impacto TINYINT NULL,
    control_recepcion TINYINT NULL,
    reclamaciones TINYINT NULL,
    parametro NVARCHAR(1000) NULL,
    -- Riesgo del proveedor para cometer fraude, por producto como en el Excel
    relacion TINYINT NULL,
    historial TINYINT NULL,
    subcontratado TINYINT NULL,
    -- Vulnerabilidad al fraude: probabilidad de ocurrencia (P.) y de detección (D.)
    p_historial TINYINT NULL,
    p_motivacion TINYINT NULL,
    p_facilidad TINYINT NULL,
    d_origen TINYINT NULL,
    d_cadena TINYINT NULL,
    d_medidas TINYINT NULL,
    medidas_preventivas NVARCHAR(1000) NULL,
    -- Lo que en el Excel no cabía en su columna ("1 UE Y CHINA" en D. ORIGEN, fechas mal escritas...)
    observaciones NVARCHAR(MAX) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_proveedor_producto_creado DEFAULT SYSDATETIME(),
    version ROWVERSION NOT NULL,
    CONSTRAINT CK_proveedor_producto_impacto CHECK (impacto BETWEEN 1 AND 3),
    CONSTRAINT CK_proveedor_producto_control CHECK (control_recepcion BETWEEN 1 AND 3),
    CONSTRAINT CK_proveedor_producto_reclamaciones CHECK (reclamaciones BETWEEN 0 AND 2),
    CONSTRAINT CK_proveedor_producto_fraude CHECK (
        p_historial BETWEEN 0 AND 3 AND p_motivacion BETWEEN 0 AND 3 AND p_facilidad BETWEEN 0 AND 3
        AND d_origen BETWEEN 0 AND 3 AND d_cadena BETWEEN 0 AND 3 AND d_medidas BETWEEN 0 AND 3),
    CONSTRAINT CK_proveedor_producto_relacion CHECK (relacion BETWEEN 0 AND 3),
    CONSTRAINT CK_proveedor_producto_historial CHECK (historial BETWEEN 0 AND 3),
    CONSTRAINT CK_proveedor_producto_subcontratado CHECK (subcontratado BETWEEN 0 AND 3),
    CONSTRAINT FK_proveedor_producto_proveedor FOREIGN KEY (proveedor_id) REFERENCES PROVEEDOR(id),
    CONSTRAINT FK_proveedor_producto_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);
CREATE INDEX IX_proveedor_producto_proveedor ON PROVEEDOR_PRODUCTO (proveedor_id);
GO

-- Historial: igual que TR_AGUA_CONTROL_HISTORIAL
CREATE OR ALTER TRIGGER TR_PROVEEDOR_HISTORIAL ON PROVEEDOR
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
    SELECT NULL, @usuario, 'PROVEEDOR', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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

CREATE OR ALTER TRIGGER TR_PROVEEDOR_PRODUCTO_HISTORIAL ON PROVEEDOR_PRODUCTO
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
    SELECT NULL, @usuario, 'PROVEEDOR_PRODUCTO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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

-- Certificados de cada proveedor (BRC, IFS, ISO 9001...) con su fecha de caducidad, para avisar antes de que caduquen
CREATE TABLE PROVEEDOR_CERTIFICADO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    proveedor_id INT NOT NULL,
    nombre NVARCHAR(100) NOT NULL,
    caduca DATE NOT NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_proveedor_certificado_creado DEFAULT SYSDATETIME(),
    version ROWVERSION NOT NULL,
    CONSTRAINT FK_proveedor_certificado_proveedor FOREIGN KEY (proveedor_id) REFERENCES PROVEEDOR(id),
    CONSTRAINT FK_proveedor_certificado_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);
CREATE INDEX IX_proveedor_certificado_proveedor ON PROVEEDOR_CERTIFICADO (proveedor_id);
CREATE INDEX IX_proveedor_certificado_caduca ON PROVEEDOR_CERTIFICADO (caduca);
GO

-- Historial: igual que TR_PROVEEDOR_HISTORIAL
CREATE OR ALTER TRIGGER TR_PROVEEDOR_CERTIFICADO_HISTORIAL ON PROVEEDOR_CERTIFICADO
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
    SELECT NULL, @usuario, 'PROVEEDOR_CERTIFICADO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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

/* ============================================================
   4) Incidencias y no conformidades (Excel MT-RG09), sus acciones, fotos y avisos
   ============================================================ */

-- Listas de los desplegables. descripcion: solo los orígenes I, R, A, P.
CREATE TABLE CALIDAD_LISTA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    lista NVARCHAR(20) NOT NULL,
    valor NVARCHAR(150) NOT NULL,
    descripcion NVARCHAR(100) NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_calidad_lista_activo DEFAULT 1,
    CONSTRAINT UQ_calidad_lista UNIQUE (lista, valor),
    CONSTRAINT CK_calidad_lista CHECK (lista IN ('ORIGEN', 'SECCION', 'TIPO', 'PERSONA',
        'MC_PCC_BPM', 'PARAMETRO', 'OPERARIO', 'CAPITULO_NORMA'))
);

-- Una fila de la hoja INCIDENCIAS. El estado no se guarda: sale de la fecha prevista y la fecha fin.
CREATE TABLE NO_CONFORMIDAD (
    id INT IDENTITY(1,1) PRIMARY KEY,
    tipo_registro NVARCHAR(10) NOT NULL,          -- NC, INCIDENCIA o MEJORA
    -- Texto y sin UNIQUE: en el Excel hay otros formatos (LC25-06) y algún número repetido.
    numero NVARCHAR(30) NULL,
    fecha_detectado DATE NOT NULL,
    origen NVARCHAR(150) NULL,
    seccion NVARCHAR(150) NULL,
    tipo NVARCHAR(150) NULL,                      -- solo NC
    problema NVARCHAR(MAX) NOT NULL,
    descripcion_causa NVARCHAR(MAX) NULL,         -- lo escrito antes de los 5 porqués
    responsable NVARCHAR(150) NULL,
    fecha_prevista DATE NULL,
    fecha_fin DATE NULL,
    cliente NVARCHAR(150) NULL,
    proveedor NVARCHAR(150) NULL,                 -- nombre escrito a mano en las NC antiguas, sin enlazar
    proveedor_id INT NULL,                        -- proveedor de la lista PROVEEDOR; si lo tiene, se enseña su nombre
    lote NVARCHAR(100) NULL,                      -- texto libre
    seguridad_alimentaria BIT NULL,               -- NC de proveedor: afecta (SA) o no (NSA); NULL = sin indicar
    -- Varias opciones en un registro: se guardan en la misma columna separadas por "; " (los operarios, por ", ")
    mc_pcc_bpm NVARCHAR(1000) NULL,               -- solo incidencias
    parametro NVARCHAR(150) NULL,                 -- solo incidencias
    operario NVARCHAR(150) NULL,                  -- solo incidencias
    capitulo_norma NVARCHAR(1000) NULL,           -- varios, separados por "; "
    -- Fase 3 de la ficha (MT-RG09): los 5 porqués y la causa raíz (grupos de la hoja CAUSA RAIZ, separados por "; ")
    porque_pregunta_1 NVARCHAR(1000) NULL, porque_respuesta_1 NVARCHAR(1000) NULL,
    porque_pregunta_2 NVARCHAR(1000) NULL, porque_respuesta_2 NVARCHAR(1000) NULL,
    porque_pregunta_3 NVARCHAR(1000) NULL, porque_respuesta_3 NVARCHAR(1000) NULL,
    porque_pregunta_4 NVARCHAR(1000) NULL, porque_respuesta_4 NVARCHAR(1000) NULL,
    porque_pregunta_5 NVARCHAR(1000) NULL, porque_respuesta_5 NVARCHAR(1000) NULL,
    causa_raiz NVARCHAR(200) NULL,                -- la lista está en la aplicación (CausasRaiz.cs)
    causa_raiz_subgrupo NVARCHAR(1000) NULL,      -- las frases de cada grupo, también en CausasRaiz.cs
    analisis_causa_raiz NVARCHAR(MAX) NULL,       -- lo escrito antes de la causa raíz
    coste_economico DECIMAL(10,2) NULL,
    horas_mano_obra DECIMAL(7,2) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_no_conformidad_creado DEFAULT SYSDATETIME(),
    -- Para comprobar al guardar que nadie ha guardado desde que se abrió la ficha.
    version ROWVERSION NOT NULL,
    CONSTRAINT CK_no_conformidad_tipo CHECK (tipo_registro IN ('NC', 'INCIDENCIA', 'MEJORA')),
    CONSTRAINT CK_no_conformidad_coste CHECK (coste_economico >= 0),
    CONSTRAINT CK_no_conformidad_horas CHECK (horas_mano_obra >= 0),
    CONSTRAINT FK_no_conformidad_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id),
    CONSTRAINT FK_no_conformidad_proveedor FOREIGN KEY (proveedor_id) REFERENCES PROVEEDOR(id)
);

CREATE INDEX IX_no_conformidad_fecha ON NO_CONFORMIDAD (fecha_detectado);
CREATE INDEX IX_no_conformidad_proveedor ON NO_CONFORMIDAD (proveedor_id);

-- Acciones inmediatas, correctoras y seguimientos. En los seguimientos no se usa hecha.
CREATE TABLE NC_ACCION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    no_conformidad_id INT NOT NULL,
    clase NVARCHAR(15) NOT NULL,                  -- INMEDIATA, CORRECTORA o SEGUIMIENTO
    orden INT NOT NULL,
    accion NVARCHAR(MAX) NOT NULL,
    fecha DATE NULL,
    responsable NVARCHAR(1000) NULL,              -- varios, separados por ", "
    observaciones NVARCHAR(MAX) NULL,
    hecha BIT NOT NULL CONSTRAINT DF_nc_accion_hecha DEFAULT 0,
    prioridad NVARCHAR(20) NULL,                  -- solo en las inmediatas y correctoras; NULL = sin prioridad
    CONSTRAINT CK_nc_accion_clase CHECK (clase IN ('INMEDIATA', 'CORRECTORA', 'SEGUIMIENTO')),
    CONSTRAINT CK_nc_accion_prioridad CHECK (prioridad IN
        (N'Muy alta', N'Alta', N'Media-alta', N'Media-baja', N'Baja', N'Muy baja')),
    CONSTRAINT FK_nc_accion_no_conformidad FOREIGN KEY (no_conformidad_id)
        REFERENCES NO_CONFORMIDAD(id) ON DELETE CASCADE
);

CREATE INDEX IX_nc_accion_no_conformidad ON NC_ACCION (no_conformidad_id, clase, orden);

-- Quién tiene abierta cada ficha (los demás la ven en solo lectura). sesion: cada GPE abierto.
-- GPE renueva ultimo_aviso cada minuto; si deja de hacerlo, el bloqueo caduca. Sin historial.
CREATE TABLE NC_BLOQUEO (
    no_conformidad_id INT PRIMARY KEY,
    usuario_id INT NOT NULL,
    sesion UNIQUEIDENTIFIER NOT NULL,
    equipo NVARCHAR(100) NOT NULL,
    abierta_desde DATETIME2 NOT NULL,
    ultimo_aviso DATETIME2 NOT NULL,
    CONSTRAINT FK_nc_bloqueo_no_conformidad FOREIGN KEY (no_conformidad_id)
        REFERENCES NO_CONFORMIDAD(id) ON DELETE CASCADE,
    CONSTRAINT FK_nc_bloqueo_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id)
);


-- Acciones que un trabajador marca como hechas desde la web (/acciones): le salen a calidad en el escritorio
CREATE TABLE NC_ACCION_HECHA_WEB (
    id INT IDENTITY PRIMARY KEY,
    accion_id INT NOT NULL,
    persona NVARCHAR(150) NOT NULL,
    comentario NVARCHAR(MAX) NULL,
    hecha_en DATETIME2 NOT NULL CONSTRAINT DF_nc_accion_hecha_web_hecha DEFAULT SYSDATETIME(),
    CONSTRAINT FK_nc_accion_hecha_web_accion FOREIGN KEY (accion_id) REFERENCES NC_ACCION(id) ON DELETE CASCADE
);

-- Quién ha visto ya cada aviso (cada usuaria de calidad lo ve por su cuenta)
CREATE TABLE NC_ACCION_HECHA_VISTO (
    aviso_id INT NOT NULL,
    usuario_id INT NOT NULL,
    visto_en DATETIME2 NOT NULL CONSTRAINT DF_nc_accion_hecha_visto_visto DEFAULT SYSDATETIME(),
    CONSTRAINT PK_nc_accion_hecha_visto PRIMARY KEY (aviso_id, usuario_id),
    CONSTRAINT FK_nc_accion_hecha_visto_aviso FOREIGN KEY (aviso_id) REFERENCES NC_ACCION_HECHA_WEB(id) ON DELETE CASCADE,
    CONSTRAINT FK_nc_accion_hecha_visto_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id)
);

-- Fotos de las incidencias, NC y acciones de mejora. Como ADJUNTO en las devoluciones: el archivo va en la base de datos.
CREATE TABLE NC_FOTO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    no_conformidad_id INT NOT NULL,
    nombre_archivo NVARCHAR(260) NOT NULL,
    tamano_bytes INT NOT NULL,
    contenido VARBINARY(MAX) NOT NULL,
    usuario_id INT NOT NULL,
    subido_en DATETIME2 NOT NULL CONSTRAINT DF_nc_foto_subido DEFAULT SYSDATETIME(),
    CONSTRAINT FK_nc_foto_no_conformidad FOREIGN KEY (no_conformidad_id)
        REFERENCES NO_CONFORMIDAD(id) ON DELETE CASCADE,
    CONSTRAINT FK_nc_foto_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id)
);
CREATE INDEX IX_nc_foto_no_conformidad ON NC_FOTO (no_conformidad_id);
GO

-- Historial como el de devoluciones, con devolucion_id NULL.
CREATE OR ALTER TRIGGER TR_NO_CONFORMIDAD_HISTORIAL ON NO_CONFORMIDAD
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
    SELECT NULL, @usuario, 'NO_CONFORMIDAD', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    -- Sin la versión: cambia en cada UPDATE y un guardado sin cambios contaría como cambio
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

-- Igual para las acciones (registro_id es el id de la acción; el JSON lleva no_conformidad_id)
CREATE OR ALTER TRIGGER TR_NC_ACCION_HISTORIAL ON NC_ACCION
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
    SELECT NULL, @usuario, 'NC_ACCION', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO


-- Historial: como TR_ADJUNTO_HISTORIAL, sin copiar el contenido del archivo
CREATE OR ALTER TRIGGER TR_NC_FOTO_HISTORIAL ON NC_FOTO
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
    SELECT NULL, @usuario, 'NC_FOTO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.id = i.id
    CROSS APPLY (SELECT
        COALESCE(i.id, d.id) AS registro_id,
        CASE WHEN i.id IS NULL THEN 'DELETE' WHEN d.id IS NULL THEN 'INSERT' ELSE 'UPDATE' END AS accion,
        CASE WHEN d.id IS NULL THEN NULL
             ELSE (SELECT d.id, d.no_conformidad_id, d.nombre_archivo, d.tamano_bytes
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS anteriores,
        CASE WHEN i.id IS NULL THEN NULL
             ELSE (SELECT i.id, i.no_conformidad_id, i.nombre_archivo, i.tamano_bytes
                   FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) END AS nuevos
    ) c
    WHERE c.accion <> 'UPDATE' OR c.anteriores <> c.nuevos;
END;
GO

/* ============================================================
   5) Control de agua (hoja AGUA, MT-RG09)
   ============================================================ */



-- cloro_min / cloro_max en ppm; en NULL no se comprueba (falta que calidad dé el rango).
CREATE TABLE AGUA_TOMA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL,
    cloro_min DECIMAL(4,2) NULL,
    cloro_max DECIMAL(4,2) NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_agua_toma_activo DEFAULT 1,
    CONSTRAINT UQ_agua_toma UNIQUE (nombre),
    CONSTRAINT CK_agua_toma_rango CHECK (cloro_min IS NULL OR cloro_max IS NULL OR cloro_min <= cloro_max)
);

-- Una fila de la hoja; un punto puede repetirse el mismo día (por eso hora). Organolépticos: 1 = Ok, 0 = no correcto.
CREATE TABLE AGUA_CONTROL (
    id INT IDENTITY(1,1) PRIMARY KEY,
    fecha DATE NOT NULL,
    hora TIME(0) NULL,   -- NULL en los controles pasados del Excel
    toma_id INT NOT NULL,
    cloro DECIMAL(4,2) NULL,
    sabor_ok BIT NOT NULL CONSTRAINT DF_agua_control_sabor DEFAULT 1,
    olor_ok BIT NOT NULL CONSTRAINT DF_agua_control_olor DEFAULT 1,
    color_ok BIT NOT NULL CONSTRAINT DF_agua_control_color DEFAULT 1,
    turbidez_ok BIT NOT NULL CONSTRAINT DF_agua_control_turbidez DEFAULT 1,
    comentario NVARCHAR(1000) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_agua_control_creado DEFAULT SYSDATETIME(),
    -- Igual que en RUTINA: al guardar se comprueba que nadie lo haya cambiado desde que se abrió
    version ROWVERSION NOT NULL,
    CONSTRAINT CK_agua_control_cloro CHECK (cloro >= 0 AND cloro < 10),
    CONSTRAINT FK_agua_control_toma FOREIGN KEY (toma_id) REFERENCES AGUA_TOMA(id),
    CONSTRAINT FK_agua_control_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);
CREATE INDEX IX_agua_control_fecha ON AGUA_CONTROL (fecha);
GO

-- Historial: igual que TR_RUTINA_HISTORIAL (sin la versión en el JSON)
CREATE OR ALTER TRIGGER TR_AGUA_CONTROL_HISTORIAL ON AGUA_CONTROL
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
    SELECT NULL, @usuario, 'AGUA_CONTROL', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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



/* ============================================================
   6) Plan de análisis de calidad (Excel PLAN DE ANALISIS, hoja MICRO & FYQ). Una fila de la hoja = un análisis.
   ============================================================ */

-- Las listas de parámetro y detalle (hoja LISTAS) están en la aplicación (ListasAnalisis.cs).
CREATE TABLE ANALISIS (
    id INT IDENTITY(1,1) PRIMARY KEY,
    tipo NVARCHAR(10) NOT NULL,                  -- PRODUCTO, MMPP o ENVUELTA (ENVUELTA = envases)
    descripcion NVARCHAR(300) NOT NULL,
    lote NVARCHAR(300) NULL,
    caducidad DATE NULL,                         -- si solo se sabe el mes ("abr-26"), el día 1
    analisis_totales NVARCHAR(500) NULL,
    parametro NVARCHAR(30) NULL,
    parametro_detalle NVARCHAR(100) NULL,
    fecha_analisis DATE NULL,
    resultado NVARCHAR(500) NULL,
    proveedor_producto_id INT NULL,              -- materia prima: el producto del proveedor al que se le hizo
    producto_codigo NVARCHAR(50) NULL,           -- producto sin proveedor (fabricación propia): su código de TenDB
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_analisis_creado DEFAULT SYSDATETIME(),
    -- Igual que en AGUA_CONTROL: al guardar se comprueba que nadie lo haya cambiado desde que se abrió
    version ROWVERSION NOT NULL,
    CONSTRAINT CK_analisis_tipo CHECK (tipo IN (N'PRODUCTO', N'MMPP', N'ENVUELTA')),
    CONSTRAINT FK_analisis_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id),
    CONSTRAINT FK_analisis_proveedor_producto FOREIGN KEY (proveedor_producto_id) REFERENCES PROVEEDOR_PRODUCTO(id)
);
CREATE INDEX IX_analisis_fecha ON ANALISIS (fecha_analisis);
CREATE INDEX IX_analisis_proveedor_producto ON ANALISIS (proveedor_producto_id);
GO

-- Historial: igual que TR_AGUA_CONTROL_HISTORIAL
CREATE OR ALTER TRIGGER TR_ANALISIS_HISTORIAL ON ANALISIS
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
    SELECT NULL, @usuario, 'ANALISIS', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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



/* ============================================================
   7) Rutina del supervisor de calidad (CHEQUEOS DIARIOS - PCC, almacenes RG-AL-01, taquillas)
   ============================================================ */

-- Columnas de la hoja. seccion_calidad: la de CALIDAD_LISTA que se propone en la incidencia
-- (los nombres no coinciden: FLO 1 en la hoja, FLOWPACK en las incidencias).
CREATE TABLE RUTINA_SECCION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(50) NOT NULL,
    planta NVARCHAR(10) NOT NULL,                 -- BAJA, SUPERIOR, ALMACEN o TAQUILLAS
    seccion_calidad NVARCHAR(150) NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_rutina_seccion_activo DEFAULT 1,
    CONSTRAINT UQ_rutina_seccion UNIQUE (nombre),
    CONSTRAINT CK_rutina_seccion_planta CHECK (planta IN ('BAJA', 'SUPERIOR', 'ALMACEN', 'TAQUILLAS'))
);

-- Filas de la hoja. Los numéricos (PESOS) llevan valor; mc_pcc_bpm se propone en la incidencia.
CREATE TABLE RUTINA_PUNTO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL,
    numerico BIT NOT NULL CONSTRAINT DF_rutina_punto_numerico DEFAULT 0,
    mc_pcc_bpm NVARCHAR(150) NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_rutina_punto_activo DEFAULT 1,
    CONSTRAINT UQ_rutina_punto UNIQUE (nombre)
);

-- Plantilla: qué puntos se revisan en cada sección (las casillas grises de la hoja no están)
CREATE TABLE RUTINA_APLICA (
    punto_id INT NOT NULL,
    seccion_id INT NOT NULL,
    CONSTRAINT PK_rutina_aplica PRIMARY KEY (punto_id, seccion_id),
    CONSTRAINT FK_rutina_aplica_punto FOREIGN KEY (punto_id) REFERENCES RUTINA_PUNTO(id),
    CONSTRAINT FK_rutina_aplica_seccion FOREIGN KEY (seccion_id) REFERENCES RUTINA_SECCION(id)
);

-- Una ronda por día, con las observaciones fijas del pie de la hoja (caja de herramientas y depósitos).
CREATE TABLE RUTINA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    fecha DATE NOT NULL,
    caja_operario NVARCHAR(100) NULL,
    caja_estado NVARCHAR(100) NULL,
    depositos NVARCHAR(1000) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_rutina_creado DEFAULT SYSDATETIME(),
    -- Como en NO_CONFORMIDAD, para no pisar lo que otro haya guardado
    version ROWVERSION NOT NULL,
    CONSTRAINT UQ_rutina_fecha UNIQUE (fecha),
    CONSTRAINT FK_rutina_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);

-- La 1 es la ronda completa; las siguientes, los repasos (el segundo cuadrado de la hoja).
CREATE TABLE RUTINA_REVISION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    rutina_id INT NOT NULL,
    numero INT NOT NULL,
    hora TIME(0) NOT NULL,
    creado_por INT NOT NULL,
    taquillas NVARCHAR(2000) NULL,               -- operarios a los que se les ha revisado la taquilla
    CONSTRAINT UQ_rutina_revision UNIQUE (rutina_id, numero),
    CONSTRAINT CK_rutina_revision_numero CHECK (numero >= 1),
    CONSTRAINT FK_rutina_revision_rutina FOREIGN KEY (rutina_id) REFERENCES RUTINA(id) ON DELETE CASCADE,
    CONSTRAINT FK_rutina_revision_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);

-- Casillas rellenadas. estado: OK, NO (no correcto), NA (no aplica hoy), MTO (avisado a mantenimiento).
CREATE TABLE RUTINA_RESULTADO (
    id INT IDENTITY(1,1) PRIMARY KEY,           -- para el historial, que guarda un id por fila
    rutina_id INT NOT NULL,
    revision INT NOT NULL CONSTRAINT DF_rutina_resultado_revision DEFAULT 1,
    punto_id INT NOT NULL,
    seccion_id INT NOT NULL,
    estado NVARCHAR(3) NULL,
    valor DECIMAL(10,2) NULL,
    comentario NVARCHAR(1000) NULL,
    no_conformidad_id INT NULL,                 -- incidencia abierta desde esta casilla
    CONSTRAINT UQ_rutina_resultado UNIQUE (rutina_id, revision, punto_id, seccion_id),
    CONSTRAINT CK_rutina_resultado_estado CHECK (estado IN ('OK', 'NO', 'NA', 'MTO')),
    CONSTRAINT FK_rutina_resultado_rutina FOREIGN KEY (rutina_id) REFERENCES RUTINA(id) ON DELETE CASCADE,
    -- Sin cascada: ya la hay desde RUTINA, y SQL Server no admite dos caminos
    CONSTRAINT FK_rutina_resultado_revision FOREIGN KEY (rutina_id, revision)
        REFERENCES RUTINA_REVISION(rutina_id, numero),
    CONSTRAINT FK_rutina_resultado_punto FOREIGN KEY (punto_id) REFERENCES RUTINA_PUNTO(id),
    CONSTRAINT FK_rutina_resultado_seccion FOREIGN KEY (seccion_id) REFERENCES RUTINA_SECCION(id),
    CONSTRAINT FK_rutina_resultado_nc FOREIGN KEY (no_conformidad_id)
        REFERENCES NO_CONFORMIDAD(id) ON DELETE SET NULL
);

-- Observaciones por sección del pie de la hoja
CREATE TABLE RUTINA_OBSERVACION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    rutina_id INT NOT NULL,
    seccion_id INT NOT NULL,
    texto NVARCHAR(1000) NOT NULL,
    orden INT NOT NULL,
    CONSTRAINT FK_rutina_observacion_rutina FOREIGN KEY (rutina_id) REFERENCES RUTINA(id) ON DELETE CASCADE,
    CONSTRAINT FK_rutina_observacion_seccion FOREIGN KEY (seccion_id) REFERENCES RUTINA_SECCION(id)
);
GO

-- Historial: igual que los de NO_CONFORMIDAD (sin la versión en el JSON)
CREATE OR ALTER TRIGGER TR_RUTINA_HISTORIAL ON RUTINA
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
    SELECT NULL, @usuario, 'RUTINA', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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

-- Igual para las casillas (registro_id es el id de la casilla; el JSON lleva rutina_id)
CREATE OR ALTER TRIGGER TR_RUTINA_RESULTADO_HISTORIAL ON RUTINA_RESULTADO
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
    SELECT NULL, @usuario, 'RUTINA_RESULTADO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO

-- Igual para las observaciones por sección (el JSON lleva rutina_id)
CREATE OR ALTER TRIGGER TR_RUTINA_OBSERVACION_HISTORIAL ON RUTINA_OBSERVACION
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
    SELECT NULL, @usuario, 'RUTINA_OBSERVACION', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO

-- Igual para las revisiones del día (el JSON lleva rutina_id)
CREATE OR ALTER TRIGGER TR_RUTINA_REVISION_HISTORIAL ON RUTINA_REVISION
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
    SELECT NULL, @usuario, 'RUTINA_REVISION', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO

/* ============================================================
   8) Mantenimiento de instalaciones (Excel MT-RG21): una inspección al mes, por zonas
   ============================================================ */

-- Cada mes, cada requisito queda CORRECTO (OK) o INCORRECTO (NO), con la fecha de la inspección del mes.
-- Las incidencias de un requisito incorrecto se abren en el registro de incidencias (NO_CONFORMIDAD).
-- Zonas de la hoja (Exteriores, Accesos y perímetros...): cada una es una pestaña
IF OBJECT_ID('MANT_ZONA') IS NULL
CREATE TABLE MANT_ZONA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL CONSTRAINT UQ_mant_zona UNIQUE,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_mant_zona_activo DEFAULT 1
);

-- Filas de la hoja (columna REQUISITOS)
IF OBJECT_ID('MANT_REQUISITO') IS NULL
CREATE TABLE MANT_REQUISITO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    zona_id INT NOT NULL,
    nombre NVARCHAR(300) NOT NULL,
    grupo NVARCHAR(200) NULL,                     -- lo usa el control de frágiles; en esta hoja queda vacío
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_mant_requisito_activo DEFAULT 1,
    CONSTRAINT UQ_mant_requisito UNIQUE (zona_id, nombre),
    CONSTRAINT FK_mant_requisito_zona FOREIGN KEY (zona_id) REFERENCES MANT_ZONA(id)
);

-- Fila "Fecha:" de la hoja: el día de la inspección de cada mes (mes = día 1)
IF OBJECT_ID('MANT_INSPECCION') IS NULL
CREATE TABLE MANT_INSPECCION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    mes DATE NOT NULL CONSTRAINT UQ_mant_inspeccion UNIQUE,
    fecha DATE NOT NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_mant_inspeccion_creado DEFAULT SYSDATETIME(),
    CONSTRAINT CK_mant_inspeccion_mes CHECK (DAY(mes) = 1),
    CONSTRAINT CK_mant_inspeccion_fecha CHECK (fecha >= mes AND fecha < DATEADD(MONTH, 1, mes)),
    CONSTRAINT FK_mant_inspeccion_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);

-- Casilla de un requisito en un mes: OK = correcto, NO = incorrecto.
-- no_conformidad_id: incidencia abierta desde la casilla.
IF OBJECT_ID('MANT_RESULTADO') IS NULL
CREATE TABLE MANT_RESULTADO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    requisito_id INT NOT NULL,
    mes DATE NOT NULL,
    estado NVARCHAR(3) NOT NULL,
    no_conformidad_id INT NULL,
    observacion NVARCHAR(1000) NULL,              -- lo usa el control de frágiles; en esta hoja queda vacía
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_mant_resultado_creado DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_mant_resultado UNIQUE (requisito_id, mes),
    CONSTRAINT CK_mant_resultado_mes CHECK (DAY(mes) = 1),
    CONSTRAINT CK_mant_resultado_estado CHECK (estado IN (N'OK', N'NO')),
    CONSTRAINT FK_mant_resultado_requisito FOREIGN KEY (requisito_id) REFERENCES MANT_REQUISITO(id),
    CONSTRAINT FK_mant_resultado_nc FOREIGN KEY (no_conformidad_id) REFERENCES NO_CONFORMIDAD(id),
    CONSTRAINT FK_mant_resultado_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);
GO

-- Historial: igual que los de la rutina
CREATE OR ALTER TRIGGER TR_MANT_RESULTADO_HISTORIAL ON MANT_RESULTADO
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
    SELECT NULL, @usuario, 'MANT_RESULTADO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO

CREATE OR ALTER TRIGGER TR_MANT_INSPECCION_HISTORIAL ON MANT_INSPECCION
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
    SELECT NULL, @usuario, 'MANT_INSPECCION', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO

/* ============================================================
   9) Control de frágiles (Excel CONTROL FRAGILES CP-RG02): una revisión al mes, por zonas
   ============================================================ */

-- Mismo programa y misma forma que el mantenimiento de instalaciones (MANT_*).
-- Zonas de la hoja (columna ZONA: Obrador - planta baja...): cada una es una pestaña
IF OBJECT_ID('FRAG_ZONA') IS NULL
CREATE TABLE FRAG_ZONA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL CONSTRAINT UQ_frag_zona UNIQUE,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_frag_zona_activo DEFAULT 1
);

-- Filas de la hoja: grupo = columna ELEMENTO (LINEA 1, BAÑADORA...), nombre = DESCRIPCIÓN DEL ELEMENTO
IF OBJECT_ID('FRAG_REQUISITO') IS NULL
CREATE TABLE FRAG_REQUISITO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    zona_id INT NOT NULL,
    grupo NVARCHAR(200) NULL,
    nombre NVARCHAR(500) NOT NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_frag_requisito_activo DEFAULT 1,
    CONSTRAINT UQ_frag_requisito UNIQUE (zona_id, grupo, nombre),
    CONSTRAINT FK_frag_requisito_zona FOREIGN KEY (zona_id) REFERENCES FRAG_ZONA(id)
);

-- Fila "Fecha:" de la hoja: el día de la inspección de cada mes (mes = día 1)
IF OBJECT_ID('FRAG_INSPECCION') IS NULL
CREATE TABLE FRAG_INSPECCION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    mes DATE NOT NULL CONSTRAINT UQ_frag_inspeccion UNIQUE,
    fecha DATE NOT NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_frag_inspeccion_creado DEFAULT SYSDATETIME(),
    CONSTRAINT CK_frag_inspeccion_mes CHECK (DAY(mes) = 1),
    CONSTRAINT CK_frag_inspeccion_fecha CHECK (fecha >= mes AND fecha < DATEADD(MONTH, 1, mes)),
    CONSTRAINT FK_frag_inspeccion_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);

-- Casilla de una fila en un mes (columna ESTADO C/I): OK = correcto, NO = incorrecto.
-- no_conformidad_id: incidencia abierta desde la casilla.
IF OBJECT_ID('FRAG_RESULTADO') IS NULL
CREATE TABLE FRAG_RESULTADO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    requisito_id INT NOT NULL,
    mes DATE NOT NULL,
    estado NVARCHAR(3) NOT NULL,
    no_conformidad_id INT NULL,
    observacion NVARCHAR(1000) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_frag_resultado_creado DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_frag_resultado UNIQUE (requisito_id, mes),
    CONSTRAINT CK_frag_resultado_mes CHECK (DAY(mes) = 1),
    CONSTRAINT CK_frag_resultado_estado CHECK (estado IN (N'OK', N'NO')),
    CONSTRAINT FK_frag_resultado_requisito FOREIGN KEY (requisito_id) REFERENCES FRAG_REQUISITO(id),
    CONSTRAINT FK_frag_resultado_nc FOREIGN KEY (no_conformidad_id) REFERENCES NO_CONFORMIDAD(id),
    CONSTRAINT FK_frag_resultado_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);
GO

-- Historial: igual que los de la rutina
CREATE OR ALTER TRIGGER TR_FRAG_RESULTADO_HISTORIAL ON FRAG_RESULTADO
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
    SELECT NULL, @usuario, 'FRAG_RESULTADO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO

CREATE OR ALTER TRIGGER TR_FRAG_INSPECCION_HISTORIAL ON FRAG_INSPECCION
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
    SELECT NULL, @usuario, 'FRAG_INSPECCION', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
END;
GO

-- Registro de roturas de frágiles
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

-- Fotos de las casillas de frágiles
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

-- Servicios, limpieza, transportes y revisiones de proveedores (CP-RG05). Los datos: servicios.sql y revisiones_proveedores.sql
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

IF OBJECT_ID('PROVEEDOR_REVISION') IS NULL
CREATE TABLE PROVEEDOR_REVISION (
    id INT IDENTITY PRIMARY KEY,
    numero INT NOT NULL,
    fecha DATE NOT NULL,
    modificacion NVARCHAR(1000) NOT NULL,
    version ROWVERSION
);
GO

CREATE OR ALTER TRIGGER TR_PROVEEDOR_REVISION_HISTORIAL ON PROVEEDOR_REVISION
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
    SELECT NULL, @usuario, 'PROVEEDOR_REVISION', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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

-- Simulador de alérgenos: alérgenos de cada línea de fabricación (sección de TenDB)
CREATE TABLE ALERGENO_LINEA (
    seccion INT NOT NULL,
    alergeno NVARCHAR(40) NOT NULL,
    CONSTRAINT PK_alergeno_linea PRIMARY KEY (seccion, alergeno)
);
GO

-- Informes del laboratorio (PDF) importados en Análisis
IF OBJECT_ID('ANALISIS_INFORME') IS NULL
    CREATE TABLE ANALISIS_INFORME (
        id INT IDENTITY(1,1) PRIMARY KEY,
        numero_ensayo NVARCHAR(30) NOT NULL,          -- "M / 91773 / 26": para no importarlo dos veces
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
