using SupermercadoSCM.Domain.Entities;
using SupermercadoSCM.Domain.Enums;

namespace SupermercadoSCM.Algorithms;

public sealed record MrpRequirementResult(
    int MaterialId,
    string MaterialCode,
    string MaterialName,
    string UnitOfMeasure,
    decimal GrossDemand,
    decimal ReleasedStock,
    decimal ReservedStock,
    decimal AvailableNetStock,
    decimal NetDeficit
);

public sealed record ScoredSupplierResult(
    Supplier Supplier,
    SupplierOffer Offer,
    decimal NormalizedPrice,
    decimal NormalizedLeadTime,
    decimal TotalLandedCost,
    decimal Score,
    bool IsEligible,
    string? ExclusionReason
);

public static class MrpAndScoringAlgorithms
{
    /// <summary>
    /// Punto de reposición O(1): ROP = DemandaDiaria * LeadTime + SafetyStock.
    /// </summary>
    public static decimal CalculateReorderPoint(RawMaterial material) =>
        Math.Round((material.AvgDailyDemand * material.StdLeadTimeDays) + material.SafetyStock, 4);

    /// <summary>
    /// Explosión MRP O(l * c + m): calcula demanda bruta con merma y descuenta solo stock LIBERADO, vigente y no reservado.
    /// </summary>
    public static IReadOnlyList<MrpRequirementResult> CalculateMrp(
        SupermarketOrder order,
        IEnumerable<Product> products,
        IEnumerable<RawMaterial> materials,
        IEnumerable<MaterialBatch> batches,
        DateTime referenceDate)
    {
        var productIndex = new HashIndex<int, Product>(products, p => p.ProductId);
        var materialIndex = new HashIndex<int, RawMaterial>(materials, m => m.MaterialId);
        var grossByMaterial = new Dictionary<int, decimal>();

        // 1. Explosión BOM con merma estándar: O(l * c)
        foreach (var item in order.Items)
        {
            var product = productIndex.GetOrDefault(item.ProductId);
            if (product is null) continue;

            foreach (var bom in product.Bom.Where(b => b.IsActive))
            {
                var gross = item.RequestedQty * bom.QtyPerUnit * (1m + bom.StdWastePct);
                grossByMaterial[bom.MaterialId] = grossByMaterial.GetValueOrDefault(bom.MaterialId) + gross;
            }
        }

        // 2. Consolidación de lotes aptos (solo LIBERADO y no vencido): O(m)
        var refDay = referenceDate.Date;
        var stockByMaterial = new Dictionary<int, (decimal Released, decimal Reserved)>();

        foreach (var batch in batches)
        {
            var isUnexpired = !batch.ExpiryDate.HasValue || batch.ExpiryDate.Value.Date > refDay;
            if (batch.QaStatus == BatchQaStatuses.Liberado && batch.StockQty > 0 && isUnexpired)
            {
                var current = stockByMaterial.GetValueOrDefault(batch.MaterialId);
                stockByMaterial[batch.MaterialId] = (
                    current.Released + batch.StockQty,
                    current.Reserved + batch.ReservedQty
                );
            }
        }

        // 3. Requerimiento neto por insumo requerido
        var results = new List<MrpRequirementResult>(grossByMaterial.Count);
        foreach (var (materialId, rawGross) in grossByMaterial)
        {
            var mat = materialIndex.GetOrDefault(materialId);
            if (mat is null) continue;

            var (released, reserved) = stockByMaterial.GetValueOrDefault(materialId);
            var gross = Math.Round(rawGross, 4);
            var availableNet = Math.Max(0m, Math.Round(released - reserved, 4));
            var deficit = Math.Max(0m, Math.Round(gross - availableNet, 4));

            results.Add(new MrpRequirementResult(
                mat.MaterialId,
                mat.MaterialCode,
                mat.Name,
                mat.UnitOfMeasure,
                gross,
                Math.Round(released, 4),
                Math.Round(reserved, 4),
                availableNet,
                deficit
            ));
        }

        return results;
    }

    /// <summary>
    /// Scoring multicriterio de proveedores O(n log n) con filtro de homologación, certificaciones y capacidad (T04).
    /// </summary>
    public static IReadOnlyList<ScoredSupplierResult> RankSuppliersForMaterial(
        int materialId,
        decimal requiredQty,
        IEnumerable<Supplier> suppliers,
        IEnumerable<SupplierOffer> offers,
        DateTime referenceDate,
        int? maxLeadTimeDays = null)
    {
        var refDay = referenceDate.Date;
        var supplierIndex = new HashIndex<int, Supplier>(suppliers, s => s.SupplierId);

        var candidates = new List<(Supplier Supplier, SupplierOffer Offer, bool Eligible, string? Reason)>();

        foreach (var offer in offers.Where(o => o.MaterialId == materialId && o.IsActive))
        {
            var supplier = supplierIndex.GetOrDefault(offer.SupplierId);
            if (supplier is null) continue;

            var eligible = true;
            string? reason = null;

            var hasExpiredCriticalCert = supplier.Certifications.Any(c =>
                c.IsCritical && (c.Status != "VIGENTE" || c.ExpiryDate.Date < refDay));

            if (supplier.Status != SupplierStatuses.Homologado)
            {
                eligible = false;
                reason = $"Proveedor en estado {supplier.Status}.";
            }
            else if (hasExpiredCriticalCert)
            {
                eligible = false;
                reason = "Certificación sanitaria crítica vencida o no vigente.";
            }
            else if (offer.ValidUntil.Date < refDay)
            {
                eligible = false;
                reason = $"Oferta comercial vencida el {offer.ValidUntil:yyyy-MM-dd}.";
            }
            else if (offer.MaxCapacityQty < requiredQty)
            {
                eligible = false;
                reason = $"Capacidad máxima ({offer.MaxCapacityQty}) menor a lo requerido ({requiredQty}).";
            }
            else if (maxLeadTimeDays.HasValue && offer.LeadTimeDays > maxLeadTimeDays.Value)
            {
                eligible = false;
                reason = $"Lead time ({offer.LeadTimeDays}d) supera ventana disponible ({maxLeadTimeDays.Value}d).";
            }

            candidates.Add((supplier, offer, eligible, reason));
        }

        if (candidates.Count == 0) return [];

        var poolForNorm = candidates.Where(c => c.Eligible).ToList();
        if (poolForNorm.Count == 0) poolForNorm = candidates;

        var minEffectiveUnitPrice = poolForNorm.Min(c => c.Offer.UnitPrice);
        var minLeadTime = poolForNorm.Min(c => c.Offer.LeadTimeDays);

        var scored = candidates.Select(c =>
        {
            var normPrice = c.Offer.UnitPrice <= 0 || minEffectiveUnitPrice <= 0
                ? 100m
                : Math.Clamp(Math.Round((minEffectiveUnitPrice / c.Offer.UnitPrice) * 100m, 2), 0m, 100m);

            var normLead = c.Offer.LeadTimeDays <= 0 || minLeadTime <= 0
                ? 100m
                : Math.Clamp(Math.Round(((decimal)minLeadTime / c.Offer.LeadTimeDays) * 100m, 2), 0m, 100m);

            var score = Math.Round(
                (0.30m * c.Supplier.QualityScore) +
                (0.25m * c.Supplier.OtifScore) +
                (0.20m * normPrice) +
                (0.15m * normLead) +
                (0.10m * c.Supplier.ComplianceScore),
                2
            );

            var effectiveQty = Math.Max(requiredQty, c.Offer.MinOrderQty);
            var totalLandedCost = Math.Round((effectiveQty * c.Offer.UnitPrice) + c.Offer.FreightCost, 2);

            return new ScoredSupplierResult(
                c.Supplier,
                c.Offer,
                normPrice,
                normLead,
                totalLandedCost,
                score,
                c.Eligible,
                c.Reason
            );
        }).ToList();

        // Orden O(n log n): Elegibles primero -> Mayor Score -> Menor Costo Total -> Código ascendente
        scored.Sort((a, b) =>
        {
            if (a.IsEligible != b.IsEligible) return a.IsEligible ? -1 : 1;
            var scoreCmp = b.Score.CompareTo(a.Score);
            if (scoreCmp != 0) return scoreCmp;
            var costCmp = a.TotalLandedCost.CompareTo(b.TotalLandedCost);
            if (costCmp != 0) return costCmp;
            return string.Compare(a.Supplier.SupplierCode, b.Supplier.SupplierCode, StringComparison.OrdinalIgnoreCase);
        });

        return scored;
    }
}
