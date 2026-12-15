-- Rol Devoluciones (15/12/2026): lo que hacían Administración (alta, abono y cierre) y Transporte (recogida)
-- pasa a un solo rol. Administración se queda con la web y ve las devoluciones en consulta; Transporte,
-- solo con el DeCA. Los avisos por correo de la recogida y del abono van ahora al rol Devoluciones.
-- Quien tenía Administración o Transporte recibe también Devoluciones: después, quitárselo desde el apartado
-- Usuarios a quien no deba hacer devoluciones (el resultado final se lista al terminar).
-- Se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\rol_devoluciones.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts rol_devoluciones

IF NOT EXISTS (SELECT 1 FROM ROL WHERE nombre = N'Devoluciones')
    INSERT INTO ROL (nombre) VALUES (N'Devoluciones');
GO

-- Quien hacía pasos de devoluciones sigue pudiendo hacerlos
INSERT INTO USUARIO_ROL (usuario_id, rol_id, fabrica_id)
SELECT DISTINCT ur.usuario_id, nuevo.id, ur.fabrica_id
FROM USUARIO_ROL ur
JOIN ROL anterior ON anterior.id = ur.rol_id AND anterior.nombre IN (N'Administración', N'Transporte')
CROSS JOIN (SELECT id FROM ROL WHERE nombre = N'Devoluciones') nuevo
WHERE NOT EXISTS (
    SELECT 1 FROM USUARIO_ROL x
    WHERE x.usuario_id = ur.usuario_id AND x.rol_id = nuevo.id AND x.fabrica_id = ur.fabrica_id);
GO

-- El paso que lleva a cada fase lo hace Devoluciones (recibe el aviso): 2 recogida, 5 abono, 6 cierre.
-- La fase 1 también (el alta); las 3 y 4 siguen siendo del Almacén.
UPDATE ESTADO_DEVOLUCION
SET rol_responsable_id = (SELECT id FROM ROL WHERE nombre = N'Devoluciones')
WHERE fase IN (1, 2, 5, 6);
GO

-- Resultado: quién tiene qué
SELECT u.nombre AS usuario, STRING_AGG(r.nombre, N', ') WITHIN GROUP (ORDER BY r.nombre) AS roles
FROM USUARIO u
JOIN USUARIO_ROL ur ON ur.usuario_id = u.id
JOIN ROL r ON r.id = ur.rol_id
WHERE u.activo = 1
GROUP BY u.nombre
ORDER BY u.nombre;
GO
