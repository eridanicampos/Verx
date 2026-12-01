import http from 'k6/http';
import { config } from './config.js';
import { tokenRenewals, tokenRenewalFailures } from './metrics.js';

const TIMEOUT = '10s';
const JSON_HEADERS = { 'Content-Type': 'application/json' };

// Fora das operações medidas, quem decide se a resposta serve é o chamador, não o http_req_failed.
const anyStatus = http.expectedStatuses({ min: 200, max: 599 });

export function toCents(amount) {
  return Math.round(Number(amount) * 100);
}

export function login(tags) {
  const response = http.post(
    `${config.baseUrl}/auth/token`,
    JSON.stringify({ username: config.username, password: config.password }),
    { headers: JSON_HEADERS, timeout: TIMEOUT, tags, responseCallback: anyStatus });

  if (response.status !== 200) {
    return { ok: false, status: response.status };
  }

  const body = response.json();
  return { ok: true, token: body.accessToken, expiresIn: body.expiresIn, obtainedAt: Date.now() };
}

function authorized(token, extra) {
  return Object.assign({ Authorization: `Bearer ${token}` }, extra || {});
}

export function openAccount(token, document) {
  return http.post(
    `${config.baseUrl}/api/v1/accounts`,
    JSON.stringify({ holderName: `Carga ${document.slice(-4)}`, holderDocument: document, overdraftLimit: 0 }),
    { headers: authorized(token, JSON_HEADERS), timeout: TIMEOUT, tags: { op: 'setup' }, responseCallback: anyStatus });
}

export function registerCredit(token, accountId, amount, idempotencyKey, description, params) {
  return http.post(
    `${config.baseUrl}/api/v1/accounts/${accountId}/transactions`,
    JSON.stringify({ type: 'credit', amount, description }),
    Object.assign({ headers: authorized(token, Object.assign({ 'Idempotency-Key': idempotencyKey }, JSON_HEADERS)), timeout: TIMEOUT }, params));
}

export function consolidatedBalance(token, accountId, params) {
  return http.get(
    `${config.baseUrl}/api/v1/accounts/${accountId}/balance`,
    Object.assign({ headers: authorized(token), timeout: TIMEOUT }, params));
}

export function transactionalAccount(token, accountId) {
  return http.get(
    `${config.baseUrl}/api/v1/accounts/${accountId}`,
    { headers: authorized(token), timeout: TIMEOUT, tags: { op: 'consistency' }, responseCallback: anyStatus });
}

export function listTransactions(token, accountId, cursor) {
  const query = cursor ? `pageSize=200&cursor=${encodeURIComponent(cursor)}` : 'pageSize=200';
  return http.get(
    `${config.baseUrl}/api/v1/accounts/${accountId}/transactions?${query}`,
    { headers: authorized(token), timeout: TIMEOUT, tags: { op: 'consistency' }, responseCallback: anyStatus });
}

export const consistencyParams = { tags: { op: 'consistency' }, responseCallback: anyStatus };

// O access token dura 10 minutos e o login é limitado por IP (10/min no Identity, 20/min no gateway). Cada VU
// começa com o token do setup e só renova o seu depois de metade da validade, em instantes escalonados por VU,
// para que as renovações de um teste longo não estourem o limite de login.
const RENEW_SLOTS = 40;
let vuAuth = null;
let nextRenewalAttempt = 0;

function renewalAgeMs(auth) {
  const lifetimeMs = auth.expiresIn * 1000;
  return (lifetimeMs * 0.5) + ((__VU % RENEW_SLOTS) * (lifetimeMs * 0.4 / RENEW_SLOTS));
}

export function currentToken(setupAuth) {
  const auth = vuAuth || setupAuth;
  const now = Date.now();
  if (now - auth.obtainedAt < renewalAgeMs(auth) || now < nextRenewalAttempt) {
    return auth.token;
  }

  const renewed = login({ op: 'auth' });
  if (!renewed.ok) {
    tokenRenewalFailures.add(1);
    nextRenewalAttempt = now + 10000;
    return auth.token;
  }

  tokenRenewals.add(1);
  vuAuth = renewed;
  return renewed.token;
}
