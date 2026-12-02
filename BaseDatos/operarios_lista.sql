USE GPE;
GO

-- Lista de operarios nueva (01/12/2026): la de la caja de herramientas de la rutina y la de
-- "Operarios causantes" de incidencias y NC. Los nombres que no están aquí se borran de la lista;
-- lo ya guardado con ellos (rondas, incidencias, NC) sigue saliendo igual, porque se guarda el texto.
-- Se puede ejecutar más de una vez.

MERGE CALIDAD_LISTA AS destino
USING (VALUES
    (N'PACO ANGOSTO', 1),
    (N'JUAN CARLOS ASUNCION', 2),
    (N'EMILIO BAIDEZ', 3),
    (N'DANIEL BORRAGAN', 4),
    (N'CATI LIMPIEZA', 5),
    (N'ALBA CEBRIAN', 6),
    (N'JUAN ANTONIO CEBRIAN', 7),
    (N'RAQUEL CORREOSO', 8),
    (N'LINA CUELLAR', 9),
    (N'VANESSA DELGADO', 10),
    (N'CRISTHIAN DIAZ', 11),
    (N'ISA EGIDO', 12),
    (N'MARIFE FERNANDEZ', 13),
    (N'BELEN OFICINA', 14),
    (N'ANA TENEDOR', 15),
    (N'EVA GIL', 16),
    (N'FRAN GOMEZ', 17),
    (N'MONZO', 18),
    (N'JOSE GUARDIOLA', 19),
    (N'ROCIO HEREDIA', 20),
    (N'ROCIO HERNANDEZ', 21),
    (N'CELIA HUERTA', 22),
    (N'MICA LIMPIEZA', 23),
    (N'MARIA BELEN IBAÑEZ', 24),
    (N'ASCEN LAJARA', 25),
    (N'MONICA LOPEZ', 26),
    (N'JUANI LOPEZ', 27),
    (N'LOLI LOPEZ', 28),
    (N'ANA LOPEZ', 29),
    (N'DIEGO LOPEZ', 30),
    (N'INES LORENZ', 31),
    (N'ANGEL MARTINEZ', 32),
    (N'ASUN MARTINEZ', 33),
    (N'SONIA MARTINEZ', 34),
    (N'MARCO ANTONIO MARTINEZ', 35),
    (N'LIDIA MARTINEZ', 36),
    (N'MARISA OFICINA', 37),
    (N'MAÑAS', 38),
    (N'INMA LIMPIEZA', 39),
    (N'FINA', 40),
    (N'JOSE ANTONIO MILAN', 41),
    (N'RAUL MURCIA', 42),
    (N'NAVALON', 43),
    (N'LAURA PEREZ', 44),
    (N'ESTEBAN PIERA', 45),
    (N'JOSE INSNAR PINZON', 46),
    (N'RAQUEL REDONDO', 47),
    (N'SILVIA RUANO', 48),
    (N'ISA RUANO', 49),
    (N'PEPA', 50),
    (N'ANTONIO RAUL SANCHEZ', 51),
    (N'PEPELU', 52),
    (N'OSCAR SANCHEZ', 53),
    (N'ANDRES SENDRA', 54),
    (N'FRAN TARRAGA', 55),
    (N'ALEJANDRO TERUEL', 56),
    (N'MANOLI LIMPIEZA', 57),
    (N'ESME OFICINA', 58),
    (N'APARADORAS', 59),
    (N'CARLOS OFICINA', 60),
    (N'ALBERTO ZAFRA', 61),
    (N'JOSE LOPEZ',62),
    (N'KEKES', 63),
    (N'TONI',64)
) AS nuevo (valor, orden)
ON destino.lista = N'OPERARIO' AND destino.valor = nuevo.valor
WHEN MATCHED THEN
    UPDATE SET activo = 1, orden = nuevo.orden
WHEN NOT MATCHED THEN
    INSERT (lista, valor, descripcion, orden, activo)
    VALUES (N'OPERARIO', nuevo.valor, NULL, nuevo.orden, 1)
WHEN NOT MATCHED BY SOURCE AND destino.lista = N'OPERARIO' THEN
    DELETE;
GO

SELECT valor FROM CALIDAD_LISTA WHERE lista = N'OPERARIO' AND activo = 1 ORDER BY valor;
GO
