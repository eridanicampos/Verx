// Teste de carga do CashFlow com k6, em modelo aberto: a taxa de chegada é constante e não depende da
// latência das respostas (evita coordinated omission). Cenários e parâmetros em README.md.
import http from 'k6/http';
import exec from 'k6/execution';
import { config, SEED_AMOUNT } from './lib/config.js';
import { consolidatedBalance, currentToken, login, openAccount, registerCredit } from './lib/api.js';
import { verifyConsistency } from './lib/consistency.js';
import { countStatus, writesAcknowledged, writesAcknowledgedCents } from './lib/metrics.js';
import { buildSummary } from './lib/report.js';

const readParams = { tags: { op: 'read' }, responseCallback: http.expectedStatuses(200) };
const warmupParams = { tags: { op: 'warmup' }, responseCallback: http.expectedStatuses(200) };
const writeParams = { tags: { op: 'write' }, responseCallback: http.expectedStatuses(201) };
const seedParams = { tags: { op: 'setup' }, responseCallback: http.expectedStatuses({ min: 200, max: 599 }) };

function arrivalRate(rate, startSeconds, durationSeconds, fn) {
  return {
    executor: 'constant-arrival-rate',
    exec: fn,
    rate: Math.round(rate),
    timeUnit: '1s',
    startTime: `${startSeconds}s`,
    duration: `${durationSeconds}s`,
    preAllocatedVUs: Math.min(config.maxVus, Math.max(10, Math.round(rate))),
    maxVUs: config.maxVus,
  };
}

function scenarios() {
  const result = {};
  if (config.warmupSeconds > 0) {
    result.warmup = arrivalRate(Math.max(1, config.readRps / 2), 0, config.warmupSeconds, 'warmup');
  }

  if (config.hasReads && config.readRps > 0) {
    result.reads = arrivalRate(config.readRps, config.warmupSeconds, config.durationSeconds, 'reads');
  }

  if (config.hasWrites && config.writeRps > 0) {
    result.writes = arrivalRate(config.writeRps, config.warmupSeconds, config.durationSeconds, 'writes');
  }

  return result;
}

function thresholds() {
  const result = {};
  const criteria = (op, scenario, rps) => {
    result[`http_req_failed{op:${op}}`] = [`rate<=${config.maxErrorRate}`];
    result[`http_req_duration{op:${op}}`] = [`p(95)<=${config.p95Ms}`];
    result[`dropped_iterations{scenario:${scenario}}`] = [`count<=${Math.floor(rps * config.durationSeconds * config.maxErrorRate)}`];
  };

  if (config.hasReads) {
    criteria('read', 'reads', config.readRps);
  }

  if (config.hasWrites) {
    criteria('write', 'writes', config.writeRps);
    result.consistency_divergent_accounts = ['value==0'];
    result.consistency_duplicated_transactions = ['value==0'];
  }

  return result;
}

export const options = {
  scenarios: scenarios(),
  thresholds: thresholds(),
  setupTimeout: '120s',
  teardownTimeout: `${config.convergenceTimeoutSeconds + 120}s`,
  summaryTrendStats: ['min', 'med', 'p(95)', 'p(99)', 'max', 'count'],
  userAgent: 'cashflow-loadtest-k6',
};

export function setup() {
  const auth = login({ op: 'setup' });
  if (!auth.ok) {
    throw new Error(`Login de ${config.username} em ${config.baseUrl} falhou com status ${auth.status}.`);
  }

  const runId = Date.now().toString(36);
  const firstDocument = 90000000000 + (Date.now() % 1000000000);
  const accounts = [];
  for (let i = 0; i < config.accounts; i++) {
    const opened = openAccount(auth.token, String(firstDocument + i).slice(0, 11));
    if (opened.status !== 201) {
      throw new Error(`Abertura de conta falhou com status ${opened.status}: ${opened.body}`);
    }

    const accountId = opened.json('id');
    const seed = registerCredit(auth.token, accountId, SEED_AMOUNT, `seed-${runId}-${i}`, `k6 ${runId} seed ${i}`, seedParams);
    if (seed.status !== 201) {
      throw new Error(`Crédito inicial falhou com status ${seed.status}: ${seed.body}`);
    }

    accounts.push(accountId);
  }

  return { auth, runId, accounts };
}

function read(data, params) {
  const n = exec.scenario.iterationInTest;
  return consolidatedBalance(currentToken(data.auth), data.accounts[n % data.accounts.length], params);
}

export function warmup(data) {
  read(data, warmupParams);
}

export function reads(data) {
  countStatus('read', read(data, readParams).status);
}

export function writes(data) {
  const n = exec.scenario.iterationInTest;
  const amount = 1 + (n % 50);
  const response = registerCredit(
    currentToken(data.auth),
    data.accounts[n % data.accounts.length],
    amount,
    `k6-${data.runId}-${n}`,
    `k6 ${data.runId} ${n}`,
    writeParams);

  countStatus('write', response.status);
  if (response.status === 201) {
    writesAcknowledged.add(1);
    writesAcknowledgedCents.add(amount * 100);
  }
}

export function teardown(data) {
  if (!config.hasWrites) {
    return;
  }

  // Em execuções longas o token do setup pode estar perto de expirar; a verificação usa um novo.
  const ageMs = Date.now() - data.auth.obtainedAt;
  const fresh = ageMs > data.auth.expiresIn * 500 ? login({ op: 'consistency' }) : data.auth;
  verifyConsistency(fresh.ok ? fresh.token : data.auth.token, data.accounts);
}

export function handleSummary(data) {
  return buildSummary(data);
}
