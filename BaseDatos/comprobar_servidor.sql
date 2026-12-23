-- Solo LEE: dice qué scripts faltan en la base de datos del servidor. En SSMS, elegir la base GPE y ejecutar.
-- Están en el orden en que hay que pasarlos.
SELECT v.orden, v.script, CASE WHEN v.hecho = 1 THEN 'ya está' ELSE 'FALTA' END AS estado
FROM (VALUES
    (1,  'nc_lote',                       CASE WHEN COL_LENGTH('NO_CONFORMIDAD','lote') IS NOT NULL THEN 1 ELSE 0 END),
    (2,  'nc_varias_opciones',            CASE WHEN COL_LENGTH('NO_CONFORMIDAD','mc_pcc_bpm') >= 2000 THEN 1 ELSE 0 END),
    (3,  'causa_raiz_varias',             CASE WHEN COL_LENGTH('NO_CONFORMIDAD','causa_raiz') >= 400 THEN 1 ELSE 0 END),
    (4,  'mantenimiento_instalaciones',   CASE WHEN OBJECT_ID('MANT_ZONA') IS NOT NULL THEN 1 ELSE 0 END),
    (5,  'fragiles_cp_rg02',              CASE WHEN OBJECT_ID('FRAG_ZONA') IS NOT NULL THEN 1 ELSE 0 END),
    (6,  'rutina_taquillas',              CASE WHEN COL_LENGTH('RUTINA_REVISION','taquillas') IS NOT NULL THEN 1 ELSE 0 END),
    (7,  'acciones_varios_responsables',  CASE WHEN COL_LENGTH('NC_ACCION','responsable') >= 2000 THEN 1 ELSE 0 END),
    (8,  'acciones_seis_prioridades',     CASE WHEN COL_LENGTH('NC_ACCION','prioridad') >= 40 THEN 1 ELSE 0 END),
    (9,  'capitulo_norma_varios',         CASE WHEN COL_LENGTH('NO_CONFORMIDAD','capitulo_norma') >= 2000 THEN 1 ELSE 0 END),
    (10, 'proveedor_ensayo_aviso',        CASE WHEN COL_LENGTH('PROVEEDOR','ensayo_aviso') IS NOT NULL THEN 1 ELSE 0 END),
    (11, 'servicios',                     CASE WHEN OBJECT_ID('SERVICIO') IS NOT NULL THEN 1 ELSE 0 END),
    (12, 'revisiones_proveedores',        CASE WHEN OBJECT_ID('PROVEEDOR_REVISION') IS NOT NULL THEN 1 ELSE 0 END),
    (13, 'alergenos_linea',               CASE WHEN OBJECT_ID('ALERGENO_LINEA') IS NOT NULL THEN 1 ELSE 0 END),
    (14, 'fragiles_roturas',              CASE WHEN OBJECT_ID('FRAG_ROTURA') IS NOT NULL THEN 1 ELSE 0 END),
    (15, 'analisis_producto',             CASE WHEN COL_LENGTH('ANALISIS','proveedor_producto_id') IS NOT NULL THEN 1 ELSE 0 END),
    (16, 'rol_devoluciones',              CASE WHEN EXISTS (SELECT 1 FROM ROL WHERE nombre = N'Devoluciones') THEN 1 ELSE 0 END),
    (17, 'operarios_nombre_completo',     CASE WHEN EXISTS (SELECT 1 FROM CALIDAD_LISTA WHERE lista = N'OPERARIO' AND descripcion IS NOT NULL) THEN 1 ELSE 0 END),
    -- Este se puede pasar siempre: pone los nombres que se hayan ido añadiendo
    (18, 'personas_nombre_completo',      CASE WHEN EXISTS (SELECT 1 FROM CALIDAD_LISTA WHERE lista = N'PERSONA' AND valor = N'Esteban' AND descripcion IS NOT NULL) THEN 1 ELSE 0 END),
    (19, 'pantallas_usuario',             CASE WHEN OBJECT_ID('USUARIO_PANTALLA_OCULTA') IS NOT NULL THEN 1 ELSE 0 END),
    (20, 'numerar_acciones_mejora',       CASE WHEN NOT EXISTS (SELECT 1 FROM NO_CONFORMIDAD WHERE tipo_registro = 'MEJORA' AND numero IS NULL) THEN 1 ELSE 0 END),
    (21, 'fragiles_fotos',                CASE WHEN OBJECT_ID('FRAG_FOTO') IS NOT NULL THEN 1 ELSE 0 END),
    (22, 'analisis_informe',              CASE WHEN COL_LENGTH('ANALISIS','informe_id') IS NOT NULL THEN 1 ELSE 0 END)
) v(orden, script, hecho)
ORDER BY v.orden;
