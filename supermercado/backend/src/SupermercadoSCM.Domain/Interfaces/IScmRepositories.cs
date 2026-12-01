using SupermercadoSCM.Domain.Entities;

namespace SupermercadoSCM.Domain.Interfaces;

public interface ICatalogRepository
{
    Task<IReadOnlyList<Product>> GetProductsWithBomAsync(CancellationToken ct = default);
    Task<IReadOnlyList<RawMaterial>> GetRawMaterialsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProductionLine>> GetProductionLinesAsync(CancellationToken ct = default);
}

public interface IInventoryRepository
{
    Task<IReadOnlyList<MaterialBatch>> GetMaterialBatchesAsync(CancellationToken ct = default);
    Task<decimal> ReserveStockFefoAsync(long supermarketOrderId, int materialId, decimal requiredQty, int userId, CancellationToken ct = default);
    Task<long> ReceiveBatchInQuarantineAsync(MaterialBatch batch, string inspectionCriteria, CancellationToken ct = default);
}

public interface IProcurementRepository
{
    Task<IReadOnlyList<Supplier>> GetSuppliersWithCertsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SupplierOffer>> GetActiveOffersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PurchaseRequisition>> GetRequisitionsAsync(CancellationToken ct = default);
    Task<long> CreateRequisitionAsync(PurchaseRequisition requisition, CancellationToken ct = default);
    Task UpdateSupplierStatusAsync(int supplierId, string newStatus, string reason, int userId, CancellationToken ct = default);
}

public interface IOperationsRepository
{
    Task<IReadOnlyList<SupermarketOrder>> GetOrdersWithItemsAsync(CancellationToken ct = default);
    Task<SupermarketOrder?> FindOrderByCodeAndVersionAsync(string orderCode, int version, CancellationToken ct = default);
    Task<long> CreateOrderAsync(SupermarketOrder order, CancellationToken ct = default);
    Task UpdateOrderStatusAsync(long orderId, string newStatus, DateTime? promisedDate, int userId, string reason, CancellationToken ct = default);
    Task<IReadOnlyList<ProductionOrder>> GetProductionOrdersAsync(CancellationToken ct = default);
    Task<long> CreateProductionOrderAsync(ProductionOrder productionOrder, CancellationToken ct = default);
    Task<IReadOnlyList<QualityInspection>> GetInspectionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NonConformityCapa>> GetCapasAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ShipmentAsn>> GetShipmentsWithUnitsAsync(CancellationToken ct = default);
    Task ValidateAndEmitAsnAsync(long shipmentId, int userId, CancellationToken ct = default);
    Task<KpiSummary> GetKpiSummaryAsync(CancellationToken ct = default);
}
