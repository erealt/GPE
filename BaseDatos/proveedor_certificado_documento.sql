USE GPE;
GO

-- PDF de los certificados que mandan los proveedores, guardados en la base de datos (como las fotos de las NC).
-- Cada uno queda con la fecha de caducidad que se puso al guardarlo, así se ve el historial de renovaciones.
-- Se ejecuta después de proveedor_certificados.sql y se puede ejecutar más de una vez.
-- Con sqlcmd, usar -I -f 65001 (por las tildes).
IF OBJECT_ID('PROVEEDOR_CERTIFICADO_DOCUMENTO') IS NULL
BEGIN
    CREATE TABLE PROVEEDOR_CERTIFICADO_DOCUMENTO (
        id INT IDENTITY(1,1) PRIMARY KEY,
        certificado_id INT NOT NULL,
        nombre_archivo NVARCHAR(260) NOT NULL,
        tamano_bytes INT NOT NULL,
        contenido VARBINARY(MAX) NOT NULL,
        caduca DATE NOT NULL,
        usuario_id INT NOT NULL,
        subido_en DATETIME2 NOT NULL CONSTRAINT DF_proveedor_certificado_documento_subido DEFAULT SYSDATETIME(),
        -- Si se quita el certificado de la lista, se van con él sus documentos
        CONSTRAINT FK_proveedor_certificado_documento_certificado FOREIGN KEY (certificado_id)
            REFERENCES PROVEEDOR_CERTIFICADO(id) ON DELETE CASCADE,
        CONSTRAINT FK_proveedor_certificado_documento_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id)
    );
    CREATE INDEX IX_proveedor_certificado_documento_certificado ON PROVEEDOR_CERTIFICADO_DOCUMENTO (certificado_id);
END;
GO
