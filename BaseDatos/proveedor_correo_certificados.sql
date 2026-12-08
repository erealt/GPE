USE GPE;
GO

-- 1) PROVEEDOR.email: el correo al que se le piden los certificados.
-- 2) Pasa los certificados escritos como texto en PROVEEDOR.certificados ("IFS: 07/01/27 BRC: 22/12/26") a
--    PROVEEDOR_CERTIFICADO, cada uno con su fecha, para que GPE avise antes de que caduquen.
-- Se ejecuta después de proveedor_certificados.sql y proveedor_ensayo_auditoria_rfa.sql, y antes de publicar la
-- aplicación (lee la columna nueva). Se puede ejecutar más de una vez.
-- Con sqlcmd, usar -I -f 65001 (por las tildes).
--
-- Solo proveedores activos, y solo los que nunca han tenido certificados en la lista: lo que calidad haya puesto,
-- cambiado o quitado a mano no se toca. El texto se queda en PROVEEDOR.certificados.
-- Si el mismo certificado sale con dos fechas, se pasa solo la última.
-- Al final enseña lo que ha pasado y los proveedores activos que siguen sin certificados en la lista.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF COL_LENGTH('PROVEEDOR', 'email') IS NULL
    ALTER TABLE PROVEEDOR ADD email NVARCHAR(200) NULL;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @usuario INT = (SELECT TOP 1 id FROM USUARIO ORDER BY id);
EXEC sp_set_session_context @key = N'usuario_id', @value = @usuario;   -- lo pide el trigger de historial

DECLARE @encontrados TABLE (proveedor_id INT, nombre NVARCHAR(500), caduca DATE);

-- Busca la primera fecha dd/mm/aa o dd/mm/aaaa: lo de delante es el nombre, y sigue con lo que queda detrás
WITH textos AS (
    SELECT p.id, CAST(REPLACE(REPLACE(REPLACE(p.certificados, CHAR(13), ' '), CHAR(10), ' '), CHAR(9), ' ') AS NVARCHAR(500)) AS resto
    FROM PROVEEDOR p
    WHERE p.baja = 0 AND p.certificados IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM PROVEEDOR_CERTIFICADO c WHERE c.proveedor_id = p.id)
      AND NOT EXISTS (
            SELECT 1 FROM HISTORIAL_CAMBIOS h
            WHERE h.tabla_afectada = 'PROVEEDOR_CERTIFICADO'
              AND JSON_VALUE(COALESCE(h.valores_nuevos, h.valores_anteriores), '$.proveedor_id') = CAST(p.id AS NVARCHAR(20)))
),
partes AS (
    SELECT id, CAST(NULL AS NVARCHAR(500)) AS nombre, CAST(NULL AS NVARCHAR(10)) AS fecha, resto
    FROM textos
    UNION ALL
    SELECT t.id,
           CAST(LEFT(t.resto, x.pos - 1) AS NVARCHAR(500)),
           CAST(SUBSTRING(t.resto, x.pos, y.largo) AS NVARCHAR(10)),
           CAST(SUBSTRING(t.resto, x.pos + y.largo, 500) AS NVARCHAR(500))
    FROM partes t
    CROSS APPLY (SELECT NULLIF(PATINDEX('%[0-3][0-9]/[0-1][0-9]/[0-9][0-9]%', t.resto), 0) AS pos) x
    CROSS APPLY (SELECT CASE WHEN SUBSTRING(t.resto, x.pos, 10) LIKE '__/__/[0-9][0-9][0-9][0-9]' THEN 10 ELSE 8 END AS largo) y
    WHERE x.pos IS NOT NULL
)
INSERT INTO
 @encontrados (proveedor_id, nombre, caduca)
SELECT id,
       LTRIM(RTRIM(CASE WHEN RTRIM(nombre) LIKE '%[:-]' THEN LEFT(RTRIM(nombre), LEN(nombre) - 1) ELSE nombre END)),
       -- 3 = dd/mm/aa y 103 = dd/mm/aaaa
       CASE WHEN LEN(fecha) = 8 THEN TRY_CONVERT(DATE, fecha, 3) ELSE TRY_CONVERT(DATE, fecha, 103) END
FROM partes
WHERE fecha IS NOT NULL;

-- Los nombres mal escritos en el Excel, como en la lista de la aplicación (ProveedorServicio.NombresCertificado)
UPDATE @encontrados SET nombre = CASE
    WHEN nombre IN ('FSSC', 'FSSC 2200', 'FSSC22000') THEN 'FSSC 22000'
    WHEN nombre = 'IFSBROKER' THEN 'IFS BROKER'
    WHEN nombre = 'IFS vig' THEN 'IFS'
    ELSE nombre END;

INSERT INTO PROVEEDOR_CERTIFICADO (proveedor_id, nombre, caduca, creado_por)
SELECT proveedor_id, nombre, MAX(caduca), @usuario
FROM @encontrados
WHERE caduca IS NOT NULL AND nombre <> '' AND LEN(nombre) <= 100
GROUP BY proveedor_id, nombre;

PRINT CONCAT('Certificados pasados a la lista: ', @@ROWCOUNT);

SELECT DISTINCT p.numero, p.nombre AS proveedor, c.nombre AS certificado, c.caduca, p.certificados AS texto_excel
FROM @encontrados e
JOIN PROVEEDOR p ON p.id = e.proveedor_id
JOIN PROVEEDOR_CERTIFICADO c ON c.proveedor_id = p.id
ORDER BY p.nombre, c.nombre;

SELECT p.numero, p.nombre AS proveedor_activo_sin_certificados, p.certificados AS texto_excel
FROM PROVEEDOR p
WHERE p.baja = 0 AND NOT EXISTS (SELECT 1 FROM PROVEEDOR_CERTIFICADO c WHERE c.proveedor_id = p.id)
ORDER BY p.nombre;
GO
