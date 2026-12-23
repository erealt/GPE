-- Autocontroles de las máquinas 

IF OBJECT_ID('AUTO_MAQUINA') IS NULL
CREATE TABLE AUTO_MAQUINA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL CONSTRAINT UQ_auto_maquina UNIQUE,
    registro NVARCHAR(30) NOT NULL,
    -- Listas separadas por ";". apartados NULL = todo seguido; columnas NULL = una por producto/lote
    apartados NVARCHAR(500) NULL,
    nombres NVARCHAR(600) NULL,
    columnas NVARCHAR(500) NULL,
    nota NVARCHAR(1000) NULL,
    mecanicos BIT NOT NULL CONSTRAINT DF_auto_maquina_mecanicos DEFAULT 1,
    activo BIT NOT NULL CONSTRAINT DF_auto_maquina_activo DEFAULT 1
);

-- Filas de la hoja. apartado: posición en AUTO_MAQUINA.apartados (1 si va todo seguido).
-- tipo: OK = OK/NOK, SN = sí/no, TXT = se escribe, TR = teórico y real, TR3 = teórico y real con 3 números cada uno. una_vez: una sola casilla por turno.
-- aviso: se enseña al marcar aviso_si. compara_con: casilla cuyo valor tiene que coincidir.
IF OBJECT_ID('AUTO_PUNTO') IS NULL
CREATE TABLE AUTO_PUNTO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    maquina_id INT NOT NULL,
    apartado TINYINT NOT NULL,
    grupo NVARCHAR(100) NOT NULL,
    nombre NVARCHAR(300) NOT NULL,
    tipo NVARCHAR(3) NOT NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_auto_punto_activo DEFAULT 1,
    una_vez BIT NOT NULL CONSTRAINT DF_auto_punto_una_vez DEFAULT 0,
    aviso NVARCHAR(300) NULL,
    aviso_si NVARCHAR(3) NULL,
    compara_con INT NULL,
    CONSTRAINT CK_auto_punto_tipo CHECK (tipo IN (N'OK', N'SN', N'TXT', N'TR', N'TR3')),
    CONSTRAINT FK_auto_punto_maquina FOREIGN KEY (maquina_id) REFERENCES AUTO_MAQUINA(id)
);

-- sin_columnas: posiciones (desde 1, separadas por coma) de las columnas fijas en las que la casilla NO se rellena
-- (en la hoja salen en gris). NULL = sale en todas.
GO
IF COL_LENGTH('AUTO_PUNTO', 'sin_columnas') IS NULL
    ALTER TABLE AUTO_PUNTO ADD sin_columnas NVARCHAR(50) NULL;
GO

IF OBJECT_ID('AUTO_PARTE') IS NULL
CREATE TABLE AUTO_PARTE (
    id INT IDENTITY(1,1) PRIMARY KEY,
    maquina_id INT NOT NULL,
    fecha DATE NOT NULL,
    turno NVARCHAR(10) NOT NULL,
    nombre1 NVARCHAR(100) NULL,
    nombre2 NVARCHAR(100) NULL,
    nombre3 NVARCHAR(100) NULL,
    nombre4 NVARCHAR(100) NULL,
    producto NVARCHAR(200) NULL,   -- solo con momentos fijos
    incidencias NVARCHAR(2000) NULL,
    -- Intervenciones de mecánicos (verificación de seguridad): 1 = OK, 0 = NOK
    mec_periodo NVARCHAR(100) NULL,
    mec_protegido BIT NULL,
    mec_quimicos BIT NULL,
    mec_herramientas BIT NULL,
    mec_piezas BIT NULL,
    mec_limpieza BIT NULL,
    mec_verifica NVARCHAR(100) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_auto_parte_creado DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_auto_parte UNIQUE (maquina_id, fecha, turno),
    CONSTRAINT FK_auto_parte_maquina FOREIGN KEY (maquina_id) REFERENCES AUTO_MAQUINA(id),
    CONSTRAINT FK_auto_parte_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);

-- Cada columna de la hoja: un producto/lote, un momento fijo o "Una vez por turno" (en producto)
IF OBJECT_ID('AUTO_LOTE') IS NULL
CREATE TABLE AUTO_LOTE (
    id INT IDENTITY(1,1) PRIMARY KEY,
    parte_id INT NOT NULL,
    producto NVARCHAR(200) NOT NULL,
    lote NVARCHAR(100) NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_auto_lote_creado DEFAULT SYSDATETIME(),
    CONSTRAINT FK_auto_lote_parte FOREIGN KEY (parte_id) REFERENCES AUTO_PARTE(id),
    CONSTRAINT FK_auto_lote_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);

-- Casillas. valor: OK / NOK, SI / NO, el texto escrito o "teórico|real"
IF OBJECT_ID('AUTO_RESULTADO') IS NULL
CREATE TABLE AUTO_RESULTADO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    lote_id INT NOT NULL,
    punto_id INT NOT NULL,
    valor NVARCHAR(100) NOT NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_auto_resultado_creado DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_auto_resultado UNIQUE (lote_id, punto_id),
    CONSTRAINT FK_auto_resultado_lote FOREIGN KEY (lote_id) REFERENCES AUTO_LOTE(id) ON DELETE CASCADE,
    CONSTRAINT FK_auto_resultado_punto FOREIGN KEY (punto_id) REFERENCES AUTO_PUNTO(id),
    CONSTRAINT FK_auto_resultado_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);
GO

CREATE OR ALTER TRIGGER TR_AUTO_PARTE_HISTORIAL ON AUTO_PARTE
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
    SELECT NULL, @usuario, 'AUTO_PARTE', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
CREATE OR ALTER TRIGGER TR_AUTO_LOTE_HISTORIAL ON AUTO_LOTE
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
    SELECT NULL, @usuario, 'AUTO_LOTE', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
CREATE OR ALTER TRIGGER TR_AUTO_RESULTADO_HISTORIAL ON AUTO_RESULTADO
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
    SELECT NULL, @usuario, 'AUTO_RESULTADO', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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

-- Embolsadora (hoja "HOJA (2)"). Los puntos solo se cargan al crearla: después manda lo que se configure.
IF NOT EXISTS (SELECT 1 FROM AUTO_MAQUINA WHERE nombre = N'Embolsadora (EMB 1)')
BEGIN
    INSERT INTO AUTO_MAQUINA (nombre, registro, apartados, nombres) VALUES (N'Embolsadora (EMB 1)', N'RG.CTR.PRO.02',
        N'Tolvas;Embalaje y paletizado;Requisitos y parámetros',
        N'Quién llena las tolvas;Quién hace el embalaje y paletizado;Quién ajusta los equipos y vigila los parámetros');
    DECLARE @emb INT = SCOPE_IDENTITY();

    INSERT INTO AUTO_PUNTO (maquina_id, apartado, grupo, nombre, tipo, orden)
    SELECT @emb, p.apartado, p.grupo, p.nombre, p.tipo, p.orden
    FROM (VALUES
        (1, N'MC0 Cuerpos extraños', N'Materias primas (producto comestible)', N'OK', 10),
        (1, N'MC0 Cuerpos extraños', N'Materias auxiliares', N'OK', 20),
        (1, N'MC12 Integridad / roturas', N'Estado tolva', N'OK', 30),
        (1, N'MC12 Integridad / roturas', N'Estado cintas transportadoras', N'OK', 40),
        (1, N'MC12 Integridad / roturas', N'Estado de cintas cajones dosificadores', N'OK', 50),
        (1, N'MC12 Integridad / roturas', N'Estado cajones / tolvas dosificadoras', N'OK', 60),
        (1, N'MC12 Integridad / roturas', N'Estado herramientas', N'OK', 70),
        (1, N'MC12 Integridad / roturas', N'Estado frágiles', N'OK', 80),
        (1, N'MC12 Integridad / roturas', N'Presencia precinto en el equipo', N'OK', 90),
        (1, N'MC3 Trazabilidad parte', N'Materia prima (producto comestible)', N'OK', 100),
        (1, N'Parámetro de control', N'Limpieza plataforma', N'OK', 110),
        (1, N'Parámetro de control', N'Limpieza dosificadores', N'OK', 120),
        (1, N'Parámetro de control', N'Limpieza escalera', N'OK', 130),
        (1, N'Parámetro de control', N'Limpieza tolvas', N'OK', 140),
        (1, N'Parámetro de control', N'Estado limpieza del equipo', N'OK', 150),
        (1, N'Parámetro de control', N'Ausencia de restos de otras producciones', N'OK', 160),
        (1, N'Material devuelto a almacén - materias primas', N'Paletizado correcto', N'OK', 170),
        (1, N'Material devuelto a almacén - materias primas', N'Cajas identificadas', N'OK', 180),
        (1, N'Material devuelto a almacén - materias primas', N'Cartel "Para almacén" puesto', N'OK', 190),
        (2, N'MC3 Trazabilidad parte', N'Embalaje', N'OK', 200),
        (2, N'Parámetro de control', N'Número de unidades por embalaje según especificación', N'OK', 210),
        (2, N'Parámetro de control', N'Etiqueta embalaje', N'OK', 220),
        (2, N'Parámetro de control', N'Requisitos paletizado conforme especificaciones', N'OK', 230),
        (2, N'Material devuelto a almacén - embalajes y producto terminado', N'Paletizado correcto', N'OK', 240),
        (2, N'Material devuelto a almacén - embalajes y producto terminado', N'Cajas identificadas', N'OK', 250),
        (2, N'Material devuelto a almacén - embalajes y producto terminado', N'Cartel "Para almacén" puesto', N'OK', 260),
        (3, N'MC10 Alérgenos', N'¿Presencia de alérgenos?', N'SN', 300),
        (3, N'PCC2 Detector de metales', N'¿Envasamos mix gomas, mix fruit o lollipop?', N'SN', 310),
        (3, N'MC3 Trazabilidad parte', N'Bobinas', N'OK', 320),
        (3, N'MC3 Trazabilidad parte', N'Estuches cartón o tarros plástico', N'OK', 330),
        (3, N'MC9 Peso neto - requisito legal', N'Nº programa BIZERBA', N'TXT', 340),
        (3, N'MC9 Peso neto - requisito legal', N'Cantidad nominal BIZERBA', N'TXT', 350),
        (3, N'MC9 Peso neto - requisito legal', N'TS admitida BIZERBA', N'TXT', 360),
        (3, N'MC9 Peso neto - requisito legal', N'Envío estadística control peso', N'OK', 370),
        (3, N'MC9 Peso neto - requisito legal', N'Rechazador funciona correctamente', N'OK', 380),
        (3, N'MC9 Etiquetado - requisito legal', N'Nº programa etiquetado', N'TXT', 390),
        (3, N'MC9 Etiquetado - requisito legal', N'Lote impreso bolsa / estuche', N'TXT', 400),
        (3, N'MC9 Etiquetado - requisito legal', N'Caducidad impresa bolsa / estuche', N'TXT', 410),
        (3, N'MC9 Etiquetado - requisito legal', N'Código de barras impreso bolsa / estuche', N'TXT', 420),
        (3, N'MC9 Etiquetado - requisito legal', N'Código de barras en especificaciones', N'TXT', 430),
        (3, N'MC9 Etiquetado - requisito legal', N'Revisión etiquetado legible y sin cortes', N'OK', 440),
        (3, N'MC9 Etiquetado - requisito legal', N'Muestra solo etiquetado', N'OK', 450),
        (3, N'MC9 Etiquetado - requisito legal', N'Lote impreso caja', N'TXT', 460),
        (3, N'MC9 Etiquetado - requisito legal', N'Caducidad impresa caja', N'TXT', 470),
        (3, N'MC9 Etiquetado - requisito legal', N'Correcta lectura código barras bobina / estuche', N'OK', 480),
        (3, N'MC9 Etiquetado - requisito legal', N'Correcta lectura código barras embalaje', N'OK', 490),
        (3, N'MC9 Etiquetado - requisito legal', N'¿Se han desechado las etiquetas sobrantes (unidad de venta y embalaje)?', N'SN', 500),
        (3, N'Parámetro de control', N'Sellado superior', N'OK', 510),
        (3, N'Parámetro de control', N'Sellado inferior', N'OK', 520),
        (3, N'Parámetro de control', N'Sellado lateral', N'OK', 530),
        (3, N'Parámetro de control', N'Diseño bobina centrado', N'OK', 540),
        (3, N'Parámetro de control', N'Bolsas limpias', N'OK', 550),
        (3, N'Parámetro de control', N'Impresión textos centrado', N'OK', 560),
        (3, N'Biblioteca de muestras (1 al inicio y 1 al final del turno, por lote)', N'Envase vacío', N'OK', 570),
        (3, N'Biblioteca de muestras (1 al inicio y 1 al final del turno, por lote)', N'Envase lleno', N'OK', 580),
        (3, N'Biblioteca de muestras (1 al inicio y 1 al final del turno, por lote)', N'Etiqueta del embalaje pegada en el parte', N'OK', 590)
    ) AS p(apartado, grupo, nombre, tipo, orden);

    UPDATE AUTO_PUNTO SET aviso_si = N'SI', aviso = N'Aplicar el protocolo de alérgenos y cumplimentar el registro de medidas especiales.'
    WHERE maquina_id = @emb AND nombre = N'¿Presencia de alérgenos?';
    UPDATE AUTO_PUNTO SET aviso_si = N'SI', aviso = N'Verificar el detector de metales y cumplimentar su registro.'
    WHERE maquina_id = @emb AND nombre = N'¿Envasamos mix gomas, mix fruit o lollipop?';
    UPDATE p SET compara_con = i.id FROM AUTO_PUNTO p
    JOIN AUTO_PUNTO i ON i.maquina_id = p.maquina_id AND i.nombre = N'Código de barras impreso bolsa / estuche'
    WHERE p.maquina_id = @emb AND p.nombre = N'Código de barras en especificaciones';
END
GO

-- Las tablas creadas antes de las casillas de 3 números
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_auto_punto_tipo' AND definition NOT LIKE '%TR3%')
BEGIN
    ALTER TABLE AUTO_PUNTO DROP CONSTRAINT CK_auto_punto_tipo;
    ALTER TABLE AUTO_PUNTO ADD CONSTRAINT CK_auto_punto_tipo CHECK (tipo IN (N'OK', N'SN', N'TXT', N'TR', N'TR3'));
END
GO

-- Obrador L1: columnas fijas y los mecánicos por columna, como en la hoja
IF NOT EXISTS (SELECT 1 FROM AUTO_MAQUINA WHERE nombre = N'Obrador L1')
BEGIN
    INSERT INTO AUTO_MAQUINA (nombre, registro, nombres, columnas, nota, mecanicos) VALUES (N'Obrador L1', N'RG.CTR.PRO.02',
        N'Nombre', N'Inicio;Después del descanso;Final',
        N'Inicio y Después del descanso: siempre. Final: cuando después de nuestro turno se pare la máquina. Teórica: la del parte de trabajo. Real: la que indica la máquina.', 0);
    DECLARE @obr INT = SCOPE_IDENTITY();

    INSERT INTO AUTO_PUNTO (maquina_id, apartado, grupo, nombre, tipo, una_vez, orden)
    SELECT @obr, 1, p.grupo, p.nombre, p.tipo, p.una_vez, p.orden
    FROM (VALUES
        (N'MC10 Protocolo alérgenos', N'¿Aplicamos protocolo de alérgenos?', N'SN', 1, 10),
        (N'MC10 Protocolo alérgenos', N'Cacahuete (huevos relleno cacahuete)', N'SN', 1, 11),
        (N'MC10 Protocolo alérgenos', N'Gluten (figuras relleno galleta)', N'SN', 1, 12),
        (N'MC0 Cuerpos extraños', N'Materias primas', N'OK', 0, 20),
        (N'MC12 Integridad / roturas / faltas', N'Estado moldes', N'OK', 1, 30),
        (N'MC12 Integridad / roturas / faltas', N'Estado placas / cubetas', N'OK', 1, 40),
        (N'MC12 Integridad / roturas / faltas', N'Estado de cubos', N'OK', 1, 50),
        (N'MC12 Integridad / roturas / faltas', N'Estado útiles manuales', N'OK', 1, 60),
        (N'MC12 Integridad / roturas / faltas', N'Estado herramientas', N'OK', 1, 70),
        (N'MC12 Integridad / roturas / faltas', N'Presencia precinto', N'OK', 1, 80),
        (N'Estado de limpieza', N'Awema', N'OK', 1, 90),
        (N'Estado de limpieza', N'Depósito ATP relleno', N'OK', 1, 100),
        (N'Estado de limpieza', N'Depósito fondant', N'OK', 1, 110),
        (N'Estado de limpieza', N'Depósito ATP chocolate', N'OK', 1, 120),
        (N'Estado de limpieza', N'Línea', N'OK', 1, 130),
        (N'Programas', N'Nombre programa - Awema', N'TR', 0, 140),
        (N'Programas', N'Nombre programa - Línea', N'TR', 0, 150),
        (N'MC4 Cuerpos extraños', N'Filtro Solich', N'OK', 0, 160),
        (N'MC6 Cuerpos extraños', N'Filtros Awema', N'OK', 0, 170),
        (N'MC6 Cuerpos extraños', N'Filtros relleno', N'OK', 0, 180),
        (N'MC7 Integridad / roturas', N'Cuchilla rasuradora', N'OK', 0, 190),
        (N'Parámetro de control', N'Choco Solich - temperatura °C', N'TR', 0, 200),
        (N'Parámetro de control', N'Choco Awema - temperatura °C', N'TR', 0, 210),
        (N'Parámetro de control', N'Relleno atemperadora - temperatura °C', N'TR', 0, 220),
        (N'Parámetro de control', N'Relleno Awema - temperatura °C', N'TR', 0, 230),
        (N'Parámetro de control', N'Frío - temperatura °C', N'TR3', 0, 240),
        (N'Parámetro de control', N'Calientamoldes - temperatura °C', N'TR', 0, 250),
        (N'Parámetro de control', N'Velocidad línea moldes/minuto', N'TR', 0, 260),
        (N'Parámetro de control', N'Vibración correcta', N'OK', 0, 270),
        (N'MC3 Formulación / trazabilidad', N'Cantidad choco - %', N'TR', 0, 280),
        (N'MC3 Formulación / trazabilidad', N'Cantidad relleno - %', N'TR', 0, 290),
        (N'MC3 Formulación / trazabilidad', N'Materias primas y lotes asignados', N'OK', 0, 300),
        (N'Control del producto', N'Boquillas centradas', N'OK', 1, 310),
        (N'Control del producto', N'Peso uniforme', N'OK', 1, 320),
        (N'Control del producto', N'Distribución capas', N'OK', 1, 330),
        (N'Control del producto', N'Sin rebaba', N'OK', 1, 340),
        (N'Control del producto', N'Color y brillo', N'OK', 1, 350),
        (N'Control del producto', N'Sabor estándar', N'OK', 1, 360),
        (N'Control del producto', N'Textura estándar', N'OK', 1, 370),
        (N'Intervención de mecánicos', N'Periodo (hora - hora)', N'TXT', 0, 380),
        (N'Intervención de mecánicos', N'Producto protegido', N'OK', 0, 390),
        (N'Intervención de mecánicos', N'Productos químicos', N'OK', 0, 400),
        (N'Intervención de mecánicos', N'Herramientas', N'OK', 0, 410),
        (N'Intervención de mecánicos', N'Piezas / elementos', N'OK', 0, 420),
        (N'Intervención de mecánicos', N'Limpieza', N'OK', 0, 430)
    ) AS p(grupo, nombre, tipo, una_vez, orden);

    UPDATE AUTO_PUNTO SET aviso_si = N'SI', aviso = N'Cumplimentar el registro de medidas especiales. Cacahuete: en huevos relleno cacahuete. Gluten: en figuras relleno galleta.'
    WHERE maquina_id = @obr AND nombre = N'¿Aplicamos protocolo de alérgenos?';

    -- En la hoja salen en gris en "Después del descanso" (la 2ª columna): no se rellenan ahí
    UPDATE AUTO_PUNTO SET sin_columnas = N'2'
    WHERE maquina_id = @obr AND nombre IN (N'Materias primas', N'Filtro Solich', N'Filtros Awema', N'Filtros relleno');
END
GO
-- Obrador L2
IF NOT EXISTS (SELECT 1 FROM AUTO_MAQUINA WHERE nombre = N'Obrador L2')
BEGIN
    INSERT INTO AUTO_MAQUINA (nombre, registro, nombres, columnas, nota, mecanicos) VALUES (N'Obrador L2', N'RG.CTR.PRO.02',
        N'Nombre', N'Inicio;Después del descanso;Final',
        N'Inicio y Después del descanso: siempre. Final: cuando después de nuestro turno se pare la máquina. Teórica: la del parte de trabajo. Real: la que indica la máquina.', 0);
    DECLARE @obr INT = SCOPE_IDENTITY();

    INSERT INTO AUTO_PUNTO (maquina_id, apartado, grupo, nombre, tipo, una_vez, orden)
    SELECT @obr, 1, p.grupo, p.nombre, p.tipo, p.una_vez, p.orden
    FROM (VALUES
        (N'MC10 Protocolo alérgenos', N'¿Aplicamos protocolo de alérgenos?', N'SN', 1, 10),
        (N'MC10 Protocolo alérgenos', N'Huevo: en bombones de turrón', N'SN', 1, 11),
        (N'MC10 Protocolo alérgenos', N'Cacahuete: en Minicups', N'SN', 1, 12),
        (N'MC10 Protocolo alérgenos',N'Gluten: en figuras relleno galleta',N'SN',1,13),
        (N'MC0 Cuerpos extraños', N'Materias primas', N'OK', 0, 20),
        (N'MC12 Integridad / roturas / faltas', N'Estado moldes', N'OK', 1, 30),
        (N'MC12 Integridad / roturas / faltas', N'Estado placas / cubetas', N'OK', 1, 40),
        (N'MC12 Integridad / roturas / faltas', N'Estado de cubos', N'OK', 1, 50),
        (N'MC12 Integridad / roturas / faltas', N'Estado útiles manuales', N'OK', 1, 60),
        (N'MC12 Integridad / roturas / faltas', N'Herramientas (Armario Awema)', N'OK', 1, 70),
        (N'MC12 Integridad / roturas / faltas', N'Presencia precinto', N'OK', 1, 80),
        (N'Estado de limpieza', N'Awema', N'OK', 1, 90),
        (N'Estado de limpieza', N'Depósito ATP relleno', N'OK', 1, 100),
        (N'Estado de limpieza', N'Depósito fondant', N'OK', 1, 110),
        (N'Estado de limpieza', N'Depósito ATP chocolate', N'OK', 1, 120),
        (N'Estado de limpieza', N'Línea', N'OK', 1, 130),
        (N'MC6 Cuerpos extraños', N'Filtros Awema', N'OK', 0, 140),
        (N'MC6 Cuerpos extraños', N'Filtro atemperadora - chocolate', N'OK', 0, 150),
        (N'MC6 Cuerpos extraños', N'Filtro atemperadora - relleno', N'OK', 0, 160),
        (N'Parámetro de control', N'Nombre programa - Awema', N'TR', 0, 170),
        (N'Parámetro de control', N'Choco Delver - temperatura °C', N'TR', 0, 180),
        (N'Parámetro de control', N'Choco Awema - temperatura °C', N'TR', 0, 190),
        (N'Parámetro de control', N'Relleno atemperadora - temperatura °C', N'TR', 0, 200),
        (N'Parámetro de control', N'Relleno Awema - temperatura °C', N'TR', 0, 210),
        (N'Parámetro de control', N'Frío - temperatura °C', N'TR3', 0, 220),
        (N'Parámetro de control', N'Calientamoldes - temperatura °C', N'TR', 0, 230),
        (N'Parámetro de control', N'Velocidad línea moldes/minuto', N'TR', 0, 240),
        (N'Parámetro de control', N'Vibración correcta', N'OK', 0, 250),
        (N'MC3 Formulación / trazabilidad', N'Cantidad choco - %', N'TR', 0, 260),
        (N'MC3 Formulación / trazabilidad', N'Cantidad relleno - %', N'TR', 0, 270),
        (N'MC3 Formulación / trazabilidad', N'Materias primas y lotes asignados', N'OK', 0, 280),
        (N'Control del producto', N'Boquillas centradas', N'OK', 1, 290),
        (N'Control del producto', N'Peso uniforme', N'OK', 1, 300),
        (N'Control del producto', N'Distribución capas', N'OK', 1, 310),
        (N'Control del producto', N'Sin rebaba', N'OK', 1, 320),
        (N'Control del producto', N'Color y brillo', N'OK', 1, 340),
        (N'Control del producto', N'Sabor estándar', N'OK', 1, 350),
        (N'Control del producto', N'Textura estándar', N'OK', 1, 360),
        (N'Intervención de mecánicos', N'Periodo (hora - hora)', N'TXT', 0, 370),
        (N'Intervención de mecánicos', N'Producto protegido', N'OK', 0, 380),
        (N'Intervención de mecánicos', N'Productos químicos', N'OK', 0,390 ),
        (N'Intervención de mecánicos', N'Herramientas', N'OK', 0, 400),
        (N'Intervención de mecánicos', N'Piezas / elementos', N'OK', 0, 410),
        (N'Intervención de mecánicos', N'Limpieza', N'OK', 0, 420)
    ) AS p(grupo, nombre, tipo, una_vez, orden);

    UPDATE AUTO_PUNTO SET aviso_si = N'SI', aviso = N'Cumplimentar el registro de medidas especiales. Huevo: en bombones de turrón. Cacahuete: en Minicups. Gluten: en figuras relleno galleta.'
    WHERE maquina_id = @obr AND nombre = N'¿Aplicamos protocolo de alérgenos?';

    -- En la hoja salen en gris en "Después del descanso" (la 2ª columna): no se rellenan ahí
    UPDATE AUTO_PUNTO SET sin_columnas = N'2'
    WHERE maquina_id = @obr AND nombre IN (N'Materias primas', N'Filtros Awema', N'Filtro atemperadora - chocolate', N'Filtro atemperadora - relleno');
END
GO
-- Obrador L4 (su hoja no tiene protocolo de alérgenos)
IF NOT EXISTS (SELECT 1 FROM AUTO_MAQUINA WHERE nombre = N'Obrador L4')
BEGIN
    INSERT INTO AUTO_MAQUINA (nombre, registro, nombres, columnas, nota, mecanicos) VALUES (N'Obrador L4', N'RG.CTR.PRO.02',
        N'Nombre', N'Inicio;Después del descanso;Final',
        N'Inicio y Después del descanso: siempre. Final: cuando después de nuestro turno se pare la máquina. Teórica: la del parte de trabajo. Real: la que indica la máquina.', 0);
    DECLARE @obr INT = SCOPE_IDENTITY();

    INSERT INTO AUTO_PUNTO (maquina_id, apartado, grupo, nombre, tipo, una_vez, orden)
    SELECT @obr, 1, p.grupo, p.nombre, p.tipo, p.una_vez, p.orden
    FROM (VALUES
        (N'MC0 Cuerpos extraños', N'Materias primas', N'OK', 0, 10),
        (N'MC12 Integridad / roturas / faltas', N'Estado moldes', N'OK', 1, 20),
        (N'MC12 Integridad / roturas / faltas', N'Estado placas / cubetas', N'OK', 1, 30),
        (N'MC12 Integridad / roturas / faltas', N'Estado de cubos', N'OK', 1, 40),
        (N'MC12 Integridad / roturas / faltas', N'Estado útiles manuales', N'OK', 1, 50),
        (N'MC12 Integridad / roturas / faltas', N'Presencia precinto', N'OK', 1, 60),
        (N'MC12 Integridad / roturas / faltas', N'Integridad resistencias túnel calientamoldes', N'OK', 1, 70),
        (N'Estado de limpieza', N'Awema', N'OK', 1, 80),
        (N'Estado de limpieza', N'Depósito chocolate', N'OK', 1, 90),
        (N'Estado de limpieza', N'Línea', N'OK', 1, 100),
        (N'MC6 Cuerpos extraños', N'Filtros Awema', N'OK', 0, 110),
        (N'MC6 Cuerpos extraños', N'Filtro atemperadora - chocolate', N'OK', 0, 120),
        (N'Parámetro de control', N'Nombre programa - Awema', N'TR', 0, 130),
        (N'Parámetro de control', N'Choco Awema - temperatura °C', N'TR', 0, 140),
        (N'Parámetro de control', N'Choco atemperadora - temperatura °C', N'TR', 0, 150),
        (N'Parámetro de control', N'Frío - temperatura °C', N'TR3', 0, 160),
        (N'Parámetro de control', N'Calientamoldes - temperatura °C', N'TR', 0, 170),
        (N'Parámetro de control', N'Velocidad línea moldes/minuto', N'TR', 0, 180),
        (N'Parámetro de control', N'Vibración correcta', N'OK', 0, 190),
        (N'MC3 Formulación / trazabilidad', N'Cantidad choco - %', N'TR', 0, 200),
        (N'MC3 Formulación / trazabilidad', N'Cantidad relleno - %', N'TR', 0, 210),
        (N'MC3 Formulación / trazabilidad', N'Materias primas y lotes asignados', N'OK', 0, 220),
        (N'Control del producto', N'Boquillas centradas', N'OK', 1, 230),
        (N'Control del producto', N'Peso uniforme', N'OK', 1, 240),
        (N'Control del producto', N'Sin rebaba', N'OK', 1, 250),
        (N'Control del producto', N'Color y brillo', N'OK', 1, 260),
        (N'Control del producto', N'Sabor estándar', N'OK', 1, 270),
        (N'Control del producto', N'Textura estándar', N'OK', 1, 280),
        (N'Intervención de mecánicos', N'Periodo (hora - hora)', N'TXT', 0, 290),
        (N'Intervención de mecánicos', N'Producto protegido', N'OK', 0, 300),
        (N'Intervención de mecánicos', N'Productos químicos', N'OK', 0, 310),
        (N'Intervención de mecánicos', N'Herramientas', N'OK', 0, 320),
        (N'Intervención de mecánicos', N'Piezas / elementos', N'OK', 0, 330),
        (N'Intervención de mecánicos', N'Limpieza', N'OK', 0, 340)
    ) AS p(grupo, nombre, tipo, una_vez, orden);

    -- En la hoja salen en gris en "Después del descanso" (la 2ª columna): no se rellenan ahí
    UPDATE AUTO_PUNTO SET sin_columnas = N'2'
    WHERE maquina_id = @obr AND nombre IN (N'Materias primas', N'Filtros Awema', N'Filtro atemperadora - chocolate');
END
GO

-- Permisos: "Autocontroles" (configurarlos en el escritorio) y "Tablet" (rellenarlos en la web, en las máquinas).
-- La primera vez, "Autocontroles" se le pone a quien ya tiene Calidad; se quita en Gestión de Usuarios.
IF NOT EXISTS (SELECT 1 FROM ROL WHERE nombre = N'Autocontroles')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT INTO ROL (nombre) VALUES (N'Autocontroles');
    INSERT INTO USUARIO_ROL (usuario_id, rol_id, fabrica_id)
    SELECT ur.usuario_id, SCOPE_IDENTITY(), ur.fabrica_id
    FROM USUARIO_ROL ur JOIN ROL r ON r.id = ur.rol_id
    WHERE r.nombre = N'Calidad';
    COMMIT;
END
GO
IF NOT EXISTS (SELECT 1 FROM ROL WHERE nombre = N'Tablet')
    INSERT INTO ROL (nombre) VALUES (N'Tablet');
GO

-- Detector de metales (PCC2, registro MT-RG01): los detectores y los mm de sus testigos, como en cada hoja
IF OBJECT_ID('DETECTOR') IS NULL
CREATE TABLE DETECTOR (
    id INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL CONSTRAINT UQ_detector UNIQUE,
    ferrico DECIMAL(3,1) NOT NULL,
    no_ferrico DECIMAL(3,1) NOT NULL,
    inox DECIMAL(3,1) NOT NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_detector_activo DEFAULT 1
);
GO
IF NOT EXISTS (SELECT 1 FROM DETECTOR)
BEGIN
    INSERT INTO DETECTOR (nombre, ferrico, no_ferrico, inox, orden) VALUES
        (N'Embolsadora', 1.8, 2.0, 2.5, 1),
        (N'Línea 1', 1.8, 2.0, 2.5, 2),
        (N'Línea 2', 2.0, 2.5, 3.0, 3),
        (N'Línea 3 integrado (DET-1)', 1.8, 2.0, 2.5, 4),
        (N'Línea 3 auxiliar (DET-2)', 1.8, 2.0, 2.5, 5),
        (N'Línea 4', 1.8, 2.0, 2.5, 6),
        (N'Línea rocas / bañadora', 2.2, 2.5, 3.0, 7);
    -- De momento solo se usa el de la embolsadora; los demás quedan guardados con sus mm (activo = 1 para enseñarlos)
    UPDATE DETECTOR SET activo = 0 WHERE nombre <> N'Embolsadora';
END
GO
-- Cada fila de la hoja. motivos: los marcados, separados por ";". ferrico, no_ferrico, inox: 1 = OK, 0 = NOK
IF OBJECT_ID('DETECTOR_VERIFICACION') IS NULL
CREATE TABLE DETECTOR_VERIFICACION (
    id INT IDENTITY(1,1) PRIMARY KEY,
    detector_id INT NOT NULL,
    fecha DATE NOT NULL,
    hora TIME(0) NOT NULL,
    motivos NVARCHAR(300) NOT NULL,
    ferrico BIT NOT NULL,
    no_ferrico BIT NOT NULL,
    inox BIT NOT NULL,
    observaciones NVARCHAR(1000) NULL,
    programa NVARCHAR(100) NULL,
    nombre NVARCHAR(100) NOT NULL,
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_detector_verif_creado DEFAULT SYSDATETIME(),
    CONSTRAINT FK_detector_verif_detector FOREIGN KEY (detector_id) REFERENCES DETECTOR(id),
    CONSTRAINT FK_detector_verif_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);
GO
-- lote_id: el producto del autocontrol desde el que se apuntó (vacío si se hizo en la pantalla del detector)
IF COL_LENGTH('DETECTOR_VERIFICACION', 'lote_id') IS NULL
    ALTER TABLE DETECTOR_VERIFICACION ADD lote_id INT NULL
        CONSTRAINT FK_detector_verif_lote FOREIGN KEY REFERENCES AUTO_LOTE(id) ON DELETE SET NULL;
GO
CREATE OR ALTER TRIGGER TR_DETECTOR_VERIFICACION_HISTORIAL ON DETECTOR_VERIFICACION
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
    SELECT NULL, @usuario, 'DETECTOR_VERIFICACION', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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
