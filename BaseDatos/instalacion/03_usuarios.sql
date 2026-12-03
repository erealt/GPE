-- GPE: usuarios de verdad (25/11/2026 y 01/12/2026), en la fábrica 1. Se ejecuta después de 02_datos_iniciales.sql
-- y se puede ejecutar más de una vez (cada vez vuelve a poner estas contraseñas).
--   admin          contraseña admin                  todos los roles (lo ve todo)
--   celia          contraseña celia@calidad          Calidad
--   alba           contraseña alba@calidad           Calidad
--   marcoantonio   contraseña marcoAntonio@almacen   Almacén y Trabajador
--   ana            contraseña ana@produccion          Trabajador   (Ana López, encargada de producción)
--   lidia          contraseña lidia@envasado          Trabajador   (Lidia Martínez, encargada de envasado final)
--   cati           contraseña cati@limpieza           Trabajador   (Cati Cantos, encargada de limpieza)
--   antonioraul    contraseña antonioRaul@planta      todos los roles, como admin (Antonio Raúl, jefe de planta)
-- El nombre tiene que ser igual que en la lista de responsables (PERSONA, en 02_datos_iniciales.sql):
-- así le salen sus acciones en la web. Un usuario puede tener varios roles separados por comas.
-- Los correos son provisionales (llegan a estelaretin10@gmail.com) hasta tener los de cada uno.
-- Cambiar las contraseñas al instalar en otro sitio (Despliegue\cambiar_clave.ps1 o BaseDatos\cambiar_clave.ps1).
--
-- No lleva USE: la base se elige al ejecutarlo (-d), o lo hace instalar.ps1. Con sqlcmd, usar -f 65001 (tildes).

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @fabrica INT = 1;

DECLARE @usuarios TABLE (usuario NVARCHAR(50), nombre NVARCHAR(100), email NVARCHAR(150), rol NVARCHAR(50), clave NVARCHAR(200));
INSERT INTO @usuarios (usuario, nombre, email, rol, clave) VALUES
    (N'admin',        N'Administrador', N'estelaretin10@gmail.com',              NULL,         -- NULL: todos los roles
     N'PBKDF2-SHA256$100000$0Tagh/HN0OeIUQgBeNrn2Q==$2MWgtJsNoz7ldhnVnA9paG+GlLG2cOOV7JOlSIpqUvY='),
    (N'celia',        N'Celia',         N'estelaretin10+celia@gmail.com',        N'Calidad',
     N'PBKDF2-SHA256$100000$GEoVTlu6aGXNikK5S0DeRQ==$hOGm757ZbiaUa7xwgTnrghW82xgydg/iP8kPOvfFaxM='),
    (N'alba',         N'Alba',          N'estelaretin10+alba@gmail.com',         N'Calidad',
     N'PBKDF2-SHA256$100000$SkGvaBlBFflPd2X7Rm0hkw==$9RBwzcHjKvKpsIbxUoYKhaV1J8lC0bez2FOPxcGGsdc='),
    (N'marcoantonio', N'Marco Antonio', N'estelaretin10+marcoantonio@gmail.com', N'Almacén,Trabajador',
     N'PBKDF2-SHA256$100000$3iHd6o+tLlr+GVLD79OEYQ==$QM4MJsJQmD4++U2JNI8kJrL4LzLiPDc1nr4v7cZxvCc='),
    (N'ana',          N'Ana López',     N'estelaretin10+ana@gmail.com',          N'Trabajador',
     N'PBKDF2-SHA256$100000$a1SgkNnDniRzqOmPYuLAwA==$J0joNJB3rFlBC53wYpv2AK0bcLLBwGJm5u8JWZBEncg='),
    (N'lidia',        N'Lidia Martínez', N'estelaretin10+lidia@gmail.com',       N'Trabajador',
     N'PBKDF2-SHA256$100000$UuSzAoXxd4s/HOVsvpqmvQ==$2Gvmk17fyXg/W6mQQuo0TiGuViRHRn3X27Q+7NzcCb0='),
    (N'cati',         N'Cati Cantos',   N'estelaretin10+cati@gmail.com',         N'Trabajador',
     N'PBKDF2-SHA256$100000$dMvdWG2LXKi8pgs/XE+CtA==$M8lcD4QwxWOy/Oj0k+0/GxjfQ8hT9JEYN7k/skn86tI='),
    (N'antonioraul',  N'Antonio Raúl',  N'estelaretin10+antonioraul@gmail.com',  NULL,         -- NULL: todos los roles
     N'PBKDF2-SHA256$100000$nHfIxzIABL7SfPw7sS7oow==$tg/aJ6mOCtxdkNuOG0Ymum1TIT+imKlbP31uEWklBWg=');

-- Cada usuario con cada uno de sus roles (NULL: todos)
DECLARE @roles TABLE (usuario NVARCHAR(50), rol NVARCHAR(50));
INSERT INTO @roles (usuario, rol)
SELECT u.usuario, LTRIM(RTRIM(s.value))
FROM @usuarios u
CROSS APPLY STRING_SPLIT(u.rol, N',') s
UNION ALL
SELECT u.usuario, NULL FROM @usuarios u WHERE u.rol IS NULL;

-- Si algún rol no coincide con la tabla ROL (pasa si el archivo se lee sin UTF-8), no se toca nada
IF EXISTS (SELECT 1 FROM @roles u WHERE u.rol IS NOT NULL AND NOT EXISTS (SELECT 1 FROM ROL r WHERE r.nombre = u.rol))
BEGIN
    RAISERROR(N'Algún rol de la lista no existe en la tabla ROL. Si usas sqlcmd, ejecútalo con -f 65001.', 16, 1);
    RETURN;
END

BEGIN TRANSACTION;

-- 1. Los nuevos se crean; a todos se les pone nombre, contraseña y se activan
INSERT INTO USUARIO (nombre, email, usuario, clave)
SELECT u.nombre, u.email, u.usuario, u.clave
FROM @usuarios u
WHERE NOT EXISTS (SELECT 1 FROM USUARIO us WHERE us.usuario = u.usuario);

UPDATE us SET nombre = u.nombre, clave = u.clave, activo = 1
FROM USUARIO us
JOIN @usuarios u ON u.usuario = us.usuario;

-- 2. Roles: admin todos; los demás, solo los suyos
DELETE ur
FROM USUARIO_ROL ur
JOIN USUARIO us ON us.id = ur.usuario_id
JOIN @usuarios u ON u.usuario = us.usuario
JOIN ROL r ON r.id = ur.rol_id
WHERE ur.fabrica_id = @fabrica
  AND u.rol IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM @roles x WHERE x.usuario = u.usuario AND x.rol = r.nombre);

INSERT INTO USUARIO_ROL (usuario_id, rol_id, fabrica_id)
SELECT DISTINCT us.id, r.id, @fabrica
FROM @roles u
JOIN USUARIO us ON us.usuario = u.usuario
JOIN ROL r ON u.rol IS NULL OR r.nombre = u.rol
WHERE NOT EXISTS (SELECT 1 FROM USUARIO_ROL ur
                  WHERE ur.usuario_id = us.id AND ur.rol_id = r.id AND ur.fabrica_id = @fabrica);

COMMIT;

-- Comprobación
SELECT us.id, us.usuario, us.nombre, us.activo, r.nombre AS rol
FROM USUARIO us
LEFT JOIN USUARIO_ROL ur ON ur.usuario_id = us.id AND ur.fabrica_id = @fabrica
LEFT JOIN ROL r ON r.id = ur.rol_id
ORDER BY us.activo DESC, us.usuario, r.nombre;
GO
