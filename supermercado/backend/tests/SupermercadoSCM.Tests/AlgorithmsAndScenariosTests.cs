using SupermercadoSCM.Algorithms;
using SupermercadoSCM.Domain.Entities;
using SupermercadoSCM.Domain.Enums;
using SupermercadoSCM.Domain.StateMachines;

namespace SupermercadoSCM.Tests;

public sealed class AlgorithmsAndScenariosTests
{
    private static readonly DateTime RefDate = new(2026, 12, 1);

    [Fact]
    public void HashIndex_And_BinarySearch_Resolve_Exact_Items()
    {
        var catalog = new List<Product>
        {
            new() { ProductId = 1, Sku = "PT-JUG-1L", Name = "Néctar Durazno" },
            new() { ProductId = 2, Sku = "PT-PAN-500", Name = "Pan Integral" },
            new() { ProductId = 3, Sku = "PT-YOG-1L", Name = "Yogurt Griego" }
        };

        // Tabla Hash O(1)
        var hash = new HashIndex<int, Product>(catalog, p => p.ProductId);
        Assert.Equal("PT-YOG-1L", hash.GetOrDefault(3)?.Sku);

        // Búsqueda Binaria O(log n) sobre catálogo ordenado por SKU
        var found = BinarySearchCatalog.SearchByCode(catalog, p => p.Sku, "pt-pan-500");
        Assert.NotNull(found);
        Assert.Equal(2, found!.ProductId);
    }

    [Fact]
    public void T01_And_T03_Mrp_Calculates_Net_Deficit_And_Excludes_Quarantine_Or_Expired()
    {
        var products = new List<Product>
        {
            new()
            {
                ProductId = 1,
                Sku = "PT-YOG-1L",
                Bom = [new ProductBom { ProductId = 1, MaterialId = 10, QtyPerUnit = 1.0m, StdWastePct = 0.05m, IsActive = true }]
            }
        };
        var materials = new List<RawMaterial>
        {
            new() { MaterialId = 10, MaterialCode = "MP-LECHE", Name = "Leche Fresca", UnitOfMeasure = "LT" }
        };
        var batches = new List<MaterialBatch>
        {
            // Disponible neto = 400 - 50 = 350 LT
            new() { BatchId = 1, MaterialId = 10, StockQty = 400, ReservedQty = 50, QaStatus = BatchQaStatuses.Liberado, ExpiryDate = RefDate.AddDays(10) },
            // T06: En inspección/cuarentena -> MRP debe ignorarlo
            new() { BatchId = 2, MaterialId = 10, StockQty = 900, ReservedQty = 0, QaStatus = BatchQaStatuses.EnInspeccion, ExpiryDate = RefDate.AddDays(15) },
            // Vencido -> MRP debe ignorarlo
            new() { BatchId = 3, MaterialId = 10, StockQty = 500, ReservedQty = 0, QaStatus = BatchQaStatuses.Liberado, ExpiryDate = RefDate.AddDays(-1) }
        };

        // Caso T01: 200 und * 1.05 = 210 LT brutos <= 350 disponibles -> Déficit 0
        var orderT01 = new SupermarketOrder { OrderId = 1, Items = [new SupermarketOrderItem { ProductId = 1, RequestedQty = 200 }] };
        var resT01 = MrpAndScoringAlgorithms.CalculateMrp(orderT01, products, materials, batches, RefDate);
        Assert.Equal(210m, resT01[0].GrossDemand);
        Assert.Equal(350m, resT01[0].AvailableNetStock);
        Assert.Equal(0m, resT01[0].NetDeficit);

        // Caso T03: 500 und * 1.05 = 525 LT brutos > 350 disponibles -> Déficit 175 LT
        var orderT03 = new SupermarketOrder { OrderId = 2, Items = [new SupermarketOrderItem { ProductId = 1, RequestedQty = 500 }] };
        var resT03 = MrpAndScoringAlgorithms.CalculateMrp(orderT03, products, materials, batches, RefDate);
        Assert.Equal(525m, resT03[0].GrossDemand);
        Assert.Equal(175m, resT03[0].NetDeficit);
    }

    [Fact]
    public void T02_And_T07_StateMachine_Blocks_Illegal_Dispatch_Jumps()
    {
        // Prohibido saltar de RECIBIDA a ASN_ENVIADO sin pasar por Producción y QA
        Assert.False(OrderStateMachine.CanTransition(OrderStatuses.Recibida, OrderStatuses.AsnEnviado));
        Assert.Throws<InvalidOperationException>(() =>
            OrderStateMachine.EnsureValidTransition("OCS-2026-0001", OrderStatuses.Recibida, OrderStatuses.Despachada));

        // Transición válida tras liberación QA
        Assert.True(OrderStateMachine.CanTransition(OrderStatuses.ListaParaDespacho, OrderStatuses.AsnEnviado));
    }

    [Fact]
    public void T04_Supplier_Scoring_Excludes_Blocked_And_Reassigns_When_Primary_Blocked()
    {
        var suppliers = new List<Supplier>
        {
            new()
            {
                SupplierId = 1, SupplierCode = "PROV-01", Status = SupplierStatuses.Homologado,
                QualityScore = 96, OtifScore = 94, ComplianceScore = 95,
                Certifications = [new SupplierCertification { IsCritical = true, Status = "VIGENTE", ExpiryDate = RefDate.AddMonths(6) }]
            },
            new()
            {
                SupplierId = 2, SupplierCode = "PROV-02", Status = SupplierStatuses.Homologado,
                QualityScore = 88, OtifScore = 87, ComplianceScore = 90,
                Certifications = [new SupplierCertification { IsCritical = true, Status = "VIGENTE", ExpiryDate = RefDate.AddMonths(6) }]
            },
            new()
            {
                SupplierId = 3, SupplierCode = "PROV-03", Status = SupplierStatuses.Bloqueado,
                QualityScore = 99, OtifScore = 99, ComplianceScore = 99
            }
        };

        var offers = new List<SupplierOffer>
        {
            new() { OfferId = 1, SupplierId = 1, MaterialId = 10, UnitPrice = 2.40m, FreightCost = 100m, MinOrderQty = 100, MaxCapacityQty = 5000, LeadTimeDays = 2, ValidUntil = RefDate.AddMonths(3), IsActive = true },
            new() { OfferId = 2, SupplierId = 2, MaterialId = 10, UnitPrice = 2.30m, FreightCost = 120m, MinOrderQty = 100, MaxCapacityQty = 4000, LeadTimeDays = 3, ValidUntil = RefDate.AddMonths(3), IsActive = true },
            new() { OfferId = 3, SupplierId = 3, MaterialId = 10, UnitPrice = 1.50m, FreightCost = 50m, MinOrderQty = 100, MaxCapacityQty = 6000, LeadTimeDays = 1, ValidUntil = RefDate.AddMonths(3), IsActive = true }
        };

        var initialRanking = MrpAndScoringAlgorithms.RankSuppliersForMaterial(10, 500, suppliers, offers, RefDate);
        Assert.Equal("PROV-01", initialRanking[0].Supplier.SupplierCode);
        Assert.False(initialRanking.Last().IsEligible); // PROV-03 excluido por estar BLOQUEADO

        // T04: Bloqueamos al proveedor #1 y verificamos reasignación automática a PROV-02
        suppliers[0].Status = SupplierStatuses.Bloqueado;
        var reassigned = MrpAndScoringAlgorithms.RankSuppliersForMaterial(10, 500, suppliers, offers, RefDate);
        Assert.Equal("PROV-02", reassigned[0].Supplier.SupplierCode);
        Assert.True(reassigned[0].IsEligible);
    }

    [Fact]
    public void T05_Edd_Prioritizes_Earliest_DueDate_And_Detects_Capacity_Overload()
    {
        var lines = new List<ProductionLine>
        {
            new() { LineId = 1, LineCode = "LINEA-LAC-01", DailyCapacityUnits = 1000m }
        };
        var orders = new List<ProductionOrder>
        {
            new() { ProductionOrderId = 1, OpCode = "OP-NORMAL", LineId = 1, PlannedQty = 800m, DueDate = RefDate.AddDays(5), Priority = 3, Status = ProductionStatuses.Planificada },
            new() { ProductionOrderId = 2, OpCode = "OP-URGENTE", LineId = 1, PlannedQty = 1500m, DueDate = RefDate.AddDays(1), Priority = 1, Status = ProductionStatuses.Planificada }
        };

        var schedule = FefoAndEddAlgorithms.ScheduleEdd(orders, lines, RefDate);

        // OP-URGENTE va primero por tener DueDate más cercana
        Assert.Equal("OP-URGENTE", schedule[0].Order.OpCode);
        Assert.Equal(1, schedule[0].EddSequence);
        // 1500 und / 1000 cap = 2 días > 1 día disponible -> detecta sobrecarga (!IsFeasible)
        Assert.False(schedule[0].IsFeasible);
    }

    [Fact]
    public void T06_And_T09_FefoMinHeap_Picks_Earliest_Expiry_And_Skips_Quarantine()
    {
        var batches = new List<MaterialBatch>
        {
            new() { BatchId = 1, BatchCode = "LOT-CUARENTENA", MaterialId = 10, StockQty = 500, ReservedQty = 0, ExpiryDate = RefDate.AddDays(2), QaStatus = BatchQaStatuses.EnInspeccion },
            new() { BatchId = 2, BatchCode = "LOT-LEJANO", MaterialId = 10, StockQty = 500, ReservedQty = 0, ExpiryDate = RefDate.AddDays(25), QaStatus = BatchQaStatuses.Liberado },
            new() { BatchId = 3, BatchCode = "LOT-PROXIMO", MaterialId = 10, StockQty = 300, ReservedQty = 0, ExpiryDate = RefDate.AddDays(5), QaStatus = BatchQaStatuses.Liberado }
        };

        var allocation = FefoAndEddAlgorithms.AllocateFefo(10, 400m, batches, RefDate);

        Assert.True(allocation.IsFulfilled);
        Assert.Equal(2, allocation.Picks.Count);
        Assert.Equal("LOT-PROXIMO", allocation.Picks[0].BatchCode);
        Assert.Equal(300m, allocation.Picks[0].PickedQty);
        Assert.Equal("LOT-LEJANO", allocation.Picks[1].BatchCode);
        Assert.Equal(100m, allocation.Picks[1].PickedQty);
    }

    [Fact]
    public void Gs1_Sscc18_And_ReorderPoint_Calculate_Accurately()
    {
        var sscc = FefoAndEddAlgorithms.GenerateGs1Sscc18(2026001);
        Assert.Equal(18, sscc.Length);
        Assert.True(FefoAndEddAlgorithms.IsValidSscc18(sscc));

        // Alterar el dígito verificador invalida el SSCC-18
        var tampered = sscc[..17] + (sscc[17] == '9' ? '0' : '9');
        Assert.False(FefoAndEddAlgorithms.IsValidSscc18(tampered));

        // ROP = 150 * 2 + 200 = 500
        var milk = new RawMaterial { AvgDailyDemand = 150m, StdLeadTimeDays = 2, SafetyStock = 200m };
        Assert.Equal(500m, MrpAndScoringAlgorithms.CalculateReorderPoint(milk));
    }
}
