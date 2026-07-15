/**
 * full-scenario.js — Realistic mixed-workload scenario.
 *
 * Simulates a production traffic mix using k6 scenarios.
 * All scenario groups run in parallel with separate VU pools.
 *
 * Traffic mix rationale:
 *   - Readers dominate (70 %): browsing products, opening dashboard
 *   - Searchers moderate (20 %): searching by keyword
 *   - Writers light (10 %): stock-in and stock-out operations
 *
 * Configurable:
 *   BASE_URL   — default: https://localhost:62076
 *   DURATION   — default: 2m
 *   VUS        — base VU count; each scenario multiplies this
 *
 * Run:
 *   k6 run k6/full-scenario.js
 *   k6 run -e VUS=5 -e DURATION=3m k6/full-scenario.js
 *   k6 run -e BASE_URL=https://api.example.com -e VUS=10 -e DURATION=5m k6/full-scenario.js
 */

import http     from 'k6/http';
import { check, sleep, group } from 'k6';
import { BASE_URL, ADMIN_USERNAME, ADMIN_PASSWORD, VUS, DURATION, PAGE_SIZE } from './config.js';
import { login, authHeaders, checkResponse } from './helpers.js';

const base = VUS;

export const options = {
  scenarios: {
    // ── Readers: GET products + dashboard ───────────────────────────────────
    readers: {
      executor:  'constant-vus',
      vus:       Math.max(1, Math.floor(base * 0.5)),
      duration:  DURATION,
      tags:      { scenario: 'readers' },
    },

    // ── Searchers: keyword search ────────────────────────────────────────────
    searchers: {
      executor:  'constant-vus',
      vus:       Math.max(1, Math.floor(base * 0.3)),
      duration:  DURATION,
      tags:      { scenario: 'searchers' },
    },

    // ── Writers: stock-in and stock-out ──────────────────────────────────────
    writers: {
      executor:  'constant-vus',
      vus:       Math.max(1, Math.floor(base * 0.2)),
      duration:  DURATION,
      tags:      { scenario: 'writers' },
    },
  },

  thresholds: {
    http_req_failed:                                    [{ threshold: 'rate<0.01' }],
    'http_req_duration{endpoint:get_products}':         [{ threshold: 'p(95)<200' }],
    'http_req_duration{endpoint:dashboard_summary}':    [{ threshold: 'p(95)<200' }],
    'http_req_duration{endpoint:search_products}':      [{ threshold: 'p(95)<200' }],
    'http_req_duration{endpoint:stock_in}':             [{ threshold: 'p(95)<500' }],
    'http_req_duration{endpoint:stock_out}':            [{ threshold: 'p(95)<500' }],
  },
};

// ── Shared setup: authenticate and fetch product IDs once ───────────────────
export function setup() {
  const token = login(ADMIN_USERNAME, ADMIN_PASSWORD);
  const h     = authHeaders(token);

  let productIds = [];
  const res = http.get(
    `${BASE_URL}/api/v1/products?pageNumber=1&pageSize=50`,
    { headers: h }
  );
  if (res.status === 200) {
    try { productIds = JSON.parse(res.body).items.map((p) => p.id); } catch {}
  }

  return { token, productIds };
}

// ── Reader scenario ──────────────────────────────────────────────────────────
export function readers({ token, productIds }) {
  const h    = authHeaders(token);
  const page = Math.floor(Math.random() * 5) + 1;

  group('GET products', () => {
    checkResponse(
      http.get(`${BASE_URL}/api/v1/products?pageNumber=${page}&pageSize=${PAGE_SIZE}`,
        { headers: h, tags: { endpoint: 'get_products' } }),
      'GET /products'
    );
  });

  group('Dashboard', () => {
    checkResponse(
      http.get(`${BASE_URL}/api/v1/dashboard/summary`,
        { headers: h, tags: { endpoint: 'dashboard_summary' } }),
      'GET /dashboard/summary'
    );
    checkResponse(
      http.get(`${BASE_URL}/api/v1/dashboard/low-stock?pageNumber=1&pageSize=20`,
        { headers: h, tags: { endpoint: 'dashboard_low_stock' } }),
      'GET /dashboard/low-stock'
    );
    checkResponse(
      http.get(`${BASE_URL}/api/v1/dashboard/recent-transactions?pageNumber=1&pageSize=10`,
        { headers: h, tags: { endpoint: 'recent_transactions' } }),
      'GET /dashboard/recent-transactions'
    );
  });

  sleep(1);
}

// ── Searcher scenario ────────────────────────────────────────────────────────
const KEYWORDS = ['prod', 'elec', 'office', 'a', 'widget', 'supply', 'zzz'];

export function searchers({ token }) {
  const h       = authHeaders(token);
  const keyword = KEYWORDS[Math.floor(Math.random() * KEYWORDS.length)];
  const page    = Math.floor(Math.random() * 3) + 1;

  group('Search products', () => {
    checkResponse(
      http.get(
        `${BASE_URL}/api/v1/products/search?keyword=${encodeURIComponent(keyword)}&pageNumber=${page}&pageSize=${PAGE_SIZE}`,
        { headers: h, tags: { endpoint: 'search_products' } }
      ),
      'GET /products/search'
    );
  });

  sleep(1);
}

// ── Writer scenario ──────────────────────────────────────────────────────────
export function writers({ token, productIds }) {
  if (!productIds || productIds.length === 0) return;

  const h         = authHeaders(token);
  const productId = productIds[Math.floor(Math.random() * productIds.length)];

  // Alternate between stock-in and stock-out.
  const isStockIn = Math.random() > 0.5;

  if (isStockIn) {
    group('Stock-In', () => {
      const res = http.post(
        `${BASE_URL}/api/v1/inventory/stock-in`,
        JSON.stringify({
          productId,
          quantity:        Math.floor(Math.random() * 10) + 1,
          supplierId:      null,
          referenceNumber: `K6-IN-${Date.now()}`,
          notes:           'k6 full scenario',
        }),
        { headers: h, tags: { endpoint: 'stock_in' } }
      );
      check(res, { 'stock-in 200': (r) => r.status === 200 });
    });
  } else {
    group('Stock-Out', () => {
      const res = http.post(
        `${BASE_URL}/api/v1/inventory/stock-out`,
        JSON.stringify({
          productId,
          quantity:        1,
          referenceNumber: `K6-OUT-${Date.now()}`,
          notes:           'k6 full scenario',
        }),
        { headers: h, tags: { endpoint: 'stock_out' } }
      );
      check(res, { 'stock-out ok': (r) => r.status === 200 || r.status === 422 });
    });
  }

  sleep(2);
}

// ── Default function (required by k6, routes to all scenarios) ──────────────
export default function (data) {
  readers(data);
}
