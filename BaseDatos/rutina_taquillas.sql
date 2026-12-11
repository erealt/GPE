USE GPE;
GO

-- Taquillas en la rutina de calidad: una pestaña más, como Almacenes, con una columna TAQUILLAS y sus puntos.
-- Se ejecuta después de rutina_calidad.sql y se puede ejecutar más de una vez.

-- La planta TAQUILLAS en las bases creadas antes
IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = 'CK_rutina_seccion_planta' AND definition NOT LIKE '%TAQUILLAS%')
    ALTER TABLE RUTINA_SECCION DROP CONSTRAINT CK_rutina_seccion_planta;
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_rutina_seccion_planta')
    ALTER TABLE RUTINA_SECCION ADD CONSTRAINT CK_rutina_seccion_planta
        CHECK (planta IN ('BAJA', 'SUPERIOR', 'ALMACEN', 'TAQUILLAS'));
GO

-- A quién se le ha revisado la taquilla en cada revisión (operarios separados por comas)
IF COL_LENGTH('RUTINA_REVISION', 'taquillas') IS NULL
    ALTER TABLE RUTINA_REVISION ADD taquillas NVARCHAR(2000) NULL;
GO

-- Columna, detrás de todas
IF NOT EXISTS (SELECT 1 FROM RUTINA_SECCION WHERE nombre = N'TAQUILLAS')
    INSERT INTO RUTINA_SECCION (nombre, planta, seccion_calidad, orden)
    SELECT N'TAQUILLAS', 'TAQUILLAS', NULL, ISNULL(MAX(orden), 0) + 1 FROM RUTINA_SECCION;

-- Puntos, detrás de los demás
INSERT INTO RUTINA_PUNTO (nombre, numerico, mc_pcc_bpm, orden)
SELECT h.nombre, 0, NULL, (SELECT ISNULL(MAX(orden), 0) FROM RUTINA_PUNTO) + h.n
FROM (VALUES
    (1, N'Normas de uso taquilla'),
    (2, N'Nada fuera de la taquilla'),
    (3, N'Separación ropa trabajo y ropa calle'),
    (4, N'Ausencia líquidos/químicos'),
    (5, N'Ausencia de comida'),
    (6, N'Bata para almuerzo')
) AS h (n, nombre)
WHERE NOT EXISTS (SELECT 1 FROM RUTINA_PUNTO p WHERE p.nombre = h.nombre);

-- Plantilla: los 6 puntos se revisan en TAQUILLAS
INSERT INTO RUTINA_APLICA (punto_id, seccion_id)
SELECT p.id, s.id
FROM RUTINA_PUNTO p
CROSS JOIN RUTINA_SECCION s
WHERE s.nombre = N'TAQUILLAS'
  AND p.nombre IN (
        N'Normas de uso taquilla',
        N'Nada fuera de la taquilla',
        N'Separación ropa trabajo y ropa calle',
        N'Ausencia líquidos/químicos',
        N'Ausencia de comida',
        N'Bata para almuerzo')
  AND NOT EXISTS (SELECT 1 FROM RUTINA_APLICA a WHERE a.punto_id = p.id AND a.seccion_id = s.id);
GO
