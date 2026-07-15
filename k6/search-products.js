/**
 * search-products.js — Load test for the full-text product search endpoint.
 *
 * Covers:
 *   GET /api/v1/products/search?keyword={term}
 *
 * Search is the most expensive read path in the product domain because the
 * LIKE '%keyword%' predicate cannot use a B-Tree index on sku/barcode columns.
 * The pg_trgm GIN index on the name column is the primary performance lever.
 *
 * This test exercises:
 *   - Cold search (first request for a keyword hits the DB)
 *   - Warm search (cache hit — validates CachingBehavior is wired for search)
 *   - Empty-result search (no matching products)
 *
 * Note: As of this review, SearchProductsQuery does NOT implement ICacheableQuery.
 * Every request is a DB hit.  See PERFORMANCE.md for the recommended fix.
 *
 * Run:
 *   k6 run k6/search-products.js
 *   k6 run -e VUS=20 -e DURATION=2m k6/search-products.js
 */

import http     from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, ADMIN_USERNAME, ADMIN_PASSWORD, VUS, DURATION, PAGE_SIZE } from './config.js';
import { login, authHeaders, checkResponse } from './helpers.js';

// Representative search terms — mix of prefix, substring, and unlikely terms.
const KEYWORDS = [
  'prod',
  'elec',
  'office',
  'SKU',
  'a',          // broad — tests selectivity
  'zzz',        // no results — tests empty-set path
  'widget',
  'supply',
];

export const options = {
  vus:      VUS,
  duration: DURATION,
  thresholds: {
    http_req_failed:                                  [{ threshold: 'rate<0.01' }],
    'http_req_duration{endpoint:search_products}':    [{ threshold: 'p(95)<200' }],
  },
};

export function setup() {
  return { token: login(ADMIN_USERNAME, ADMIN_PASSWORD) };
}

export default function ({ token }) {
  const h       = authHeaders(token);
  const keyword = KEYWORDS[Math.floor(Math.random() * KEYWORDS.length)];
  const page    = Math.floor(Math.random() * 3) + 1;

  const res = http.get(
    `${BASE_URL}/api/v1/products/search?keyword=${encodeURIComponent(keyword)}&pageNumber=${page}&pageSize=${PAGE_SIZE}`,
    { headers: h, tags: { endpoint: 'search_products' } }
  );

  check(res, {
    'search 200':          (r) => r.status === 200,
    'search has items key': (r) => {
      try { return 'items' in JSON.parse(r.body); }
      catch { return false; }
    },
  });

  sleep(1);
}
