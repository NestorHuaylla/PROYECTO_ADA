using SupermercadoSCM.Algorithms;
using SupermercadoSCM.Application.Telemetry;
using SupermercadoSCM.Domain.Entities;

namespace SupermercadoSCM.Application.Dtos;

public sealed record ApiEnvelope<T>(
    bool Ok,
    string Message,
    T Data,
    TelemetryInfo Telemetry
);

public sealed record OrderLineInputDto(
    int ProductId,
    decimal RequestedQty,
    string UnitOfMeasure,
    decimal UnitPrice
);

public sealed record RegisterOrderRequestDto(
    string OrderCode,
    int OrderVersion,
    string SupermarketName,
    string DestinationDc,
    DateTime RequiredDate,
    byte Priority,
    string? Notes,
    int UserId,
    IReadOnlyList<OrderLineInputDto> Items
);

public sealed record RegisterOrderResultDto(
    long OrderId,
    string OrderCode,
    int OrderVersion,
    string Status,
    bool WasIdempotentHit
);

public sealed record MrpRunResultDto(
    long OrderId,
    string OrderCode,
    string NewOrderStatus,
    IReadOnlyList<MrpRequirementResult> Requirements,
    IReadOnlyList<long> CreatedRequisitionIds,
    long? CreatedProductionOrderId
);

public sealed record ReceiveBatchRequestDto(
    string BatchCode,
    int MaterialId,
    int SupplierId,
    string SourceDocument,
    decimal Quantity,
    DateTime? ExpiryDate,
    string WarehouseLocation,
    string InspectionCriteria
);

public sealed record UpdateSupplierStatusRequestDto(
    string NewStatus,
    string Reason,
    int UserId
);

public sealed record SearchHitDto(
    string EntityType,
    string Code,
    string Title,
    string Status,
    string MatchStrategy
);


public sealed record ControlTowerSnapshotDto(
    KpiSummary Kpis,
    IReadOnlyList<ProductionLine> Lines,
    IReadOnlyList<Product> Products,
    IReadOnlyList<RawMaterial> RawMaterials,
    IReadOnlyList<MaterialBatch> Batches,
    IReadOnlyList<Supplier> Suppliers,
    IReadOnlyList<SupplierOffer> Offers,
    IReadOnlyList<SupermarketOrder> Orders,
    IReadOnlyList<PurchaseRequisition> Requisitions,
    IReadOnlyList<EddScheduledOrder> EddSchedule,
    IReadOnlyList<QualityInspection> Inspections,
    IReadOnlyList<NonConformityCapa> Capas,
    IReadOnlyList<ShipmentAsn> Shipments
);
