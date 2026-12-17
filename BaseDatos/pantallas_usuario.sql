-- Pantallas quitadas a un usuario (17/12/2026): sus roles dicen qué ve, y en su ficha se desmarcan las que no.
-- Se puede ejecutar más de una vez. No lleva USE: la base se elige con -d.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\pantallas_usuario.sql

IF OBJECT_ID('USUARIO_PANTALLA_OCULTA') IS NULL
    CREATE TABLE USUARIO_PANTALLA_OCULTA (
        usuario_id INT NOT NULL,
        pantalla NVARCHAR(50) NOT NULL,
        CONSTRAINT PK_usuario_pantalla PRIMARY KEY (usuario_id, pantalla),
        CONSTRAINT FK_usuario_pantalla_usuario FOREIGN KEY (usuario_id) REFERENCES USUARIO(id) ON DELETE CASCADE
    );