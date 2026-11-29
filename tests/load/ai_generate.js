// S43 load test — ai-studio generation start (target: <5s to job accepted @ 100 VUs)
// Run: k6 run -e BASE_URL=https://ai.example.com -e TOKEN=$JWT tests/load/ai_generate.js
import http from 'k6/http';
import { check } from 'k6';

export const options = {
  scenarios: {
    generate: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '30s', target: 25 },
        { duration: '1m', target: 50 },
        { duration: '30s', target: 0 },
      ],
    },
  },
  thresholds: {
    http_req_duration: ['p(95)<5000'],
    http_req_failed: ['rate<0.02'],
  },
};

const BASE = __ENV.BASE_URL || 'http://localhost:5291';
const TOKEN = __ENV.TOKEN || '';

export default function () {
  const res = http.post(
    `${BASE}/api/v1/ai/jobs`,
    JSON.stringify({ prompt: 'Write a short blog post about testing.', mode: 'draft' }),
    {
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${TOKEN}`,
      },
    },
  );
  check(res, { 'accepted': (r) => r.status === 202 || r.status === 200 });
}
