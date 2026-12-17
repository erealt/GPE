
-- Los análisis de productos que no son de ningún proveedor (fabricación propia) guardan su código de TenDB, y la
-- ficha del producto los enseña.
-- Se ejecuta después de analisis.sql, y se puede ejecutar más de una vez. No lleva USE: la base se elige con -d.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\analisis_producto_propio.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts analisis_producto_propio

IF COL_LENGTH('ANALISIS', 'producto_codigo') IS NULL
    ALTER TABLE ANALISIS ADD producto_codigo NVARCHAR(50) NULL;
GO
