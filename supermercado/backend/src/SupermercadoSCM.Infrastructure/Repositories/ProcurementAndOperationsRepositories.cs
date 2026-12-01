using System.Data;
using Dapper;
using SupermercadoSCM.Domain.Entities;
using SupermercadoSCM.Domain.Interfaces;
using SupermercadoSCM.Infrastructure.Persistence;

namespace SupermercadoSCM.Infrastructure.Repositories;

public sealed class ProcurementRepository(ISqlConnectionFactory connectionFactory) : IProcurementRepository
{
    public async Task<IReadOnlyList<Supplier>> GetSuppliersWithCertsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT * FROM dbo.Suppliers ORDER BY supplier_code;
            SELECT * FROM dbo.SupplierCertifications;
            """;

        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync(ct);

        using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: ct));
        var suppliers = (await multi.ReadAsync<Supplier>()).ToList();
        var certs = await multi.ReadAsync<SupplierCertification>();

        var certsBySupplier = certs.GroupBy(c => c.SupplierId)
                                   .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var supplier in suppliers)
        {
            if (certsBySupplier.TryGetValue(supplier.SupplierId, out var list))
            {
                supplier.Certifications = list;
            }
        }

        return suppliers;
    }

    public async Task<IReadOnlyList<SupplierOffer>> GetActiveOffersAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.SupplierOffers WHERE is_active = 1;";
        await using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<SupplierOffer>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<PurchaseRequisition>> GetRequisitionsAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.PurchaseRequisitions ORDER BY created_at DESC;";
        await using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<PurchaseRequisition>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<long> CreateRequisitionAsync(PurchaseRequisition requisition, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO dbo.PurchaseRequisitions (
                req_code, supermarket_order_id, material_id, required_qty,
                required_date, trigger_reason, status, created_by
            )
            OUTPUT INSERTED.requisition_id
            VALUES (
                @ReqCode, @SupermarketOrderId, @MaterialId, @RequiredQty,
                @RequiredDate, @TriggerReason, @Status, @CreatedBy
            );
            """;

        await using var conn = connectionFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<long>(new CommandDefinition(sql, requisition, cancellationToken: ct));
    }

    public async Task UpdateSupplierStatusAsync(
        int supplierId,
        string newStatus,
        string reason,
        int userId,
        CancellationToken ct = default)
    {
        const string getOldSql = "SELECT status FROM dbo.Suppliers WHERE supplier_id = @SupplierId;";
        const string updateSql = "UPDATE dbo.Suppliers SET status = @NewStatus WHERE supplier_id = @SupplierId;";
        const string auditSql = """
            INSERT INTO dbo.AuditLogs (entity_name, entity_id, action_name, previous_status, new_status, reason, changed_by)
            VALUES ('Suppliers', @SupplierId, 'CAMBIO_ESTADO_PROVEEDOR', @OldStatus, @NewStatus, @Reason, @UserId);
            """;

        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        try
        {
            var oldStatus = await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(getOldSql, new { SupplierId = supplierId }, transaction: tx, cancellationToken: ct)
            );

            await conn.ExecuteAsync(
                new CommandDefinition(updateSql, new { SupplierId = supplierId, NewStatus = newStatus }, transaction: tx, cancellationToken: ct)
            );

            await conn.ExecuteAsync(
                new CommandDefinition(
                    auditSql,
                    new { SupplierId = supplierId, OldStatus = oldStatus, NewStatus = newStatus, Reason = reason, UserId = userId },
                    transaction: tx,
                    cancellationToken: ct
                )
            );

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}

public sealed class OperationsRepository(ISqlConnectionFactory connectionFactory) : IOperationsRepository
{
    public async Task<IReadOnlyList<SupermarketOrder>> GetOrdersWithItemsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT * FROM dbo.SupermarketOrders ORDER BY created_at DESC;
            SELECT * FROM dbo.SupermarketOrderItems;
            """;

        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync(ct);

        using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: ct));
        var orders = (await multi.ReadAsync<SupermarketOrder>()).ToList();
        var items = await multi.ReadAsync<SupermarketOrderItem>();

        var itemsByOrder = items.GroupBy(i => i.OrderId)
                                .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var order in orders)
        {
            if (itemsByOrder.TryGetValue(order.OrderId, out var list))
            {
                order.Items = list;
            }
        }

        return orders;
    }

    public async Task<SupermarketOrder?> FindOrderByCodeAndVersionAsync(string orderCode, int version, CancellationToken ct = default)
    {
        const string sql = """
            SELECT * FROM dbo.SupermarketOrders
            WHERE order_code = @OrderCode AND order_version = @Version;
            """;

        await using var conn = connectionFactory.CreateConnection();
        var order = await conn.QuerySingleOrDefaultAsync<SupermarketOrder>(
            new CommandDefinition(sql, new { OrderCode = orderCode, Version = version }, cancellationToken: ct)
        );

        if (order is not null)
        {
            const string itemsSql = "SELECT * FROM dbo.SupermarketOrderItems WHERE order_id = @OrderId;";
            var items = await conn.QueryAsync<SupermarketOrderItem>(
                new CommandDefinition(itemsSql, new { order.OrderId }, cancellationToken: ct)
            );
            order.Items = items.ToList();
        }

        return order;
    }

    public async Task<long> CreateOrderAsync(SupermarketOrder order, CancellationToken ct = default)
    {
        const string insertOrderSql = """
            INSERT INTO dbo.SupermarketOrders (
                order_code, order_version, supermarket_name, required_date,
                destination_dc, priority, status, notes, created_by
            )
            OUTPUT INSERTED.order_id
            VALUES (
                @OrderCode, @OrderVersion, @SupermarketName, @RequiredDate,
                @DestinationDc, @Priority, @Status, @Notes, @CreatedBy
            );
            """;

        const string insertItemSql = """
            INSERT INTO dbo.SupermarketOrderItems (
                order_id, product_id, requested_qty, unit_of_measure, unit_price
            )
            VALUES (
                @OrderId, @ProductId, @RequestedQty, @UnitOfMeasure, @UnitPrice
            );
            """;

        const string auditSql = """
            INSERT INTO dbo.AuditLogs (entity_name, entity_id, action_name, new_status, reason, changed_by)
            VALUES ('SupermarketOrders', @OrderId, 'REGISTRAR_OCS', @Status, @Reason, @CreatedBy);
            """;

        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        try
        {
            var orderId = await conn.ExecuteScalarAsync<long>(
                new CommandDefinition(insertOrderSql, order, transaction: tx, cancellationToken: ct)
            );

            foreach (var item in order.Items)
            {
                item.OrderId = orderId;
                await conn.ExecuteAsync(new CommandDefinition(insertItemSql, item, transaction: tx, cancellationToken: ct));
            }

            await conn.ExecuteAsync(new CommandDefinition(
                auditSql,
                new { OrderId = orderId, order.Status, Reason = $"Recepción OCS {order.OrderCode} v{order.OrderVersion}", order.CreatedBy },
                transaction: tx,
                cancellationToken: ct
            ));

            await tx.CommitAsync(ct);
            return orderId;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task UpdateOrderStatusAsync(
        long orderId,
        string newStatus,
        DateTime? promisedDate,
        int userId,
        string reason,
        CancellationToken ct = default)
    {
        const string getOldSql = "SELECT status FROM dbo.SupermarketOrders WHERE order_id = @OrderId;";
        const string updateSql = """
            UPDATE dbo.SupermarketOrders
            SET status = @NewStatus,
                promised_date = COALESCE(@PromisedDate, promised_date),
                confirmed_at = CASE WHEN confirmed_at IS NULL AND @NewStatus IN ('CONFIRMADA', 'PLANIFICADA') THEN SYSUTCDATETIME() ELSE confirmed_at END
            WHERE order_id = @OrderId;
            """;
        const string auditSql = """
            INSERT INTO dbo.AuditLogs (entity_name, entity_id, action_name, previous_status, new_status, reason, changed_by)
            VALUES ('SupermarketOrders', @OrderId, 'TRANSICION_OCS', @OldStatus, @NewStatus, @Reason, @UserId);
            """;

        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        try
        {
            var oldStatus = await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(getOldSql, new { OrderId = orderId }, transaction: tx, cancellationToken: ct)
            );

            await conn.ExecuteAsync(
                new CommandDefinition(updateSql, new { OrderId = orderId, NewStatus = newStatus, PromisedDate = promisedDate }, transaction: tx, cancellationToken: ct)
            );

            await conn.ExecuteAsync(
                new CommandDefinition(auditSql, new { OrderId = orderId, OldStatus = oldStatus, NewStatus = newStatus, Reason = reason, UserId = userId }, transaction: tx, cancellationToken: ct)
            );

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<IReadOnlyList<ProductionOrder>> GetProductionOrdersAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.ProductionOrders ORDER BY due_date ASC, priority ASC;";
        await using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<ProductionOrder>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<long> CreateProductionOrderAsync(ProductionOrder productionOrder, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO dbo.ProductionOrders (
                op_code, supermarket_order_id, product_id, line_id,
                planned_qty, produced_qty, waste_qty, due_date,
                planned_start, planned_end, priority, status
            )
            OUTPUT INSERTED.production_order_id
            VALUES (
                @OpCode, @SupermarketOrderId, @ProductId, @LineId,
                @PlannedQty, 0, 0, @DueDate,
                @PlannedStart, @PlannedEnd, @Priority, @Status
            );
            """;

        await using var conn = connectionFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<long>(new CommandDefinition(sql, productionOrder, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<QualityInspection>> GetInspectionsAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.QualityInspections ORDER BY created_at DESC;";
        await using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<QualityInspection>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<NonConformityCapa>> GetCapasAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.NonConformitiesCapa ORDER BY due_date ASC;";
        await using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<NonConformityCapa>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<ShipmentAsn>> GetShipmentsWithUnitsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT * FROM dbo.ShipmentsAsn ORDER BY created_at DESC;
            SELECT * FROM dbo.LogisticUnitsSscc;
            """;

        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync(ct);

        using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: ct));
        var shipments = (await multi.ReadAsync<ShipmentAsn>()).ToList();
        var units = await multi.ReadAsync<LogisticUnitSscc>();

        var unitsByShipment = units.GroupBy(u => u.ShipmentId)
                                   .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var shipment in shipments)
        {
            if (unitsByShipment.TryGetValue(shipment.ShipmentId, out var list))
            {
                shipment.Units = list;
            }
        }

        return shipments;
    }

    public async Task ValidateAndEmitAsnAsync(long shipmentId, int userId, CancellationToken ct = default)
    {
        await using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.sp_ValidarYEmitirAsn",
            new { ShipmentId = shipmentId, UserId = userId },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct
        ));
    }

    public async Task<KpiSummary> GetKpiSummaryAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.vw_KpisResumen;";
        await using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<KpiSummary>(new CommandDefinition(sql, cancellationToken: ct))
               ?? new KpiSummary();
    }
}
