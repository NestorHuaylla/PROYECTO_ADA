namespace SupermercadoSCM.Domain.Entities;

public sealed class MaterialBatch
{
    public long BatchId { get; set; }
    public string BatchCode { get; set; } = string.Empty;
    public int MaterialId { get; set; }
    public int SupplierId { get; set; }
    public long? PoId { get; set; }
    public string SourceDocument { get; set; } = string.Empty;
    public decimal ReceivedQty { get; set; }
    public decimal StockQty { get; set; }
    public decimal ReservedQty { get; set; }
    public DateTime ReceivedDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string WarehouseLocation { get; set; } = "ZONA-RECEPCION";
    public string QaStatus { get; set; } = "EN_INSPECCION";

    public decimal AvailableQty => StockQty - ReservedQty;
}

public sealed class MaterialReservation
{
    public long ReservationId { get; set; }
    public long SupermarketOrderId { get; set; }
    public int MaterialId { get; set; }
    public long MaterialBatchId { get; set; }
    public decimal ReservedQty { get; set; }
    public string Status { get; set; } = "ACTIVA";
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class SupermarketOrder
{
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int OrderVersion { get; set; } = 1;
    public string SupermarketName { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public DateTime RequiredDate { get; set; }
    public DateTime? PromisedDate { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public string DestinationDc { get; set; } = string.Empty;
    public byte Priority { get; set; } = 3;
    public string Status { get; set; } = "RECIBIDA";
    public string? IdempotentResponseJson { get; set; }
    public string? Notes { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<SupermarketOrderItem> Items { get; set; } = [];
}

public sealed class SupermarketOrderItem
{
    public long OrderItemId { get; set; }
    public long OrderId { get; set; }
    public int ProductId { get; set; }
    public decimal RequestedQty { get; set; }
    public decimal? ConfirmedQty { get; set; }
    public decimal DispatchedQty { get; set; }
    public string UnitOfMeasure { get; set; } = "UND";
    public decimal UnitPrice { get; set; }
}

public sealed class ProductionOrder
{
    public long ProductionOrderId { get; set; }
    public string OpCode { get; set; } = string.Empty;
    public long SupermarketOrderId { get; set; }
    public int ProductId { get; set; }
    public int LineId { get; set; }
    public decimal PlannedQty { get; set; }
    public decimal ProducedQty { get; set; }
    public decimal WasteQty { get; set; }
    public DateTime DueDate { get; set; }
    public DateTime PlannedStart { get; set; }
    public DateTime PlannedEnd { get; set; }
    public DateTime? ActualStart { get; set; }
    public DateTime? ActualEnd { get; set; }
    public byte Priority { get; set; } = 3;
    public string Status { get; set; } = "PLANIFICADA";
}

public sealed class FinishedProductBatch
{
    public long FinishedBatchId { get; set; }
    public string BatchCode { get; set; } = string.Empty;
    public long ProductionOrderId { get; set; }
    public int ProductId { get; set; }
    public decimal ProducedQty { get; set; }
    public decimal AvailableQty { get; set; }
    public DateTime ProductionDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string QaStatus { get; set; } = "EN_INSPECCION";
}

public sealed class QualityInspection
{
    public long InspectionId { get; set; }
    public string LotType { get; set; } = "MATERIA_PRIMA";
    public long? MaterialBatchId { get; set; }
    public long? FinishedBatchId { get; set; }
    public string Criteria { get; set; } = string.Empty;
    public string Result { get; set; } = "PENDIENTE";
    public string Disposition { get; set; } = "PENDIENTE";
    public string? Evidence { get; set; }
    public string? Reason { get; set; }
    public int? InspectorId { get; set; }
    public DateTime? InspectedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class NonConformityCapa
{
    public long CapaId { get; set; }
    public string NcCode { get; set; } = string.Empty;
    public long InspectionId { get; set; }
    public string Severity { get; set; } = "MEDIA";
    public string Description { get; set; } = string.Empty;
    public string? RootCause { get; set; }
    public string CorrectiveAction { get; set; } = string.Empty;
    public int OwnerUserId { get; set; }
    public DateTime DueDate { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string Status { get; set; } = "ABIERTA";
}

public sealed class ShipmentAsn
{
    public long ShipmentId { get; set; }
    public string AsnCode { get; set; } = string.Empty;
    public long SupermarketOrderId { get; set; }
    public string CarrierName { get; set; } = string.Empty;
    public string? VehiclePlate { get; set; }
    public string DestinationDc { get; set; } = string.Empty;
    public DateTime ScheduledDispatchAt { get; set; }
    public DateTime? AsnSentAt { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public bool AllowPartialDelivery { get; set; }
    public string Status { get; set; } = "EN_PREPARACION";
    public int CreatedBy { get; set; }
    public List<LogisticUnitSscc> Units { get; set; } = [];
}

public sealed class LogisticUnitSscc
{
    public long SsccId { get; set; }
    public string SsccCode { get; set; } = string.Empty;
    public long ShipmentId { get; set; }
    public long FinishedBatchId { get; set; }
    public string UnitType { get; set; } = "PALLET";
    public decimal QuantityUnits { get; set; }
    public decimal? GrossWeightKg { get; set; }
    public string Status { get; set; } = "ARMADO";
}

public sealed class OperationalAlert
{
    public long AlertId { get; set; }
    public string AlertType { get; set; } = string.Empty;
    public string Severity { get; set; } = "WARNING";
    public string EntityName { get; set; } = string.Empty;
    public long EntityId { get; set; }
    public string Message { get; set; } = string.Empty;
    public string Status { get; set; } = "ACTIVA";
    public DateTime CreatedAt { get; set; }
}

public sealed class KpiSummary
{
    public decimal? OtifPct { get; set; }
    public decimal? FillRatePct { get; set; }
    public decimal? SupplierDefectRatePct { get; set; }
    public decimal? AvgPurchaseLeadTimeDays { get; set; }
    public decimal? PlanAdherencePct { get; set; }
    public decimal? StockoutRatePct { get; set; }
    public decimal? AvgConfirmationMinutes { get; set; }
}
