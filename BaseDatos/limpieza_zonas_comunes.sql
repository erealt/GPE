-- Limpieza de zonas comunes (Excel RG-LP-01): las hojas GENERAL, OBRADOR L1 Y L2 y LINEA 3 Y LINEA 4.
-- Cada hoja es una pestaña; dentro van sus zonas (las cabeceras de la hoja) con sus elementos y su frecuencia.
-- Por cada mes: los días en que se ha limpiado cada elemento y lo que se apunta en INCIDENCIAS.
-- Se ejecuta después de no_conformidades.sql y se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\limpieza_zonas_comunes.sql

-- Cabeceras de la hoja ("COMUNES PLANTA BAJA"...). hoja: GENERAL, OBRADOR_L12 o LINEAS_L34
IF OBJECT_ID('LIMPIEZA_ZONA') IS NULL
CREATE TABLE LIMPIEZA_ZONA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    hoja NVARCHAR(20) NOT NULL,
    nombre NVARCHAR(100) NOT NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_limpieza_zona_activo DEFAULT 1,
    CONSTRAINT UQ_limpieza_zona UNIQUE (hoja, nombre),
    CONSTRAINT CK_limpieza_zona_hoja CHECK (hoja IN ('GENERAL', 'OBRADOR_L12', 'LINEAS_L34'))
);

-- Filas de la hoja. La frecuencia tal cual viene (DIARIO, SEMANAL, D-B, S-F...); solo se enseña.
-- "Paneles sanitarios AT" sale dos veces en OBRADOR L1 Y L2 (mensual y semestral): por eso la frecuencia va en la clave.
IF OBJECT_ID('LIMPIEZA_ELEMENTO') IS NULL
CREATE TABLE LIMPIEZA_ELEMENTO (
    id INT IDENTITY(1,1) PRIMARY KEY,
    zona_id INT NOT NULL,
    nombre NVARCHAR(150) NOT NULL,
    frecuencia NVARCHAR(20) NOT NULL,
    orden INT NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_limpieza_elemento_activo DEFAULT 1,
    CONSTRAINT UQ_limpieza_elemento UNIQUE (zona_id, nombre, frecuencia),
    CONSTRAINT FK_limpieza_elemento_zona FOREIGN KEY (zona_id) REFERENCES LIMPIEZA_ZONA(id)
);

-- Casilla marcada ese día: X = limpieza, P = parada, R = revisado (como se marcaba en la hoja)
IF OBJECT_ID('LIMPIEZA_HECHA') IS NULL
CREATE TABLE LIMPIEZA_HECHA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    elemento_id INT NOT NULL,
    fecha DATE NOT NULL,
    estado NCHAR(1) NOT NULL CONSTRAINT DF_limpieza_hecha_estado DEFAULT N'X',
    creado_por INT NOT NULL,
    creado_en DATETIME2 NOT NULL CONSTRAINT DF_limpieza_hecha_creado DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_limpieza_hecha UNIQUE (elemento_id, fecha),
    CONSTRAINT CK_limpieza_hecha_estado CHECK (estado IN (N'X', N'P', N'R')),
    CONSTRAINT FK_limpieza_hecha_elemento FOREIGN KEY (elemento_id) REFERENCES LIMPIEZA_ELEMENTO(id),
    CONSTRAINT FK_limpieza_hecha_usuario FOREIGN KEY (creado_por) REFERENCES USUARIO(id)
);

-- Columna INCIDENCIAS de la hoja: un texto por elemento y mes (mes = día 1)
IF OBJECT_ID('LIMPIEZA_INCIDENCIA') IS NULL
CREATE TABLE LIMPIEZA_INCIDENCIA (
    id INT IDENTITY(1,1) PRIMARY KEY,
    elemento_id INT NOT NULL,
    mes DATE NOT NULL,
    texto NVARCHAR(1000) NOT NULL,
    modificado_por INT NOT NULL,
    modificado_en DATETIME2 NOT NULL CONSTRAINT DF_limpieza_incidencia_modificado DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_limpieza_incidencia UNIQUE (elemento_id, mes),
    CONSTRAINT CK_limpieza_incidencia_mes CHECK (DAY(mes) = 1),
    CONSTRAINT FK_limpieza_incidencia_elemento FOREIGN KEY (elemento_id) REFERENCES LIMPIEZA_ELEMENTO(id),
    CONSTRAINT FK_limpieza_incidencia_usuario FOREIGN KEY (modificado_por) REFERENCES USUARIO(id)
);
GO

-- X / P / R en las bases creadas cuando la casilla solo era "limpio" (lo marcado queda como X)
IF COL_LENGTH('LIMPIEZA_HECHA', 'estado') IS NULL
    ALTER TABLE LIMPIEZA_HECHA ADD estado NCHAR(1) NOT NULL CONSTRAINT DF_limpieza_hecha_estado DEFAULT N'X'
        CONSTRAINT CK_limpieza_hecha_estado CHECK (estado IN (N'X', N'P', N'R'));
GO

-- Historial: igual que los de la rutina
CREATE OR ALTER TRIGGER TR_LIMPIEZA_HECHA_HISTORIAL ON LIMPIEZA_HECHA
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
    SELECT NULL, @usuario, 'LIMPIEZA_HECHA', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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

-- Historial: igual que los de la rutina
CREATE OR ALTER TRIGGER TR_LIMPIEZA_INCIDENCIA_HISTORIAL ON LIMPIEZA_INCIDENCIA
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
    SELECT NULL, @usuario, 'LIMPIEZA_INCIDENCIA', c.registro_id, c.accion, c.anteriores, c.nuevos, CURRENT_TRANSACTION_ID()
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

-- Zonas de cada hoja, en el orden de la hoja
INSERT INTO LIMPIEZA_ZONA (hoja, nombre, orden)
SELECT h.hoja, h.nombre, h.n
FROM (VALUES
    (1, 'GENERAL', N'COMUNES PLANTA BAJA'),
    (2, 'GENERAL', N'COMUNES PLANTA SUPERIOR'),
    (3, 'GENERAL', N'ZONA DEPOSITOS CHOCOLATE'),
    (4, 'GENERAL', N'EMBOLSADORA'),
    (5, 'GENERAL', N'CUBETAS - PALLETS - BASURAS'),
    (6, 'GENERAL', N'CUARTO TUNEL LAVADO'),
    (7, 'GENERAL', N'ARMARIO ATEMPERADO'),
    (8, 'GENERAL', N'CAMARA ATEMPERADO'),
    (9, 'GENERAL', N'ALMACEN PLANTA SUPERIOR'),
    (10, 'GENERAL', N'GENERAL'),
    (11, 'OBRADOR_L12', N'OBRADOR L1 Y L2'),
    (12, 'LINEAS_L34', N'OBRADOR L3 Y L4'),
    (13, 'LINEAS_L34', N'ENVASADO L3 Y L4')
) AS h (n, hoja, nombre)
WHERE NOT EXISTS (SELECT 1 FROM LIMPIEZA_ZONA z WHERE z.hoja = h.hoja AND z.nombre = h.nombre);

-- Elementos de cada zona, en el orden de la hoja
INSERT INTO LIMPIEZA_ELEMENTO (zona_id, nombre, frecuencia, orden)
SELECT z.id, h.nombre, h.frecuencia, h.n
FROM (VALUES
    (1, 'GENERAL', N'COMUNES PLANTA BAJA', N'DIARIO', N'Vestuarios M/F Suelo/Sanitario'),
    (2, 'GENERAL', N'COMUNES PLANTA BAJA', N'DIARIO', N'Pasillo vestuario'),
    (3, 'GENERAL', N'COMUNES PLANTA BAJA', N'DIARIO', N'Comedor'),
    (4, 'GENERAL', N'COMUNES PLANTA BAJA', N'DIARIO', N'Hall acceso producción (Alfombrilla)'),
    (5, 'GENERAL', N'COMUNES PLANTA BAJA', N'SEMANAL', N'Taquillas Ext. Vestuarios M/F'),
    (6, 'GENERAL', N'COMUNES PLANTA BAJA', N'SEMANAL', N'Hall acceso principal'),
    (7, 'GENERAL', N'COMUNES PLANTA BAJA', N'SEMANAL', N'Perfiles suelo'),
    (8, 'GENERAL', N'COMUNES PLANTA SUPERIOR', N'DIARIO', N'Vestuarios-M/F Suelo/Sanitario'),
    (9, 'GENERAL', N'COMUNES PLANTA SUPERIOR', N'SEMANAL', N'Escaleras y hall'),
    (10, 'GENERAL', N'COMUNES PLANTA SUPERIOR', N'SEMANAL', N'Oficinas'),
    (11, 'GENERAL', N'COMUNES PLANTA SUPERIOR', N'SEMANAL', N'Baños - Oficinas'),
    (12, 'GENERAL', N'COMUNES PLANTA SUPERIOR', N'SEMANAL', N'Baños - M/F'),
    (13, 'GENERAL', N'COMUNES PLANTA SUPERIOR', N'MENSUAL', N'Sala de juntas'),
    (14, 'GENERAL', N'ZONA DEPOSITOS CHOCOLATE', N'MENSUAL', N'Rincones y rodapies'),
    (15, 'GENERAL', N'ZONA DEPOSITOS CHOCOLATE', N'SEMANAL', N'Suelo'),
    (16, 'GENERAL', N'ZONA DEPOSITOS CHOCOLATE', N'SEMANAL', N'Bombas y retenes'),
    (17, 'GENERAL', N'ZONA DEPOSITOS CHOCOLATE', N'SEMESTRAL', N'Paneles sanitarios AT'),
    (18, 'GENERAL', N'ZONA DEPOSITOS CHOCOLATE', N'SEMESTRAL', N'Exteriores depósitos'),
    (19, 'GENERAL', N'EMBOLSADORA', N'MENSUAL', N'TOLVA 1'),
    (20, 'GENERAL', N'EMBOLSADORA', N'MENSUAL', N'TOLVA 2'),
    (21, 'GENERAL', N'EMBOLSADORA', N'MENSUAL', N'TOLVA 3'),
    (22, 'GENERAL', N'EMBOLSADORA', N'MENSUAL', N'TOLVA 4'),
    (23, 'GENERAL', N'EMBOLSADORA', N'MENSUAL', N'CINTAS TRANSPORTADORAS'),
    (24, 'GENERAL', N'EMBOLSADORA', N'MENSUAL', N'DOSIFICADORES'),
    (25, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'DIARIO', N'Cubetas linea 1'),
    (26, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'DIARIO', N'Cubetas linea 3'),
    (27, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'DIARIO', N'Cubos Linea 1 y 2'),
    (28, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'DIARIO', N'Cubos Linea 3'),
    (29, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'SEMANAL', N'Palets lisos linea 1 y 2'),
    (30, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'SEMANAL', N'Palets lisos linea 3'),
    (31, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'SEMANAL', N'Basura obrador L1 y L2'),
    (32, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'SEMANAL', N'Basura obrador L3 y L4'),
    (33, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'SEMANAL', N'Basura envasado L1 y L2'),
    (34, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'SEMANAL', N'Basura envasado L3'),
    (35, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'SEMANAL', N'Baldosas en uso L1 y L2'),
    (36, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'SEMANAL', N'Baldosas en uso L3 y L4'),
    (37, 'GENERAL', N'CUBETAS - PALLETS - BASURAS', N'MENSUAL', N'Palets agujeros'),
    (38, 'GENERAL', N'CUARTO TUNEL LAVADO', N'USO', N'Cuba'),
    (39, 'GENERAL', N'CUARTO TUNEL LAVADO', N'USO', N'Interior túnel lavado'),
    (40, 'GENERAL', N'CUARTO TUNEL LAVADO', N'USO', N'Cubeta descarga'),
    (41, 'GENERAL', N'CUARTO TUNEL LAVADO', N'SEMANAL', N'Exteriores'),
    (42, 'GENERAL', N'CUARTO TUNEL LAVADO', N'SEMANAL', N'Suelo y rodapies'),
    (43, 'GENERAL', N'CUARTO TUNEL LAVADO', N'SEMANAL', N'Palet productos'),
    (44, 'GENERAL', N'ARMARIO ATEMPERADO', N'SEMANAL', N'Exteriores'),
    (45, 'GENERAL', N'ARMARIO ATEMPERADO', N'SEMANAL', N'Interior'),
    (46, 'GENERAL', N'CAMARA ATEMPERADO', N'SEMANAL', N'Suelo'),
    (47, 'GENERAL', N'CAMARA ATEMPERADO', N'SEMANAL', N'Puertas'),
    (48, 'GENERAL', N'CAMARA ATEMPERADO', N'SEMANAL', N'Depositos dentro'),
    (49, 'GENERAL', N'ALMACEN PLANTA SUPERIOR', N'MENSUAL', N'Pasarela depósito 5'),
    (50, 'GENERAL', N'ALMACEN PLANTA SUPERIOR', N'MENSUAL', N'Pasarela depósito 4'),
    (51, 'GENERAL', N'ALMACEN PLANTA SUPERIOR', N'MENSUAL', N'Tapaderas depósito 5'),
    (52, 'GENERAL', N'ALMACEN PLANTA SUPERIOR', N'MENSUAL', N'Sala máquinas'),
    (53, 'GENERAL', N'ALMACEN PLANTA SUPERIOR', N'MENSUAL', N'Armario limpieza'),
    (54, 'GENERAL', N'ALMACEN PLANTA SUPERIOR', N'SEMESTRAL', N'Montacargas'),
    (55, 'GENERAL', N'ALMACEN PLANTA SUPERIOR', N'SEMESTRAL', N'Escaleras caracol'),
    (56, 'GENERAL', N'GENERAL', N'SEMANAL', N'Repisa ventana tienda'),
    (57, 'GENERAL', N'GENERAL', N'SEMANAL', N'Repisa ventana comedor'),
    (58, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'D-B, S-F', N'Suelo centro ENVOLVEDORAS'),
    (59, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'D-B, S-F', N'Suelo derech. ENVOLVEDORAS'),
    (60, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'D-B, S-F', N'Suelo izq. ENVOLVEDORAS'),
    (61, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'D-B, S-F', N'Suelo EMBOLSADORA'),
    (62, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'D-B, S-F', N'Escalera EMBOLSADORA'),
    (63, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'D-B, S-F', N'Suelo detrás EMBOLSADORA'),
    (64, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'D-B, S-F', N'Suelo acceso ALMACEN'),
    (65, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Pila lavado/alrededores'),
    (66, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Lavavajillas'),
    (67, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Mesa pila'),
    (68, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Mesa atemperadora'),
    (69, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Mesa aditivos'),
    (70, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Palet almíbar'),
    (71, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'AT choco L1 Filtro'),
    (72, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Superficies/Exteriores atemp. choco y relleno L1'),
    (73, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Superficies/Exteriores atemp. choco y relleno L2'),
    (74, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Superficies/Exteriores echadora Fondat'),
    (75, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Exteriores Awema 1'),
    (76, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Exteriores Awema 2'),
    (77, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Fregar suelo (todo menos zona tunel frio L1)'),
    (78, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Cinta detector L1'),
    (79, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Cinta detector L2'),
    (80, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Lavamanos rocas'),
    (81, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Lavamanos, fuente'),
    (82, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Mesa partes'),
    (83, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Suelo desmoldeo L1'),
    (84, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'DIARIO', N'Suelo desmoldeo L2'),
    (85, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Calefactores'),
    (86, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Fondant bomba'),
    (87, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Fregar Suelo zona tunel frio L1'),
    (88, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Puertas L1 Ob. Frio'),
    (89, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Puerta L2'),
    (90, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Puerta rellenos'),
    (91, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Armario atemperado'),
    (92, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Superficie tuneles L1'),
    (93, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Superficie tuneles L2'),
    (94, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Mamparas L1'),
    (95, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Mamparas L2'),
    (96, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Mamparas tunel L1'),
    (97, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Mamparas tunel L2'),
    (98, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Cintas y Guías L1'),
    (99, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Cintas y Guías L2'),
    (100, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Empujadores L1'),
    (101, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Empujadores L2'),
    (102, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Mamparas rasurador'),
    (103, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Equipo acoplamoldes'),
    (104, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Agitador helice y soporte'),
    (105, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'AT choco/relleno L1 Tuberías/Reten Superior/Bomba inferior'),
    (106, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'AT choco/relleno L2 Tuberías/Reten Superior/Bomba inferior'),
    (107, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Superficie tuneles calientamoles, pequeño frio L1'),
    (108, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Superficie tuneles calientamoles L2'),
    (109, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Tunel frio L1 bandejas'),
    (110, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Tunel frio L2 superf. inter.'),
    (111, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Escaleras'),
    (112, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Mangueras'),
    (113, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Estanteria fuente'),
    (114, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMANAL', N'Suelo deposito palets plástico/madera/cartón'),
    (115, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'CUADROS ELÉCTRICOS (encima y por detrás)'),
    (116, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'Paneles sanitarios AT'),
    (117, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 Mampara obrador'),
    (118, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 Mampara obrador'),
    (119, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'Mampara rellenos'),
    (120, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'Conducciones aereas'),
    (121, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 CINTAS TRANSPORTADORAS - Rodillos'),
    (122, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 CINTAS TRANS. - Quitar mamparas'),
    (123, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 CINTAS TRANS. - Empujadores'),
    (124, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 CINTAS TRANS. - Motores y retenes'),
    (125, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 CINTAS TRANS. - Rincones y huecos'),
    (126, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL CALIENTAMOLDES - Desmontar carcasa'),
    (127, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL CALIENTAMOLDES - Rodillos y cintas 60°C'),
    (128, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL CALIENTAMOLDES - Motores y retenes'),
    (129, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL CALIENTAMOLDES - Rincones y huecos'),
    (130, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 AWEMA - Mampara'),
    (131, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 AWEMA - Chasis equipo'),
    (132, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 AWEMA - Rodillos y cintas'),
    (133, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 AWEMA - Motores y retenes'),
    (134, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 AWEMA - Rincones y huecos'),
    (135, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 AWEMA - Conducciones aereas'),
    (136, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL FRIO - Guías'),
    (137, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL FRIO - Ascensores laterales'),
    (138, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL FRIO - Superficie'),
    (139, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL FRIO - Puertas mamparas'),
    (140, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL FRIO - Motores y retenes'),
    (141, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 TUNEL FRIO - Rincones y huecos'),
    (142, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 ATEMPERADORA CHOCO. - Conducciones'),
    (143, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 ATEMPERADORA CHOCO. - Supercicies'),
    (144, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 ATEMPERADORA CHOCO. - Motores y retenes'),
    (145, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 ATEMPERADORA RELLE. - Conducciones'),
    (146, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 ATEMPERADORA RELLE. - Supercicies'),
    (147, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 ATEMPERADORA RELLE. - Motores y retenes'),
    (148, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 DETECTOR - Rincones y huecos'),
    (149, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 DETECTOR - Rodillos y cintas'),
    (150, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L2 DETECTOR - Motores y retenes'),
    (151, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 CINTAS TRANSPORTADORAS - Rodillos'),
    (152, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 CINTAS TRANS. - Quitar mamparas'),
    (153, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 CINTAS TRANS. - Empujadores'),
    (154, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 CINTAS TRANS. - Motores y retenes'),
    (155, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 CINTAS TRANS. - Rincones y huecos'),
    (156, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL CALIENTAMOLDES - Desmontar carcasa'),
    (157, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL CALIENTAMOLDES - Rodillos y cintas 60°C'),
    (158, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL CALIENTAMOLDES - Motores y retenes'),
    (159, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL CALIENTAMOLDES - Rincones y huecos'),
    (160, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA - Mampara'),
    (161, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA - Chasis equipo'),
    (162, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA - Rodillos y cintas'),
    (163, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA - Motores y retenes'),
    (164, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA - Rincones y huecos'),
    (165, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA - Conducciones aereas'),
    (166, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA MINI - Mampara'),
    (167, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA MINI - Chasis equipo'),
    (168, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA MINI - Rodillos y cintas'),
    (169, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA MINI - Motores y retenes'),
    (170, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AWEMA MINI - Rincones y huecos'),
    (171, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 RASURADORA - Quitar mamaparas'),
    (172, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 RASURADORA - Rodillos y cintas'),
    (173, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 RASURADORA - Motores y retenes'),
    (174, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 RASURADORA - Rincones y huecos'),
    (175, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ACOPLADORA - Quitar mamparas'),
    (176, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ACOPLADORA - Equipo acople'),
    (177, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ACOPLADORA - Rodillos y cintas'),
    (178, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ACOPLADORA - Motores y retenes'),
    (179, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ACOPLADORA - Rincones y huecos'),
    (180, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL FRIO - Guías'),
    (181, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL FRIO - Ascensores laterales'),
    (182, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL FRIO - Superficie'),
    (183, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL FRIO - Puertas mamparas'),
    (184, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL FRIO - Motores y retenes'),
    (185, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 TUNEL FRIO - Rincones y huecos'),
    (186, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AGITADORA - Helice'),
    (187, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 AGITADORA - Soporte'),
    (188, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ATEMPERADORA CHOCO. - Conducciones'),
    (189, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ATEMPERADORA CHOCO. - Supercicies'),
    (190, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ATEMPERADORA CHOCO. - Motores y retenes'),
    (191, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ATEMPERADORA RELLE. - Conducciones'),
    (192, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ATEMPERADORA RELLE. - Supercicies'),
    (193, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ATEMPERADORA RELLE. - Motores y retenes'),
    (194, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ATEMPERADORA MINI - Deposito y conducciones'),
    (195, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 ATEMPERADORA MINI - Motores y retenes'),
    (196, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 DETECTOR - Rincones y huecos'),
    (197, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 DETECTOR - Rodillos y cintas'),
    (198, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 DETECTOR - Motores y retenes'),
    (199, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 DETECTOR AUX.- Rincones y huecos'),
    (200, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 DETECTOR AUX.- Rodillos y cintas'),
    (201, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'MENSUAL', N'L1 DETECTOR AUX.- Motores y retenes'),
    (202, 'OBRADOR_L12', N'OBRADOR L1 Y L2', N'SEMESTRAL', N'Paneles sanitarios AT'),
    (203, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Fregador'),
    (204, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Lavamanos'),
    (205, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Mesa y armario'),
    (206, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Mesa partes'),
    (207, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Suelo zona fregador'),
    (208, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Suelo pasillo puerta'),
    (209, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Suelo zona dosificado cintas'),
    (210, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Suelo zona L4'),
    (211, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Suelo zona AT L3'),
    (212, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Suelo zona AT L4'),
    (213, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'AT L3 choco exteriores'),
    (214, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'AT L3 relleno exteriores'),
    (215, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'AT L4 exteriores'),
    (216, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Cintas y guías L4'),
    (217, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Empujadores L4'),
    (218, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Exteriores AWEMA L4'),
    (219, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'DIARIO', N'Mamparas tunel L4'),
    (220, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Bandejas tunel L4'),
    (221, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Superficies tunel L4'),
    (222, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Mampara tolva crujiente'),
    (223, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Cintas linea obrador L3'),
    (224, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Cintas linea obrador L4'),
    (225, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Bandejas linea obrador'),
    (226, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Suelo detrás linea'),
    (227, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'AT L3 choco bomba'),
    (228, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'AT L3 choco manguera'),
    (229, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'AT L3 relleno bomba'),
    (230, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'AT L3 relleno manguera'),
    (231, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'AT L4 bomba'),
    (232, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'AT L4 manguera'),
    (233, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Deshadora grande'),
    (234, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Deshadora pequeña'),
    (235, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Puerta'),
    (236, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Mampara separadora'),
    (237, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Techo metacrilato L3'),
    (238, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'Zona corte de monedas L3'),
    (239, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'AWEMA L3'),
    (240, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'SEMANAL', N'AWEMA L4'),
    (241, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'Conducciones aereas'),
    (242, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'Paneles sanitarios AT'),
    (243, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'L3 Rodillos'),
    (244, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'L3 Cintas'),
    (245, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'L3 Guías blancas de cintas (desmontarlas)'),
    (246, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'L3 Bandejas'),
    (247, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'L3 Motores y retenes'),
    (248, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'L3 Rincones y huecos'),
    (249, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'TOLVA DE CRUJIENTES - Interior'),
    (250, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'TOLVA DE CRUJIENTES - Alrededores'),
    (251, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'TOLVA DE CRUJIENTES - Huecos y rincones'),
    (252, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'RODILLOS Y TOLVAS - Interior'),
    (253, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'RODILLOS Y TOLVAS - Alrededores'),
    (254, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'RODILLOS Y TOLVAS - Huecos y rincones'),
    (255, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'MENSUAL', N'CUADRO ELÉCTRICO (encima y por detrás)'),
    (256, 'LINEAS_L34', N'OBRADOR L3 Y L4', N'TRIMESTRAL', N'Desmontaje general de cintas L3 para acceder a los puntos conflictivos'),
    (257, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Fuente'),
    (258, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Suelo L4'),
    (259, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Cintas detector L4'),
    (260, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Suelo desmoldeo'),
    (261, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Suelo debajo linea'),
    (262, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Suelo central linea'),
    (263, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Suelo cortados'),
    (264, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'D-B, S-F', N'Suelo pasillo central'),
    (265, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'D-B, S-F', N'Suelo fondo nave'),
    (266, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Bandejas cortadores'),
    (267, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'DIARIO', N'Bandejas linea TSV'),
    (268, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Cintas tunel frío'),
    (269, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Superficie túneles'),
    (270, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Bandejas vistas linea frio L3'),
    (271, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Bandejas ocultas linea frio L3'),
    (272, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Cintas equipo corte'),
    (273, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Cintas equipo monedas'),
    (274, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Mampara cortadores'),
    (275, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Mampara monedas'),
    (276, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Detector metales L3'),
    (277, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Cintas TSV'),
    (278, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Mampara TSV'),
    (279, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Cajones rechazo'),
    (280, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Cintas flow pack'),
    (281, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Mampara flow pack'),
    (282, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Mesas acero inox.'),
    (283, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMANAL', N'Mesa muestras'),
    (284, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'MENSUAL', N'Cuadros electricos encima y por detrás'),
    (285, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'MENSUAL', N'FLOWPACK - Chasis'),
    (286, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'MENSUAL', N'FLOWPACK - Motores y retenes'),
    (287, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'MENSUAL', N'FLOWPACK - Mampara'),
    (288, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'MENSUAL', N'FLOWPACK - Huecos y rincones'),
    (289, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'MENSUAL', N'FLOWPACK - Rodillos y cintas'),
    (290, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'MENSUAL', N'BIZERBA PESADORA - Cajones de rechazos'),
    (291, 'LINEAS_L34', N'ENVASADO L3 Y L4', N'SEMESTRAL', N'Paneles sanitarios AT')
) AS h (n, hoja, zona, frecuencia, nombre)
JOIN LIMPIEZA_ZONA z ON z.hoja = h.hoja AND z.nombre = h.zona
WHERE NOT EXISTS (SELECT 1 FROM LIMPIEZA_ELEMENTO e
                  WHERE e.zona_id = z.id AND e.nombre = h.nombre AND e.frecuencia = h.frecuencia);
GO
