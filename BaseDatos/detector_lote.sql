-- Para una base que ya tiene el detector de metales: cada verificación guarda desde qué autocontrol se apuntó
-- lote_id: el producto del autocontrol desde el que se apuntó (vacío si se hizo en la pantalla del detector)
IF COL_LENGTH('DETECTOR_VERIFICACION', 'lote_id') IS NULL
    ALTER TABLE DETECTOR_VERIFICACION ADD lote_id INT NULL
        CONSTRAINT FK_detector_verif_lote FOREIGN KEY REFERENCES AUTO_LOTE(id) ON DELETE SET NULL;
GO
