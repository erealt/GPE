-- Quita NO_CONFORMIDAD.subseccion: ningún código la usa y no está en BaseDatos\instalacion.
-- No borra nada si la columna tiene algún valor.
IF COL_LENGTH('NO_CONFORMIDAD', 'subseccion') IS NOT NULL
BEGIN
    DECLARE @con INT;
    EXEC sp_executesql N'SELECT @n = COUNT(*) FROM NO_CONFORMIDAD WHERE subseccion IS NOT NULL', N'@n INT OUTPUT', @n = @con OUTPUT;
    IF @con > 0
        PRINT 'NO se quita: ' + CAST(@con AS VARCHAR(10)) + ' no conformidades tienen subseccion.';
    ELSE
    BEGIN
        ALTER TABLE NO_CONFORMIDAD DROP COLUMN subseccion;
        PRINT 'Columna NO_CONFORMIDAD.subseccion quitada.';
    END
END
ELSE PRINT 'NO_CONFORMIDAD.subseccion ya no existe.';
