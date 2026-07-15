/**
 * stock-in.js — Load test for the Stock-In command endpoint.
 *
 * Covers:
 *   POST /api/v1/inventory/stock-in
 *
 * Each iteration:
 *   1. Logs in to get a fresh token (shared across VUs via setup()).
 *   2. Lists available products (page 1) to get real product IDs.
 *   3. Picks a random product and issues a stock-in of 1–10 units.
 *
 * This test also stresses:
 *   - EF Core optimistic concurrency (xmin token on Product)
 *   - Cache invalidation for Dashboard and Product caches
 *   - PostgreSQL row-level locking (two VUs hitting the same product)
 *
 * Run:
 *   k6 run k6/stock-in.js
 *   k6 run -e VUS=15 -e DURATION=2m k6/stock-in.js
 */

import http     from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, ADMIN_USERNAME, ADMIN_PASSWORD, VUS, DURATION } from './config.js';
import { login, authHeaders, checkResponse } from './helpers.js';

export const options = {
  vus:      VUS,
  duration: DURATION,
  thresholds: {
    http_req_failed:                        [{ threshold: 'rate<0.01' }],
    'http_req_duration{endpoint:stock_in}': [{ threshold: 'p(95)<500' }],
  },
};

// Product IDs fetched once and shared across all VUs.
let productIds = [];

export function setup() {
  const token = login(ADMIN_USERNAME, ADMIN_PASSWORD);
  const h     = authHeaders(token);

  // Paginate through all products so VUs spread evenly across the full catalogue.
  let ids = [];
  for (let page = 1; page <= 20; page++) {
    const res = http.get(
      `${BASE_URL}/api/v1/products?pageNumber=${page}&pageSize=100`,
      { headers: h }
    );
    if (res.status !== 200) break;
    try {
      const data = JSON.parse(res.body);
      ids = ids.concat(data.items.map((p) => p.id));
      if (data.items.length < 100) break; // last page
    } catch { break; }
  }

  return { token, productIds: ids };
}

export default function ({ token, productIds: ids }) {
  if (!ids || ids.length === 0) return;

  const h         = authHeaders(token);
  const productId = ids[Math.floor(Math.random() * ids.length)];
  const quantity  = Math.floor(Math.random() * 10) + 1; // 1–10 units

  const payload = {
    productId,
    quantity,
    supplierId:      null,
    referenceNumber: `K6-IN-${Date.now()}`,
    notes:           'k6 load test',
  };

  const res = http.post(
    `${BASE_URL}/api/v1/inventory/stock-in`,
    JSON.stringify(payload),
    { headers: h, tags: { endpoint: 'stock_in' } }
  );

  check(res, {
    'stock-in 200':          (r) => r.status === 200,
    'stock-in has transactionId': (r) => {
      try { return !!JSON.parse(r.body).transactionId; }
      catch { return false; }
    },
  });

  sleep(1);
}
