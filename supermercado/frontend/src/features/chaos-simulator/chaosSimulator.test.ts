import test from 'node:test';
import assert from 'node:assert/strict';
import { createInitialSeedState } from '../../shared/engine/seedData';
import { TEST_SCENARIOS, runChaosScenario } from './chaosSimulator';

test('chaosSimulator expone los 10 escenarios T01–T10 y ejecuta T01/T02 con telemetría', () => {
  assert.equal(TEST_SCENARIOS.length, 10);
  const seed = createInitialSeedState();

  const resT01 = runChaosScenario(seed, 'T01');
  assert.equal(resT01.ok, true);
  assert.ok(resT01.telemetry.durationUs >= 1);

  const resT02 = runChaosScenario(seed, 'T02');
  assert.equal(resT02.telemetry.complexity, 'O(1)');
});
