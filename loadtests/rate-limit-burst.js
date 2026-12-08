// k6 smoke test: verifies rate limiting returns 429 + Retry-After + ProblemDetails under burst.
// Run with RateLimiting__Enabled=true (default).
// Usage:
//   k6 run -e BASE_URL=http://localhost:8080 loadtests/rate-limit-burst.js

import http from 'k6/http';
import { check } from 'k6';
import { Counter } from 'k6/metrics';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8080';
const TENANT_SLUG = __ENV.TENANT_SLUG || 'default';
const BURST_REQUESTS = Number(__ENV.BURST_REQUESTS || 80);

const rateLimitedCount = new Counter('rate_limited_429_count');

export const options = {
  scenarios: {
    auth_burst: {
      executor: 'shared-iterations',
      vus: 10,
      iterations: BURST_REQUESTS,
      maxDuration: '30s',
    },
  },
  thresholds: {
    rate_limited_429_count: ['count>0'],
  },
};

export default function () {
  const res = http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({
      email: `k6-ratelimit-probe-${__VU}@vinaexam.vn`,
      password: 'WrongPassword@123',
      tenantSlug: TENANT_SLUG,
    }),
    {
      headers: {
        'Content-Type': 'application/json',
        'X-Tenant-Slug': TENANT_SLUG,
      },
      tags: { step: 'auth_burst' },
    }
  );

  if (res.status === 429) {
    rateLimitedCount.add(1);
    check(res, {
      '429 has Retry-After header': (r) => Boolean(r.headers['Retry-After'] || r.headers['retry-after']),
      '429 returns RATE_LIMIT_EXCEEDED': (r) => r.json('errorCode') === 'RATE_LIMIT_EXCEEDED',
    });
  } else {
    check(res, {
      'non-429 is expected 401': (r) => r.status === 401,
    });
  }
}
