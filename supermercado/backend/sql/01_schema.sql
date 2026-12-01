IF DB_ID(N'SupermercadoSCM') IS NULL
BEGIN
    CREATE DATABASE SupermercadoSCM;
END
GO

USE SupermercadoSCM;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
CREATE TABLE dbo.Roles (
    role_id         INT IDENTITY(1,1) PRIMARY KEY,
    role_code       VARCHAR(30)   NOT NULL UNIQUE,
    role_name       NVARCHAR(80)  NOT NULL,
    description     NVARCHAR(250) NULL
);

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    user_id         INT IDENTITY(1,1) PRIMARY KEY,
    role_id         INT           NOT NULL REFERENCES dbo.Roles(role_id),
    full_name       NVARCHAR(120) NOT NULL,
    email           NVARCHAR(150) NOT NULL UNIQUE,
    password_hash   NVARCHAR(255) NOT NULL,
    is_active       BIT           NOT NULL DEFAULT 1,
    created_at      DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
CREATE TABLE dbo.AuditLogs (
    audit_id        BIGINT IDENTITY(1,1) PRIMARY KEY,
    entity_name     VARCHAR(60)   NOT NULL,
    entity_id       BIGINT        NOT NULL,
    action_name     VARCHAR(50)   NOT NULL,
    previous_status VARCHAR(40)   NULL,
    new_status      VARCHAR(40)   NULL,
    reason          NVARCHAR(400) NOT NULL,
    changed_by      INT           NOT NULL REFERENCES dbo.Users(user_id),
    changed_at      DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    metadata_json   NVARCHAR(MAX) NULL
);

IF OBJECT_ID(N'dbo.ProductionLines', N'U') IS NULL
CREATE TABLE dbo.ProductionLines (
    line_id              INT IDENTITY(1,1) PRIMARY KEY,
    line_code            VARCHAR(20)   NOT NULL UNIQUE,
    line_name            NVARCHAR(100) NOT NULL,
    daily_capacity_units DECIMAL(18,4) NOT NULL CHECK (daily_capacity_units > 0),
    daily_capacity_hours DECIMAL(5,2)  NOT NULL CHECK (daily_capacity_hours > 0 AND daily_capacity_hours <= 24),
    status               VARCHAR(20)   NOT NULL DEFAULT 'ACTIVA'
                         CHECK (status IN ('ACTIVA', 'MANTENIMIENTO', 'INACTIVA'))
);

IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
CREATE TABLE dbo.Products (
    product_id                INT IDENTITY(1,1) PRIMARY KEY,
    sku                       VARCHAR(40)    NOT NULL UNIQUE,
    gtin                      VARCHAR(14)    NOT NULL UNIQUE,
    name                      NVARCHAR(150)  NOT NULL,
    description               NVARCHAR(300)  NULL,
    unit_of_measure           VARCHAR(20)    NOT NULL,
    std_prod_minutes_per_unit DECIMAL(10,4)  NOT NULL CHECK (std_prod_minutes_per_unit > 0),
    default_line_id           INT            NULL REFERENCES dbo.ProductionLines(line_id),
    is_active                 BIT            NOT NULL DEFAULT 1,
    created_at                DATETIME2(3)   NOT NULL DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.RawMaterials', N'U') IS NULL
CREATE TABLE dbo.RawMaterials (
    material_id         INT IDENTITY(1,1) PRIMARY KEY,
    material_code       VARCHAR(40)   NOT NULL UNIQUE,
    name                NVARCHAR(150) NOT NULL,
    unit_of_measure     VARCHAR(20)   NOT NULL,
    reorder_point       DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (reorder_point >= 0),
    safety_stock        DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (safety_stock >= 0),
    avg_daily_demand    DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (avg_daily_demand >= 0),
    std_lead_time_days  INT           NOT NULL DEFAULT 1 CHECK (std_lead_time_days >= 0),
    is_perishable       BIT           NOT NULL DEFAULT 1,
    is_active           BIT           NOT NULL DEFAULT 1
);

IF OBJECT_ID(N'dbo.ProductBom', N'U') IS NULL
CREATE TABLE dbo.ProductBom (
    bom_id          INT IDENTITY(1,1) PRIMARY KEY,
    product_id      INT           NOT NULL REFERENCES dbo.Products(product_id),
    material_id     INT           NOT NULL REFERENCES dbo.RawMaterials(material_id),
    qty_per_unit    DECIMAL(18,4) NOT NULL CHECK (qty_per_unit > 0),
    std_waste_pct   DECIMAL(5,4)  NOT NULL DEFAULT 0 CHECK (std_waste_pct >= 0 AND std_waste_pct < 1),
    effective_from  DATE          NOT NULL DEFAULT CAST(SYSUTCDATETIME() AS DATE),
    effective_to    DATE          NULL,
    is_active       BIT           NOT NULL DEFAULT 1,
    CONSTRAINT UQ_ProductBom_ProductMaterial UNIQUE (product_id, material_id, effective_from)
);

IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
CREATE TABLE dbo.Suppliers (
    supplier_id        INT IDENTITY(1,1) PRIMARY KEY,
    supplier_code      VARCHAR(30)   NOT NULL UNIQUE,
    business_name      NVARCHAR(180) NOT NULL,
    tax_id             VARCHAR(20)   NOT NULL UNIQUE,
    category           NVARCHAR(80)  NOT NULL,
    std_lead_time_days INT           NOT NULL CHECK (std_lead_time_days >= 0),
    status             VARCHAR(20)   NOT NULL DEFAULT 'PENDIENTE'
                       CHECK (status IN ('PENDIENTE', 'HOMOLOGADO', 'BLOQUEADO', 'INACTIVO')),
    quality_score      DECIMAL(5,2)  NOT NULL DEFAULT 0 CHECK (quality_score BETWEEN 0 AND 100),
    otif_score         DECIMAL(5,2)  NOT NULL DEFAULT 0 CHECK (otif_score BETWEEN 0 AND 100),
    compliance_score   DECIMAL(5,2)  NOT NULL DEFAULT 0 CHECK (compliance_score BETWEEN 0 AND 100),
    overall_score      DECIMAL(5,2)  NOT NULL DEFAULT 0 CHECK (overall_score BETWEEN 0 AND 100),
    created_at         DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.SupplierCertifications', N'U') IS NULL
CREATE TABLE dbo.SupplierCertifications (
    certification_id INT IDENTITY(1,1) PRIMARY KEY,
    supplier_id      INT           NOT NULL REFERENCES dbo.Suppliers(supplier_id),
    cert_type        NVARCHAR(80)  NOT NULL,
    cert_code        VARCHAR(60)   NOT NULL,
    issued_date      DATE          NOT NULL,
    expiry_date      DATE          NOT NULL,
    is_critical      BIT           NOT NULL DEFAULT 1,
    status           VARCHAR(20)   NOT NULL DEFAULT 'VIGENTE'
                     CHECK (status IN ('VIGENTE', 'VENCIDA', 'REVOCADA')),
    CONSTRAINT CK_Cert_Dates CHECK (expiry_date >= issued_date)
);

IF OBJECT_ID(N'dbo.SupplierOffers', N'U') IS NULL
CREATE TABLE dbo.SupplierOffers (
    offer_id         INT IDENTITY(1,1) PRIMARY KEY,
    supplier_id      INT           NOT NULL REFERENCES dbo.Suppliers(supplier_id),
    material_id      INT           NOT NULL REFERENCES dbo.RawMaterials(material_id),
    unit_price       DECIMAL(18,4) NOT NULL CHECK (unit_price > 0),
    freight_cost     DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (freight_cost >= 0),
    currency_code    CHAR(3)       NOT NULL DEFAULT 'PEN',
    min_order_qty    DECIMAL(18,4) NOT NULL DEFAULT 1 CHECK (min_order_qty > 0),
    max_capacity_qty DECIMAL(18,4) NOT NULL,
    lead_time_days   INT           NOT NULL CHECK (lead_time_days >= 0),
    valid_until      DATE          NOT NULL,
    is_active        BIT           NOT NULL DEFAULT 1,
    CONSTRAINT CK_SupplierOffers_Capacity CHECK (max_capacity_qty >= min_order_qty)
);

IF OBJECT_ID(N'dbo.SupermarketOrders', N'U') IS NULL
CREATE TABLE dbo.SupermarketOrders (
    order_id                 BIGINT IDENTITY(1,1) PRIMARY KEY,
    order_code               VARCHAR(50)   NOT NULL,
    order_version            INT           NOT NULL DEFAULT 1 CHECK (order_version >= 1),
    supermarket_name         NVARCHAR(120) NOT NULL DEFAULT N'Supermercado Central',
    order_date               DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    required_date            DATE          NOT NULL,
    promised_date            DATE          NULL,
    confirmed_at             DATETIME2(3)  NULL,
    destination_dc           NVARCHAR(120) NOT NULL,
    priority                 TINYINT       NOT NULL DEFAULT 3 CHECK (priority BETWEEN 1 AND 5),
    status                   VARCHAR(30)   NOT NULL DEFAULT 'RECIBIDA'
                             CHECK (status IN (
                                 'RECIBIDA', 'VALIDADA', 'CONFIRMADA', 'PLANIFICADA',
                                 'EN_PRODUCCION', 'LISTA_PARA_DESPACHO', 'ASN_ENVIADO',
                                 'DESPACHADA', 'CERRADA', 'RECHAZADA', 'BLOQUEADA', 'CANCELADA'
                             )),
    idempotent_response_json NVARCHAR(MAX) NULL,
    notes                    NVARCHAR(400) NULL,
    created_by               INT           NOT NULL REFERENCES dbo.Users(user_id),
    created_at               DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_SupermarketOrders_Idempotency UNIQUE (order_code, order_version)
);

IF OBJECT_ID(N'dbo.SupermarketOrderItems', N'U') IS NULL
CREATE TABLE dbo.SupermarketOrderItems (
    order_item_id   BIGINT IDENTITY(1,1) PRIMARY KEY,
    order_id        BIGINT        NOT NULL REFERENCES dbo.SupermarketOrders(order_id),
    product_id      INT           NOT NULL REFERENCES dbo.Products(product_id),
    requested_qty   DECIMAL(18,4) NOT NULL CHECK (requested_qty > 0),
    confirmed_qty   DECIMAL(18,4) NULL     CHECK (confirmed_qty >= 0),
    dispatched_qty  DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (dispatched_qty >= 0),
    unit_of_measure VARCHAR(20)   NOT NULL,
    unit_price      DECIMAL(18,4) NOT NULL CHECK (unit_price >= 0),
    CONSTRAINT UQ_OrderItems_OrderProduct UNIQUE (order_id, product_id)
);

IF OBJECT_ID(N'dbo.PurchaseRequisitions', N'U') IS NULL
CREATE TABLE dbo.PurchaseRequisitions (
    requisition_id       BIGINT IDENTITY(1,1) PRIMARY KEY,
    req_code             VARCHAR(40)   NOT NULL UNIQUE,
    supermarket_order_id BIGINT        NULL REFERENCES dbo.SupermarketOrders(order_id),
    material_id          INT           NOT NULL REFERENCES dbo.RawMaterials(material_id),
    required_qty         DECIMAL(18,4) NOT NULL CHECK (required_qty > 0),
    required_date        DATE          NOT NULL,
    trigger_reason       VARCHAR(30)   NOT NULL
                         CHECK (trigger_reason IN ('DEFICIT_MRP', 'PUNTO_REPOSICION', 'MANUAL')),
    status               VARCHAR(25)   NOT NULL DEFAULT 'ABIERTA'
                         CHECK (status IN ('ABIERTA', 'COTIZADA', 'APROBADA', 'CONVERTIDA_OCP', 'CANCELADA')),
    created_by           INT           NOT NULL REFERENCES dbo.Users(user_id),
    created_at           DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.MaterialPurchaseOrders', N'U') IS NULL
CREATE TABLE dbo.MaterialPurchaseOrders (
    po_id          BIGINT IDENTITY(1,1) PRIMARY KEY,
    po_code        VARCHAR(40)   NOT NULL UNIQUE,
    requisition_id BIGINT        NULL REFERENCES dbo.PurchaseRequisitions(requisition_id),
    supplier_id    INT           NOT NULL REFERENCES dbo.Suppliers(supplier_id),
    issue_date     DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    expected_date  DATE          NOT NULL,
    received_date  DATETIME2(3)  NULL,
    total_amount   DECIMAL(18,2) NOT NULL DEFAULT 0 CHECK (total_amount >= 0),
    status         VARCHAR(30)   NOT NULL DEFAULT 'PENDIENTE_APROBACION'
                   CHECK (status IN (
                       'PENDIENTE_APROBACION', 'APROBADA', 'EMITIDA',
                       'EN_TRANSITO', 'RECIBIDA_PARCIAL', 'RECIBIDA', 'CANCELADA'
                   )),
    approved_by    INT           NULL REFERENCES dbo.Users(user_id),
    approved_at    DATETIME2(3)  NULL,
    created_by     INT           NOT NULL REFERENCES dbo.Users(user_id),
    created_at     DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.MaterialPurchaseOrderItems', N'U') IS NULL
CREATE TABLE dbo.MaterialPurchaseOrderItems (
    po_item_id   BIGINT IDENTITY(1,1) PRIMARY KEY,
    po_id        BIGINT        NOT NULL REFERENCES dbo.MaterialPurchaseOrders(po_id),
    material_id  INT           NOT NULL REFERENCES dbo.RawMaterials(material_id),
    ordered_qty  DECIMAL(18,4) NOT NULL CHECK (ordered_qty > 0),
    received_qty DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (received_qty >= 0),
    unit_price   DECIMAL(18,4) NOT NULL CHECK (unit_price > 0),
    freight_cost DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (freight_cost >= 0)
);

IF OBJECT_ID(N'dbo.MaterialBatches', N'U') IS NULL
CREATE TABLE dbo.MaterialBatches (
    batch_id           BIGINT IDENTITY(1,1) PRIMARY KEY,
    batch_code         VARCHAR(50)   NOT NULL UNIQUE,
    material_id        INT           NOT NULL REFERENCES dbo.RawMaterials(material_id),
    supplier_id        INT           NOT NULL REFERENCES dbo.Suppliers(supplier_id),
    po_id              BIGINT        NULL REFERENCES dbo.MaterialPurchaseOrders(po_id),
    source_document    VARCHAR(60)   NOT NULL,
    received_qty       DECIMAL(18,4) NOT NULL CHECK (received_qty > 0),
    stock_qty          DECIMAL(18,4) NOT NULL CHECK (stock_qty >= 0),
    reserved_qty       DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (reserved_qty >= 0),
    received_date      DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    expiry_date        DATE          NULL,
    warehouse_location VARCHAR(40)   NOT NULL DEFAULT 'ZONA-RECEPCION',
    qa_status          VARCHAR(20)   NOT NULL DEFAULT 'EN_INSPECCION'
                       CHECK (qa_status IN ('EN_INSPECCION', 'LIBERADO', 'BLOQUEADO', 'RECHAZADO', 'VENCIDO', 'AGOTADO')),
    CONSTRAINT CK_MaterialBatches_NoOverReserve CHECK (reserved_qty <= stock_qty)
);

IF OBJECT_ID(N'dbo.MaterialReservations', N'U') IS NULL
CREATE TABLE dbo.MaterialReservations (
    reservation_id       BIGINT IDENTITY(1,1) PRIMARY KEY,
    supermarket_order_id BIGINT        NOT NULL REFERENCES dbo.SupermarketOrders(order_id),
    material_id          INT           NOT NULL REFERENCES dbo.RawMaterials(material_id),
    material_batch_id    BIGINT        NOT NULL REFERENCES dbo.MaterialBatches(batch_id),
    reserved_qty         DECIMAL(18,4) NOT NULL CHECK (reserved_qty > 0),
    status               VARCHAR(20)   NOT NULL DEFAULT 'ACTIVA'
                         CHECK (status IN ('ACTIVA', 'CONSUMIDA', 'LIBERADA')),
    created_by           INT           NOT NULL REFERENCES dbo.Users(user_id),
    created_at           DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.ProductionOrders', N'U') IS NULL
CREATE TABLE dbo.ProductionOrders (
    production_order_id  BIGINT IDENTITY(1,1) PRIMARY KEY,
    op_code              VARCHAR(40)   NOT NULL UNIQUE,
    supermarket_order_id BIGINT        NOT NULL REFERENCES dbo.SupermarketOrders(order_id),
    product_id           INT           NOT NULL REFERENCES dbo.Products(product_id),
    line_id              INT           NOT NULL REFERENCES dbo.ProductionLines(line_id),
    planned_qty          DECIMAL(18,4) NOT NULL CHECK (planned_qty > 0),
    produced_qty         DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (produced_qty >= 0),
    waste_qty            DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (waste_qty >= 0),
    due_date             DATE          NOT NULL,
    planned_start        DATETIME2(3)  NOT NULL,
    planned_end          DATETIME2(3)  NOT NULL,
    actual_start         DATETIME2(3)  NULL,
    actual_end           DATETIME2(3)  NULL,
    priority             TINYINT       NOT NULL DEFAULT 3 CHECK (priority BETWEEN 1 AND 5),
    status               VARCHAR(25)   NOT NULL DEFAULT 'PLANIFICADA'
                         CHECK (status IN ('PLANIFICADA', 'LIBERADA', 'EN_PROCESO', 'PAUSADA', 'TERMINADA', 'CANCELADA')),
    CONSTRAINT CK_ProdOrder_Dates CHECK (planned_end >= planned_start)
);

IF OBJECT_ID(N'dbo.FinishedProductBatches', N'U') IS NULL
CREATE TABLE dbo.FinishedProductBatches (
    finished_batch_id   BIGINT IDENTITY(1,1) PRIMARY KEY,
    batch_code          VARCHAR(50)   NOT NULL UNIQUE,
    production_order_id BIGINT        NOT NULL REFERENCES dbo.ProductionOrders(production_order_id),
    product_id          INT           NOT NULL REFERENCES dbo.Products(product_id),
    produced_qty        DECIMAL(18,4) NOT NULL CHECK (produced_qty > 0),
    available_qty       DECIMAL(18,4) NOT NULL,
    production_date     DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    expiry_date         DATE          NULL,
    qa_status           VARCHAR(20)   NOT NULL DEFAULT 'EN_INSPECCION'
                        CHECK (qa_status IN ('EN_INSPECCION', 'LIBERADO', 'BLOQUEADO', 'RECHAZADO', 'DESPACHADO')),
    CONSTRAINT CK_FinishedBatches_Qty CHECK (available_qty >= 0 AND available_qty <= produced_qty)
);

IF OBJECT_ID(N'dbo.ProductionConsumptions', N'U') IS NULL
CREATE TABLE dbo.ProductionConsumptions (
    consumption_id      BIGINT IDENTITY(1,1) PRIMARY KEY,
    production_order_id BIGINT        NOT NULL REFERENCES dbo.ProductionOrders(production_order_id),
    material_batch_id   BIGINT        NOT NULL REFERENCES dbo.MaterialBatches(batch_id),
    finished_batch_id   BIGINT        NULL     REFERENCES dbo.FinishedProductBatches(finished_batch_id),
    consumed_qty        DECIMAL(18,4) NOT NULL CHECK (consumed_qty > 0),
    actual_waste_qty    DECIMAL(18,4) NOT NULL DEFAULT 0 CHECK (actual_waste_qty >= 0),
    consumed_at         DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    recorded_by         INT           NOT NULL REFERENCES dbo.Users(user_id)
);

IF OBJECT_ID(N'dbo.QualityInspections', N'U') IS NULL
CREATE TABLE dbo.QualityInspections (
    inspection_id     BIGINT IDENTITY(1,1) PRIMARY KEY,
    lot_type          VARCHAR(25)   NOT NULL CHECK (lot_type IN ('MATERIA_PRIMA', 'PRODUCTO_TERMINADO')),
    material_batch_id BIGINT        NULL REFERENCES dbo.MaterialBatches(batch_id),
    finished_batch_id BIGINT        NULL REFERENCES dbo.FinishedProductBatches(finished_batch_id),
    criteria          NVARCHAR(250) NOT NULL,
    result            VARCHAR(20)   NOT NULL DEFAULT 'PENDIENTE'
                      CHECK (result IN ('PENDIENTE', 'APROBADO', 'RECHAZADO', 'CONDICIONADO')),
    disposition       VARCHAR(30)   NOT NULL DEFAULT 'PENDIENTE'
                      CHECK (disposition IN ('PENDIENTE', 'LIBERAR', 'BLOQUEAR', 'REPROCESO', 'DESCARTE', 'DEVOLUCION_PROVEEDOR')),
    evidence          NVARCHAR(300) NULL,
    reason            NVARCHAR(400) NULL,
    inspector_id      INT           NULL REFERENCES dbo.Users(user_id),
    inspected_at      DATETIME2(3)  NULL,
    created_at        DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_QA_ExactOneBatch CHECK (
        (lot_type = 'MATERIA_PRIMA'      AND material_batch_id IS NOT NULL AND finished_batch_id IS NULL) OR
        (lot_type = 'PRODUCTO_TERMINADO' AND finished_batch_id IS NOT NULL AND material_batch_id IS NULL)
    )
);

IF OBJECT_ID(N'dbo.NonConformitiesCapa', N'U') IS NULL
CREATE TABLE dbo.NonConformitiesCapa (
    capa_id           BIGINT IDENTITY(1,1) PRIMARY KEY,
    nc_code           VARCHAR(40)   NOT NULL UNIQUE,
    inspection_id     BIGINT        NOT NULL REFERENCES dbo.QualityInspections(inspection_id),
    severity          VARCHAR(15)   NOT NULL CHECK (severity IN ('BAJA', 'MEDIA', 'ALTA', 'CRITICA')),
    description       NVARCHAR(400) NOT NULL,
    root_cause        NVARCHAR(400) NULL,
    corrective_action NVARCHAR(400) NOT NULL,
    owner_user_id     INT           NOT NULL REFERENCES dbo.Users(user_id),
    due_date          DATE          NOT NULL,
    closed_at         DATETIME2(3)  NULL,
    status            VARCHAR(20)   NOT NULL DEFAULT 'ABIERTA'
                      CHECK (status IN ('ABIERTA', 'EN_PROCESO', 'VERIFICADA', 'CERRADA'))
);

IF OBJECT_ID(N'dbo.ShipmentsAsn', N'U') IS NULL
CREATE TABLE dbo.ShipmentsAsn (
    shipment_id            BIGINT IDENTITY(1,1) PRIMARY KEY,
    asn_code               VARCHAR(40)   NOT NULL UNIQUE,
    supermarket_order_id   BIGINT        NOT NULL REFERENCES dbo.SupermarketOrders(order_id),
    carrier_name           NVARCHAR(120) NOT NULL,
    vehicle_plate          VARCHAR(20)   NULL,
    destination_dc         NVARCHAR(120) NOT NULL,
    scheduled_dispatch_at  DATETIME2(3)  NOT NULL,
    asn_sent_at            DATETIME2(3)  NULL,
    dispatched_at          DATETIME2(3)  NULL,
    allow_partial_delivery BIT           NOT NULL DEFAULT 0,
    status                 VARCHAR(25)   NOT NULL DEFAULT 'EN_PREPARACION'
                           CHECK (status IN ('EN_PREPARACION', 'VALIDADO', 'ASN_ENVIADO', 'DESPACHADO', 'ENTREGADO', 'RECHAZADO')),
    edi_payload_json       NVARCHAR(MAX) NULL,
    created_by             INT           NOT NULL REFERENCES dbo.Users(user_id),
    created_at             DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.LogisticUnitsSscc', N'U') IS NULL
CREATE TABLE dbo.LogisticUnitsSscc (
    sscc_id           BIGINT IDENTITY(1,1) PRIMARY KEY,
    sscc_code         CHAR(18)      NOT NULL UNIQUE,
    shipment_id       BIGINT        NOT NULL REFERENCES dbo.ShipmentsAsn(shipment_id),
    finished_batch_id BIGINT        NOT NULL REFERENCES dbo.FinishedProductBatches(finished_batch_id),
    unit_type         VARCHAR(20)   NOT NULL DEFAULT 'PALLET'
                      CHECK (unit_type IN ('PALLET', 'CONTENEDOR', 'CAJA_MASTER')),
    quantity_units    DECIMAL(18,4) NOT NULL CHECK (quantity_units > 0),
    gross_weight_kg   DECIMAL(10,2) NULL     CHECK (gross_weight_kg > 0),
    status            VARCHAR(20)   NOT NULL DEFAULT 'ARMADO'
                      CHECK (status IN ('ARMADO', 'ETIQUETADO', 'CARGADO', 'DESPACHADO'))
);

IF OBJECT_ID(N'dbo.OperationalAlerts', N'U') IS NULL
CREATE TABLE dbo.OperationalAlerts (
    alert_id     BIGINT IDENTITY(1,1) PRIMARY KEY,
    alert_type   VARCHAR(35)   NOT NULL CHECK (alert_type IN (
                     'STOCK_CRITICO', 'RETRASO_PROVEEDOR', 'PROVEEDOR_BLOQUEADO',
                     'CERTIFICACION_VENCIDA', 'LOTE_VENCIDO', 'RIESGO_INCUMPLIMIENTO', 'CALIDAD_RECHAZO'
                 )),
    severity     VARCHAR(15)   NOT NULL CHECK (severity IN ('INFO', 'WARNING', 'CRITICAL')),
    entity_name  VARCHAR(60)   NOT NULL,
    entity_id    BIGINT        NOT NULL,
    message      NVARCHAR(400) NOT NULL,
    status       VARCHAR(20)   NOT NULL DEFAULT 'ACTIVA'
                 CHECK (status IN ('ACTIVA', 'RECONOCIDA', 'RESUELTA')),
    created_at   DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    resolved_by  INT           NULL REFERENCES dbo.Users(user_id),
    resolved_at  DATETIME2(3)  NULL
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Reservations_ActiveOrderBatch' AND object_id = OBJECT_ID(N'dbo.MaterialReservations'))
    CREATE UNIQUE INDEX UX_Reservations_ActiveOrderBatch
        ON dbo.MaterialReservations(supermarket_order_id, material_batch_id)
        WHERE status = 'ACTIVA';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MaterialBatches_Fefo' AND object_id = OBJECT_ID(N'dbo.MaterialBatches'))
    CREATE INDEX IX_MaterialBatches_Fefo
        ON dbo.MaterialBatches(material_id, qa_status, expiry_date)
        INCLUDE (stock_qty, reserved_qty, batch_code);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProductionOrders_Edd' AND object_id = OBJECT_ID(N'dbo.ProductionOrders'))
    CREATE INDEX IX_ProductionOrders_Edd
        ON dbo.ProductionOrders(line_id, status, due_date, priority);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SupplierOffers_MaterialActive' AND object_id = OBJECT_ID(N'dbo.SupplierOffers'))
    CREATE INDEX IX_SupplierOffers_MaterialActive
        ON dbo.SupplierOffers(material_id, is_active, valid_until)
        INCLUDE (supplier_id, unit_price, freight_cost, lead_time_days);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_Entity' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_Entity ON dbo.AuditLogs(entity_name, entity_id, changed_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Alerts_Active' AND object_id = OBJECT_ID(N'dbo.OperationalAlerts'))
    CREATE INDEX IX_Alerts_Active ON dbo.OperationalAlerts(status, severity, created_at DESC);
GO