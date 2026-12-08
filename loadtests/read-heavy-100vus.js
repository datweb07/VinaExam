// k6 load test: simulates 100 concurrent users hammering read-heavy dashboard, catalog,
// statistics, and list endpoints (measures caching + composite index + ETag/304 impact).
// Usage:
//   k6 run -e BASE_URL=http://localhost:8080 loadtests/read-heavy-100vus.js

import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8080';
const TENANT_SLUG = __ENV.TENANT_SLUG || 'default';
const ADMIN_EMAIL = __ENV.ADMIN_EMAIL || 'admin@vinaexam.vn';
const ADMIN_PASSWORD = __ENV.ADMIN_PASSWORD || 'Admin@123';
const VUS = Number(__ENV.VUS || 100);
const DURATION = __ENV.DURATION || '25s';

const etag304Hits = new Counter('etag_304_hits');

export const options = {
  scenarios: {
    read_heavy_dashboard: {
      executor: 'constant-vus',
      vus: VUS,
      duration: DURATION,
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_req_duration{step:entitlements}': ['p(95)<500'],
    'http_req_duration{step:subjects}': ['p(95)<500'],
    'http_req_duration{step:financial_summary}': ['p(95)<800'],
  },
};

export function setup() {
  const loginRes = http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ email: ADMIN_EMAIL, password: ADMIN_PASSWORD, tenantSlug: TENANT_SLUG }),
    { headers: { 'Content-Type': 'application/json', 'X-Tenant-Slug': TENANT_SLUG } }
  );
  check(loginRes, { 'admin login ok': (r) => r.status === 200 });
  const token = loginRes.json('accessToken');
  const authHeaders = {
    Authorization: `Bearer ${token}`,
  };

  const examsRes = http.get(`${BASE_URL}/api/v1/exams?page=1&pageSize=10&isPublished=true`, { headers: authHeaders });
  const examId = examsRes.json('items.0.id');
  if (!examId) {
    throw new Error('No published exam found for read-heavy benchmark.');
  }

  return { token, examId };
}

// Per-VU ETag cache to test conditional GET (If-None-Match -> 304 Not Modified)
const vuEtags = {};

function getWithOptionalEtag(url, baseHeaders, stepTag) {
  const headers = Object.assign({}, baseHeaders);
  if (vuEtags[stepTag]) {
    headers['If-None-Match'] = vuEtags[stepTag];
  }

  const res = http.get(url, { headers, tags: { step: stepTag } });
  const etag = res.headers['Etag'] || res.headers['ETag'];
  if (etag) {
    vuEtags[stepTag] = etag;
  }
  if (res.status === 304) {
    etag304Hits.add(1);
  }

  check(res, {
    [`${stepTag} ok (200/304)`]: (r) => r.status === 200 || r.status === 304,
  });
  return res;
}

export default function (data) {
  const authHeaders = { Authorization: `Bearer ${data.token}` };
  const anonHeaders = { 'X-Tenant-Slug': TENANT_SLUG };

  getWithOptionalEtag(`${BASE_URL}/api/v1/plans`, anonHeaders, 'plans');
  getWithOptionalEtag(`${BASE_URL}/api/v1/tenants/public/${TENANT_SLUG}`, anonHeaders, 'tenant_public');
  getWithOptionalEtag(`${BASE_URL}/api/v1/tenants/entitlements`, authHeaders, 'entitlements');
  getWithOptionalEtag(`${BASE_URL}/api/v1/subjects`, authHeaders, 'subjects');
  getWithOptionalEtag(`${BASE_URL}/api/v1/exams?page=1&pageSize=20`, authHeaders, 'exams_list');
  getWithOptionalEtag(`${BASE_URL}/api/v1/exams/${data.examId}/statistics`, authHeaders, 'exam_stats');
  getWithOptionalEtag(`${BASE_URL}/api/v1/audit-logs?page=1&pageSize=20`, authHeaders, 'audit_logs');
  getWithOptionalEtag(`${BASE_URL}/api/v1/notifications?page=1&pageSize=20`, authHeaders, 'notifications');
  getWithOptionalEtag(`${BASE_URL}/api/v1/invoices/financial-summary`, authHeaders, 'financial_summary');

  sleep(0.1);
}
