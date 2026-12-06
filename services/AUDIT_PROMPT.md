# HiAuditAgent Security Audit Prompt

## Audit Scope
Audit the entire `services/` directory for security vulnerabilities and verify all implemented security fixes are working correctly.

## Services to Audit
- activity-service
- ai-search-service
- ai-studio
- auth-service
- blog-service
- landing-page-service
- notification-service
- professional-network-service
- project-service
- record-service
- risk-service

## Security Measures Implemented (Verify These)

### 1. Rate Limiting
- **Professional Network Service**: Fixed window rate limiter (100 req/min per IP)
  - Policy name: "api"
  - QueueLimit: 0 (immediate rejection)
  - AutoReplenishment: true
  - OnRejected handler with proper headers
- **Record Service**: Redis sliding window rate limiter
  - Keys: `blog:ratelimit:{scope}:{key}`
  - In-memory fallback when Redis unavailable
  - Per-user and per-IP rate limiting
  - Endpoint-specific rules (e.g., `/api/v1/studio/generate`: 5 req/min)
- **Risk Service**: Rate limiting middleware

### 2. Authentication & Authorization
- JWT Bearer authentication
- Role-based authorization (Admin, User, Service)
- Inter-service API key authentication
- Per-consumer API keys with cryptographic binding
- Fixed-time comparison for API keys

### 3. Security Headers
All services should have:
- `X-Content-Type-Options: nosniff`
- `X-Frame-Options: DENY`
- `X-XSS-Protection: 1; mode=block`
- `Referrer-Policy: strict-origin-when-cross-origin` or `no-referrer`
- `Permissions-Policy: geolocation=(), microphone=(), camera=()`
- `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`
- `Strict-Transport-Security: max-age=31536000; includeSubDomains`

### 4. CORS Configuration
- Configured allowed origins
- Proper CORS policy setup
- External API CORS handling

### 5. Input Validation
- DTO validation
- Model validation
- Request body size limits (10MB max)
- SQL injection protection via EF Core

### 6. API Security
- CSRF protection
- Origin policy enforcement
- Fetch metadata validation
- Content negotiation
- Request correlation IDs

### 7. Infrastructure Security
- Forwarded headers configuration
- Swagger access control (basic auth)
- Sensitive data scrubbing in logs
- Request/response logging
- Error handling middleware

### 8. Database Security
- Connection string security
- Parameterized queries
- Soft delete pattern
- Audit logging

## Specific Files to Review

### Program.cs Files
- `services/professional-network-service/ProfessionalNetworkService.API/Program.cs`
- `services/record-service/RecordService.API/Program.cs`
- `services/risk-service/RiskService.API/Program.cs`
- `services/auth-service/AuthService.API/Program.cs`
- All other service Program.cs files

### Middleware
- `services/record-service/RecordService.API/Middleware/RateLimitingMiddleware.cs`
- `services/record-service/RecordService.API/Middleware/SecurityHeadersMiddleware.cs`
- `services/risk-service/RiskService.API/Middleware/SecurityHeadersMiddleware.cs`
- `services/professional-network-service/ProfessionalNetworkService.API/Middleware/*`

### Security Components
- `services/record-service/RecordService.Infrastructure/Security/RedisRateLimiter.cs`
- `services/risk-service/RiskService.API/Controllers/InterServiceAuth.cs`
- `services/record-service/RecordService.API/Security/*`

### Controllers
- All controllers in `services/*/Controllers/` directories
- Check for proper `[Authorize]` attributes
- Check for `[EnableRateLimiting]` attributes
- Check for input validation

## Audit Checklist

### Rate Limiting
- [ ] Rate limiting configured in all services
- [ ] Rate limiting middleware in correct pipeline position
- [ ] `[EnableRateLimiting]` attributes on controllers
- [ ] Proper rejection status codes (429)
- [ ] Rate limiting headers in responses
- [ ] QueueLimit set to 0 for immediate rejection
- [ ] AutoReplenishment enabled

### Authentication
- [ ] JWT validation configured correctly
- [ ] Token validation parameters set properly
- [ ] Issuer and audience validation
- [ ] Token lifetime validation
- [ ] Signing key validation

### Authorization
- [ ] Role-based policies configured
- [ ] `[Authorize]` attributes on protected endpoints
- [ ] Proper role requirements
- [ ] Service-to-service authentication

### Security Headers
- [ ] All required headers present
- [ ] CSP configured correctly
- [ ] HSTS enabled in production
- [ ] X-Frame-Options set to DENY
- [ ] X-Content-Type-Options set to nosniff

### CORS
- [ ] Allowed origins configured
- [ ] CORS policy properly set up
- [ ] Credentials handling correct
- [ ] Preflight requests handled

### Input Validation
- [ ] DTO validation attributes
- [ ] Model validation
- [ ] Request size limits
- [ ] SQL injection protection
- [ ] XSS protection

### API Security
- [ ] CSRF protection enabled
- [ ] Origin policy enforcement
- [ ] Fetch metadata validation
- [ ] Content negotiation
- [ ] Error handling

### Infrastructure
- [ ] Forwarded headers configured
- [ ] Swagger access controlled
- [ ] Sensitive data scrubbing
- [ ] Logging configured
- [ ] Error handling middleware

## Expected Findings
- All security measures should be properly implemented
- No critical vulnerabilities should be present
- Rate limiting should work correctly (100 req/min limit)
- Authentication and authorization should be enforced
- Security headers should be present in all responses
- Input validation should prevent common attacks

## Reporting Format
For each service, report:
1. Security measures implemented
2. Any vulnerabilities found
3. Severity level (Critical/High/Medium/Low)
4. Recommended fixes
5. Verification status

## Priority Services
1. **professional-network-service** - Recently fixed rate limiting
2. **record-service** - Complex rate limiting implementation
3. **risk-service** - Inter-service authentication
4. **auth-service** - Core authentication service
5. **All other services** - Verify basic security measures

## Notes
- Rate limiting was recently fixed in professional-network-service
- All services should follow similar security patterns
- Pay special attention to middleware pipeline order
- Verify that security measures don't break functionality
- Check for any hardcoded secrets or credentials
