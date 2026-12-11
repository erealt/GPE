USE GPE;
GO

-- Fecha en la que calidad quiere que se le avise del próximo ensayo de trazabilidad (campo "Avisar el" de la
-- ficha). Vacía: al año del último ensayo. Se puede ejecutar más de una vez.
IF COL_LENGTH('PROVEEDOR', 'ensayo_aviso') IS NULL
    ALTER TABLE PROVEEDOR ADD ensayo_aviso DATE NULL;
GO
