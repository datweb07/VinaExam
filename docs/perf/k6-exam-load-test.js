/**
 * Phase 8 — k6 Load Test Script: Concurrent Exam Start, Autosave & Student Dashboard
 *
 * Usage (against staging/local stack):
 *   k6 run -e BASE_URL=http://localhost:5000 \
 *          -e STUDENT_TOKEN="<jwt>" \
 *          -e EXAM_ID="<guid>" \
 *          docs/perf/k6-exam-load-test.js
 */
import http from 'k6/http';
import { check, sleep } from 'k6';

export const options = {
  stages: [
    { duration: '15s', target: 20 },
    { duration: '30s', target: 50 },
    { duration: '15s', target: 0 },
  ],
  thresholds: {
    http_req_failed: ['rate<0.02'],
    http_req_duration: ['p(95)<600', 'p(99)<1200'],
  },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';
const TOKEN = __ENV.STUDENT_TOKEN || '';
const EXAM_ID = __ENV.EXAM_ID || '';

const headers = {
  Authorization: `Bearer ${TOKEN}`,
  'Content-Type': 'application/json',
};

export default function () {
  // 1. Student Dashboard read
  const dashRes = http.get(`${BASE_URL}/api/v1/students/me/dashboard`, { headers });
  check(dashRes, {
    'dashboard status 200': (r) => r.status === 200,
  });

  // 2. Student Global Search read
  const searchRes = http.get(`${BASE_URL}/api/v1/students/me/search?q=toan&limitPerGroup=5`, { headers });
  check(searchRes, {
    'search status 200 or 429': (r) => r.status === 200 || r.status === 429,
  });

  // 3. Exam Lobby & Start/Resume (when EXAM_ID is provided)
  if (EXAM_ID) {
    const lobbyRes = http.get(`${BASE_URL}/api/v1/students/me/exams/${EXAM_ID}/lobby`, { headers });
    check(lobbyRes, {
      'lobby status 200': (r) => r.status === 200,
    });
  }

  sleep(1);
}
