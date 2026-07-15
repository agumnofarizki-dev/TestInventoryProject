/**
 * smoke.js — Smoke test (1 VU, 30 s).
 *
 * Purpose: verify the API is up and all covered endpoints return 2xx
 * after a deployment.  Not a load test.
 *
 * Run:
 *   k6 run k6/smoke.js
 *   k6 run -e BASE_URL=https://api.example.com k6/smoke.js
 */

import http  from 'k6/http';
import { sleep } from 'k6';
import { BASE_URL, ADMIN_USERNAME, ADMIN_PASSWORD, THRESHOLDS } from './config.js';
import { login, authHeaders, checkResponse }                    from './helpers.js';

export const options = {
  vus:        1,
  duration:   '30s',
  thresholds: {
    http_req_failed:  [{ threshold: 'rate<0.01' }],
    http_req_duration: [{ threshold: 'p(95)<1000' }], // lenient for smoke
  },
};

export function setup() {
  return { token: login(ADMIN_USERNAME, ADMIN_PASSWORD) };
}

export default function ({ token }) {
  const h = authHeaders(token);

  // Login (warmup — already done in setup, this verifies re-auth path)
  http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ usernameOrEmail: ADMIN_USERNAME, password: ADMIN_PASSWORD }),
    { headers: h, tags: { endpoint: 'login' } }
  );

  // GET products
  checkResponse(
    http.get(`${BASE_URL}/api/v1/products?pageNumber=1&pageSize=20`, { headers: h, tags: { endpoint: 'get_products' } }),
    'GET /products'
  );

  // Search products
  checkResponse(
    http.get(`${BASE_URL}/api/v1/products/search?keyword=prod&pageNumber=1&pageSize=10`, { headers: h, tags: { endpoint: 'search_products' } }),
    'GET /products/search'
  );

  // Dashboard summary
  checkResponse(
    http.get(`${BASE_URL}/api/v1/dashboard/summary`, { headers: h, tags: { endpoint: 'dashboard_summary' } }),
    'GET /dashboard/summary'
  );

  // Dashboard low-stock
  checkResponse(
    http.get(`${BASE_URL}/api/v1/dashboard/low-stock?pageNumber=1&pageSize=20`, { headers: h, tags: { endpoint: 'dashboard_low_stock' } }),
    'GET /dashboard/low-stock'
  );

  // Recent transactions
  checkResponse(
    http.get(`${BASE_URL}/api/v1/dashboard/recent-transactions?pageNumber=1&pageSize=10`, { headers: h, tags: { endpoint: 'recent_transactions' } }),
    'GET /dashboard/recent-transactions'
  );

  // Health check
  checkResponse(
    http.get(`${BASE_URL}/health/live`),
    'GET /health/live'
  );

  sleep(1);
}
