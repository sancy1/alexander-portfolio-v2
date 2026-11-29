// k6 load test — Blog Service external API key traffic (S31)
// Usage: k6 run -e BASE_URL=https://<host> -e API_KEY=bp_live_... external-api.k6.js
// Stages: ramp to 50 VUs over 2m, hold 5m, ramp down. Adjust to tier limits.

import http from 'k6/http';
import { check, sleep } from 'k6';
import { Rate } from 'k6/metrics';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';
const API_KEY = __ENV.API_KEY || '';

const rateLimited = new Rate('rate_limited_responses');
const authFailures = new Rate('auth_failures');

export const options = {
  stages: [
    { duration: '2m', target: 50 },
    { duration: '5m', target: 50 },
    { duration: '1m', target: 0 },
  ],
  thresholds: {
    http_req_failed: ['rate<0.05'],
    http_req_duration: ['p(95)<500'],
    rate_limited_responses: ['rate<0.10'], // expect some 429s near tier ceiling
  },
};

const headers = {
  'X-API-Key': API_KEY,
  'Content-Type': 'application/json',
};

export default function () {
  // Read-heavy mix: public feed + own posts list
  const feed = http.get(`${BASE_URL}/api/v1/blog/posts?limit=10`);
  check(feed, { 'feed 200': (r) => r.status === 200 });

  const posts = http.get(`${BASE_URL}/api/v1/external/posts?limit=20`, { headers });
  check(posts, {
    'posts 200': (r) => r.status === 200,
    'posts not 401': (r) => r.status !== 401,
  });
  rateLimited.add(posts.status === 429);
  authFailures.add(posts.status === 401);

  // Occasional write (idempotent create → expect 201 or 429, never 500)
  if (Math.random() < 0.05) {
    const create = http.post(
      `${BASE_URL}/api/v1/external/posts`,
      JSON.stringify({
        title: `k6-${__VU}-${__ITER}`,
        slug: `k6-${__VU}-${__ITER}-${Date.now()}`,
        bodyMarkdown: 'load test',
        status: 'draft',
      }),
      { headers: { ...headers, 'Idempotency-Key': `k6-${__VU}-${__ITER}-${Date.now()}` } },
    );
    check(create, {
      'create 201/429': (r) => r.status === 201 || r.status === 429,
      'create not 500': (r) => r.status !== 500,
    });
    rateLimited.add(create.status === 429);
  }

  sleep(0.5 + Math.random());
}
