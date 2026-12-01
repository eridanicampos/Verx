import { Counter, Gauge } from 'k6/metrics';

// Distribuição de respostas por status HTTP ("0" = sem resposta: timeout ou falha de conexão).
export const STATUS_CODES = ['200', '201', '400', '401', '403', '404', '409', '422', '429', '500', '502', '503', '504', '0', 'outros'];

function statusCounters(prefix) {
  const counters = {};
  for (const code of STATUS_CODES) {
    counters[code] = new Counter(`${prefix}_status_${code}`);
  }

  return counters;
}

const byStatus = {
  read: statusCounters('reads'),
  write: statusCounters('writes'),
};

export function countStatus(op, status) {
  const counters = byStatus[op];
  (counters[String(status)] || counters.outros).add(1);
}

// O que o cliente viu ser confirmado (201); comparado ao extrato do servidor no relatório final.
export const writesAcknowledged = new Counter('writes_acknowledged');
export const writesAcknowledgedCents = new Counter('writes_acknowledged_cents');

export const tokenRenewals = new Counter('token_renewals');
export const tokenRenewalFailures = new Counter('token_renewal_failures');

// Resultado da verificação de consistência feita no teardown.
export const consistencyAccounts = new Gauge('consistency_accounts');
export const consistencyDivergent = new Gauge('consistency_divergent_accounts');
export const consistencyDuplicates = new Gauge('consistency_duplicated_transactions');
export const consistencyConvergenceMs = new Gauge('consistency_convergence_ms');
export const consistencyListed = new Gauge('consistency_listed_transactions');
export const consistencyListedCents = new Gauge('consistency_listed_cents');
