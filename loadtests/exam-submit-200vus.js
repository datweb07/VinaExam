// k6 load test: simulates 200 virtual students starting, autosaving, and submitting an exam concurrently,
// including an idempotent duplicate submit check.
// Usage:
//   docker compose up -d
//   k6 run -e BASE_URL=http://localhost:8080 loadtests/exam-submit-200vus.js
//
// Note: Set RateLimiting__Enabled=false on the api service when running load benchmarks
// (or raise per-policy limits such as RateLimiting__AuthPermitLimit=1000 and
// RateLimiting__ApiDefaultTokenLimit=2000). See docs/RATE-LIMITING.md for all 11 policies.

import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8080';
const TENANT_SLUG = __ENV.TENANT_SLUG || 'default';
const ADMIN_EMAIL = __ENV.ADMIN_EMAIL || 'admin@vinaexam.vn';
const ADMIN_PASSWORD = __ENV.ADMIN_PASSWORD || 'Admin@123';
const STUDENT_COUNT = Number(__ENV.VUS || 200);

export const options = {
  setupTimeout: '120s',
  scenarios: {
    concurrent_exam_submit: {
      executor: 'per-vu-iterations',
      vus: STUDENT_COUNT,
      iterations: 1,
      maxDuration: '3m',
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_req_duration{step:submit}': ['p(95)<1500'],
  },
};

export function setup() {
  const loginRes = http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ email: ADMIN_EMAIL, password: ADMIN_PASSWORD, tenantSlug: TENANT_SLUG }),
    { headers: { 'Content-Type': 'application/json', 'X-Tenant-Slug': TENANT_SLUG } }
  );
  check(loginRes, { 'admin login ok': (r) => r.status === 200 });
  const adminToken = loginRes.json('accessToken');
  const authHeaders = {
    'Content-Type': 'application/json',
    Authorization: `Bearer ${adminToken}`,
  };

  const examsRes = http.get(`${BASE_URL}/api/v1/exams?page=1&pageSize=10&isPublished=true`, { headers: authHeaders });
  const examId = examsRes.json('items.0.id');
  if (!examId) {
    throw new Error('No published exam found. Ensure DevDataSeeder ran.');
  }

  const runId = Date.now();
  const students = [];
  for (let i = 1; i <= STUDENT_COUNT; i++) {
    const email = `loadtest.${runId}.${i}@vinaexam.vn`;
    const password = 'LoadTest@123';
    const createRes = http.post(
      `${BASE_URL}/api/v1/users`,
      JSON.stringify({ email, fullName: `Load Student ${i}`, password, role: 'Student' }),
      { headers: authHeaders }
    );
    if (createRes.status === 201) {
      students.push({ email, password });
    }
  }

  if (students.length < STUDENT_COUNT) {
    throw new Error(`Expected ${STUDENT_COUNT} load-test students, provisioned ${students.length}.`);
  }

  return { examId, students };
}

export default function (data) {
  const student = data.students[(__VU - 1) % data.students.length];

  // 1. Student login
  const loginRes = http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ email: student.email, password: student.password, tenantSlug: TENANT_SLUG }),
    { headers: { 'Content-Type': 'application/json', 'X-Tenant-Slug': TENANT_SLUG }, tags: { step: 'login' } }
  );
  check(loginRes, { 'student login 200': (r) => r.status === 200 });
  const token = loginRes.json('accessToken');
  const headers = {
    'Content-Type': 'application/json',
    Authorization: `Bearer ${token}`,
  };

  // 2. Start exam attempt
  const startRes = http.post(
    `${BASE_URL}/api/v1/exams/${data.examId}/attempts/start`,
    null,
    { headers, tags: { step: 'start' } }
  );
  check(startRes, { 'start 200': (r) => r.status === 200 });
  const attemptId = startRes.json('attemptId');
  const questions = startRes.json('questions') || [];

  // 3. Autosave answers
  const answers = questions.map((q) => ({
    questionId: q.questionId,
    selectedOptionIds: q.options && q.options.length > 0 ? [q.options[0].optionId] : [],
  }));
  const saveRes = http.put(
    `${BASE_URL}/api/v1/attempts/${attemptId}/answers`,
    JSON.stringify({ answers }),
    { headers, tags: { step: 'autosave' } }
  );
  check(saveRes, { 'autosave 200': (r) => r.status === 200 });

  // Small jitter so all VUs hit submit in a tight burst
  sleep(0.3);

  // 4. Submit exam
  const submitRes = http.post(
    `${BASE_URL}/api/v1/attempts/${attemptId}/submit`,
    null,
    { headers, tags: { step: 'submit' } }
  );
  const firstScore = submitRes.json('score');
  check(submitRes, {
    'submit 200': (r) => r.status === 200,
    'submit returned score': () => firstScore !== undefined,
  });

  // 5. Idempotent duplicate submit (must return 200 with the exact same score)
  const dupRes = http.post(
    `${BASE_URL}/api/v1/attempts/${attemptId}/submit`,
    null,
    { headers, tags: { step: 'submit_duplicate' } }
  );
  check(dupRes, {
    'duplicate submit 200': (r) => r.status === 200,
    'duplicate submit idempotent score': (r) => r.json('score') === firstScore,
  });
}
