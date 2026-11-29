// S43 load test — blog-service public reads (target: p95 < 200ms @ 100 VUs)
// Run: k6 run -e BASE_URL=https://blog.example.com tests/load/blog_reads.js
import http from 'k6/http';
import { check } from 'k6';

export const options = {
  scenarios: {
    reads: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '30s', target: 50 },
        { duration: '1m', target: 100 },
        { duration: '30s', target: 0 },
      ],
    },
  },
  thresholds: {
    http_req_duration: ['p(95)<200'],
    http_req_failed: ['rate<0.01'],
  },
};

const BASE = __ENV.BASE_URL || 'http://localhost:5290';

export default function () {
  const res = http.get(`${BASE}/api/v1/blog/posts?limit=10`);
  check(res, { 'status 200': (r) => r.status === 200 });
}
