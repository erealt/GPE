-- Limpieza de máquinas (Excel RG-LP-ENV01 a ENV20 y RG-LP-L301): una pestaña más, "Máquinas", dentro de la
-- limpieza de zonas comunes. Cada máquina es una zona de la hoja MAQUINAS, con su código del registro y el texto
-- de "SISTEMATICA Y FRECUENCIA"; sus columnas del Excel son los elementos, con la frecuencia que pone debajo.
-- Las marcas (X, P, R) y las incidencias van en las mismas tablas que las zonas comunes.
-- MABEN: "Producto a envasar", "Último producto envasado" y "Acciones correctoras" son texto, no casillas: no se
-- ponen (lo que haya que apuntar va en la incidencia del mes).
-- Se ejecuta después de limpieza_zonas_comunes.sql y se puede ejecutar más de una vez.
-- No lleva USE: se elige la base de datos al ejecutarlo, con -d. Con sqlcmd, usar -f 65001.
--   sqlcmd -S localhost -E -C -b -f 65001 -d miGPE -i BaseDatos\limpieza_maquinas.sql

-- La hoja MAQUINAS
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_limpieza_zona_hoja'
           AND definition NOT LIKE '%MAQUINAS%')
    ALTER TABLE LIMPIEZA_ZONA DROP CONSTRAINT CK_limpieza_zona_hoja;
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_limpieza_zona_hoja')
    ALTER TABLE LIMPIEZA_ZONA ADD CONSTRAINT CK_limpieza_zona_hoja
        CHECK (hoja IN ('GENERAL', 'OBRADOR_L12', 'LINEAS_L34', 'MAQUINAS'));

-- Código del registro (RG-LP-ENV01) y cómo se limpia; en las zonas comunes van vacíos
IF COL_LENGTH('LIMPIEZA_ZONA', 'codigo') IS NULL
    ALTER TABLE LIMPIEZA_ZONA ADD codigo NVARCHAR(20) NULL;
IF COL_LENGTH('LIMPIEZA_ZONA', 'sistematica') IS NULL
    ALTER TABLE LIMPIEZA_ZONA ADD sistematica NVARCHAR(MAX) NULL;
GO

-- Las máquinas, en el orden de los registros
MERGE LIMPIEZA_ZONA AS z
USING (VALUES
    (1, N'RG-LP-ENV01', N'MABEN', N'SISTEMATICA DE USO DE LAS TOLVAS:    
a) Tolvas 1 y 4: Para productos con surtido de 4 modelos excepto cremas de 1kg y 9kg o cuando no se pueda dosificar en proporciones iguales.
b) Tolva 1: Para gominolas
c) Tolva 2: Para rocas        
SISTEMATICAS Y FRECUENCIAS DE LIMPIEZA:    
1) DIARIAMENTE Y EN CADA CAMBIO DE PRODUCTOS ENVUELTOS:
a) Insuflar con aire todo el equipo para eliminar posibles restos de productos y de sus envolturas. (Aluminio, Plastico).
b) Barrer suelo.
c) Limpiar mordazas.
d) Limpiar vertical de sellado y superficie inferior.
2) SEMANALMENTE:
a) Barrer y fregar escalera y plataforma.
b) Fregar suelo perímetro embolsadora.
c) Limpiar mampara y chasis general del equipo.
d) Limpiar cinta salida embolsadora.
3) MENSUALMENTE (Registrado en RG-LP-01)
a) Desmontaje y limpieza de las cuatro tolvas.
b) Limpieza de las cuatro cintas transportadoras.
c) Desmontaje y limpieza de los dosificadores así como las cintas de los mismos.
4) GOMINOLAS TOLVA EXCLUSIVA Nº1:
4.1.) ANTES DE ENVASAR GOMINOLAS:
a) Si antes de llenar la tolva con las gominolas, esta se ha utilizado para otro producto (bombones envueltos), limpiar la tolva y las cintas de subida para eliminar los restos de tintas de los envoltorios.
b) Limpiar rodillos contacto directo bobina.
4.2.) DESPUES DE ENVASAR GOMINOLAS:
a) Insuflar con aire a presión por todo el equipo (cintas, tolvas, dosificadores, escalera, plataforma, etc.) para eliminar los restos de azúcar y gominolas que se quedan tras el envasado de las golosinas.
b) Tapar tolva con funda de plástico
c) Barrer y fregar suelo.'),
    (2, N'RG-LP-ENV02', N'ESC 1 - ESCARGOTS', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (3, N'RG-LP-ENV03', N'ESC 2 - ESCARGOTS', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (4, N'RG-LP-ENV04', N'MC3 - HUEVOS', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (5, N'RG-LP-ENV05', N'MC1 - FLECO', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (6, N'RG-LP-ENV06', N'MC2 - CREMAS', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (7, N'RG-LP-ENV07', N'FLO 1 - SYNCROPACK', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (8, N'RG-LP-ENV08', N'MIN - GD MINIBOMBÓN', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (9, N'RG-LP-ENV09', N'MON - MONEDAS', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (10, N'RG-LP-ENV10', N'NAP 1 - NAPOLITANA SAPAL', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (11, N'RG-LP-ENV11', N'NAP 2 - NAPOLITANA', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (12, N'RG-LP-ENV12', N'COR - CORTADOS', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (13, N'RG-LP-ENV13', N'MAYMA', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (14, N'RG-LP-ENV14', N'CURVA THINS Y STICKS', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (15, N'RG-LP-ENV15', N'EST 1 - COMETSAPACK', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (16, N'RG-LP-ENV16', N'LINEA ROCAS - BAÑADORA', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal. En las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (17, N'RG-LP-ENV17', N'FLO 3 - IMANPACK ROCAS', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (18, N'RG-LP-ENV18', N'EQUIPO BAÑADORA', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (19, N'RG-LP-ENV19', N'EQUIPO DESMOLDEO - MOLDE DOBLE', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (20, N'RG-LP-ENV20', N'MC4', N'SISTEMATICA Y FRECUENCIA:
1) DIARIO: Después de cada turno, eliminar en seco con pistola de aire y espátulas los restos de producto y/o materiales. Rascar y barrer el suelo. 
2) SEMANAL: Todo lo marcado como semanal con HIGIDEX/CLOROGEL, aclarar y secar. Hacerlo cuando se inicia el turno semanal.Las zonas de dificil acceso utilizar SIN RIESGO PARA EL EQUIPO la vaporeta.
3) PARADA PROLONGADA: Todo lo marcado como diario/semanal/mensual con HIGIDEX/CLOROGEL, aclarar y secar. 
4) COMPROBAR AUSENCIA DE PRODUCTOS QUÍMICOS: Sobre las superficies de alimentación y antes del aclarado, colocar una tira de pH y humedecerla en la superficie mojada del agua de aclarado, después comprobar el color en la carta de intervalos y sino se corresponde con el color de pH7 volver a aclarar y repetir la prueba hasta que sea así.'),
    (21, N'RG-LP-L301', N'L3 - MEZCLAS CRUJIENTES', N'SISTEMATICA Y FRECUENCIA:
1.	CAMBIOS DE PRODUCTO Y/O PARADA INFERIOR A UNA SEMANA
Limpieza a fondo de todos los elementos de la máquina, rasurar las tolvas, eliminar los restos con papel y comprobar que no haya restos de producto.
Limpieza de todos los exteriores con bayeta (USAR Y TIRAR), agua e HIGIDEX y CLOROGEL y secar con papel.
Quitar filtro tubería chocolate, limpiarlo y anotar incidencias.
Quitar las conducciones de llenado de las tolvas y limpiarlas en la pila con cepillo limpiatubos, dejar secar en vertical. Limpiar las salidas y poner tapones a las conducciones.
Limpiar carcasa.
Al reiniciar la producción de diferente producto hacer barrido con el mismo y desecharlo. RIESGO DE TROZOS DE ALERGENOS (BOLITAS CEREALES, GRANOS DE SESAMO, DADOS DE FRUTAS…). Verificación de limpieza y barrido por operario/a envasado.
2.	LIMPIEZA ESPECIAL AUSENCIA ALÉRGENO GLUTEN Y SESAMO EN CORTADOS. DESPUÉS DE FABRICACIÓN SI VA A HABER PARADA DE VACACIONES O PARADA SUPERIOR A UN MES
Limpieza a fondo de todos los elementos de la máquina las tolvas se rasuran y se lavan con agua e HIGIDEX y CLOROGEL, comprobar con tira de pH (6,5-7,2) la ausencia de restos de químicos, después se secan todos los elementos y se vuelven a colocar.
Limpieza de todos los exteriores con agua e HIGIDEX y CLOROGEL aclarando después con agua y secando con papel.
Quitar las conducciones de llenado de las tolvas y limpiarlas en la pila con cepillo limpiatubos, dejar secar en vertical. Limpiar las salidas y poner tapones a las conducciones.
Limpiar carcasa.
Al reiniciar la producción de diferente producto hacer barrido con el mismo y desecharlo. RIESGO DE TROZOS DE ALERGENOS (BOLITAS CEREALES, GRANOS DE SESAMO, DADOS DE FRUTAS…). Verificación de limpieza y barrido por operario/a envasado.
Limpiar carcasa.')
) AS m (orden, codigo, nombre, sistematica)
ON z.hoja = 'MAQUINAS' AND z.codigo = m.codigo
WHEN MATCHED THEN UPDATE SET nombre = m.nombre, sistematica = m.sistematica
WHEN NOT MATCHED THEN INSERT (hoja, nombre, orden, codigo, sistematica)
    VALUES ('MAQUINAS', m.nombre, m.orden, m.codigo, m.sistematica);
GO

-- Las columnas de cada registro. Frecuencia tal cual pone el Excel (DIARIO, SEMANAL, FIN. PROD., QUINCENAL...);
-- la L301 no pone frecuencia.
INSERT INTO LIMPIEZA_ELEMENTO (zona_id, nombre, frecuencia, orden)
SELECT z.id, e.nombre, e.frecuencia, e.orden
FROM (VALUES
    (N'RG-LP-ENV01', 1, N'DIARIO', N'ESTADO DE LIMPIEZA CORRECTO'),
    (N'RG-LP-ENV01', 2, N'DIARIO', N'SISTEMATICA: 1, 2 Y 4'),
    (N'RG-LP-ENV01', 3, N'DIARIO', N'INSUFLAR CON AIRE'),
    (N'RG-LP-ENV01', 4, N'DIARIO', N'ELEMENTOS FRAGILES CORRECTOS'),
    (N'RG-LP-ENV01', 5, N'DIARIO', N'DEFICIT DE PIEZAS O FUGA DE GRASA Y/O ACEITE'),
    (N'RG-LP-ENV01', 6, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV02', 1, N'DIARIO', N'PLATO DE ALIMENTACION'),
    (N'RG-LP-ENV02', 2, N'DIARIO', N'SUPERFICIES ALIMENTACION'),
    (N'RG-LP-ENV02', 3, N'DIARIO', N'PINZAS SUJECIÓN'),
    (N'RG-LP-ENV02', 4, N'DIARIO', N'CINTA SALIDA'),
    (N'RG-LP-ENV02', 5, N'SEMANAL', N'MAMPARA'),
    (N'RG-LP-ENV02', 6, N'SEMANAL', N'ALIMENTADOR BOBINA'),
    (N'RG-LP-ENV02', 7, N'SEMANAL', N'CHASIS GENERAL'),
    (N'RG-LP-ENV02', 8, N'MENSUAL', N'DEBAJO ALIMENTADOR BOBINA'),
    (N'RG-LP-ENV02', 9, N'MENSUAL', N'ZONA RODILLOS FRONTAL Y TRASERA'),
    (N'RG-LP-ENV02', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV03', 1, N'DIARIO', N'PLATO DE ALIMENTACION'),
    (N'RG-LP-ENV03', 2, N'DIARIO', N'SUPERFICIES ALIMENTACION'),
    (N'RG-LP-ENV03', 3, N'DIARIO', N'PINZAS SUJECIÓN'),
    (N'RG-LP-ENV03', 4, N'DIARIO', N'CINTA SALIDA'),
    (N'RG-LP-ENV03', 5, N'SEMANAL', N'MAMPARA'),
    (N'RG-LP-ENV03', 6, N'SEMANAL', N'ALIMENTADOR BOBINA'),
    (N'RG-LP-ENV03', 7, N'SEMANAL', N'CHASIS GENERAL'),
    (N'RG-LP-ENV03', 8, N'MENSUAL', N'DEBAJO ALIMENTADOR BOBINA'),
    (N'RG-LP-ENV03', 9, N'MENSUAL', N'ZONA RODILLOS FRONTAL Y TRASERA'),
    (N'RG-LP-ENV03', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV04', 1, N'DIARIO', N'TOLVA LLENADO'),
    (N'RG-LP-ENV04', 2, N'DIARIO', N'REJILLA ALIMENTACION DEBAJO TOLVA'),
    (N'RG-LP-ENV04', 3, N'DIARIO', N'CINTA DE ALIMENTACION'),
    (N'RG-LP-ENV04', 4, N'DIARIO', N'BANDEJA EXTRAIBLE DEBAJO TOLVA'),
    (N'RG-LP-ENV04', 5, N'DIARIO', N'PINZAS RECOGE BOMBONES Y BOBINA'),
    (N'RG-LP-ENV04', 6, N'SEMANAL', N'ESTRUCTURA EQUIPO DEBAJO TOLVA'),
    (N'RG-LP-ENV04', 7, N'SEMANAL', N'MAMPARA Y CINTA SALIDA'),
    (N'RG-LP-ENV04', 8, N'MENSUAL', N'CHASIS EN GENERAL'),
    (N'RG-LP-ENV04', 9, N'MENSUAL', N'ZONA CONFLICTIVA ACUMULACION RESTOS'),
    (N'RG-LP-ENV04', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV05', 1, N'DIARIO', N'CINTA ALIMENTACION AZUL'),
    (N'RG-LP-ENV05', 2, N'DIARIO', N'CINTA BLANCA 1 Y GUIAS'),
    (N'RG-LP-ENV05', 3, N'DIARIO', N'CINTA BLANCA 2 Y GUIAS'),
    (N'RG-LP-ENV05', 4, N'DIARIO', N'CINTA BLANCA 3 Y GUIAS'),
    (N'RG-LP-ENV05', 5, N'DIARIO', N'CINTA BLANCA 4 FINAL'),
    (N'RG-LP-ENV05', 6, N'DIARIO', N'PINZAS ENVOLTURA Y DEBAJO'),
    (N'RG-LP-ENV05', 7, N'DIARIO', N'VACIAR BANDEJAS BAJO CINTAS DIARIO'),
    (N'RG-LP-ENV05', 8, N'MENSUAL', N'CHASIS EN GENERAL Y MAMPARA'),
    (N'RG-LP-ENV05', 9, N'MENSUAL', N'ZONA ACUMULACION RESTOS (MOTORES Y RODILLOS)'),
    (N'RG-LP-ENV05', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV06', 1, N'DIARIO', N'CINTA ALIMENTACION AZUL'),
    (N'RG-LP-ENV06', 2, N'DIARIO', N'CINTA AZUL 1 Y GUIAS'),
    (N'RG-LP-ENV06', 3, N'DIARIO', N'CINTA AZUL 2 Y GUIAS'),
    (N'RG-LP-ENV06', 4, N'DIARIO', N'CINTA AZUL 3 Y GUIAS'),
    (N'RG-LP-ENV06', 5, N'DIARIO', N'CINTA 4 BLANCA FINAL'),
    (N'RG-LP-ENV06', 6, N'DIARIO', N'PINZAS ENVOLTURA Y DEBAJO'),
    (N'RG-LP-ENV06', 7, N'DIARIO', N'VACIAR BANDEJAS BAJO CINTAS DIARIO'),
    (N'RG-LP-ENV06', 8, N'MENSUAL', N'CHASIS EN GENERAL Y MAMPARA'),
    (N'RG-LP-ENV06', 9, N'MENSUAL', N'ZONA ACUMULACION RESTOS (MOTORES-RODILLOS)'),
    (N'RG-LP-ENV06', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV07', 1, N'DIARIO', N'CINTA 1 ALIMENTACION AZUL'),
    (N'RG-LP-ENV07', 2, N'DIARIO', N'CINTA AZUL 2 Y GUIA AZUL'),
    (N'RG-LP-ENV07', 3, N'DIARIO', N'CINTA AZUL 3 Y GUIA BLANCA'),
    (N'RG-LP-ENV07', 4, N'DIARIO', N'CINTA AZUL 4, GUIA Y BANDEJA SALIDA'),
    (N'RG-LP-ENV07', 5, N'DIARIO', N'7 CINTAS ESTRECHAS CON SUS GUIAS'),
    (N'RG-LP-ENV07', 6, N'DIARIO', N'PASO ACERO INOXIDABLE HASTA PALAS'),
    (N'RG-LP-ENV07', 7, N'DIARIO', N'TRAMO Y PALAS HASTA MORDAZA'),
    (N'RG-LP-ENV07', 8, N'DIARIO', N'TRAMO MORDAZA Y MORDAZA'),
    (N'RG-LP-ENV07', 9, N'DIARIO', N'CINTA AZUL SALIDA'),
    (N'RG-LP-ENV07', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV08', 1, N'DIARIO', N'CINTA ALIMENTACION BLANCA'),
    (N'RG-LP-ENV08', 2, N'DIARIO', N'PLATO GIRATORIO Y GUIAS'),
    (N'RG-LP-ENV08', 3, N'DIARIO', N'GUIAS ALIMENTACION HASTA ENVOLVER'),
    (N'RG-LP-ENV08', 4, N'DIARIO', N'ZONA PINZAS ENVOLTURA'),
    (N'RG-LP-ENV08', 5, N'MENSUAL', N'CHASIS DEBAJO DE PLATO Y CINTA'),
    (N'RG-LP-ENV08', 6, N'MENSUAL', N'CHASIS DEBAJO ZONA ENVOLVER'),
    (N'RG-LP-ENV08', 7, N'MENSUAL', N'MAMPARA'),
    (N'RG-LP-ENV08', 8, N'MENSUAL', N'INTERIOR CUADRO ELECTRICO'),
    (N'RG-LP-ENV08', 9, N'MENSUAL', N'ZONA ACUMULACION RESTOS (MOTORES-RODILLOS)'),
    (N'RG-LP-ENV08', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV09', 1, N'DIARIO', N'CARGADORES'),
    (N'RG-LP-ENV09', 2, N'DIARIO', N'SUPERFICIE CARGADORES'),
    (N'RG-LP-ENV09', 3, N'DIARIO', N'ZONA DEL SELLO'),
    (N'RG-LP-ENV09', 4, N'DIARIO', N'SELLO'),
    (N'RG-LP-ENV09', 5, N'MENSUAL', N'VACIAR CAJON DEBAJO SELLO'),
    (N'RG-LP-ENV09', 6, N'MENSUAL', N'MAMPARA'),
    (N'RG-LP-ENV09', 7, N'MENSUAL', N'CHASIS EN GENERAL'),
    (N'RG-LP-ENV09', 8, N'MENSUAL', N'ZONA ACUMULACION RESTOS (MOTORES-RINCONES)'),
    (N'RG-LP-ENV09', 9, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV10', 1, N'DIARIO', N'4 CINTAS AZULES ALIMENTACION'),
    (N'RG-LP-ENV10', 2, N'DIARIO', N'CINTA BLANCA ENTRE AZULES'),
    (N'RG-LP-ENV10', 3, N'TRIMESTRAL', N'CINTA AZUL GUIA A EMPUJADORES'),
    (N'RG-LP-ENV10', 4, N'DIARIO', N'EMPUJADORES'),
    (N'RG-LP-ENV10', 5, N'DIARIO', N'ZONA ALIMENTACION PAPEL'),
    (N'RG-LP-ENV10', 6, N'DIARIO', N'VACIAR BANDEJAS DEBAJO CINTAS'),
    (N'RG-LP-ENV10', 7, N'MENSUAL', N'CHASIS DEBAJO CINTAS TRANSPORTADORAS'),
    (N'RG-LP-ENV10', 8, N'MENSUAL', N'MAMPARA Y CHASIS ZONA ENVOLTURA'),
    (N'RG-LP-ENV10', 9, N'TRIMESTRAL', N'ZONA CONFLICTIVA (RODILLOS/ MOTORES). QUITAR TAPAS'),
    (N'RG-LP-ENV10', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV11', 1, N'DIARIO', N'CINTA BLANCA ALIMENTACION'),
    (N'RG-LP-ENV11', 2, N'DIARIO', N'SUPERFICIE INOX ALIMENTACION'),
    (N'RG-LP-ENV11', 3, N'DIARIO', N'BANDEJA DEBAJO CINTA'),
    (N'RG-LP-ENV11', 4, N'DIARIO', N'EMPUJADORES'),
    (N'RG-LP-ENV11', 5, N'DIARIO', N'ZONA ALIMENTACION PAPEL'),
    (N'RG-LP-ENV11', 6, N'MENSUAL', N'BANDEJA RECOGIDA ACEITE'),
    (N'RG-LP-ENV11', 7, N'MENSUAL', N'MAMPARA'),
    (N'RG-LP-ENV11', 8, N'MENSUAL', N'CHASIS GENERAL MAQUINA'),
    (N'RG-LP-ENV11', 9, N'MENSUAL', N'ZONA CONFLICTIVA (RODILLOS / MOTORES)'),
    (N'RG-LP-ENV11', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV12', 1, N'DIARIO', N'SUPERFICIE INOX ALIMENTACION'),
    (N'RG-LP-ENV12', 2, N'DIARIO', N'GUIAS ALIMENTACION'),
    (N'RG-LP-ENV12', 3, N'DIARIO', N'SOPLAR CAJON DEBAJO GUIAS'),
    (N'RG-LP-ENV12', 4, N'DIARIO', N'ZONA EMPUJADORES'),
    (N'RG-LP-ENV12', 5, N'DIARIO', N'ZONA ALIMENTACION DE PAPEL'),
    (N'RG-LP-ENV12', 6, N'DIARIO', N'GUIAS SALIDA'),
    (N'RG-LP-ENV12', 7, N'DIARIO', N'DEBAJO DE LA MÁQUINA BARRER'),
    (N'RG-LP-ENV12', 8, N'MENSUAL', N'MAMPARA Y CHASIS'),
    (N'RG-LP-ENV12', 9, N'MENSUAL', N'ZONA ACUMULACION RESTOS (MOTORES Y RODILLOS)'),
    (N'RG-LP-ENV12', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV13', 1, N'DIARIO', N'CINTA DE ALIMENTACION'),
    (N'RG-LP-ENV13', 2, N'DIARIO', N'SUPERFICIES ALIMENTACION'),
    (N'RG-LP-ENV13', 3, N'DIARIO', N'ZONA ALIMENTACION PAPEL'),
    (N'RG-LP-ENV13', 4, N'DIARIO', N'MORDAZA'),
    (N'RG-LP-ENV13', 5, N'DIARIO', N'CINTA SALIDA'),
    (N'RG-LP-ENV13', 6, N'DIARIO', N'DEBAJO EQUIPO'),
    (N'RG-LP-ENV13', 7, N'MENSUAL', N'MAMPARA ENTRADA MORDAZA'),
    (N'RG-LP-ENV13', 8, N'MENSUAL', N'MAMPARA SALIDA MORDAZA'),
    (N'RG-LP-ENV13', 9, N'MENSUAL', N'CHASIS GENERAL'),
    (N'RG-LP-ENV13', 10, N'SEMANAL', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV14', 1, N'DIARIO', N'CINTA BLANCA'),
    (N'RG-LP-ENV14', 2, N'DIARIO', N'CONTORNO ACERO INOXIDABLE DE LA CINTA'),
    (N'RG-LP-ENV14', 3, N'MENSUAL', N'RODILLOS DEBAJO DE LA CINTA'),
    (N'RG-LP-ENV14', 4, N'MENSUAL', N'ESTRUCTURA METALICA CURVA'),
    (N'RG-LP-ENV14', 5, N'MENSUAL', N'ZONA ACUMULACION RESTOS (MOTORES-RODILLOS)'),
    (N'RG-LP-ENV14', 6, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV15', 1, N'SEMANAL', N'CINTA ALIMENTACION'),
    (N'RG-LP-ENV15', 2, N'SEMANAL', N'EMPUJADORES'),
    (N'RG-LP-ENV15', 3, N'SEMANAL', N'GUIAS Y CADENAS'),
    (N'RG-LP-ENV15', 4, N'SEMANAL', N'ZONA PEGADO'),
    (N'RG-LP-ENV15', 5, N'MENSUAL', N'MAMPARAS'),
    (N'RG-LP-ENV15', 6, N'MENSUAL', N'ESTRUCTURA GENERAL'),
    (N'RG-LP-ENV15', 7, N'MENSUAL', N'ZONA ACUMULACION RESTOS (MOTORES Y RODILLOS)'),
    (N'RG-LP-ENV15', 8, N'MENSUAL', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV16', 1, N'DIARIO', N'OPERACIONES BÁSICAS (BARRER, TOLVA…)'),
    (N'RG-LP-ENV16', 2, N'DIARIO', N'DETECTOR (Medir pH)'),
    (N'RG-LP-ENV16', 3, N'SEMANAL', N'REMOVEDOR Y TOLVA'),
    (N'RG-LP-ENV16', 4, N'SEMANAL', N'RASURADORES CINTA'),
    (N'RG-LP-ENV16', 5, N'SEMANAL', N'VACIAR BANDEJAS'),
    (N'RG-LP-ENV16', 6, N'SEMANAL', N'MAMPARA ZONA ALIMENTACIÓN'),
    (N'RG-LP-ENV16', 7, N'SEMANAL', N'FILTRO CHOCOLATE'),
    (N'RG-LP-ENV16', 8, N'QUINCENAL', N'SUPERFICIES TUNELES'),
    (N'RG-LP-ENV16', 9, N'MENSUAL', N'MAMPARA SEPARADORA Y CINTAS TRANSPORTADORAS'),
    (N'RG-LP-ENV16', 10, N'PARADA', N'CINTA, TOLVA Y REMOVEDOR (Medir pH)'),
    (N'RG-LP-ENV16', 11, N'DIARIO', N'TRAMO SALIDA LINEA (DE ACERO)'),
    (N'RG-LP-ENV16', 12, N'DIARIO', N'MESA DE BAÑOS'),
    (N'RG-LP-ENV16', 13, N'DIARIO', N'CARRITO'),
    (N'RG-LP-ENV16', 14, N'DIARIO', N'MESA DE ALIMENTACIÓN'),
    (N'RG-LP-ENV16', 15, N'DIARIO', N'DOSIFICADORES'),
    (N'RG-LP-ENV16', 16, N'DIARIO', N'CALEFACTORES'),
    (N'RG-LP-ENV16', 17, N'MENSUAL', N'SOPLADOR DE AIRE'),
    (N'RG-LP-ENV16', 18, N'MENSUAL', N'TOLVA DE CHOCOLATE'),
    (N'RG-LP-ENV16', 19, N'MENSUAL', N'CHASIS GENERAL MAQUINA'),
    (N'RG-LP-ENV16', 20, N'MENSUAL', N'ZONA CONFLICTIVA (RODILLOS/ MOTORES)'),
    (N'RG-LP-ENV16', 21, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV17', 1, N'DIARIO', N'SUPERFICIES DE ALIMENTACION'),
    (N'RG-LP-ENV17', 2, N'DIARIO', N'GUIAS Y PALAS DE ALIMENTACION'),
    (N'RG-LP-ENV17', 3, N'DIARIO', N'GUIA PAPEL'),
    (N'RG-LP-ENV17', 4, N'DIARIO', N'MORDAZAS'),
    (N'RG-LP-ENV17', 5, N'DIARIO', N'CINTAS SALIDA'),
    (N'RG-LP-ENV17', 6, N'MENSUAL', N'ZONA CADENAS'),
    (N'RG-LP-ENV17', 7, N'MENSUAL', N'CHASIS GENERAL'),
    (N'RG-LP-ENV17', 8, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV18', 1, N'DIARIO', N'MESA DE BAÑOS'),
    (N'RG-LP-ENV18', 2, N'DIARIO', N'CARRITO'),
    (N'RG-LP-ENV18', 3, N'DIARIO', N'MESA DE ALIMENTACIÓN'),
    (N'RG-LP-ENV18', 4, N'DIARIO', N'DOSIFICADORES'),
    (N'RG-LP-ENV18', 5, N'DIARIO', N'CALEFACTORES'),
    (N'RG-LP-ENV18', 6, N'MENSUAL', N'SOPLADOR DE AIRE'),
    (N'RG-LP-ENV18', 7, N'MENSUAL', N'TOLVA DE CHOCOLATE'),
    (N'RG-LP-ENV18', 8, N'MENSUAL', N'CHASIS GENERAL MAQUINA'),
    (N'RG-LP-ENV18', 9, N'MENSUAL', N'ZONA CONFLICTIVA (RODILLOS/ MOTORES)'),
    (N'RG-LP-ENV18', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-ENV19', 1, N'FIN. PROD.', N'SOPORTE DE DESMOLDEO - CINTA Y PLÁSTICOS'),
    (N'RG-LP-ENV19', 2, N'FIN. PROD.', N'SOPORTE DE DESMOLDEO - RODILLOS'),
    (N'RG-LP-ENV19', 3, N'FIN. PROD.', N'SOPORTE DE DESMOLDEO - RETENES'),
    (N'RG-LP-ENV19', 4, N'FIN. PROD.', N'SOPORTE DE DESMOLDEO - ESTRUCTURA'),
    (N'RG-LP-ENV19', 5, N'FIN. PROD.', N'RASURADOR DE MOLDES - MAMPARA'),
    (N'RG-LP-ENV19', 6, N'FIN. PROD.', N'RASURADOR DE MOLDES - CUCHILLA'),
    (N'RG-LP-ENV19', 7, N'FIN. PROD.', N'RASURADOR DE MOLDES - ESTRUCTURA'),
    (N'RG-LP-ENV19', 8, N'FIN. PROD.', N'ACOMPLAMOLDES - TODO'),
    (N'RG-LP-ENV19', 9, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH - CINTA DESMOLDEO'),
    (N'RG-LP-ENV20', 1, N'DIARIO', N'CINTA ALIMENTACION AZUL'),
    (N'RG-LP-ENV20', 2, N'DIARIO', N'CINTA 1 Y GUIAS'),
    (N'RG-LP-ENV20', 3, N'DIARIO', N'CINTA 2 Y GUIAS'),
    (N'RG-LP-ENV20', 4, N'DIARIO', N'CINTA 3 Y GUIAS'),
    (N'RG-LP-ENV20', 5, N'DIARIO', N'CINTA 4 FINAL'),
    (N'RG-LP-ENV20', 6, N'SEMANAL', N'PINZAS ENVOLTURA Y DEBAJO'),
    (N'RG-LP-ENV20', 7, N'SEMANAL', N'VACIAR BANDEJAS BAJO CINTAS DIARIO'),
    (N'RG-LP-ENV20', 8, N'MENSUAL', N'CHASIS EN GENERAL Y MAMPARA'),
    (N'RG-LP-ENV20', 9, N'MENSUAL', N'ZONA ACUMULACION RESTOS (MOTORES-RODILLOS)'),
    (N'RG-LP-ENV20', 10, N'DIARIO', N'AUSENCIA DE QUIMICOS VALOR DEL pH'),
    (N'RG-LP-L301', 1, N'', N'EXTERIORES'),
    (N'RG-LP-L301', 2, N'', N'CARCASA'),
    (N'RG-LP-L301', 3, N'', N'TOLVA CHOCOLATE'),
    (N'RG-LP-L301', 4, N'', N'TOLVA CRUJIENTE')
) AS e (codigo, orden, frecuencia, nombre)
JOIN LIMPIEZA_ZONA z ON z.hoja = 'MAQUINAS' AND z.codigo = e.codigo
WHERE NOT EXISTS (SELECT 1 FROM LIMPIEZA_ELEMENTO x
                  WHERE x.zona_id = z.id AND x.nombre = e.nombre AND x.frecuencia = e.frecuencia);
GO
