/**
 * get-products.js — Load test for paginated product listing.
 *
 * Covers:
 *   GET /api/v1/products               (cached by CachingBehavior)
 *   GET /api/v1/products/{id}          (cached by CachingBehavior)
 *
 * The first request per page warms the Redis cache; subsequent VUs should
 * hit the cache and show much lower latency (validates cache effectiveness).
 *
 * Run:
 *   k6 run k6/get-products.js
 *   k6 run -e VUS=30 -e DURATION=3m k6/get-products.js
 *   k6 run -e BASE_URL=https://api.example.com -e VUS=50 -e PAGE_SIZE=50 k6/get-products.js
 */

import http     from 'k6/http';
import { check, sleep } from 'k6';
import { SharedArray }  from 'k6/data';
import { BASE_URL, ADMIN_USERNAME, ADMIN_PASSWORD, VUS, DURATION, PAGE_SIZE } from './config.js';
import { login, authHeaders, checkResponse } from './helpers.js';

export const options = {
  vus:      VUS,
  duration: DURATION,
  thresholds: {
    http_req_failed:                                [{ threshold: 'rate<0.01' }],
    'http_req_duration{endpoint:get_products}':     [{ threshold: 'p(95)<200' }],
    'http_req_duration{endpoint:get_product_by_id}': [{ threshold: 'p(95)<200' }],
  },
};

// Shared: token is obtained once in setup() and passed to all VUs.
export function setup() {
  return { token: login(ADMIN_USERNAME, ADMIN_PASSWORD) };
}

export default function ({ token }) {
  const h = authHeaders(token);

  // ── Page through products (simulates list browsing) ────────────────────────
  const page = Math.floor(Math.random() * 5) + 1; // pages 1–5

  const listRes = http.get(
    `${BASE_URL}/api/v1/products?pageNumber=${page}&pageSize=${PAGE_SIZE}`,
    { headers: h, tags: { endpoint: 'get_products' } }
  );

  const listOk = check(listRes, {
    'list 200':           (r) => r.status === 200,
    'list has items':     (r) => {
      try { return Array.isArray(JSON.parse(r.body).items); }
      catch { return false; }
    },
  });

  // ── Drill into a random product from the first page ────────────────────────
  if (listOk && listRes.status === 200) {
    let items = [];
    try { items = JSON.parse(listRes.body).items || []; } catch {}

    if (items.length > 0) {
      const productId = items[Math.floor(Math.random() * items.length)].id;

      const detailRes = http.get(
        `${BASE_URL}/api/v1/products/${productId}`,
        { headers: h, tags: { endpoint: 'get_product_by_id' } }
      );

      checkResponse(detailRes, `GET /products/${productId}`);
    }
  }

  sleep(1);
}
