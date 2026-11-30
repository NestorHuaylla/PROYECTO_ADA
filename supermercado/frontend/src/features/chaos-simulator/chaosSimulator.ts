import type { AppState } from '../../shared/types/domain';
import {
  TEST_SCENARIOS,
  apiService,
  type ApiActionResponse,
  type ScenarioDescriptor,
  type ScenarioId,
} from '../../shared/api/apiService';

export { TEST_SCENARIOS, type ScenarioDescriptor, type ScenarioId };

export function runChaosScenario(
  currentState: AppState,
  scenarioId: ScenarioId
): ApiActionResponse {
  return apiService.runScenario(currentState, scenarioId);
}
