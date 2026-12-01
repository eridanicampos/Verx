import { sleep } from 'k6';
import { config } from './config.js';
import { consistencyParams, consolidatedBalance, listTransactions, toCents, transactionalAccount } from './api.js';
import {
  consistencyAccounts,
  consistencyConvergenceMs,
  consistencyDivergent,
  consistencyDuplicates,
  consistencyListed,
  consistencyListedCents,
} from './metrics.js';

const POLL_INTERVAL_SECONDS = 1;

function divergentAccounts(token, accounts) {
  const divergent = [];
  for (const accountId of accounts) {
    const transactional = transactionalAccount(token, accountId);
    const consolidated = consolidatedBalance(token, accountId, consistencyParams);
    const equal = transactional.status === 200
      && consolidated.status === 200
      && toCents(transactional.json('balance')) === toCents(consolidated.json('balance'));
    if (!equal) {
      divergent.push(accountId);
    }
  }

  return divergent;
}

// Soma o extrato inteiro da conta (paginado por cursor) e conta descrições repetidas, que indicariam duplicidade.
function statement(token, accountId, seenDescriptions) {
  const result = { complete: true, count: 0, cents: 0, duplicates: 0 };
  let cursor = null;
  do {
    const page = listTransactions(token, accountId, cursor);
    if (page.status !== 200) {
      result.complete = false;
      return result;
    }

    const body = page.json();
    for (const item of body.items) {
      result.count += 1;
      result.cents += item.type === 'credit' ? toCents(item.amount) : -toCents(item.amount);
      if (seenDescriptions.has(item.description)) {
        result.duplicates += 1;
      }

      seenDescriptions.add(item.description);
    }

    cursor = body.hasMore ? body.nextCursor : null;
  } while (cursor);

  return result;
}

// Espera o consolidado convergir para o saldo transacional de cada conta e confere os dois contra o extrato.
export function verifyConsistency(token, accounts) {
  const started = Date.now();
  const deadline = started + (config.convergenceTimeoutSeconds * 1000);
  let divergent = divergentAccounts(token, accounts);
  while (divergent.length > 0 && Date.now() < deadline) {
    sleep(POLL_INTERVAL_SECONDS);
    divergent = divergentAccounts(token, accounts);
  }

  const convergenceMs = Date.now() - started;
  const divergentSet = new Set(divergent);
  const seenDescriptions = new Set();
  let listed = 0;
  let listedCents = 0;
  let duplicates = 0;
  for (const accountId of accounts) {
    const extract = statement(token, accountId, seenDescriptions);
    const account = transactionalAccount(token, accountId);
    listed += extract.count;
    listedCents += extract.cents;
    duplicates += extract.duplicates;
    if (!extract.complete || account.status !== 200 || toCents(account.json('balance')) !== extract.cents) {
      divergentSet.add(accountId);
    }
  }

  consistencyAccounts.add(accounts.length);
  consistencyDivergent.add(divergentSet.size);
  consistencyDuplicates.add(duplicates);
  consistencyConvergenceMs.add(convergenceMs);
  consistencyListed.add(listed);
  consistencyListedCents.add(listedCents);

  if (divergentSet.size > 0) {
    console.error(`Consistência: ${divergentSet.size} conta(s) divergente(s) após ${(convergenceMs / 1000).toFixed(1)}s: ${[...divergentSet].join(', ')}`);
  }
}
