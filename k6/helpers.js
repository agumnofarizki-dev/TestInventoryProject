/**
 * helpers.js — shared utilities for all k6 scripts.
 *
 * Provides:
 *   - login(username, password) → JWT access token string
 *   - authHeaders(token)        → headers object with Bearer token
 *   - checkResponse(res, name)  → assert 2xx and log failures
 */

import http    from 'k6/http';
import { check, fail } from 'k6';
import { BASE_URL }    from './config.js';

/**
 * Authenticates against POST /api/v1/auth/login and returns the
 * accessToken string.  Aborts the VU if login fails.
 *
 * @param {string} username
 * @param {string} password
 * @returns {string} JWT access token
 */
export function login(username, password) {
  const url = `${BASE_URL}/api/v1/auth/login`;

  const res = http.post(
    url,
    JSON.stringify({ usernameOrEmail: username, password }),
    { headers: { 'Content-Type': 'application/json' }, tags: { endpoint: 'login' } }
  );

  const ok = check(res, {
    'login 200':           (r) => r.status === 200,
    'login has token':     (r) => {
      try { return JSON.parse(r.body).accessToken !== undefined; }
      catch { return false; }
    },
  });

  if (!ok) {
    fail(`Login failed for ${username}: ${res.status} ${res.body}`);
  }

  return JSON.parse(res.body).accessToken;
}

/**
 * Builds the Authorization + Content-Type headers object.
 *
 * @param {string} token  JWT access token
 * @returns {Object}
 */
export function authHeaders(token) {
  return {
    Authorization:  `Bearer ${token}`,
    'Content-Type': 'application/json',
  };
}

/**
 * Asserts that a response has a 2xx status.
 * Logs the URL, status, and body on failure.
 *
 * @param {Object} res   k6 Response object
 * @param {string} name  Human-readable name for the check label
 * @returns {boolean}    true when the check passed
 */
export function checkResponse(res, name) {
  return check(res, {
    [`${name} 2xx`]: (r) => r.status >= 200 && r.status < 300,
  });
}
