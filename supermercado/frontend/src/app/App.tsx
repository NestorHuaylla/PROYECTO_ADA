import React, { useCallback, useEffect, useState } from 'react';
import type { AppState, Priority, SupplierStatus } from '../shared/types/domain';
import type { ProcurementSection } from '../shared/engine/searchAlgorithm';
import { apiService, type ApiActionResponse } from '../shared/api/apiService';
import { backendBridge } from '../shared/api/backendBridge';
import { LiquidChromeBackdrop } from '../shared/components/LiquidChromeBackdrop';
import { CrystalSpiralHero } from '../features/control-tower/CrystalSpiralHero';
import { ProcurementWebApp } from './WorkspaceShell';

const VALID_SECTIONS: ProcurementSection[] = [
  'orders-stock',
  'suppliers',
  'purchases',
  'plant-fefo',
  'quality-dispatch',
];

function getInitialScreen(): 'start' | 'app' {
  try {
    const params = new URLSearchParams(window.location.search);
    if (params.get('view') === 'app') return 'app';
  } catch {
    // default to start screen
  }
  return 'start';
}

function getInitialSection(): ProcurementSection {
  try {
    const params = new URLSearchParams(window.location.search);
    const tab = params.get('tab') as ProcurementSection | null;
    if (tab && VALID_SECTIONS.includes(tab)) return tab;
  } catch {
    // default section
  }
  return 'orders-stock';
}

export default function App() {
  const [state, setState] = useState<AppState>(() => apiService.loadState());
  const [liveApi, setLiveApi] = useState(false);
  const [screen, setScreen] = useState<'start' | 'app'>(() => getInitialScreen());
  const [activeSection, setActiveSection] = useState<ProcurementSection>(() => getInitialSection());
  const [toast, setToast] = useState<{ ok: boolean; message: string } | null>(null);

  // Al iniciar, intenta sincronizar con el Backend .NET + SQL Server en puerto 5000
  useEffect(() => {
    let cancelled = false;
    backendBridge
      .fetchSnapshot('ADMIN_PROVEEDOR')
      .then((res) => {
        if (cancelled) return;
        setLiveApi(true);
        setState(res.state);
        setToast({ ok: true, message: `SQL Server conectado: ${res.message}` });
      })
      .catch(() => {
        if (cancelled) return;
        setLiveApi(false);
      });
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (!liveApi) {
      apiService.saveState(state);
    }
  }, [state, liveApi]);

  const applyResponse = useCallback((res: ApiActionResponse) => {
    setState(res.state);
    setToast({ ok: res.ok, message: res.message });
  }, []);

  const runHybrid = useCallback(
    async (
      remoteCall: () => Promise<{ ok: boolean; state: AppState; message: string }>,
      localFallback: () => ApiActionResponse
    ) => {
      if (!liveApi) {
        applyResponse(localFallback());
        return;
      }
      try {
        const res = await remoteCall();
        setState(res.state);
        setToast({ ok: res.ok, message: res.message });
      } catch (err: any) {
        const msg = err?.payload?.message || err?.message || 'Error al ejecutar operación en API .NET';
        setToast({ ok: false, message: msg });
      }
    },
    [liveApi, applyResponse]
  );

  const sceneKey = screen === 'start' ? 'start' : activeSection;

  return (
    <div
      className={`relative w-full bg-[#050507] text-[#F4F4F6] ${
        screen === 'start' ? 'h-screen overflow-hidden' : 'min-h-screen'
      }`}
    >
      <LiquidChromeBackdrop sceneKey={sceneKey} />

      {screen === 'start' ? (
        <CrystalSpiralHero
          onStart={() => {
            setScreen('app');
            window.scrollTo({ top: 0, behavior: 'instant' as ScrollBehavior });
          }}
        />
      ) : (
        <ProcurementWebApp
          state={state}
          activeSection={activeSection}
          onChangeSection={(section) => {
            setActiveSection(section);
            window.scrollTo({ top: 0, behavior: 'instant' as ScrollBehavior });
          }}
          toast={toast}
          onDismissToast={() => setToast(null)}
          onReturnToStart={() => setScreen('start')}
          onRegisterOrder={(payload: {
            id: string;
            version: number;
            supermarketName: string;
            destinationDC: string;
            requiredDate: string;
            priority: Priority;
            lines: { productId: string; sku: string; quantity: number; unitPrice: number }[];
            notes?: string;
          }) =>
            runHybrid(
              () => backendBridge.registerOrder(state.activeRole, payload),
              () => apiService.registerOrder(state, payload)
            )
          }
          onRunMrp={(orderId) =>
            runHybrid(
              () => backendBridge.runMrp(state.activeRole, orderId),
              () => apiService.runMrpForOrder(state, orderId)
            )
          }
          onAcceptProposedDate={(orderId) =>
            applyResponse(apiService.acceptProposedDate(state, orderId))
          }
          onReceiveLot={(payload) =>
            runHybrid(
              () => backendBridge.receiveLot(state.activeRole, payload),
              () => apiService.receiveLot(state, payload)
            )
          }
          onUpdateSupplier={(id, status: SupplierStatus, reason) =>
            runHybrid(
              () => backendBridge.updateSupplier(state.activeRole, id, status, reason),
              () => apiService.updateSupplier(state, id, status, reason)
            )
          }
          onRecordDelay={(id) => applyResponse(apiService.recordDelay(state, id))}
          onAdvanceRequisition={(reqId, action) =>
            applyResponse(apiService.advanceReq(state, reqId, action))
          }
          onExecuteProductionStep={(poId, step) =>
            applyResponse(apiService.runProductionStep(state, poId, step))
          }
          onResolveInspection={(inspId, decision, reason) =>
            applyResponse(apiService.resolveQuality(state, inspId, decision, reason))
          }
          onAdvanceCapa={(ncId) => applyResponse(apiService.advanceCapa(state, ncId))}
          onCreateASN={(payload) => applyResponse(apiService.transmitAsn(state, payload))}
          onAdvanceDispatch={(asnId) => applyResponse(apiService.advanceDispatch(state, asnId))}
        />
      )}
    </div>
  );
}
