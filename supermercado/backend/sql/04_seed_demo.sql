USE SupermercadoSCM;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_code = 'ADMIN')
BEGIN
    INSERT INTO dbo.Roles (role_code, role_name, description) VALUES
    ('SUPERMARKET_BUYER', 'Comprador Supermercado',  'Emite OCS y recibe confirmaciones/excepciones'),
    ('ADMIN',             'Administrador Proveedor', 'Configura empresa, contratos, usuarios y parámetros'),
    ('PLANNER',           'Planificador Producción', 'Ejecuta MRP y programa líneas de producción'),
    ('PROCUREMENT',       'Analista de Compras',     'Gestiona requisiciones, scoring y aprueba OCP'),
    ('RAW_SUPPLIER',      'Proveedor Materia Prima', 'Confirma abastecimiento y despacha insumos'),
    ('WAREHOUSE',         'Almacén',                 'Registra recepciones, lotes, ubicaciones y consumos'),
    ('QUALITY',           'Calidad (QA)',            'Inspecciona lotes MP/PT, libera/bloquea y gestiona CAPA'),
    ('LOGISTICS',         'Logística y Despacho',    'Consolida pallets, genera SSCC y transmite ASN');

    INSERT INTO dbo.Users (role_id, full_name, email, password_hash) VALUES
    ((SELECT role_id FROM dbo.Roles WHERE role_code = 'ADMIN'),       N'Nestor Huaylla',     N'admin@scm-demo.pe',     N'HASH_DEMO_ADMIN'),
    ((SELECT role_id FROM dbo.Roles WHERE role_code = 'PLANNER'),     N'Milagros Chachaque', N'planner@scm-demo.pe',   N'HASH_DEMO_PLANNER'),
    ((SELECT role_id FROM dbo.Roles WHERE role_code = 'PROCUREMENT'), N'Cristhian Jallo',    N'compras@scm-demo.pe',   N'HASH_DEMO_PROC'),
    ((SELECT role_id FROM dbo.Roles WHERE role_code = 'QUALITY'),     N'Johan Quispe',       N'calidad@scm-demo.pe',   N'HASH_DEMO_QA'),
    ((SELECT role_id FROM dbo.Roles WHERE role_code = 'WAREHOUSE'),   N'Operador Almacén',   N'almacen@scm-demo.pe',   N'HASH_DEMO_WH'),
    ((SELECT role_id FROM dbo.Roles WHERE role_code = 'LOGISTICS'),   N'Operador Despacho',  N'logistica@scm-demo.pe', N'HASH_DEMO_LOG');

    INSERT INTO dbo.ProductionLines (line_code, line_name, daily_capacity_units, daily_capacity_hours, status) VALUES
    ('LINEA-LAC-01', N'Línea Lácteos y Fermentados 1', 1500, 16.0, 'ACTIVA'),
    ('LINEA-BEB-01', N'Línea Envasado Bebidas 1',      2000, 16.0, 'ACTIVA'),
    ('LINEA-PAN-01', N'Línea Panificación 1',          1800, 14.0, 'ACTIVA');

    INSERT INTO dbo.Products (sku, gtin, name, description, unit_of_measure, std_prod_minutes_per_unit, default_line_id) VALUES
    ('PT-YOG-1L',  '7750123456001', N'Yogurt Griego Natural 1L',  N'Botella PET 1L refrigerada', 'UND', 0.45, (SELECT line_id FROM dbo.ProductionLines WHERE line_code = 'LINEA-LAC-01')),
    ('PT-PAN-500', '7750123456002', N'Pan Integral Multisemilla', N'Bolsa 500g rebanado',        'UND', 0.30, (SELECT line_id FROM dbo.ProductionLines WHERE line_code = 'LINEA-PAN-01')),
    ('PT-JUG-1L',  '7750123456003', N'Néctar de Durazno 1L',      N'Tetra Pak 1L pasteurizado',  'UND', 0.35, (SELECT line_id FROM dbo.ProductionLines WHERE line_code = 'LINEA-BEB-01'));

    INSERT INTO dbo.RawMaterials (material_code, name, unit_of_measure, reorder_point, safety_stock, avg_daily_demand, std_lead_time_days, is_perishable) VALUES
    ('MP-LECHE',  N'Leche Fresca Entera',        'LT',  500.0, 200.0, 150.0, 2, 1),
    ('MP-CULT',   N'Cultivo Láctico Probiótico', 'KG',   15.0,   5.0,   3.0, 3, 1),
    ('MP-ENV1L',  N'Botella PET 1L con Tapa',    'UND', 600.0, 200.0, 200.0, 2, 0),
    ('MP-HARINA', N'Harina Integral de Trigo',   'KG',  300.0, 100.0,  80.0, 3, 1),
    ('MP-PULPA',  N'Pulpa de Durazno Aséptica',  'KG',  250.0,  80.0,  60.0, 4, 1);

    INSERT INTO dbo.ProductBom (product_id, material_id, qty_per_unit, std_waste_pct) VALUES
    ((SELECT product_id FROM dbo.Products WHERE sku = 'PT-YOG-1L'),  (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-LECHE'),  0.95, 0.03),
    ((SELECT product_id FROM dbo.Products WHERE sku = 'PT-YOG-1L'),  (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-CULT'),   0.02, 0.01),
    ((SELECT product_id FROM dbo.Products WHERE sku = 'PT-YOG-1L'),  (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-ENV1L'),  1.00, 0.02),
    ((SELECT product_id FROM dbo.Products WHERE sku = 'PT-PAN-500'), (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-HARINA'), 0.42, 0.04),
    ((SELECT product_id FROM dbo.Products WHERE sku = 'PT-JUG-1L'),  (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-PULPA'),  0.35, 0.03),
    ((SELECT product_id FROM dbo.Products WHERE sku = 'PT-JUG-1L'),  (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-ENV1L'),  1.00, 0.02);

    INSERT INTO dbo.Suppliers (supplier_code, business_name, tax_id, category, std_lead_time_days, status, quality_score, otif_score, compliance_score, overall_score) VALUES
    ('PROV-01', N'Ganadera Altiplano S.A.C.',      '20510000101', N'Lácteos',  2, 'HOMOLOGADO', 96.0, 94.0, 95.0, 92.4),
    ('PROV-02', N'Lácteos del Sur E.I.R.L.',       '20510000102', N'Lácteos',  3, 'HOMOLOGADO', 89.0, 88.0, 90.0, 86.1),
    ('PROV-03', N'Insumos Rápidos Norte S.A.',     '20510000103', N'Lácteos',  1, 'BLOQUEADO',  62.0, 58.0, 50.0, 59.0),
    ('PROV-04', N'Envases Industriales Perú S.A.', '20510000104', N'Empaques', 2, 'HOMOLOGADO', 94.0, 92.0, 96.0, 91.8),
    ('PROV-05', N'Agrofrutas Andinas S.R.L.',      '20510000105', N'Frutas',   5, 'HOMOLOGADO', 75.0, 64.0, 72.0, 70.5);

    INSERT INTO dbo.SupplierCertifications (supplier_id, cert_type, cert_code, issued_date, expiry_date, is_critical, status) VALUES
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-01'), N'ISO 22000', 'ISO22-2026-01', '2025-11-01', '2027-11-01', 1, 'VIGENTE'),
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-02'), N'HACCP',     'HACCP-2026-02', '2026-01-15', '2027-01-15', 1, 'VIGENTE'),
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-03'), N'ISO 22000', 'ISO22-2024-99', '2024-01-01', '2025-12-31', 1, 'VENCIDA'),
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-04'), N'BPM',       'BPM-2026-04',   '2026-02-01', '2027-02-01', 1, 'VIGENTE'),
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-05'), N'DIGESA',    'DIG-2026-05',   '2026-03-01', '2027-03-01', 1, 'VIGENTE');

    INSERT INTO dbo.SupplierOffers (supplier_id, material_id, unit_price, freight_cost, min_order_qty, max_capacity_qty, lead_time_days, valid_until) VALUES
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-01'), (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-LECHE'), 2.40, 120.0, 200,  5000, 2, '2027-06-30'),
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-02'), (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-LECHE'), 2.25, 150.0, 200,  4000, 3, '2027-06-30'),
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-03'), (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-LECHE'), 1.95,  80.0, 100,  6000, 1, '2027-06-30'),
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-04'), (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-ENV1L'), 0.45,  60.0, 500, 20000, 2, '2027-06-30'),
    ((SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-05'), (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-PULPA'), 5.80, 180.0, 100,  3000, 5, '2027-06-30');

    INSERT INTO dbo.MaterialBatches (batch_code, material_id, supplier_id, source_document, received_qty, stock_qty, reserved_qty, expiry_date, warehouse_location, qa_status) VALUES
    ('LMP-LECHE-001', (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-LECHE'), (SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-01'), 'GR-001-101',  600,  600, 0, '2026-12-10', 'CAMARA-FRIA-A1',  'LIBERADO'),
    ('LMP-LECHE-002', (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-LECHE'), (SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-01'), 'GR-001-102',  900,  900, 0, '2026-12-22', 'CAMARA-FRIA-A2',  'LIBERADO'),
    ('LMP-LECHE-003', (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-LECHE'), (SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-02'), 'GR-002-055',  400,  400, 0, '2026-12-25', 'CUARENTENA-QA',   'EN_INSPECCION'),
    ('LMP-CULT-001',  (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-CULT'),  (SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-01'), 'GR-001-103',   40,   40, 0, '2027-02-15', 'CAMARA-FRIA-B1',  'LIBERADO'),
    ('LMP-ENV-001',   (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-ENV1L'), (SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-04'), 'GR-004-210', 2500, 2500, 0, NULL,         'ALMACEN-SECO-01', 'LIBERADO'),
    ('LMP-PULPA-001', (SELECT material_id FROM dbo.RawMaterials WHERE material_code = 'MP-PULPA'), (SELECT supplier_id FROM dbo.Suppliers WHERE supplier_code = 'PROV-05'), 'GR-005-019',  100,  100, 0, '2026-12-28', 'ALMACEN-SECO-03', 'LIBERADO');

    INSERT INTO dbo.QualityInspections (lot_type, material_batch_id, criteria, result, disposition, evidence) VALUES
    (
        'MATERIA_PRIMA',
        (SELECT batch_id FROM dbo.MaterialBatches WHERE batch_code = 'LMP-LECHE-003'),
        N'Acidez titulable, temperatura <= 4°C y recuento microbiológico',
        'PENDIENTE',
        'PENDIENTE',
        N'Muestra tomada en rampa de recepción GR-002-055'
    );

    INSERT INTO dbo.SupermarketOrders (order_code, order_version, supermarket_name, required_date, destination_dc, priority, status, created_by)
    VALUES (
        'OCS-2026-0001', 1, N'Supermercados Andinos S.A.', '2026-12-12', N'CD Lima Sur - Supermercado Central', 1, 'VALIDADA',
        (SELECT user_id FROM dbo.Users WHERE email = N'admin@scm-demo.pe')
    );

    INSERT INTO dbo.SupermarketOrderItems (order_id, product_id, requested_qty, unit_of_measure, unit_price)
    VALUES (
        (SELECT order_id FROM dbo.SupermarketOrders WHERE order_code = 'OCS-2026-0001'),
        (SELECT product_id FROM dbo.Products WHERE sku = 'PT-YOG-1L'),
        500, 'UND', 7.50
    );
END
GO