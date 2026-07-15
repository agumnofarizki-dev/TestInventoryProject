/**
 * dashboard.js — Load test for all dashboard endpoints.
 *
 * Covers:
 *   GET /api/v1/dashboard/summary                (cached)
 *   GET /api/v1/dashboard/low-stock              (cached)
 *   GET /api/v1/dashboard/recent-transactions    (NOT cached — LEFT JOIN query)
 *   GET /api/v1/dashboard/inventory-movement     (NOT cached — loads data into memory)
 *   GET /api/v1/dashboard/top-moving-products    (NOT cached — GROUP BY aggregate)
 *
 * The dashboard is typically opened by every user on login, so it is the
 * highest read-frequency path in the application.
 *
 * Run:
 *   k6 run k6/dashboard.js
 *   k6 run -e VUS=40 -e DURATION=3m k6/dashboard.js
 */

import http     from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, ADMIN_USERNAME, ADMIN_PASSWORD, VUS, DURATION } from './config.js';
import { login, authHeaders, checkResponse } from './helpers.js';

export const options = {
  vus:      VUS,
  duration: DURATION,
  thresholds: {
    http_req_failed:                                       [{ threshold: 'rate<0.01' }],
    'http_req_duration{endpoint:dashboard_summary}':       [{ threshold: 'p(95)<200' }],
    'http_req_duration{endpoint:dashboard_low_stock}':     [{ threshold: 'p(95)<200' }],
    'http_req_duration{endpoint:recent_transactions}':     [{ threshold: 'p(95)<500' }],
    'http_req_duration{endpoint:inventory_movement}':      [{ threshold: 'p(95)<500' }],
    'http_req_duration{endpoint:top_moving_products}':     [{ threshold: 'p(95)<300' }],
  },
};

export function setup() {
  return { token: login(ADMIN_USERNAME, ADMIN_PASSWORD) };
}

export default function ({ token }) {
  const h = authHeaders(token);

  // ── Summary (cached after first hit) ──────────────────────────────────────
  checkResponse(
    http.get(`${BASE_URL}/api/v1/dashboard/summary`,
      { headers: h, tags: { endpoint: 'dashboard_summary' } }),
    'summary'
  );

  // ── Low-stock (cached after first hit) ─────────────────────────────────────
  checkResponse(
    http.get(`${BASE_URL}/api/v1/dashboard/low-stock?pageNumber=1&pageSize=20`,
      { headers: h, tags: { endpoint: 'dashboard_low_stock' } }),
    'low-stock'
  );

  // ── Recent transactions (not cached — measures raw LEFT JOIN performance) ──
  checkResponse(
    http.get(`${BASE_URL}/api/v1/dashboard/recent-transactions?pageNumber=1&pageSize=10`,
      { headers: h, tags: { endpoint: 'recent_transactions' } }),
    'recent-transactions'
  );

  // ── Inventory movement chart — DAILY, last 30 days ─────────────────────────
  // This endpoint loads all matching transactions into memory.
  // Date-bounded requests are safer than unbounded (no dateFrom/dateTo).
  const today     = new Date();
  const thirtyAgo = new Date(today);
  thirtyAgo.setDate(thirtyAgo.getDate() - 30);

  const dateFrom = thirtyAgo.toISOString().split('T')[0];
  const dateTo   = today.toISOString().split('T')[0];

  checkResponse(
    http.get(
      `${BASE_URL}/api/v1/dashboard/inventory-movement?period=Daily&dateFrom=${dateFrom}&dateTo=${dateTo}`,
      { headers: h, tags: { endpoint: 'inventory_movement' } }
    ),
    'inventory-movement'
  );

  // ── Top-moving products — last 30 days ────────────────────────────────────
  checkResponse(
    http.get(
      `${BASE_URL}/api/v1/dashboard/top-moving-products?topN=10&dateFrom=${dateFrom}&dateTo=${dateTo}`,
      { headers: h, tags: { endpoint: 'top_moving_products' } }
    ),
    'top-moving-products'
  );

  sleep(1);
}
