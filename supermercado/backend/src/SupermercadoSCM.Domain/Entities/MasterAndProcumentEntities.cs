namespace SupermercadoSCM.Domain.Entities;

public sealed class ProductionLine
{
    public int LineId { get; set; }
    public string LineCode { get; set; } = string.Empty;
    public string LineName { get; set; } = string.Empty;
    public decimal DailyCapacityUnits { get; set; }
    public decimal DailyCapacityHours { get; set; }
    public string Status { get; set; } = "ACTIVA";
}

public sealed class Product
{
    public int ProductId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Gtin { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string UnitOfMeasure { get; set; } = "UND";
    public decimal StdProdMinutesPerUnit { get; set; }
    public int? DefaultLineId { get; set; }
    public bool IsActive { get; set; } = true;
    public List<ProductBom> Bom { get; set; } = [];
}

public sealed class RawMaterial
{
    public int MaterialId { get; set; }
    public string MaterialCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string UnitOfMeasure { get; set; } = string.Empty;
    public decimal ReorderPoint { get; set; }
    public decimal SafetyStock { get; set; }
    public decimal AvgDailyDemand { get; set; }
    public int StdLeadTimeDays { get; set; }
    public bool IsPerishable { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public sealed class ProductBom
{
    public int BomId { get; set; }
    public int ProductId { get; set; }
    public int MaterialId { get; set; }
    public decimal QtyPerUnit { get; set; }
    public decimal StdWastePct { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Supplier
{
    public int SupplierId { get; set; }
    public string SupplierCode { get; set; } = string.Empty;
    public string BusinessName { get; set; } = string.Empty;
    public string TaxId { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int StdLeadTimeDays { get; set; }
    public string Status { get; set; } = "PENDIENTE";
    public decimal QualityScore { get; set; }
    public decimal OtifScore { get; set; }
    public decimal ComplianceScore { get; set; }
    public decimal OverallScore { get; set; }
    public List<SupplierCertification> Certifications { get; set; } = [];
}

public sealed class SupplierCertification
{
    public int CertificationId { get; set; }
    public int SupplierId { get; set; }
    public string CertType { get; set; } = string.Empty;
    public string CertCode { get; set; } = string.Empty;
    public DateTime IssuedDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public bool IsCritical { get; set; } = true;
    public string Status { get; set; } = "VIGENTE";
}

public sealed class SupplierOffer
{
    public int OfferId { get; set; }
    public int SupplierId { get; set; }
    public int MaterialId { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal FreightCost { get; set; }
    public string CurrencyCode { get; set; } = "PEN";
    public decimal MinOrderQty { get; set; }
    public decimal MaxCapacityQty { get; set; }
    public int LeadTimeDays { get; set; }
    public DateTime ValidUntil { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class PurchaseRequisition
{
    public long RequisitionId { get; set; }
    public string ReqCode { get; set; } = string.Empty;
    public long? SupermarketOrderId { get; set; }
    public int MaterialId { get; set; }
    public decimal RequiredQty { get; set; }
    public DateTime RequiredDate { get; set; }
    public string TriggerReason { get; set; } = "DEFICIT_MRP";
    public string Status { get; set; } = "ABIERTA";
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class MaterialPurchaseOrder
{
    public long PoId { get; set; }
    public string PoCode { get; set; } = string.Empty;
    public long? RequisitionId { get; set; }
    public int SupplierId { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime ExpectedDate { get; set; }
    public DateTime? ReceivedDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "PENDIENTE_APROBACION";
    public int? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public int CreatedBy { get; set; }
}
