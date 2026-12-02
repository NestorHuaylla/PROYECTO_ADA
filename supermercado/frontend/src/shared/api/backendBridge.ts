import type {
  AppState,
  CapaStatus,
  InspectionResult,
  LotStatus,
  OrderStatus,
  Priority,
  ProductionStatus,
  RequisitionStatus,
  SupplierStatus,
} from '../types/domain';
import { createInitialSeedState } from '../engine/seedData';
import { httpClient } from './httpClient';

interface BackendEnvelope<T> {
  ok: boolean;
  message: string;
  data: T;
  telemetry: {
    algorithm: string;
    complexity: string;
    durationUs: number;
    timestampUtc: string;
    summary: string;
  };
}

// Mapas internos Código Visible -> ID numérico de SQL Server
const dbIds = {
  orders: new Map<string, number>(),
  products: new Map<string, { id: number; unit: string }>(),
  materials: new Map<string, number>(),
  suppliers: new Map<string, number>(),
};

const toIsoDate = (val?: string | null, fallback = '2026-12-01'): string =>
  val ? val.slice(0, 10) : fallback;

const mapPriority = (p: number): Priority => (p <= 2 ? 'ALTA' : p === 3 ? 'MEDIA' : 'BAJA');
const toPriorityByte = (p: Priority): number => (p === 'ALTA' ? 1 : p === 'MEDIA' ? 3 : 5);

const mapLotStatus = (qa: string): LotStatus => {
  if (qa === 'LIBERADO') return 'LIBERADO';
  if (qa === 'EN_INSPECCION') return 'CUARENTENA';
  if (qa === 'RECHAZADO') return 'RECHAZADO';
  if (qa === 'AGOTADO') return 'AGOTADO';
  return 'BLOQUEADO';
};

const mapSupplierStatus = (st: string): SupplierStatus =>
  st === 'HOMOLOGADO' ? 'HOMOLOGADO' : st === 'BLOQUEADO' ? 'BLOQUEADO' : 'PENDIENTE';

const mapReqStatus = (st: string): RequisitionStatus => {
  if (st === 'APROBADA') return 'APROBADA';
  if (st === 'CONVERTIDA_OCP') return 'OCP_EMITIDA';
  if (st === 'CANCELADA') return 'CANCELADA';
  return 'PENDIENTE_APROBACION';
};

const mapProdStatus = (st: string): ProductionStatus => {
  if (st === 'EN_PROCESO') return 'EN_PROCESO';
  if (st === 'TERMINADA') return 'COMPLETADA';
  if (st === 'PAUSADA') return 'BLOQUEADA_CALIDAD';
  return 'PROGRAMADA';
};

const mapInspResult = (res: string): InspectionResult => {
  if (res === 'APROBADO') return 'LIBERADO';
  if (res === 'RECHAZADO') return 'RECHAZADO';
  return 'PENDIENTE';
};

const mapCapaStatus = (st: string): CapaStatus => {
  if (st === 'CERRADA') return 'CERRADA';
  if (st === 'ABIERTA') return 'ABIERTA';
  return 'EN_ACCION';
};

function mapSnapshotToAppState(raw: any, activeRole: AppState['activeRole']): AppState {
  const base = createInitialSeedState();
  const today = new Date().toISOString().slice(0, 10);

  dbIds.orders.clear();
  dbIds.products.clear();
  dbIds.materials.clear();
  dbIds.suppliers.clear();

  const lineIdToCode = new Map<number, string>();
  const lines = (raw.lines ?? []).map((l: any) => {
    lineIdToCode.set(l.lineId, l.lineCode);
    return {
      id: l.lineCode,
      name: l.lineName,
      category: 'Planta Industrial',
      dailyCapacityUnits: Number(l.dailyCapacityUnits),
    };
  });

  const matIdToCode = new Map<number, string>();
  const matIdToName = new Map<number, string>();
  (raw.rawMaterials ?? []).forEach((m: any) => {
    matIdToCode.set(m.materialId, m.materialCode);
    matIdToName.set(m.materialId, m.name);
    dbIds.materials.set(m.materialCode, m.materialId);
  });

  const supIdToCode = new Map<number, string>();
  const suppliers = (raw.suppliers ?? []).map((s: any) => {
    supIdToCode.set(s.supplierId, s.supplierCode);
    dbIds.suppliers.set(s.supplierCode, s.supplierId);
    const certs = s.certifications ?? [];
    const expiredCert = certs.find((c: any) => c.status !== 'VIGENTE');
    const expiry = expiredCert
      ? toIsoDate(expiredCert.expiryDate)
      : certs[0]
        ? toIsoDate(certs[0].expiryDate)
        : '2027-12-31';

    return {
      id: s.supplierCode,
      name: s.businessName,
      ruc: s.taxId,
      category: s.category,
      status: mapSupplierStatus(s.status),
      certifications: certs.map((c: any) => c.certType),
      docsExpiryDate: expiry,
      qualityScore: Number(s.qualityScore),
      otifScore: Number(s.otifScore),
      complianceScore: Number(s.complianceScore),
      totalDeliveries: 20,
      onTimeFullDeliveries: Math.round((Number(s.otifScore) / 100) * 20),
      rejectedLots: s.status === 'BLOQUEADO' ? 3 : 0,
      receivedLots: 20,
      avgLeadTimeDays: Number(s.stdLeadTimeDays),
    };
  });

  const batchIdToCode = new Map<number, string>();
  const batchIdToMatName = new Map<number, string>();
  const reservedByMatId = new Map<number, number>();

  const materialLots = (raw.batches ?? []).map((b: any) => {
    const matCode = matIdToCode.get(b.materialId) ?? String(b.materialId);
    batchIdToCode.set(b.batchId, b.batchCode);
    batchIdToMatName.set(b.batchId, matIdToName.get(b.materialId) ?? b.batchCode);

    if (b.qaStatus === 'LIBERADO') {
      reservedByMatId.set(
        b.materialId,
        (reservedByMatId.get(b.materialId) ?? 0) + Number(b.reservedQty)
      );
    }

    return {
      id: b.batchCode,
      materialId: matCode,
      supplierId: supIdToCode.get(b.supplierId) ?? String(b.supplierId),
      quantity: Number(b.stockQty),
      reservedForOrders: Number(b.reservedQty),
      receivedDate: toIsoDate(b.receivedDate, today),
      expiryDate: toIsoDate(b.expiryDate, '2099-12-31'),
      sourceDocument: b.sourceDocument,
      status: mapLotStatus(b.qaStatus),
      location: b.warehouseLocation,
    };
  });

  const materials = (raw.rawMaterials ?? []).map((m: any) => ({
    id: m.materialCode,
    code: m.materialCode,
    name: m.name,
    unit: m.unitOfMeasure.toLowerCase(),
    perishable: Boolean(m.isPerishable),
    avgDailyDemand: Number(m.avgDailyDemand),
    leadTimeDays: Number(m.stdLeadTimeDays),
    safetyStock: Number(m.safetyStock),
    reservedStock: reservedByMatId.get(m.materialId) ?? 0,
  }));

  const prodIdToSku = new Map<number, string>();
  const products = (raw.products ?? []).map((p: any) => {
    prodIdToSku.set(p.productId, p.sku);
    dbIds.products.set(p.sku, { id: p.productId, unit: p.unitOfMeasure });
    const defaultLineCode = (p.defaultLineId && lineIdToCode.get(p.defaultLineId)) || lines[0]?.id || 'LINEA-01';

    return {
      id: p.sku,
      sku: p.sku,
      gtin: p.gtin,
      name: p.name,
      category: 'Catálogo Industrial',
      unit: p.unitOfMeasure.toLowerCase(),
      lineId: defaultLineCode,
      standardBatchHours: Number(p.stdProdMinutesPerUnit),
      unitsPerDayCapacity: 1500,
      bom: (p.bom ?? []).map((b: any) => ({
        materialId: matIdToCode.get(b.materialId) ?? String(b.materialId),
        unitConsumption: Number(b.qtyPerUnit),
        extraScrapRate: Number(b.stdWastePct),
      })),
    };
  });

  const offers = (raw.offers ?? []).map((o: any) => ({
    supplierId: supIdToCode.get(o.supplierId) ?? String(o.supplierId),
    materialId: matIdToCode.get(o.materialId) ?? String(o.materialId),
    unitPrice: Number(o.unitPrice),
    leadTimeDays: Number(o.leadTimeDays),
    maxQuantity: Number(o.maxCapacityQty),
  }));

  const orderIdToCode = new Map<number, string>();
  const orders = (raw.orders ?? []).map((o: any) => {
    orderIdToCode.set(o.orderId, o.orderCode);
    dbIds.orders.set(o.orderCode, o.orderId);
    return {
      id: o.orderCode,
      version: Number(o.orderVersion),
      supermarketName: o.supermarketName,
      destinationDC: o.destinationDc,
      receivedAt: o.orderDate ?? new Date().toISOString(),
      confirmedAt: o.confirmedAt ?? undefined,
      requiredDate: toIsoDate(o.requiredDate, today),
      proposedDate: o.promisedDate ? toIsoDate(o.promisedDate) : undefined,
      priority: mapPriority(Number(o.priority)),
      status: o.status as OrderStatus,
      notes: o.notes ?? undefined,
      lines: (o.items ?? []).map((it: any) => {
        const sku = prodIdToSku.get(it.productId) ?? String(it.productId);
        return {
          productId: sku,
          sku,
          quantity: Number(it.requestedQty),
          unitPrice: Number(it.unitPrice),
        };
      }),
      history: [],
      reservedMaterials: [],
      productionOrderIds: [],
    };
  });

  const requisitions = (raw.requisitions ?? []).map((r: any) => {
    const matCode = matIdToCode.get(r.materialId) ?? String(r.materialId);
    const matchingOffer = offers.find((o: any) => o.materialId === matCode);
    const unitPrice = matchingOffer?.unitPrice ?? 1;
    return {
      id: r.reqCode,
      orderId: r.supermarketOrderId ? orderIdToCode.get(r.supermarketOrderId) : undefined,
      materialId: matCode,
      quantity: Number(r.requiredQty),
      recommendedSupplierId: matchingOffer?.supplierId ?? suppliers[0]?.id ?? 'PROV-01',
      unitPrice,
      totalCost: Number((Number(r.requiredQty) * unitPrice).toFixed(2)),
      supplierScore: 90,
      requiredDate: toIsoDate(r.requiredDate, today),
      createdAt: r.createdAt ?? new Date().toISOString(),
      status: mapReqStatus(r.status),
      reason: r.triggerReason,
    };
  });

  const productionOrders = (raw.eddSchedule ?? []).map((sched: any) => {
    const po = sched.order;
    return {
      id: po.opCode,
      orderId: orderIdToCode.get(po.supermarketOrderId) ?? String(po.supermarketOrderId),
      productId: prodIdToSku.get(po.productId) ?? String(po.productId),
      quantity: Number(po.plannedQty),
      lineId: lineIdToCode.get(po.lineId) ?? lines[0]?.id ?? 'LINEA-01',
      dueDate: toIsoDate(po.dueDate, today),
      plannedStartDate: toIsoDate(sched.plannedStart, today),
      plannedEndDate: toIsoDate(sched.plannedEnd, today),
      priority: mapPriority(Number(po.priority)),
      status: mapProdStatus(po.status),
      feasible: Boolean(sched.isFeasible),
      eddSequence: Number(sched.eddSequence),
      consumptions: [],
    };
  });

  const inspections = (raw.inspections ?? []).map((ins: any) => {
    const lotCode = ins.materialBatchId
      ? batchIdToCode.get(ins.materialBatchId) ?? `BATCH-${ins.materialBatchId}`
      : `PT-${ins.finishedBatchId}`;
    const itemName = ins.materialBatchId
      ? batchIdToMatName.get(ins.materialBatchId) ?? lotCode
      : 'Producto Terminado';

    return {
      id: `QA-${ins.inspectionId}`,
      type: ins.lotType,
      lotId: lotCode,
      itemName,
      criteria: ins.criteria,
      result: mapInspResult(ins.result),
      inspector: ins.inspectorId ? `Inspector #${ins.inspectorId}` : 'Pendiente QA',
      inspectedAt: ins.inspectedAt ?? undefined,
      disposition: ins.disposition,
      evidenceNote: ins.evidence ?? ins.reason ?? '',
    };
  });

  const nonConformities = (raw.capas ?? []).map((c: any) => ({
    id: c.ncCode,
    inspectionId: `QA-${c.inspectionId}`,
    lotId: `INSP-${c.inspectionId}`,
    description: c.description,
    severity: c.severity === 'CRITICA' ? 'CRITICA' : c.severity === 'ALTA' ? 'MAYOR' : 'MENOR',
    responsible: `Usuario #${c.ownerUserId}`,
    dueDate: toIsoDate(c.dueDate, today),
    actionPlan: c.correctiveAction,
    status: mapCapaStatus(c.status),
    createdAt: today,
  }));

  const dispatches = (raw.shipments ?? []).map((sh: any) => {
    const units = sh.units ?? [];
    const dispatchedQty = units.reduce((acc: number, u: any) => acc + Number(u.quantityUnits), 0);
    return {
      id: sh.asnCode,
      orderId: orderIdToCode.get(sh.supermarketOrderId) ?? String(sh.supermarketOrderId),
      finishedLotId: units[0] ? `PT-${units[0].finishedBatchId}` : 'PT-PEND',
      orderedQty: dispatchedQty,
      dispatchedQty,
      partialAuthorized: Boolean(sh.allowPartialDelivery),
      carrier: sh.carrierName,
      destinationDC: sh.destinationDc,
      dispatchDate: toIsoDate(sh.scheduledDispatchAt, today),
      logisticUnits: units.map((u: any, i: number) => ({
        sscc: u.ssccCode,
        palletNumber: i + 1,
        units: Number(u.quantityUnits),
      })),
      status:
        sh.status === 'ASN_ENVIADO'
          ? 'ASN_ENVIADO'
          : sh.status === 'DESPACHADO'
            ? 'DESPACHADO'
            : sh.status === 'ENTREGADO'
              ? 'ENTREGADO'
              : 'PREPARADO',
    };
  });

  return {
    ...base,
    currentDate: today,
    activeRole,
    lines,
    products,
    materials,
    materialLots,
    suppliers,
    offers,
    orders,
    requisitions,
    productionOrders,
    finishedLots: [],
    inspections,
    nonConformities,
    dispatches,
  };
}

export const backendBridge = {
  async fetchSnapshot(activeRole: AppState['activeRole']) {
    const env = await httpClient.get<BackendEnvelope<any>>('/scm/snapshot');
    return {
      state: mapSnapshotToAppState(env.data, activeRole),
      message: `${env.message} (${env.telemetry.algorithm}: ${env.telemetry.durationUs} µs)`,
    };
  },

  async registerOrder(
    activeRole: AppState['activeRole'],
    payload: {
      id: string;
      version: number;
      supermarketName: string;
      destinationDC: string;
      requiredDate: string;
      priority: Priority;
      lines: { productId: string; sku: string; quantity: number; unitPrice: number }[];
      notes?: string;
    }
  ) {
    const items = payload.lines.map((l) => {
      const prodMeta = dbIds.products.get(l.productId) ?? dbIds.products.get(l.sku) ?? { id: 1, unit: 'UND' };
      return {
        productId: prodMeta.id,
        requestedQty: l.quantity,
        unitOfMeasure: prodMeta.unit,
        unitPrice: l.unitPrice,
      };
    });

    const res = await httpClient.post<BackendEnvelope<any>>('/scm/orders', {
      orderCode: payload.id,
      orderVersion: payload.version,
      supermarketName: payload.supermarketName,
      destinationDc: payload.destinationDC,
      requiredDate: payload.requiredDate,
      priority: toPriorityByte(payload.priority),
      notes: payload.notes ?? null,
      userId: 1,
      items,
    });

    const refreshed = await this.fetchSnapshot(activeRole);
    return {
      ok: res.ok,
      state: refreshed.state,
      message: `${res.message} [${res.telemetry.durationUs} µs en .NET]`,
    };
  },

  async runMrp(activeRole: AppState['activeRole'], orderCode: string) {
    const orderId = dbIds.orders.get(orderCode);
    if (!orderId) throw new Error(`Orden ${orderCode} no encontrada en índice SQL.`);

    const res = await httpClient.post<BackendEnvelope<any>>(`/scm/orders/${orderId}/mrp?userId=1`);
    const refreshed = await this.fetchSnapshot(activeRole);
    return {
      ok: res.ok,
      state: refreshed.state,
      message: `${res.message} [${res.telemetry.algorithm}: ${res.telemetry.durationUs} µs en .NET]`,
    };
  },

  async receiveLot(
    activeRole: AppState['activeRole'],
    payload: {
      materialId: string;
      supplierId: string;
      quantity: number;
      expiryDate: string;
      sourceDocument: string;
      location: string;
    }
  ) {
    const materialDbId = dbIds.materials.get(payload.materialId) ?? 1;
    const supplierDbId = dbIds.suppliers.get(payload.supplierId) ?? 1;

    const res = await httpClient.post<BackendEnvelope<any>>('/scm/batches', {
      batchCode: `LMP-${payload.materialId.replace('MP-', '')}-${Date.now().toString().slice(-4)}`,
      materialId: materialDbId,
      supplierId: supplierDbId,
      sourceDocument: payload.sourceDocument,
      quantity: payload.quantity,
      expiryDate: payload.expiryDate,
      warehouseLocation: payload.location,
      inspectionCriteria: 'Inspección fisicoquímica y documental de recepción',
    });

    const refreshed = await this.fetchSnapshot(activeRole);
    return {
      ok: res.ok,
      state: refreshed.state,
      message: `${res.message} [${res.telemetry.durationUs} µs en .NET]`,
    };
  },

  async updateSupplier(
    activeRole: AppState['activeRole'],
    supplierCode: string,
    status: SupplierStatus,
    reason: string
  ) {
    const supplierDbId = dbIds.suppliers.get(supplierCode);
    if (!supplierDbId) throw new Error(`Proveedor ${supplierCode} no encontrado en SQL.`);

    const res = await httpClient.patch<BackendEnvelope<any>>(`/scm/suppliers/${supplierDbId}/status`, {
      newStatus: status,
      reason,
      userId: 1,
    });

    const refreshed = await this.fetchSnapshot(activeRole);
    return {
      ok: res.ok,
      state: refreshed.state,
      message: `${res.message} [${res.telemetry.durationUs} µs en .NET]`,
    };
  },
};
