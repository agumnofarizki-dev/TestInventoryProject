/**
 * login.js — Isolated load test for the authentication endpoint.
 *
 * Scenario: N concurrent users logging in repeatedly.
 * This exercises the ASP.NET Core Identity password-hash path (bcrypt),
 * the JWT signing, and the refresh-token persistence.
 *
 * Run:
 *   k6 run k6/login.js
 *   k6 run -e VUS=20 -e DURATION=2m k6/login.js
 *   k6 run -e BASE_URL=https://api.example.com -e VUS=50 k6/login.js
 */

import http     from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, ADMIN_USERNAME, ADMIN_PASSWORD, VUS, DURATION, THRESHOLDS } from './config.js';

export const options = {
  vus:      VUS,
  duration: DURATION,
  thresholds: {
    http_req_failed:                          [{ threshold: 'rate<0.01',  abortOnFail: false }],
    'http_req_duration{endpoint:login}':      [{ threshold: 'p(95)<500'  }],
    'http_req_duration{endpoint:auth_me}':    [{ threshold: 'p(95)<200'  }],
  },
};

export default function () {
  // ── Step 1: Login ──────────────────────────────────────────────────────────
  const loginRes = http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ usernameOrEmail: ADMIN_USERNAME, password: ADMIN_PASSWORD }),
    {
      headers: { 'Content-Type': 'application/json' },
      tags:    { endpoint: 'login' },
    }
  );

  const loginOk = check(loginRes, {
    'login status 200':    (r) => r.status === 200,
    'login has accessToken': (r) => {
      try { return !!JSON.parse(r.body).accessToken; }
      catch { return false; }
    },
  });

  if (!loginOk) return; // abort iteration on login failure

  const token = JSON.parse(loginRes.body).accessToken;

  // ── Step 2: Verify token via /auth/me ──────────────────────────────────────
  const meRes = http.get(
    `${BASE_URL}/api/v1/auth/me`,
    {
      headers: { Authorization: `Bearer ${token}` },
      tags:    { endpoint: 'auth_me' },
    }
  );

  check(meRes, {
    'auth/me 200':     (r) => r.status === 200,
    'auth/me has userId': (r) => {
      try { return !!JSON.parse(r.body).userId; }
      catch { return false; }
    },
  });

  sleep(1);
}
