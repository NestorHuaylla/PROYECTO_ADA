USE SupermercadoSCM;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER VIEW dbo.vw_StockAptoMRP AS
SELECT
    rm.material_id,
    rm.material_code,
    rm.name AS material_name,
    rm.unit_of_measure,
    rm.reorder_point,
    rm.safety_stock,
    ISNULL(SUM(mb.stock_qty), 0)                     AS stock_liberado_total,
    ISNULL(SUM(mb.reserved_qty), 0)                  AS stock_reservado_total,
    ISNULL(SUM(mb.stock_qty - mb.reserved_qty), 0)   AS stock_disponible_neto,
    CASE
        WHEN ISNULL(SUM(mb.stock_qty - mb.reserved_qty), 0) <= rm.reorder_point THEN 1
        ELSE 0
    END AS requiere_reposicion
FROM dbo.RawMaterials rm
LEFT JOIN dbo.MaterialBatches mb
    ON mb.material_id = rm.material_id
   AND mb.qa_status = 'LIBERADO'
   AND mb.stock_qty > 0
   AND (mb.expiry_date IS NULL OR mb.expiry_date > CAST(SYSUTCDATETIME() AS DATE))
WHERE rm.is_active = 1
GROUP BY
    rm.material_id, rm.material_code, rm.name,
    rm.unit_of_measure, rm.reorder_point, rm.safety_stock;
GO

CREATE OR ALTER VIEW dbo.vw_TrazabilidadLoteALote AS
SELECT
    so.order_code,
    so.supermarket_name,
    so.status              AS order_status,
    p.sku,
    p.gtin,
    p.name                 AS product_name,
    po.op_code,
    mb.batch_code          AS raw_material_batch,
    rm.material_code,
    s.business_name        AS raw_material_supplier,
    pc.consumed_qty,
    fb.batch_code          AS finished_product_batch,
    fb.qa_status           AS finished_qa_status,
    lu.sscc_code,
    sa.asn_code,
    sa.status              AS shipment_status
FROM dbo.SupermarketOrders so
JOIN dbo.ProductionOrders po            ON po.supermarket_order_id = so.order_id
JOIN dbo.Products p                     ON p.product_id = po.product_id
LEFT JOIN dbo.ProductionConsumptions pc ON pc.production_order_id = po.production_order_id
LEFT JOIN dbo.MaterialBatches mb        ON mb.batch_id = pc.material_batch_id
LEFT JOIN dbo.RawMaterials rm           ON rm.material_id = mb.material_id
LEFT JOIN dbo.Suppliers s               ON s.supplier_id = mb.supplier_id
LEFT JOIN dbo.FinishedProductBatches fb ON fb.production_order_id = po.production_order_id
LEFT JOIN dbo.LogisticUnitsSscc lu      ON lu.finished_batch_id = fb.finished_batch_id
LEFT JOIN dbo.ShipmentsAsn sa           ON sa.shipment_id = lu.shipment_id;
GO

CREATE OR ALTER VIEW dbo.vw_KpisResumen AS
WITH OrderStats AS (
    SELECT
        COUNT(*) AS total_orders,
        SUM(CASE
            WHEN status IN ('DESPACHADA', 'CERRADA')
             AND promised_date IS NOT NULL
             AND promised_date <= required_date THEN 1 ELSE 0
        END) AS otif_orders,
        AVG(CAST(DATEDIFF(MINUTE, order_date, confirmed_at) AS DECIMAL(18,2))) AS avg_confirm_minutes
    FROM dbo.SupermarketOrders
    WHERE status NOT IN ('RECHAZADA', 'CANCELADA')
),
FillStats AS (
    SELECT
        SUM(requested_qty)  AS total_requested,
        SUM(dispatched_qty) AS total_dispatched
    FROM dbo.SupermarketOrderItems
),
DefectStats AS (
    SELECT
        COUNT(*) AS total_batches,
        SUM(CASE WHEN qa_status IN ('RECHAZADO', 'BLOQUEADO') THEN 1 ELSE 0 END) AS rejected_batches
    FROM dbo.MaterialBatches
),
PoLeadTime AS (
    SELECT
        AVG(CAST(DATEDIFF(DAY, issue_date, received_date) AS DECIMAL(18,2))) AS avg_purchase_lead_days
    FROM dbo.MaterialPurchaseOrders
    WHERE received_date IS NOT NULL
),
PlanStats AS (
    SELECT
        COUNT(*) AS total_planned_ops,
        SUM(CASE WHEN status = 'TERMINADA' AND actual_end <= planned_end THEN 1 ELSE 0 END) AS on_plan_ops
    FROM dbo.ProductionOrders
    WHERE status <> 'CANCELADA'
),
StockoutStats AS (
    SELECT
        COUNT(*) AS total_reqs,
        SUM(CASE WHEN trigger_reason = 'DEFICIT_MRP' THEN 1 ELSE 0 END) AS stockout_reqs
    FROM dbo.PurchaseRequisitions
)
SELECT
    CAST(100.0 * o.otif_orders / NULLIF(o.total_orders, 0) AS DECIMAL(6,2))         AS otif_pct,
    CAST(100.0 * f.total_dispatched / NULLIF(f.total_requested, 0) AS DECIMAL(6,2)) AS fill_rate_pct,
    CAST(100.0 * d.rejected_batches / NULLIF(d.total_batches, 0) AS DECIMAL(6,2))   AS supplier_defect_rate_pct,
    CAST(pl.avg_purchase_lead_days AS DECIMAL(8,2))                                  AS avg_purchase_lead_time_days,
    CAST(100.0 * ps.on_plan_ops / NULLIF(ps.total_planned_ops, 0) AS DECIMAL(6,2))  AS plan_adherence_pct,
    CAST(100.0 * st.stockout_reqs / NULLIF(st.total_reqs, 0) AS DECIMAL(6,2))       AS stockout_rate_pct,
    CAST(o.avg_confirm_minutes AS DECIMAL(10,2))                                     AS avg_confirmation_minutes
FROM OrderStats o
CROSS JOIN FillStats f
CROSS JOIN DefectStats d
CROSS JOIN PoLeadTime pl
CROSS JOIN PlanStats ps
CROSS JOIN StockoutStats st;
GO