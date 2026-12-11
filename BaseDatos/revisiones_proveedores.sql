USE GPE;
GO

-- Hoja REVISIONES del Excel CP-RG05: cambios hechos en la evaluación de proveedores.
-- Los datos del Excel se cargan solo si la tabla está vacía, así que se puede ejecutar más de una vez.
-- Con sqlcmd, usar -I -f 65001 (por las tildes).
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

IF NOT EXISTS (SELECT 1 FROM PROVEEDOR_REVISION)
BEGIN
    DECLARE @usuario INT = (SELECT TOP 1 id FROM USUARIO ORDER BY id);
    EXEC sp_set_session_context @key = N'usuario_id', @value = @usuario;   -- lo pide el trigger de historial
    INSERT INTO PROVEEDOR_REVISION (numero, fecha, modificacion)
    VALUES
    (7, '20210701', N'Alta proveedor aceites de las Heras'),
    (8, '20210101', N'Reevaluar el proveedor de leche Valimex por varios casos de adulteración de leche de origen PAKISTAN'),
    (9, '20220322', N'Proveedor Tubau, pasa tanto el proveedor como las materias primas de B a C, auditoría documental y revisión de todos los lotes en la recepción.'),
    (10, '20220415', N'Alerta salmonella huevos kinder'),
    (11, '20220209', N'Revisión por fraude del aceite de girasol por variación fuerte en el precio motivado por la escasez a consecuencia de la guerra de Ucrania. Alerta lecitina de soja con cacahuete'),
    (12, '20220630', N'Alerta salmonella en chocolate BARRY CALLEBAUT'),
    (13, '20220730', N'Alta VICORQUIMIA 138'),
    (14, '20221030', N'Alta AGRUDISPA 141'),
    (15, '20220228', N'Alta ROSHEN 145'),
    (16, '20220330', N'Alta PUCHOL 146 y PLIMON 147'),
    (17, '20230326', N'Revisión por una alerta en España por fraude en almendras con altos niveles de toxina importadas de Australia. Reevaluamos proveedores de almendra.'),
    (18, '20240215', N'Alta DULIA 164'),
    (19, '20240610', N'Revisión para establecer medidas adicionales para el control de proveedores de materias primas con cacao debido a la fuerte variación de precio experimentada.'),
    (20, '20241009', N'Alta PREMIUMTASTE 169'),
    (21, '20250114', N'Alta Lipsa 176 y EPBAR 177'),
    (22, '20250312', N'Alta TUKAN 178 y IFF 179'),
    (23, '20250324', N'Alta CAFÉ ORUS 180, BORGES 181 y NOVAPAN 182'),
    (24, '20250618', N'Alta TOFILM PACKAGING 183'),
    (25, '20250704', N'Alta FARTONS POLO 184, EL PEQUEÑO MOLINO 185, DIMMI MARKETS 186'),
    (26, '20250709', N'Alta IMCD 187'),
    (27, '20250711', N'Alta CALDIC IBERICA 188'),
    (28, '20250718', N'Alta DISPROQUIMIA 189'),
    (29, '20250730', N'Alta PISTACHOS DEL SOL 190, MILTONAS 191'),
    (30, '20250910', N'Alta CHOCODROP 192'),
    (31, '20250913', N'Alta MONER COCOA 193, OSKRI ORGANICS 194'),
    (32, '20251210', N'Alta BEURRESPA 200'),
    (33, '20260206', N'Alta DERIVADOS ESENCIALES DEL LIMON 201, SAFAYA 203'),
    (34, '20260206', N'Revisión por presencia de ocractoxina en vainilla proveniente de Madagascar. Nuestro proveedor ECOFRESCO nos confirma que no aplica pues el aroma de vainilla que nos suministran es de origen sintetico'),
    (35, '20260211', N'Alta SMURFIT WESTROK 204'),
    (36, '20260219', N'Alta DUPONT DISIGNY 205'),
    (37, '20260408', N'Alta DIFORTI');
END;
GO