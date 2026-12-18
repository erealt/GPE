-- Obrador L1: las casillas que en la hoja (1. OBRADOR L1.xlsx) salen en gris en "Después del descanso",
-- la 2ª columna, y por tanto no se rellenan ahí. Necesita la columna sin_columnas (autocontroles.sql).
-- Se puede ejecutar más de una vez. No lleva USE: se elige la base de datos con -d.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\obrador_l1_sale_en.sql

UPDATE p SET sin_columnas = N'2'
FROM AUTO_PUNTO p JOIN AUTO_MAQUINA m ON m.id = p.maquina_id
WHERE m.nombre = N'Obrador L1' AND p.activo = 1
  AND p.nombre IN (N'Materias primas', N'Filtro Solich', N'Filtros Awema', N'Filtros relleno');

SELECT p.grupo, p.nombre, p.sin_columnas
FROM AUTO_PUNTO p JOIN AUTO_MAQUINA m ON m.id = p.maquina_id
WHERE m.nombre = N'Obrador L1' AND p.activo = 1 AND p.sin_columnas IS NOT NULL
ORDER BY p.orden;
