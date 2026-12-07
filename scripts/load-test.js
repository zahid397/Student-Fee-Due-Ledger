/**
 * Bonus B: Reproducible k6 Load & Concurrency Test Script
 *
 * Simulates concurrent cashiers submitting payments across branches and competing
 * on shared student ledgers, verifying HTTP correctness (201 vs 422) and zero 5xx errors.
 *
 * Usage:
 *   k6 run -e BASE_URL=http://localhost:8080 scripts/load-test.js
 */
import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8080';

export const options = {
  scenarios: {
    concurrent_cashiers: {
      executor: 'ramping-vus',
      startVUs: 5,
      stages: [
        { duration: '15s', target: 25 },
        { duration: '30s', target: 50 },
        { duration: '10s', target: 0 }
      ]
    }
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<500']
  }
};

export function setup() {
  const suffix = Date.now();
  const bRes = http.post(`${BASE_URL}/branches`, JSON.stringify({ name: `LoadBranch-${suffix}` }), {
    headers: { 'Content-Type': 'application/json' }
  });
  const branch = bRes.json();

  const pRes = http.post(
    `${BASE_URL}/programs`,
    JSON.stringify({ name: `LoadProgram-${suffix}`, courses: [{ name: 'Full Stack', currentFee: 50000 }] }),
    { headers: { 'Content-Type': 'application/json' } }
  );
  const program = pRes.json();

  const studentIds = [];
  for (let i = 0; i < 20; i++) {
    const sRes = http.post(
      `${BASE_URL}/students`,
      JSON.stringify({
        name: `Load Student ${i}`,
        mobile: `017${String(suffix).slice(-6)}${String(i).padStart(2, '0')}`,
        enrollmentBranchId: branch.id,
        programId: program.id,
        courseIds: [program.courses[0].id],
        discountPercent: 10
      }),
      { headers: { 'Content-Type': 'application/json' } }
    );
    studentIds.push(sRes.json().id);
  }

  return { branchId: branch.id, studentIds };
}

export default function (data) {
  const studentId = data.studentIds[Math.floor(Math.random() * data.studentIds.length)];
  const idemKey = `k6-${__VU}-${__ITER}-${Date.now()}`;
  const res = http.post(
    `${BASE_URL}/students/${studentId}/payments`,
    JSON.stringify({ receivingBranchId: data.branchId, amount: 500 }),
    {
      headers: {
        'Content-Type': 'application/json',
        'Idempotency-Key': idemKey
      }
    }
  );

  check(res, {
    'status is 201 (paid) or 422 (overpayment guard)': (r) => r.status === 201 || r.status === 422,
    'no 5xx server error': (r) => r.status < 500
  });

  sleep(0.1);
}
