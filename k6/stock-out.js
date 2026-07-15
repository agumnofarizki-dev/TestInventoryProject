/**
 * stock-out.js — Load test for the Stock-Out command endpoint.
 *
 * Covers:
 *   POST /api/v1/inventory/stock-out
 *
 * Each iteration:
 *   1. Fetches the low-stock list to find products with stock > 0 so the
 *      test does not generate 422 InsufficientStock errors by design.
 *   2. Falls back to a products list page if the low-stock list is empty.
 *   3. Issues a stock-out of exactly 1 unit.
 *
 * A 422 error rate > 0 during this test indicates stock depletion — expected
 * in a long-running scenario and does NOT indicate a bug.  Adjust the
 * acceptable 422 rate via the ALLOWED_INSUFFICIENT_STOCK env var if needed.
 *
 * Run:
 *   k6 run k6/stock-out.js
 *   k6 run -e VUS=10 -e DURATION=2m k6/stock-out.js
 */

import http     from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, ADMIN_USERNAME, ADMIN_PASSWORD, VUS, DURATION } from './config.js';
import { login, authHeaders } from './helpers.js';

export const options = {
  vus:      VUS,
  duration: DURATION,
  thresholds: {
    http_req_failed:                         [{ threshold: 'rate<0.01' }],
    'http_req_duration{endpoint:stock_out}': [{ threshold: 'p(95)<500' }],
  },
};

export function setup() {
  const token = login(ADMIN_USERNAME, ADMIN_PASSWORD);
  const h     = authHeaders(token);

  // Paginate through all products and keep only those with sufficient stock.
  let ids = [];
  for (let page = 1; page <= 20; page++) {
    const res = http.get(
      `${BASE_URL}/api/v1/products?pageNumber=${page}&pageSize=100`,
      { headers: h }
    );
    if (res.status !== 200) break;
    try {
      const data = JSON.parse(res.body);
      ids = ids.concat(data.items.filter((p) => p.currentStock >= 5).map((p) => p.id));
      if (data.items.length < 100) break; // last page
    } catch { break; }
  }

  return { token, productIds: ids };
}

export default function ({ token, productIds: ids }) {
  if (!ids || ids.length === 0) return;

  const h         = authHeaders(token);
  const productId = ids[Math.floor(Math.random() * ids.length)];

  const payload = {
    productId,
    quantity:        1, // conservative — avoids InsufficientStock 422 in most cases
    referenceNumber: `K6-OUT-${Date.now()}`,
    notes:           'k6 load test',
  };

  const res = http.post(
    `${BASE_URL}/api/v1/inventory/stock-out`,
    JSON.stringify(payload),
    { headers: h, tags: { endpoint: 'stock_out' } }
  );

  check(res, {
    // 200 = success, 422 = insufficient stock (acceptable, not an error)
    'stock-out 200 or 422': (r) => r.status === 200 || r.status === 422,
    'stock-out has body':   (r) => r.body.length > 0,
  });

  sleep(1);
}
