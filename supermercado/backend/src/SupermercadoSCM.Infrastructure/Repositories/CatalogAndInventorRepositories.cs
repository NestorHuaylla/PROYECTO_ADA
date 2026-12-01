using System.Data;
using Dapper;
using SupermercadoSCM.Domain.Entities;
using SupermercadoSCM.Domain.Interfaces;
using SupermercadoSCM.Infrastructure.Persistence;

namespace SupermercadoSCM.Infrastructure.Repositories;

public sealed class CatalogRepository(ISqlConnectionFactory connectionFactory) : ICatalogRepository
{
    public async Task<IReadOnlyList<Product>> GetProductsWithBomAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT * FROM dbo.Products WHERE is_active = 1 ORDER BY sku;
            SELECT * FROM dbo.ProductBom WHERE is_active = 1;
            """;

        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync(ct);

        using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: ct));
        var products = (await multi.ReadAsync<Product>()).ToList();
        var boms = await multi.ReadAsync<ProductBom>();

        var bomByProduct = boms.GroupBy(b => b.ProductId)
                               .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var product in products)
        {
            if (bomByProduct.TryGetValue(product.ProductId, out var productBoms))
            {
                product.Bom = productBoms;
            }
        }

        return products;
    }

    public async Task<IReadOnlyList<RawMaterial>> GetRawMaterialsAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.RawMaterials WHERE is_active = 1 ORDER BY material_code;";
        await using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<RawMaterial>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<ProductionLine>> GetProductionLinesAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.ProductionLines ORDER BY line_code;";
        await using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<ProductionLine>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }
}

public sealed class InventoryRepository(ISqlConnectionFactory connectionFactory) : IInventoryRepository
{
    public async Task<IReadOnlyList<MaterialBatch>> GetMaterialBatchesAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM dbo.MaterialBatches ORDER BY expiry_date ASC, batch_id ASC;";
        await using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<MaterialBatch>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<decimal> ReserveStockFefoAsync(
        long supermarketOrderId,
        int materialId,
        decimal requiredQty,
        int userId,
        CancellationToken ct = default)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@SupermarketOrderId", supermarketOrderId, DbType.Int64);
        parameters.Add("@MaterialId", materialId, DbType.Int32);
        parameters.Add("@RequiredQty", requiredQty, DbType.Decimal);
        parameters.Add("@UserId", userId, DbType.Int32);
        parameters.Add("@DeficitQty", dbType: DbType.Decimal, direction: ParameterDirection.Output, precision: 18, scale: 4);

        await using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.sp_ReservarStockFefo",
            parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct
        ));

        return parameters.Get<decimal>("@DeficitQty");
    }

    public async Task<long> ReceiveBatchInQuarantineAsync(
        MaterialBatch batch,
        string inspectionCriteria,
        CancellationToken ct = default)
    {
        const string insertBatchSql = """
            INSERT INTO dbo.MaterialBatches (
                batch_code, material_id, supplier_id, po_id, source_document,
                received_qty, stock_qty, reserved_qty, expiry_date, warehouse_location, qa_status
            )
            OUTPUT INSERTED.batch_id
            VALUES (
                @BatchCode, @MaterialId, @SupplierId, @PoId, @SourceDocument,
                @ReceivedQty, @StockQty, 0, @ExpiryDate, @WarehouseLocation, 'EN_INSPECCION'
            );
            """;

        const string insertInspectionSql = """
            INSERT INTO dbo.QualityInspections (
                lot_type, material_batch_id, criteria, result, disposition, evidence
            )
            VALUES (
                'MATERIA_PRIMA', @BatchId, @Criteria, 'PENDIENTE', 'PENDIENTE', @Evidence
            );
            """;

        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        try
        {
            var batchId = await conn.ExecuteScalarAsync<long>(
                new CommandDefinition(insertBatchSql, batch, transaction: tx, cancellationToken: ct)
            );

            await conn.ExecuteAsync(new CommandDefinition(
                insertInspectionSql,
                new { BatchId = batchId, Criteria = inspectionCriteria, Evidence = $"Recepción {batch.SourceDocument}" },
                transaction: tx,
                cancellationToken: ct
            ));

            await tx.CommitAsync(ct);
            return batchId;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}
