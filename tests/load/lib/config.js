// Parâmetros do teste, todos por variável de ambiente (ver README.md).

const SCENARIOS = ['consolidated', 'transactions', 'mixed'];

function number(name, fallback) {
  const raw = __ENV[name];
  if (raw === undefined || raw === '') {
    return fallback;
  }

  const value = Number(raw);
  if (Number.isNaN(value) || value < 0) {
    throw new Error(`Variável ${name} inválida: "${raw}".`);
  }

  return value;
}

// A senha nunca vem por argumento de linha de comando: só por variável de ambiente ou arquivo montado.
function password() {
  if (__ENV.CASHFLOW_PASSWORD) {
    return __ENV.CASHFLOW_PASSWORD;
  }

  if (__ENV.CASHFLOW_PASSWORD_FILE) {
    return open(__ENV.CASHFLOW_PASSWORD_FILE).trim();
  }

  throw new Error('Informe CASHFLOW_PASSWORD ou CASHFLOW_PASSWORD_FILE.');
}

const scenario = (__ENV.SCENARIO || 'consolidated').toLowerCase();
if (!SCENARIOS.includes(scenario)) {
  throw new Error(`SCENARIO deve ser um de: ${SCENARIOS.join(', ')}.`);
}

export const config = {
  baseUrl: (__ENV.BASE_URL || 'http://localhost:8000').replace(/\/+$/, ''),
  username: __ENV.CASHFLOW_USERNAME || 'operador',
  password: password(),
  scenario,
  hasReads: scenario !== 'transactions',
  hasWrites: scenario !== 'consolidated',
  readRps: number('READ_RPS', 50),
  writeRps: number('WRITE_RPS', 20),
  durationSeconds: number('DURATION', 60),
  warmupSeconds: number('WARMUP', 5),
  accounts: number('ACCOUNTS', 20),
  maxErrorRate: number('MAX_ERROR_RATE', 0.05),
  p95Ms: number('P95_MS', 500),
  maxVus: number('MAX_VUS', 500),
  convergenceTimeoutSeconds: number('CONVERGENCE_TIMEOUT', 30),
  outputDir: (__ENV.OUTPUT_DIR || 'loadtest-results').replace(/\/+$/, ''),
};

export const SEED_AMOUNT = 1000;
