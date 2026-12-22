-- Obrador L1, MC10 Protocolo alérgenos: además de la pregunta general, una casilla Sí/No para el cacahuete
-- y otra para el gluten (filas 7 y 8 de la hoja 1. OBRADOR L1.xlsx).
-- Se puede ejecutar más de una vez. No lleva USE: se elige la base de datos con -d.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\obrador_l1_alergenos.sql

INSERT INTO AUTO_PUNTO (maquina_id, apartado, grupo, nombre, tipo, una_vez, orden)
SELECT m.id, 1, N'MC10 Protocolo alérgenos', p.nombre, N'SN', 1, p.orden
FROM AUTO_MAQUINA m
CROSS JOIN (VALUES
    (N'Cacahuete (huevos relleno cacahuete)', 11),
    (N'Gluten (figuras relleno galleta)', 12)
) AS p(nombre, orden)
WHERE m.nombre = N'Obrador L1'
  AND NOT EXISTS (SELECT 1 FROM AUTO_PUNTO x WHERE x.maquina_id = m.id AND x.nombre = p.nombre);

SELECT p.grupo, p.nombre, p.tipo, p.orden
FROM AUTO_PUNTO p JOIN AUTO_MAQUINA m ON m.id = p.maquina_id
WHERE m.nombre = N'Obrador L1' AND p.activo = 1 AND p.grupo LIKE N'MC10%'
ORDER BY p.orden;
