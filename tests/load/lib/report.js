import { config, SEED_AMOUNT } from './config.js';
import { STATUS_CODES } from './metrics.js';

const AMBIGUOUS_STATUS = ['0', '500', '502', '503', '504'];

function values(data, name) {
  const metric = data.metrics[name];
  return metric ? metric.values : null;
}

function count(data, name) {
  const v = values(data, name);
  return v ? v.count : 0;
}

function gauge(data, name) {
  const v = values(data, name);
  return v ? v.value : null;
}

function operation(data, op, scenario, prefix, label) {
  const duration = values(data, `http_req_duration{op:${op}}`);
  const failed = values(data, `http_req_failed{op:${op}}`);
  if (!duration || !failed || duration.count === 0) {
    return null;
  }

  const statuses = {};
  for (const code of STATUS_CODES) {
    const n = count(data, `${prefix}_status_${code}`);
    if (n > 0) {
      statuses[code] = n;
    }
  }

  // "Perda" inclui o que o gerador não conseguiu disparar no ritmo alvo, não só as respostas com erro.
  const dropped = count(data, `dropped_iterations{scenario:${scenario}}`);
  const total = duration.count;
  const loss = (failed.passes + dropped) / (total + dropped);
  return {
    label,
    total,
    rps: total / config.durationSeconds,
    failed: failed.passes,
    errorRate: failed.rate,
    dropped,
    loss,
    p50: duration.med,
    p95: duration['p(95)'],
    p99: duration['p(99)'],
    max: duration.max,
    statuses,
    errorRateOk: failed.rate <= config.maxErrorRate,
    lossOk: loss <= config.maxErrorRate,
    p95Ok: duration['p(95)'] <= config.p95Ms,
  };
}

function consistency(data, writes) {
  if (!config.hasWrites) {
    return { applicable: false, ok: true, text: 'não aplicável (cenário somente leitura)' };
  }

  const accounts = gauge(data, 'consistency_accounts');
  if (accounts === null) {
    return { applicable: true, ok: false, text: 'FALHA — a verificação não foi executada (ver saída do k6)' };
  }

  const divergent = gauge(data, 'consistency_divergent_accounts');
  const duplicates = gauge(data, 'consistency_duplicated_transactions');
  const convergenceSeconds = gauge(data, 'consistency_convergence_ms') / 1000;
  const listed = gauge(data, 'consistency_listed_transactions') - accounts;
  const listedCents = gauge(data, 'consistency_listed_cents') - (accounts * SEED_AMOUNT * 100);
  const acknowledged = count(data, 'writes_acknowledged');
  const acknowledgedCents = count(data, 'writes_acknowledged_cents');

  // Uma escrita sem resposta (timeout) ou com 5xx pode ter sido gravada: só essas podem sobrar no extrato.
  const ambiguous = writes ? AMBIGUOUS_STATUS.reduce((sum, code) => sum + (writes.statuses[code] || 0), 0) : 0;
  const nothingLost = listed >= acknowledged;
  const nothingExtra = listed <= acknowledged + ambiguous;
  const amountsMatch = ambiguous > 0 || listedCents === acknowledgedCents;
  const ok = divergent === 0 && duplicates === 0 && nothingLost && nothingExtra && amountsMatch;

  const detail = {
    accounts,
    divergentAccounts: divergent,
    duplicatedTransactions: duplicates,
    convergenceSeconds,
    acknowledgedWrites: acknowledged,
    listedTransactions: listed,
    acknowledgedAmount: acknowledgedCents / 100,
    listedAmount: listedCents / 100,
    ambiguousWrites: ambiguous,
  };

  const text = ok
    ? `OK — consolidado igual ao saldo transacional e ao extrato nas ${accounts} contas em ${convergenceSeconds.toFixed(1)}s; `
      + `${acknowledged} lançamentos confirmados (201) = ${listed} no extrato, sem duplicidade`
    : `FALHA — ${divergent} conta(s) divergente(s), ${duplicates} lançamento(s) duplicado(s), `
      + `${acknowledged} confirmados (201) × ${listed} no extrato (${ambiguous} sem confirmação), após ${convergenceSeconds.toFixed(1)}s`;

  return Object.assign({ applicable: true, ok, text }, detail);
}

function failedThresholds(data) {
  const failed = [];
  for (const name of Object.keys(data.metrics)) {
    const thresholds = data.metrics[name].thresholds || {};
    for (const expression of Object.keys(thresholds)) {
      if (!thresholds[expression].ok) {
        failed.push(`${name}: ${expression}`);
      }
    }
  }

  return failed;
}

function mark(ok) {
  return ok ? '✅' : '❌';
}

function percent(rate) {
  return `${(rate * 100).toFixed(2)}%`;
}

function markdown(result) {
  const lines = [
    `# Resultado do teste de carga (k6) — ${result.startedAt.slice(0, 16).replace('T', ' ')} UTC`,
    '',
    `Cenário **${result.scenario}**, alvo ${result.baseUrl}, duração ${result.durationSeconds}s `
      + `(mais ${result.warmupSeconds}s de aquecimento), ${result.accounts} contas, modelo aberto (constant-arrival-rate).`,
    '',
    '| Operação | Taxa alvo | Total | RPS obtido | Erros | Não disparadas | p50 ms | p95 ms | p99 ms | máx ms | Status HTTP |',
    '|---|---|---|---|---|---|---|---|---|---|---|',
  ];

  for (const op of result.operations) {
    const statuses = Object.keys(op.statuses).map((code) => `${code}:${op.statuses[code]}`).join(' ');
    lines.push(`| ${op.label} | ${op.targetRps} rps | ${op.total} | ${op.rps.toFixed(1)} | ${percent(op.errorRate)} | ${op.dropped} `
      + `| ${op.p50.toFixed(1)} | ${op.p95.toFixed(1)} | ${op.p99.toFixed(1)} | ${op.max.toFixed(1)} | ${statuses} |`);
  }

  lines.push('', '## Critérios');
  for (const op of result.operations) {
    lines.push(`- ${op.label}: erro ${percent(op.errorRate)} (limite ${percent(result.maxErrorRate)}) ${mark(op.errorRateOk)} `
      + `· perda total, com não disparadas, ${percent(op.loss)} ${mark(op.lossOk)} `
      + `· p95 ${op.p95.toFixed(1)} ms (limite ${result.p95Ms} ms) ${mark(op.p95Ok)}`);
  }

  lines.push(`- Consistência eventual: ${result.consistency.text} ${mark(result.consistency.ok)}`);
  if (result.failedThresholds.length > 0) {
    lines.push(`- Thresholds do k6 reprovados: ${result.failedThresholds.join('; ')} ❌`);
  }

  if (result.tokenRenewals > 0 || result.tokenRenewalFailures > 0) {
    lines.push(`- Renovações de token: ${result.tokenRenewals} (${result.tokenRenewalFailures} tentativa(s) recusada(s))`);
  }

  lines.push('', `**Resultado: ${result.approved ? 'APROVADO' : 'REPROVADO'}**`, '');
  return lines.join('\n');
}

export function buildSummary(data) {
  const startedAt = new Date(Date.now() - data.state.testRunDurationMs);
  const reads = config.hasReads ? operation(data, 'read', 'reads', 'reads', 'GET /balance (consolidado)') : null;
  const writes = config.hasWrites ? operation(data, 'write', 'writes', 'writes', 'POST /transactions') : null;
  if (reads) {
    reads.targetRps = config.readRps;
  }

  if (writes) {
    writes.targetRps = config.writeRps;
  }

  const operations = [reads, writes].filter((op) => op !== null);
  const expected = (config.hasReads ? 1 : 0) + (config.hasWrites ? 1 : 0);
  const check = consistency(data, writes);
  const thresholds = failedThresholds(data);
  const result = {
    tool: 'k6',
    startedAt: startedAt.toISOString(),
    scenario: config.scenario,
    baseUrl: config.baseUrl,
    durationSeconds: config.durationSeconds,
    warmupSeconds: config.warmupSeconds,
    accounts: config.accounts,
    maxErrorRate: config.maxErrorRate,
    p95Ms: config.p95Ms,
    operations,
    consistency: check,
    failedThresholds: thresholds,
    tokenRenewals: count(data, 'token_renewals'),
    tokenRenewalFailures: count(data, 'token_renewal_failures'),
    approved: operations.length === expected
      && operations.every((op) => op.errorRateOk && op.lossOk && op.p95Ok)
      && check.ok
      && thresholds.length === 0,
  };

  const stamp = result.startedAt.replace(/[-:T]/g, '').slice(0, 14);
  const base = `${config.outputDir}/loadtest-${config.scenario}-${stamp}`;
  const report = markdown(result);
  return {
    stdout: `\n${report}\nRelatório salvo em ${base}.md\n`,
    [`${base}.md`]: report,
    [`${base}.json`]: `${JSON.stringify(result, null, 2)}\n`,
  };
}
