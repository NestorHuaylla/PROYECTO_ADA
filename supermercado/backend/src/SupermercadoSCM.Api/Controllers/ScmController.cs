using Microsoft.AspNetCore.Mvc;
using SupermercadoSCM.Application.Dtos;
using SupermercadoSCM.Application.Services;

namespace SupermercadoSCM.Api.Controllers;

[ApiController]
[Route("api/scm")]
public sealed class ScmController(IScmWorkflowService workflowService) : ControllerBase
{
    // 1. Snapshot completo de Torre de Control + KPIs + EDD
    [HttpGet("snapshot")]
    public async Task<IActionResult> GetSnapshot(CancellationToken ct) =>
        Ok(await workflowService.GetControlTowerSnapshotAsync(ct));

    // 2. Buscador inteligente: Hash O(1) + BinarySearch O(log n)
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string q = "", CancellationToken ct = default) =>
        Ok(await workflowService.SearchAsync(q, ct));

    // 3. Registrar OCS con control de Idempotencia (T02)
    [HttpPost("orders")]
    public async Task<IActionResult> RegisterOrder([FromBody] RegisterOrderRequestDto request, CancellationToken ct) =>
        Ok(await workflowService.RegisterOrderAsync(request, ct));

    // 4. Ejecutar explosión MRP + Reserva atómica FEFO + Auto-Requisición (T01, T03)
    [HttpPost("orders/{orderId:long}/mrp")]
    public async Task<IActionResult> RunMrp(long orderId, [FromQuery] int userId = 1, CancellationToken ct = default) =>
        Ok(await workflowService.RunMrpForOrderAsync(orderId, userId, ct));

    // 5. Ranking multicriterio de proveedores O(n log n) (T04)
    [HttpGet("suppliers/ranking")]
    public async Task<IActionResult> RankSuppliers(
        [FromQuery] int materialId,
        [FromQuery] decimal requiredQty = 500,
        [FromQuery] int? maxLeadTimeDays = null,
        CancellationToken ct = default) =>
        Ok(await workflowService.RankSuppliersAsync(materialId, requiredQty, maxLeadTimeDays, ct));

    // 6. Homologar o bloquear proveedor (T04, T10)
    [HttpPatch("suppliers/{supplierId:int}/status")]
    public async Task<IActionResult> UpdateSupplierStatus(
        int supplierId,
        [FromBody] UpdateSupplierStatusRequestDto request,
        CancellationToken ct) =>
        Ok(await workflowService.UpdateSupplierStatusAsync(supplierId, request, ct));

    // 7. Recepcionar lote MP en cuarentena + vista previa Min-Heap FEFO (T06, T09)
    [HttpPost("batches")]
    public async Task<IActionResult> ReceiveBatch([FromBody] ReceiveBatchRequestDto request, CancellationToken ct) =>
        Ok(await workflowService.ReceiveBatchAsync(request, ct));

    // 8. Emitir ASN validando candado QA y cantidad + SSCC-18 (T07, T08)
    [HttpPost("shipments/{shipmentId:long}/emit-asn")]
    public async Task<IActionResult> EmitAsn(long shipmentId, [FromQuery] int userId = 1, CancellationToken ct = default) =>
        Ok(await workflowService.EmitAsnAsync(shipmentId, userId, ct));
}
