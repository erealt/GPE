-- Simulador de alérgenos: qué alérgenos hay en cada línea de fabricación (los marca calidad en el programa).
-- La línea es la sección de TenDB (dbo.tblSecciones, IdNumero). Se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\alergenos_linea.sql

IF OBJECT_ID('ALERGENO_LINEA') IS NULL
CREATE TABLE ALERGENO_LINEA (
    seccion INT NOT NULL,
    alergeno NVARCHAR(40) NOT NULL,
    CONSTRAINT PK_alergeno_linea PRIMARY KEY (seccion, alergeno)
);
