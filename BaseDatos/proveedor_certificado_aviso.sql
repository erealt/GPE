USE GPE;
GO

-- Correos de aviso de certificados que caducan, enviados a los proveedores (GPE.Avisos --certificados).
-- Cada uno lleva un código que va en el asunto ([CERT-4F7K2Q]): con él se sabe de qué proveedor y certificado es una respuesta.
-- "caduca" es la fecha del certificado cuando se envió: al poner la fecha nueva empieza una cuenta nueva.
-- Se ejecuta después de proveedor_certificados.sql y se puede ejecutar más de una vez.
-- Con sqlcmd, usar -I -f 65001 (por las tildes).
IF OBJECT_ID('PROVEEDOR_CERTIFICADO_AVISO') IS NULL
BEGIN
    CREATE TABLE PROVEEDOR_CERTIFICADO_AVISO (
        id INT IDENTITY(1,1) PRIMARY KEY,
        certificado_id INT NOT NULL,
        codigo NVARCHAR(12) NOT NULL,
        caduca DATE NOT NULL,
        destinatario NVARCHAR(200) NOT NULL,
        enviado_en DATETIME2 NOT NULL CONSTRAINT DF_proveedor_certificado_aviso_enviado DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_proveedor_certificado_aviso_codigo UNIQUE (codigo),
        -- Si se quita el certificado de la lista, se van con él sus avisos
        CONSTRAINT FK_proveedor_certificado_aviso_certificado FOREIGN KEY (certificado_id)
            REFERENCES PROVEEDOR_CERTIFICADO(id) ON DELETE CASCADE
    );
    CREATE INDEX IX_proveedor_certificado_aviso_certificado ON PROVEEDOR_CERTIFICADO_AVISO (certificado_id, caduca);
END;
GO
