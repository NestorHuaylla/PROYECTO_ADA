using SupermercadoSCM.Algorithms;
using SupermercadoSCM.Application.Dtos;
using SupermercadoSCM.Application.Telemetry;
using SupermercadoSCM.Domain.Entities;
using SupermercadoSCM.Domain.Enums;
using SupermercadoSCM.Domain.Interfaces;
using SupermercadoSCM.Domain.StateMachines;

namespace SupermercadoSCM.Application.Services;

public interface IScmWorkflowService
{
    Task<ApiEnvelope<ControlTowerSnapshotDto>> GetControlTowerSnapshotAsync(CancellationToken ct = default);
    Task<ApiEnvelope<IReadOnlyList<SearchHitDto>>> SearchAsync(string query, CancellationToken ct = default);
    Task<ApiEnvelope<RegisterOrderResultDto>> RegisterOrderAsync(RegisterOrderRequestDto request, CancellationToken ct = default);
    Task<ApiEnvelope<MrpRunResultDto>> RunMrpForOrderAsync(long orderId, int userId, CancellationToken ct = default);
    Task<ApiEnvelope<IReadOnlyList<ScoredSupplierResult>>> RankSuppliersAsync(int materialId, decimal requiredQty, int? maxLeadTimeDays, CancellationToken ct = default);
    Task<ApiEnvelope<string>> UpdateSupplierStatusAsync(int supplierId, UpdateSupplierStatusRequestDto request, CancellationToken ct = default);
    Task<ApiEnvelope<FefoAllocationSummary>> ReceiveBatchAsync(ReceiveBatchRequestDto request, CancellationToken ct = default);
    Task<ApiEnvelope<string>> EmitAsnAsync(long shipmentId, int userId, CancellationToken ct = default);
}

public sealed class ScmWorkflowService(
    ICatalogRepository catalogRepo,
    IInventoryRepository inventoryRepo,
    IProcurementRepository procurementRepo,
    IOperationsRepository operationsRepo
) : IScmWorkflowService
{
    // 1. Torre de Control + KPIs + Cronograma EDD
    public async Task<ApiEnvelope<ControlTowerSnapshotDto>> GetControlTowerSnapshotAsync(CancellationToken ct = default)
    {
        var kpis = await operationsRepo.GetKpiSummaryAsync(ct);
        var products = await catalogRepo.GetProductsWithBomAsync(ct);
        var materials = await catalogRepo.GetRawMaterialsAsync(ct);
        var lines = await catalogRepo.GetProductionLinesAsync(ct);
        var batches = await inventoryRepo.GetMaterialBatchesAsync(ct);
        var suppliers = await procurementRepo.GetSuppliersWithCertsAsync(ct);
        var offers = await procurementRepo.GetActiveOffersAsync(ct);
        var orders = await operationsRepo.GetOrdersWithItemsAsync(ct);
        var requisitions = await procurementRepo.GetRequisitionsAsync(ct);
        var prodOrders = await operationsRepo.GetProductionOrdersAsync(ct);
        var inspections = await operationsRepo.GetInspectionsAsync(ct);
        var capas = await operationsRepo.GetCapasAsync(ct);
        var shipments = await operationsRepo.GetShipmentsWithUnitsAsync(ct);

        var (eddSchedule, telemetry) = AlgorithmStopwatch.Measure(
            "EDD_FINITE_CAPACITY",
            "O(o log o)",
            $"Secuenciación EDD sobre {prodOrders.Count} órdenes de planta",
            () => FefoAndEddAlgorithms.ScheduleEdd(prodOrders, lines, DateTime.UtcNow)
        );

        var snapshot = new ControlTowerSnapshotDto(
    kpis, lines, products, materials, batches, suppliers, offers,
    orders, requisitions, eddSchedule, inspections, capas, shipments
);

        return new ApiEnvelope<ControlTowerSnapshotDto>(
            true,
            "Estado consolidado de Torre de Control cargado desde SQL Server.",
            snapshot,
            telemetry
        );
    }

    // 2. Búsqueda híbrida: Hash O(1) para OCS + Búsqueda Binaria O(log n) en catálogos ordenados
    public async Task<ApiEnvelope<IReadOnlyList<SearchHitDto>>> SearchAsync(string query, CancellationToken ct = default)
    {
        var orders = await operationsRepo.GetOrdersWithItemsAsync(ct);
        var products = await catalogRepo.GetProductsWithBomAsync(ct);       // Ordenados por SKU en SQL
        var materials = await catalogRepo.GetRawMaterialsAsync(ct);         // Ordenados por MaterialCode en SQL
        var suppliers = await procurementRepo.GetSuppliersWithCertsAsync(ct); // Ordenados por SupplierCode en SQL

        var cleanQuery = (query ?? string.Empty).Trim();

        var (hits, telemetry) = AlgorithmStopwatch.Measure(
            "HASH_INDEX + BINARY_SEARCH",
            "O(1) / O(log n)",
            $"Búsqueda de '{cleanQuery}' en memoria",
            () =>
            {
                var results = new List<SearchHitDto>();
                if (string.IsNullOrWhiteSpace(cleanQuery)) return (IReadOnlyList<SearchHitDto>)results;

                // A. Tabla Hash O(1) sobre códigos de orden OCS
                var orderHash = new HashIndex<string, SupermarketOrder>(orders, o => o.OrderCode, StringComparer.OrdinalIgnoreCase);
                var exactOrder = orderHash.GetOrDefault(cleanQuery);
                if (exactOrder is not null)
                {
                    results.Add(new SearchHitDto("OCS", exactOrder.OrderCode, $"{exactOrder.SupermarketName} ({exactOrder.DestinationDc})", exactOrder.Status, "HASH O(1)"));
                }

                // B. Búsqueda Binaria O(log n) sobre catálogos ordenados por código
                var exactProduct = BinarySearchCatalog.SearchByCode(products, p => p.Sku, cleanQuery);
                if (exactProduct is not null)
                {
                    results.Add(new SearchHitDto("PRODUCTO", exactProduct.Sku, exactProduct.Name, "ACTIVO", "BINARY O(log n)"));
                }

                var exactMaterial = BinarySearchCatalog.SearchByCode(materials, m => m.MaterialCode, cleanQuery);
                if (exactMaterial is not null)
                {
                    results.Add(new SearchHitDto("MATERIA_PRIMA", exactMaterial.MaterialCode, exactMaterial.Name, exactMaterial.UnitOfMeasure, "BINARY O(log n)"));
                }

                var exactSupplier = BinarySearchCatalog.SearchByCode(suppliers, s => s.SupplierCode, cleanQuery);
                if (exactSupplier is not null)
                {
                    results.Add(new SearchHitDto("PROVEEDOR", exactSupplier.SupplierCode, exactSupplier.BusinessName, exactSupplier.Status, "BINARY O(log n)"));
                }

                // C. Respaldo por coincidencia parcial de nombre si no era un código exacto
                if (results.Count == 0)
                {
                    foreach (var p in products.Where(p => p.Name.Contains(cleanQuery, StringComparison.OrdinalIgnoreCase)))
                        results.Add(new SearchHitDto("PRODUCTO", p.Sku, p.Name, "ACTIVO", "SCAN O(n)"));

                    foreach (var m in materials.Where(m => m.Name.Contains(cleanQuery, StringComparison.OrdinalIgnoreCase)))
                        results.Add(new SearchHitDto("MATERIA_PRIMA", m.MaterialCode, m.Name, m.UnitOfMeasure, "SCAN O(n)"));

                    foreach (var s in suppliers.Where(s => s.BusinessName.Contains(cleanQuery, StringComparison.OrdinalIgnoreCase) || s.TaxId.Contains(cleanQuery)))
                        results.Add(new SearchHitDto("PROVEEDOR", s.SupplierCode, s.BusinessName, s.Status, "SCAN O(n)"));
                }

                return results;
            }
        );

        return new ApiEnvelope<IReadOnlyList<SearchHitDto>>(true, $"{hits.Count} coincidencias encontradas.", hits, telemetry);
    }

    // 3. Recepción de OCS con control de Idempotencia (T02)
    public async Task<ApiEnvelope<RegisterOrderResultDto>> RegisterOrderAsync(RegisterOrderRequestDto request, CancellationToken ct = default)
    {
        var existing = await operationsRepo.FindOrderByCodeAndVersionAsync(request.OrderCode.Trim(), request.OrderVersion, ct);
        if (existing is not null)
        {
            var (_, idempTelemetry) = AlgorithmStopwatch.Measure(
                "IDEMPOTENCY_GUARD",
                "O(1)",
                $"Orden duplicada {existing.OrderCode} v{existing.OrderVersion} interceptada",
                () => true
            );

            return new ApiEnvelope<RegisterOrderResultDto>(
                true,
                $"[T02 Idempotencia] La orden {existing.OrderCode} v{existing.OrderVersion} ya fue procesada previamente.",
                new RegisterOrderResultDto(existing.OrderId, existing.OrderCode, existing.OrderVersion, existing.Status, true),
                idempTelemetry
            );
        }

        var products = await catalogRepo.GetProductsWithBomAsync(ct);
        var (isValid, valTelemetry) = AlgorithmStopwatch.Measure(
            "OCS_CATALOG_VALIDATION",
            "O(l)",
            $"Validación de {request.Items.Count} líneas de pedido con HashIndex",
            () =>
            {
                var productHash = new HashIndex<int, Product>(products, p => p.ProductId);
                return request.Items.Count > 0 && request.Items.All(i => i.RequestedQty > 0 && productHash.Contains(i.ProductId));
            }
        );

        if (!isValid)
        {
            throw new InvalidOperationException("La orden contiene productos inexistentes o cantidades inválidas.");
        }

        var newOrder = new SupermarketOrder
        {
            OrderCode = request.OrderCode.Trim(),
            OrderVersion = request.OrderVersion,
            SupermarketName = request.SupermarketName.Trim(),
            DestinationDc = request.DestinationDc.Trim(),
            RequiredDate = request.RequiredDate,
            Priority = request.Priority,
            Status = OrderStatuses.Validada,
            Notes = request.Notes,
            CreatedBy = request.UserId,
            Items = request.Items.Select(i => new SupermarketOrderItem
            {
                ProductId = i.ProductId,
                RequestedQty = i.RequestedQty,
                UnitOfMeasure = i.UnitOfMeasure,
                UnitPrice = i.UnitPrice
            }).ToList()
        };

        var orderId = await operationsRepo.CreateOrderAsync(newOrder, ct);

        return new ApiEnvelope<RegisterOrderResultDto>(
            true,
            $"Orden {newOrder.OrderCode} v{newOrder.OrderVersion} registrada y validada.",
            new RegisterOrderResultDto(orderId, newOrder.OrderCode, newOrder.OrderVersion, newOrder.Status, false),
            valTelemetry
        );
    }

    // 4. Explosión MRP + Reserva Atómica FEFO + Auto-Requisición + Creación OP (T01, T03)
    public async Task<ApiEnvelope<MrpRunResultDto>> RunMrpForOrderAsync(long orderId, int userId, CancellationToken ct = default)
    {
        var orders = await operationsRepo.GetOrdersWithItemsAsync(ct);
        var order = orders.FirstOrDefault(o => o.OrderId == orderId)
            ?? throw new KeyNotFoundException($"No existe la orden con ID {orderId}.");

        var products = await catalogRepo.GetProductsWithBomAsync(ct);
        var materials = await catalogRepo.GetRawMaterialsAsync(ct);
        var batches = await inventoryRepo.GetMaterialBatchesAsync(ct);

        var (requirements, telemetry) = AlgorithmStopwatch.Measure(
            "MRP_EXPLOSION_BOM",
            "O(l·c + m)",
            $"Cálculo MRP para {order.OrderCode}",
            () => MrpAndScoringAlgorithms.CalculateMrp(order, products, materials, batches, DateTime.UtcNow)
        );

        var createdReqIds = new List<long>();
        var hasAnyDeficit = false;

        foreach (var req in requirements)
        {
            var qtyToReserve = Math.Min(req.GrossDemand, req.AvailableNetStock);
            if (qtyToReserve > 0)
            {
                await inventoryRepo.ReserveStockFefoAsync(order.OrderId, req.MaterialId, qtyToReserve, userId, ct);
            }

            if (req.NetDeficit > 0)
            {
                hasAnyDeficit = true;
                var reqId = await procurementRepo.CreateRequisitionAsync(new PurchaseRequisition
                {
                    ReqCode = $"REQ-{order.OrderId}-{req.MaterialCode}-{DateTime.UtcNow:HHmmss}",
                    SupermarketOrderId = order.OrderId,
                    MaterialId = req.MaterialId,
                    RequiredQty = req.NetDeficit,
                    RequiredDate = order.RequiredDate.AddDays(-2),
                    TriggerReason = "DEFICIT_MRP",
                    Status = RequisitionStatuses.Abierta,
                    CreatedBy = userId
                }, ct);
                createdReqIds.Add(reqId);
            }
        }

        long? createdProdOrderId = null;
        var nextStatus = hasAnyDeficit ? OrderStatuses.Confirmada : OrderStatuses.Planificada;
        OrderStateMachine.EnsureValidTransition(order.OrderCode, order.Status, nextStatus);

        if (!hasAnyDeficit && order.Items.Count > 0)
        {
            var firstItem = order.Items[0];
            var prod = products.First(p => p.ProductId == firstItem.ProductId);
            createdProdOrderId = await operationsRepo.CreateProductionOrderAsync(new ProductionOrder
            {
                OpCode = $"OP-{order.OrderId}-{DateTime.UtcNow:MMddHHmm}",
                SupermarketOrderId = order.OrderId,
                ProductId = firstItem.ProductId,
                LineId = prod.DefaultLineId ?? 1,
                PlannedQty = firstItem.RequestedQty,
                DueDate = order.RequiredDate,
                PlannedStart = DateTime.UtcNow.Date,
                PlannedEnd = DateTime.UtcNow.Date.AddDays(1),
                Priority = order.Priority,
                Status = ProductionStatuses.Planificada
            }, ct);
        }

        await operationsRepo.UpdateOrderStatusAsync(
            order.OrderId,
            nextStatus,
            order.RequiredDate,
            userId,
            hasAnyDeficit ? "MRP con déficit: requisiciones generadas." : "MRP completo: stock reservado por FEFO y OP creada.",
            ct
        );

        return new ApiEnvelope<MrpRunResultDto>(
            true,
            hasAnyDeficit
                ? $"MRP detectó déficit en {createdReqIds.Count} insumo(s); requisiciones automáticas creadas."
                : $"MRP cubierto al 100%: reserva atómica FEFO completada y orden {nextStatus}.",
            new MrpRunResultDto(order.OrderId, order.OrderCode, nextStatus, requirements, createdReqIds, createdProdOrderId),
            telemetry
        );
    }

    // 5. Ranking Multicriterio de Proveedores (T04)
    public async Task<ApiEnvelope<IReadOnlyList<ScoredSupplierResult>>> RankSuppliersAsync(
        int materialId,
        decimal requiredQty,
        int? maxLeadTimeDays,
        CancellationToken ct = default)
    {
        var suppliers = await procurementRepo.GetSuppliersWithCertsAsync(ct);
        var offers = await procurementRepo.GetActiveOffersAsync(ct);

        var (ranked, telemetry) = AlgorithmStopwatch.Measure(
            "SUPPLIER_MULTICRITERIA_SCORING",
            "O(n log n)",
            $"Evaluación multicriterio para material {materialId} ({requiredQty} und)",
            () => MrpAndScoringAlgorithms.RankSuppliersForMaterial(materialId, requiredQty, suppliers, offers, DateTime.UtcNow, maxLeadTimeDays)
        );

        return new ApiEnvelope<IReadOnlyList<ScoredSupplierResult>>(
            true,
            $"Ranking calculado sobre {ranked.Count} ofertas.",
            ranked,
            telemetry
        );
    }

    // 6. Homologación / Bloqueo de Proveedor (T04, T10)
    public async Task<ApiEnvelope<string>> UpdateSupplierStatusAsync(
        int supplierId,
        UpdateSupplierStatusRequestDto request,
        CancellationToken ct = default)
    {
        await procurementRepo.UpdateSupplierStatusAsync(supplierId, request.NewStatus, request.Reason, request.UserId, ct);

        var (_, telemetry) = AlgorithmStopwatch.Measure(
            "SRM_STATUS_TRANSITION",
            "O(1)",
            $"Proveedor {supplierId} actualizado a {request.NewStatus}",
            () => true
        );

        return new ApiEnvelope<string>(true, $"Proveedor actualizado a {request.NewStatus}.", request.NewStatus, telemetry);
    }

    // 7. Recepción de Lote MP en Cuarentena + Cola FEFO (T06, T09)
    public async Task<ApiEnvelope<FefoAllocationSummary>> ReceiveBatchAsync(ReceiveBatchRequestDto request, CancellationToken ct = default)
    {
        var batch = new MaterialBatch
        {
            BatchCode = request.BatchCode.Trim(),
            MaterialId = request.MaterialId,
            SupplierId = request.SupplierId,
            SourceDocument = request.SourceDocument.Trim(),
            ReceivedQty = request.Quantity,
            StockQty = request.Quantity,
            ExpiryDate = request.ExpiryDate,
            WarehouseLocation = request.WarehouseLocation.Trim(),
            QaStatus = BatchQaStatuses.EnInspeccion
        };

        await inventoryRepo.ReceiveBatchInQuarantineAsync(batch, request.InspectionCriteria, ct);
        var allBatches = await inventoryRepo.GetMaterialBatchesAsync(ct);

        var (fefoPreview, telemetry) = AlgorithmStopwatch.Measure(
            "FEFO_MIN_HEAP_PREVIEW",
            "O(k + m log k)",
            $"Vista previa de cola FEFO para material {request.MaterialId}",
            () => FefoAndEddAlgorithms.AllocateFefo(request.MaterialId, request.Quantity, allBatches, DateTime.UtcNow)
        );

        return new ApiEnvelope<FefoAllocationSummary>(
            true,
            $"Lote {batch.BatchCode} ingresado en CUARENTENA con inspección QA pendiente.",
            fefoPreview,
            telemetry
        );
    }

    // 8. Emisión de ASN con Candado QA / Cantidad + GS1 SSCC-18 (T07, T08)
    public async Task<ApiEnvelope<string>> EmitAsnAsync(long shipmentId, int userId, CancellationToken ct = default)
    {
        await operationsRepo.ValidateAndEmitAsnAsync(shipmentId, userId, ct);

        var (sampleSscc, telemetry) = AlgorithmStopwatch.Measure(
            "GS1_SSCC18_MOD10",
            "O(1)",
            $"Generación/verificación SSCC-18 para despacho {shipmentId}",
            () => FefoAndEddAlgorithms.GenerateGs1Sscc18(shipmentId)
        );

        return new ApiEnvelope<string>(
            true,
            $"ASN emitido correctamente tras superar candados QA y cantidad. SSCC ref: {sampleSscc}",
            sampleSscc,
            telemetry
        );
    }
}
