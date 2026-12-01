USE SupermercadoSCM;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.sp_ReservarStockFefo
    @SupermarketOrderId BIGINT,
    @MaterialId         INT,
    @RequiredQty        DECIMAL(18,4),
    @UserId             INT,
    @DeficitQty         DECIMAL(18,4) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Remaining DECIMAL(18,4) = @RequiredQty;
    DECLARE @BatchId   BIGINT;
    DECLARE @Available DECIMAL(18,4);
    DECLARE @ToReserve DECIMAL(18,4);

    BEGIN TRANSACTION;

    IF EXISTS (
        SELECT 1
        FROM dbo.MaterialReservations
        WHERE supermarket_order_id = @SupermarketOrderId
          AND material_id = @MaterialId
          AND status = 'ACTIVA'
    )
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50001, 'La orden ya posee una reserva activa para este material (RNF-01).', 1;
    END

    DECLARE cur_fefo CURSOR LOCAL FAST_FORWARD FOR
        SELECT batch_id, (stock_qty - reserved_qty) AS available_qty
        FROM dbo.MaterialBatches WITH (UPDLOCK, ROWLOCK)
        WHERE material_id = @MaterialId
          AND qa_status = 'LIBERADO'
          AND (stock_qty - reserved_qty) > 0
          AND (expiry_date IS NULL OR expiry_date > CAST(SYSUTCDATETIME() AS DATE))
        ORDER BY
            CASE WHEN expiry_date IS NULL THEN 1 ELSE 0 END,
            expiry_date ASC,
            batch_id ASC;

    OPEN cur_fefo;
    FETCH NEXT FROM cur_fefo INTO @BatchId, @Available;

    WHILE @@FETCH_STATUS = 0 AND @Remaining > 0
    BEGIN
        SET @ToReserve = CASE WHEN @Available >= @Remaining THEN @Remaining ELSE @Available END;

        UPDATE dbo.MaterialBatches
        SET reserved_qty = reserved_qty + @ToReserve
        WHERE batch_id = @BatchId;

        INSERT INTO dbo.MaterialReservations (
            supermarket_order_id, material_id, material_batch_id, reserved_qty, status, created_by
        )
        VALUES (
            @SupermarketOrderId, @MaterialId, @BatchId, @ToReserve, 'ACTIVA', @UserId
        );

        SET @Remaining = @Remaining - @ToReserve;
        FETCH NEXT FROM cur_fefo INTO @BatchId, @Available;
    END

    CLOSE cur_fefo;
    DEALLOCATE cur_fefo;

    SET @DeficitQty = @Remaining;

    INSERT INTO dbo.AuditLogs (entity_name, entity_id, action_name, new_status, reason, changed_by)
    VALUES (
        'SupermarketOrders',
        @SupermarketOrderId,
        'RESERVA_FEFO',
        CASE WHEN @DeficitQty = 0 THEN 'RESERVADO_COMPLETO' ELSE 'RESERVADO_PARCIAL' END,
        CONCAT('Material ID ', @MaterialId, ': solicitado ', @RequiredQty, ', déficit ', @DeficitQty),
        @UserId
    );

    COMMIT TRANSACTION;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_ValidarYEmitirAsn
    @ShipmentId BIGINT,
    @UserId     INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @OrderId        BIGINT;
    DECLARE @AllowPartial   BIT;
    DECLARE @RequestedTotal DECIMAL(18,4);
    DECLARE @PackedTotal    DECIMAL(18,4);

    BEGIN TRANSACTION;

    SELECT
        @OrderId = supermarket_order_id,
        @AllowPartial = allow_partial_delivery
    FROM dbo.ShipmentsAsn WITH (UPDLOCK)
    WHERE shipment_id = @ShipmentId;

    IF @OrderId IS NULL
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50002, 'El despacho/ASN especificado no existe.', 1;
    END

    IF EXISTS (
        SELECT 1
        FROM dbo.LogisticUnitsSscc lu
        JOIN dbo.FinishedProductBatches fb ON fb.finished_batch_id = lu.finished_batch_id
        WHERE lu.shipment_id = @ShipmentId
          AND fb.qa_status <> 'LIBERADO'
    )
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50003, 'Bloqueo QA (T07): existen lotes de producto terminado no liberados por Calidad.', 1;
    END

    SELECT @RequestedTotal = ISNULL(SUM(requested_qty), 0)
    FROM dbo.SupermarketOrderItems
    WHERE order_id = @OrderId;

    SELECT @PackedTotal = ISNULL(SUM(quantity_units), 0)
    FROM dbo.LogisticUnitsSscc
    WHERE shipment_id = @ShipmentId;

    IF @PackedTotal <= 0 OR @PackedTotal > @RequestedTotal
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50004, 'Inconsistencia de cantidad (T08): el total embalado excede la orden o es cero.', 1;
    END

    IF @PackedTotal < @RequestedTotal AND @AllowPartial = 0
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50005, 'Inconsistencia de cantidad (T08): entrega parcial no autorizada para esta orden.', 1;
    END

    UPDATE dbo.ShipmentsAsn
    SET status = 'ASN_ENVIADO',
        asn_sent_at = SYSUTCDATETIME()
    WHERE shipment_id = @ShipmentId;

    UPDATE dbo.SupermarketOrders
    SET status = 'ASN_ENVIADO'
    WHERE order_id = @OrderId;

    INSERT INTO dbo.AuditLogs (entity_name, entity_id, action_name, previous_status, new_status, reason, changed_by)
    VALUES (
        'ShipmentsAsn', @ShipmentId, 'EMITIR_ASN', 'VALIDADO', 'ASN_ENVIADO',
        CONCAT('ASN validado por QA y cantidad (', @PackedTotal, ' / ', @RequestedTotal, ')'),
        @UserId
    );

    COMMIT TRANSACTION;
END;
GO