-- Nombre completo de los responsables de acciones (lista PERSONA), 16/12/2026. Solo lo ven así Antonio Raúl y
-- el administrador, en Acciones pendientes; lo que se guarda en las acciones no cambia.
-- Se ejecuta después de personas_responsables.sql y se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\personas_nombre_completo.sql
-- En el servidor: instalar-servidor.ps1 -InstanciaSql MSSQLSERVER -Scripts personas_nombre_completo

SET NOCOUNT ON;

DECLARE @completos TABLE (valor NVARCHAR(150) NOT NULL, completo NVARCHAR(100) NOT NULL);
INSERT INTO @completos (valor, completo) VALUES
    (N'Antonio Raúl', N'Antonio Raúl Sánchez Gómez'),
    (N'Ana López', N'Ana María López Sánchez'),
    (N'Lidia Martínez', N'Lidia Martínez Tobarra'),
    (N'Marco Antonio', N'Marco Antonio Martínez Serrano'),
    (N'Cati Cantos', N'Catalina Cantos Cuenca'),
    (N'Alba', N'Alba Cebrián Aguilar'),
    (N'Celia', N'Celia Huerta Martínez'),
    (N'Pepelu', N'José Sánchez Requena'),
    (N'Kekes', N'María Ángeles Milán Bautista'),
    (N'Carlos Zafra', N'Carlos Zafra Cantos'),
    (N'Diego', N'Diego López Soro'),
    (N'Diego L.', N'Diego López Soro'),
    (N'Esteban', N'Esteban Piera del Campo'),
    (N'Esteban P.', N'Esteban Piera del Campo');

UPDATE l SET descripcion = c.completo
FROM CALIDAD_LISTA l
JOIN @completos c ON c.valor = l.valor
WHERE l.lista = N'PERSONA';

SELECT valor, descripcion AS nombre_completo FROM CALIDAD_LISTA
WHERE lista = N'PERSONA' AND activo = 1 ORDER BY valor;
GO
