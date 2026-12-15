
-- Cada análisis de materia prima se une con su producto y proveedor (PROVEEDOR_PRODUCTO), y la ficha del
-- producto lo enseña en "Análisis de Eurochoc".
-- Se ejecuta después de analisis.sql y proveedores.sql, y se puede ejecutar más de una vez.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\analisis_producto.sql
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d.
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts analisis_producto

IF COL_LENGTH('ANALISIS', 'proveedor_producto_id') IS NULL
    ALTER TABLE ANALISIS ADD proveedor_producto_id INT NULL
        CONSTRAINT FK_analisis_proveedor_producto FOREIGN KEY REFERENCES PROVEEDOR_PRODUCTO(id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_analisis_proveedor_producto')
    CREATE INDEX IX_analisis_proveedor_producto ON ANALISIS (proveedor_producto_id);
GO
