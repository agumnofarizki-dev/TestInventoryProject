/**
 * Shared configuration for all k6 load test scripts.
 *
 * Override any value by setting the corresponding environment variable before
 * running k6:
 *
 *   k6 run -e BASE_URL=https://api.prod.example.com -e VUS=50 smoke.js
 */

// ── Base URL ────────────────────────────────────────────────────────────────
export const BASE_URL = __ENV.BASE_URL || 'https://localhost:62076';

// ── Credentials ─────────────────────────────────────────────────────────────
export const ADMIN_USERNAME = __ENV.ADMIN_USERNAME || 'admin';
export const ADMIN_PASSWORD = __ENV.ADMIN_PASSWORD || 'Admin123!';

// ── Load shape ───────────────────────────────────────────────────────────────
export const VUS      = parseInt(__ENV.VUS      || '10');   // virtual users
export const DURATION = __ENV.DURATION           || '1m';   // test duration

// ── Thresholds ────────────────────────────────────────────────────────────────
// P95 targets derived from PERFORMANCE.md.
// Adjust per environment (local dev will be slower than staging/prod).
export const THRESHOLDS = {
  // HTTP error rate < 1 %
  http_req_failed: [{ threshold: 'rate<0.01', abortOnFail: false }],

  // GET endpoints: P95 < 200 ms
  'http_req_duration{endpoint:get_products}':   [{ threshold: 'p(95)<200' }],
  'http_req_duration{endpoint:search_products}': [{ threshold: 'p(95)<200' }],
  'http_req_duration{endpoint:dashboard_summary}': [{ threshold: 'p(95)<200' }],

  // POST endpoints: P95 < 500 ms
  'http_req_duration{endpoint:stock_in}':  [{ threshold: 'p(95)<500' }],
  'http_req_duration{endpoint:stock_out}': [{ threshold: 'p(95)<500' }],
  'http_req_duration{endpoint:login}':     [{ threshold: 'p(95)<500' }],
};

// ── Pagination defaults ───────────────────────────────────────────────────────
export const PAGE_SIZE = parseInt(__ENV.PAGE_SIZE || '20');
