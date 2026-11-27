PS C:\Windows\system32> $xmlPath = 'C:\Users\HP\.nuget\packages\portfolio.resilience\0.8.2\lib\net10.0\Portfolio.Resilience.xml'
>> $doc = New-Object System.Xml.XmlDocument
>> $doc.Load($xmlPath)
>> $nodes = $doc.SelectNodes('//member')
>> Write-Host ('Total members: ' + $nodes.Count)
>> Write-Host ''
>> foreach ($n in $nodes) {
>>     Write-Host ('  ' + $n.GetAttribute('name'))
>>     $sum = $n.SelectSingleNode('summary')
>>     if ($sum -ne $null) {
>>         Write-Host ('    summary: ' + ($sum.InnerText -replace '\s+', ' ').Trim())
>>     }
>> }
>> Write-Host ''
>> Write-Host ('SCRIPT COMPLETE: ' + (Get-Date).ToString('s'))
Total members: 301

  T:Portfolio.Resilience.Abstractions.CircuitState
    summary: Public circuit state, suitable for /health endpoints.
  T:Portfolio.Resilience.Abstractions.CircuitSnapshot
    summary: Snapshot of a single circuit's state.
  M:Portfolio.Resilience.Abstractions.CircuitSnapshot.#ctor(System.String,Portfolio.Resilience.Abstractions.CircuitState,System.Int32,System.Nullable{System.DateTime},System.Nullable{System.DateTime})
    summary: Snapshot of a single circuit's state.
  T:Portfolio.Resilience.Abstractions.ICircuitBreakerMonitor
    summary: Read-only access to circuit states. The health endpoint reads from this.
  T:Portfolio.Resilience.Abstractions.ICorrelationAccessor
    summary: Provides the ambient correlation ID for the current async flow. The default implementation uses AsyncLocal and echoes X-Correlation-Id.
  T:Portfolio.Resilience.Abstractions.IEventScrubber
    summary: Redacts sensitive data from a before it is delivered to any log sink. Runs once per event, before the composite fan-out, so every child sink sees the scrubbed version.
  M:Portfolio.Resilience.Abstractions.IEventScrubber.Scrub(Portfolio.Resilience.Events.ResilienceEvent)
    summary: Returns a scrubbed copy of . The input is never mutated.
  T:Portfolio.Resilience.Abstractions.LatencySnapshot
    summary: Latency statistics for a policy, over a rolling window.
  M:Portfolio.Resilience.Abstractions.LatencySnapshot.#ctor(System.String,System.Int64,System.Int64,System.Double,System.Double,System.Double,System.Double,System.Double,System.Int32)
    summary: Latency statistics for a policy, over a rolling window.
  T:Portfolio.Resilience.Abstractions.ILatencyTracker
    summary: Read-only access to latency statistics. The health endpoint reads from this.
  T:Portfolio.Resilience.Abstractions.ILogSink
    summary: Receives structured resilience events. Implementations may write to console, file, OpenTelemetry, cloud logging, etc. This is the seam that lets a service swap logging destinations without touching call sites.
  T:Portfolio.Resilience.Abstractions.IMetricSink
    summary: Receives latency and outcome samples for a policy. Implementations may keep an in-memory rolling window (for /health/resilience) or forward to Prometheus, OTel, Datadog, etc.
  T:Portfolio.Resilience.Abstractions.IResilienceExecutor
    summary: The main entry point. Every external call in every service goes through one of these methods. Retries, circuit breaking, timeout, fallback, idempotency-key propagation, time-budget enforcement, structured logging, and latency tracking all happen inside.
  M:Portfolio.Resilience.Abstractions.IResilienceExecutor.ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},System.String,System.Nullable{System.Int32},System.Threading.CancellationToken)
    summary: Execute an async operation that returns a value.
  M:Portfolio.Resilience.Abstractions.IResilienceExecutor.ExecuteAsync(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task},System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task},System.String,System.Nullable{System.Int32},System.Threading.CancellationToken)
    summary: Execute an async operation that returns no value.
  T:Portfolio.Resilience.Abstractions.IResiliencePolicy
    summary: A single layer in a resilience pipeline. Every policy builder implements this so pipelines can be composed in any order via ResiliencePipeline.Wrap.
  M:Portfolio.Resilience.Abstractions.IResiliencePolicy.ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
    summary: Executes through this policy layer.
  T:Portfolio.Resilience.Abstractions.IResiliencePolicyRegistry
    summary: Resolves the effective for a given name. Unknown names fall back to the DefaultPolicy, with the Name overridden to the requested name. Implementations must be case-insensitive.
  M:Portfolio.Resilience.Abstractions.IResiliencePolicyRegistry.Resolve(System.String)
    summary: Returns the effective policy for . The returned definition is a clone — callers may mutate it freely.
  P:Portfolio.Resilience.Abstractions.IResiliencePolicyRegistry.KnownPolicies
    summary: Names of all explicitly-registered policies.
  T:Portfolio.Resilience.Configuration.BulkheadOptions
    summary: Tuning for bulkhead isolation. A bulkhead with = false is a pass-through: every call runs immediately and no concurrency is capped.
  P:Portfolio.Resilience.Configuration.BulkheadOptions.Enabled
    summary: When false (the default), the bulkhead is a pass-through.
  P:Portfolio.Resilience.Configuration.BulkheadOptions.MaxConcurrency
    summary: The maximum number of operations that may run concurrently.
  P:Portfolio.Resilience.Configuration.BulkheadOptions.MaxQueue
    summary: The maximum number of operations that may wait for a slot. Calls beyond this are rejected immediately.
  P:Portfolio.Resilience.Configuration.BulkheadOptions.QueueTimeoutMs
    summary: How long a queued call may wait for a slot before it is rejected.
  P:Portfolio.Resilience.Configuration.BulkheadOptions.RejectionCategory
    summary: The category used when a call is rejected by the bulkhead. Defaults to .
  M:Portfolio.Resilience.Configuration.BulkheadOptions.Validate(System.String)
    summary: Returns human-readable warnings for suspicious option combinations. Never throws. Called once per policy at startup by ResiliencePolicyRegistry.Resolve. An empty list means the options are fine.
  T:Portfolio.Resilience.Configuration.CircuitOptions
    summary: Circuit breaker tuning for a policy. State machine: Closed -> Open (at FailureThreshold) -> HalfOpen (after OpenDuration) -> Closed/HalfOpen.
  P:Portfolio.Resilience.Configuration.CircuitOptions.FailureThreshold
    summary: Consecutive failures required to open the circuit.
  P:Portfolio.Resilience.Configuration.CircuitOptions.OpenDurationSeconds
    summary: Duration the circuit stays open before moving to HalfOpen.
  P:Portfolio.Resilience.Configuration.CircuitOptions.SuccessThreshold
    summary: Successful probes required in HalfOpen to close the circuit.
  P:Portfolio.Resilience.Configuration.CircuitOptions.OnlyCountTransient
    summary: When true, the circuit only counts "Transient" failures toward the threshold.
  T:Portfolio.Resilience.Configuration.ErrorClassificationOptions
    summary: Rules that determine how an arbitrary exception maps to a . All lists are overridable via configuration (e.g. bound from environment variables) so services can tune classification without code changes.
  P:Portfolio.Resilience.Configuration.ErrorClassificationOptions.TransientHttpStatusCodes
    summary: HTTP status codes that indicate a retryable (transient) failure.
  P:Portfolio.Resilience.Configuration.ErrorClassificationOptions.PermanentHttpStatusCodes
    summary: HTTP status codes that indicate a permanent failure. Not retryable.
  P:Portfolio.Resilience.Configuration.ErrorClassificationOptions.TransientSqlStates
    summary: PostgreSQL SQLSTATE codes classified as transient (retryable).
  P:Portfolio.Resilience.Configuration.ErrorClassificationOptions.TransientExceptionTypeNames
    summary: Fully-qualified exception type names classified as transient.
  P:Portfolio.Resilience.Configuration.ErrorClassificationOptions.PermanentExceptionTypeNames
    summary: Fully-qualified exception type names that are always permanent.
  P:Portfolio.Resilience.Configuration.ErrorClassificationOptions.TreatCancellationAsPermanent
    summary: When true, an caused by a caller cancellation token is classified as Permanent rather than Timeout. Default: true — a user-initiated cancel is not a failure to retry.
  T:Portfolio.Resilience.Configuration.FallbackOptions
    summary: Optional static fallback for a policy. Dynamic fallbacks (Func) are supplied per-call and take precedence over this.
  P:Portfolio.Resilience.Configuration.FallbackOptions.Enabled
    summary: When true, the policy resolves a fallback (static or per-call).
  P:Portfolio.Resilience.Configuration.FallbackOptions.Reason
    summary: Human-readable reason for the fallback (for logging).
  T:Portfolio.Resilience.Configuration.HedgingOptions
    summary: Tuning for hedged requests. A hedging policy that is disabled (the default) is a pass-through: only the primary attempt runs.
  P:Portfolio.Resilience.Configuration.HedgingOptions.Enabled
    summary: When false (the default), the hedging layer is a pass-through.
  P:Portfolio.Resilience.Configuration.HedgingOptions.MaxAttempts
    summary: The total number of attempts including the primary. 1 means no hedging; 2 means the primary plus one hedged attempt.
  P:Portfolio.Resilience.Configuration.HedgingOptions.DelayMs
    summary: The base stagger delay in milliseconds between attempts. The primary starts immediately; each subsequent attempt waits at least this long.
  P:Portfolio.Resilience.Configuration.HedgingOptions.ExponentialBackoff
    summary: When true, the stagger delay doubles for each subsequent attempt. This reduces the load on a struggling dependency during a partial outage.
  P:Portfolio.Resilience.Configuration.HedgingOptions.AttemptTimeoutMs
    summary: Optional per-attempt ceiling in milliseconds. When 0 (the default), each attempt runs until the pipeline's own timeout fires.
  P:Portfolio.Resilience.Configuration.HedgingOptions.CancelOnSuccess
    summary: When true (the default), remaining attempts are cancelled once one succeeds. Set to false only when the operation is idempotent and the side effects of the losers should complete.
  P:Portfolio.Resilience.Configuration.HedgingOptions.EmitAttemptEvents
    summary: When true (the default), emit hedge_won, hedge_lost, and hedge_cancelled events for each race.
  P:Portfolio.Resilience.Configuration.HedgingOptions.RejectionCategory
    summary: The category used when all hedged attempts fail. Defaults to .
  M:Portfolio.Resilience.Configuration.HedgingOptions.Validate(System.String)
    summary: Returns human-readable warnings for suspicious option combinations. Never throws. Called once per policy at startup.
  T:Portfolio.Resilience.Configuration.HttpClientOptions
    summary: Configuration for ResilientHttpMessageHandler. Controls which HTTP header carries the ambient idempotency key on every outbound attempt.
  F:Portfolio.Resilience.Configuration.HttpClientOptions.DefaultHeaderName
    summary: The default HTTP header name used to carry the idempotency key. Matches the convention used by Stripe, Adyen, and Square.
  P:Portfolio.Resilience.Configuration.HttpClientOptions.IdempotencyHeaderName
    summary: The HTTP header name used to carry the idempotency key. Defaults to . Must not be null or whitespace.
  M:Portfolio.Resilience.Configuration.HttpClientOptions.Validate
    summary: Returns human-readable warnings for suspicious configuration. Never throws. Called once per handler construction.
  T:Portfolio.Resilience.Configuration.LoggingOptions
    summary: Controls which event types a policy emits. The default is "all except the verbose ".
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitCallStarted
    summary: Emit call_started events. Default: false (verbose).
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitRetryAttempted
    summary: Emit retry_attempted events. Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitCallSucceeded
    summary: Emit call_succeeded events. Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitCallFailed
    summary: Emit call_failed events. Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitCircuitEvents
    summary: Emit circuit events (circuit_opened, circuit_closed, circuit_half_opened). Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitFallbackUsed
    summary: Emit fallback_used events. Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitTimeoutBreached
    summary: Emit timeout_breached events. Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitRateLimited
    summary: Emit rate_limited events. Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitBulkheadRejected
    summary: Emit bulkhead_rejected events. Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.EmitHedgeEvents
    summary: Emit hedge events (hedge_won, hedge_lost, hedge_cancelled). Default: true.
  P:Portfolio.Resilience.Configuration.LoggingOptions.ScrubSensitiveData
    summary: When true, every event runs through an (the default PCI scrubber unless a custom one is registered) before any sink sees it. Masks PAN, CVV, and SSN patterns in messages and metadata. Default: false - opt-in, so existing consumers see no change in log output.
  T:Portfolio.Resilience.Configuration.PolicyDefinition
    summary: Complete definition of a named policy. Policy name follows the pattern: domain.resource.action or a simple service name.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.Name
    summary: The policy name. Used in events, metrics, and error messages.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.Retry
    summary: Retry tuning. See docs/retry.md.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.Circuit
    summary: Circuit breaker tuning. See docs/circuit-breaker.md.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.Timeout
    summary: Timeout tuning. See docs/timeout.md.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.Fallback
    summary: Fallback tuning. See docs/executor.md.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.Logging
    summary: Per-event-type logging toggles. See docs/logging.md.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.RateLimiter
    summary: Rate limiter tuning. See docs/rate-limiter.md.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.Bulkhead
    summary: Bulkhead isolation tuning. See docs/bulkhead.md.
  P:Portfolio.Resilience.Configuration.PolicyDefinition.Hedging
    summary: Hedging tuning. See docs/hedging.md.
  T:Portfolio.Resilience.Configuration.RateLimiterOptions
    summary: Tuning for the rate limiter. A limiter with = false is a pass-through: every call is permitted and no state is tracked.
  P:Portfolio.Resilience.Configuration.RateLimiterOptions.Enabled
    summary: When false (the default), the rate limiter is a pass-through.
  P:Portfolio.Resilience.Configuration.RateLimiterOptions.Strategy
    summary: The algorithm used to decide whether a call is permitted.
  P:Portfolio.Resilience.Configuration.RateLimiterOptions.PermitLimit
    summary: The number of permits allowed. Meaning varies by .
  P:Portfolio.Resilience.Configuration.RateLimiterOptions.WindowSeconds
    summary: The window in seconds. Ignored when is .
  P:Portfolio.Resilience.Configuration.RateLimiterOptions.QueueLimit
    summary: How many calls may wait when no permit is available. Zero (the default) rejects immediately without queuing.
  P:Portfolio.Resilience.Configuration.RateLimiterOptions.QueueTimeoutMs
    summary: How long a queued call may wait before it is rejected. Only consulted when is greater than zero.
  P:Portfolio.Resilience.Configuration.RateLimiterOptions.RejectionCategory
    summary: The category used when a call is rejected by the limiter. Defaults to .
  M:Portfolio.Resilience.Configuration.RateLimiterOptions.Validate(System.String)
    summary: Returns human-readable warnings for suspicious option combinations. Never throws. Called once per policy at startup by ResiliencePolicyRegistry.Resolve. An empty list means the options are fine.
  T:Portfolio.Resilience.Configuration.RateLimitStrategy
    summary: The algorithm a rate limiter uses to decide whether a call is permitted.
  F:Portfolio.Resilience.Configuration.RateLimitStrategy.TokenBucket
    summary: Token bucket. PermitLimit is the bucket capacity; WindowSeconds is the refill period. Tokens refill continuously. Allows bursts up to capacity.
  F:Portfolio.Resilience.Configuration.RateLimitStrategy.SlidingWindow
    summary: Sliding window. PermitLimit is the maximum number of calls permitted in any rolling WindowSeconds window. No boundary effects.
  F:Portfolio.Resilience.Configuration.RateLimitStrategy.FixedWindow
    summary: Fixed window. PermitLimit is the maximum number of calls permitted per fixed WindowSeconds bucket. Cheapest to implement; allows up to 2x burst at window boundaries.
  F:Portfolio.Resilience.Configuration.RateLimitStrategy.ConcurrencyLimit
    summary: Concurrency limit. PermitLimit is the maximum number of simultaneous calls. No window is used; WindowSeconds is ignored.
  T:Portfolio.Resilience.Configuration.ResilienceBuilder
    summary: Mutable builder for the resilience library configuration. Passed to AddPortfolioResilience's configuration callback. All methods return this so calls can be chained fluently.
  P:Portfolio.Resilience.Configuration.ResilienceBuilder.Options
    summary: The root options object. Populated by AddPolicy.
  P:Portfolio.Resilience.Configuration.ResilienceBuilder.ErrorClassification
    summary: Error classification rules. Shared with the ErrorClassifier.
  P:Portfolio.Resilience.Configuration.ResilienceBuilder.LogSinks
    summary: Log sinks registered via .
  P:Portfolio.Resilience.Configuration.ResilienceBuilder.MetricSinks
    summary: Extra metric sinks (in-memory is always present).
  M:Portfolio.Resilience.Configuration.ResilienceBuilder.AddLogSink(Portfolio.Resilience.Abstractions.ILogSink)
    summary: Adds a log sink. Multiple calls register multiple sinks (composed at resolve time).
  M:Portfolio.Resilience.Configuration.ResilienceBuilder.AddMetricSink(Portfolio.Resilience.Abstractions.IMetricSink)
    summary: Adds an additional metric sink. The in-memory sink is always present.
  M:Portfolio.Resilience.Configuration.ResilienceBuilder.AddPolicy(System.String,System.Action{Portfolio.Resilience.Configuration.PolicyDefinition})
    summary: Registers a policy by name.
  M:Portfolio.Resilience.Configuration.ResilienceBuilder.UseDefaultPolicy(System.Action{Portfolio.Resilience.Configuration.PolicyDefinition})
    summary: Sets the default policy used for unknown policy names.
  T:Portfolio.Resilience.Configuration.ResilienceOptions
    summary: Root options for the resilience package. Bound from configuration (environment variables prefixed with RESILIENCE_ or appsettings sections).
  P:Portfolio.Resilience.Configuration.ResilienceOptions.Policies
    summary: Default policies applied when a policy name has no explicit entry.
  P:Portfolio.Resilience.Configuration.ResilienceOptions.DefaultPolicy
    summary: Fallback policy used when a call references a policy name that does not exist.
  T:Portfolio.Resilience.Configuration.ResilienceOptionsExtensions
    summary: Read-only helpers over .
  M:Portfolio.Resilience.Configuration.ResilienceOptionsExtensions.AnyPolicyScrubsSensitiveData(Portfolio.Resilience.Configuration.ResilienceOptions)
    summary: Returns true when the default policy or any named policy has set to true.
  T:Portfolio.Resilience.Configuration.RetryOptions
    summary: Retry tuning for a policy. Backoff formula: delay(n) = min(BaseDelayMs * 2^(n-1), MaxDelayMs) + jitter.
  P:Portfolio.Resilience.Configuration.RetryOptions.MaxAttempts
    summary: Number of retry attempts after the initial call. 0 disables retry.
  P:Portfolio.Resilience.Configuration.RetryOptions.BaseDelayMs
    summary: Base delay in milliseconds.
  P:Portfolio.Resilience.Configuration.RetryOptions.MaxDelayMs
    summary: Maximum delay cap in milliseconds.
  P:Portfolio.Resilience.Configuration.RetryOptions.JitterRatio
    summary: Jitter ratio applied to the base delay (0.0 to 1.0).
  P:Portfolio.Resilience.Configuration.RetryOptions.RetryOnPermanent
    summary: Also retry on the first attempt when the operation is classified permanent? Default: no.
  T:Portfolio.Resilience.Configuration.StandardPolicy
    summary: The built-in "standard" policy used by AddStandardResilienceHandler(). Provides safe defaults for retry, circuit breaking, and timeout.
  F:Portfolio.Resilience.Configuration.StandardPolicy.Name
    summary: The reserved policy name used by the standard handler.
  M:Portfolio.Resilience.Configuration.StandardPolicy.Create
    summary: Creates the standard policy definition with default values. Callers may mutate the returned instance before registering it.
  T:Portfolio.Resilience.Configuration.TimeoutOptions
    summary: Timeout tuning for a policy. A value of 0 disables the timeout.
  T:Portfolio.Resilience.Correlation.AsyncLocalCorrelationAccessor
    summary: Default implementation. Delegates to the ambient so injected consumers and static callers observe the same value. This is a thin adapter — it holds no state of its own. All correlation state lives in 's AsyncLocal.
  P:Portfolio.Resilience.Correlation.AsyncLocalCorrelationAccessor.Current
  M:Portfolio.Resilience.Correlation.AsyncLocalCorrelationAccessor.Push(System.String)
  T:Portfolio.Resilience.Correlation.CorrelationContext
    summary: Holds the correlation ID for the current asynchronous flow. Uses so the value flows correctly through await boundaries without being shared across unrelated concurrent operations. Reading or writing from different async branches after an await that was started before another branch will see the value that existed at the point of the branch — exactly the semantic we want for request-scoped correlation. This class is static and not intended to be injected. Use in DI-based code — the default implementation delegates to this class.
  P:Portfolio.Resilience.Correlation.CorrelationContext.CurrentId
    summary: The correlation ID for the current async flow, or null if none has been set.
  M:Portfolio.Resilience.Correlation.CorrelationContext.Push(System.String)
    summary: Sets the correlation ID for the current async flow. Returns a disposable that restores the previous value on dispose — use in using blocks.
  M:Portfolio.Resilience.Correlation.CorrelationContext.NewId
    summary: Generates a new correlation ID (GUID v4, lowercased hex without dashes) suitable for use in headers, logs, and traces.
  T:Portfolio.Resilience.Correlation.IdempotencyContext
    summary: Holds the idempotency key for the current asynchronous flow. Uses so the value flows correctly through await boundaries without being shared across unrelated concurrent operations. Retries, hedged attempts, and any operation invoked inside the pipeline see the same key. This class is static and not intended to be injected. The executor sets it; the HTTP handler and any user code read it.
  P:Portfolio.Resilience.Correlation.IdempotencyContext.CurrentKey
    summary: The idempotency key for the current async flow, or null if none has been set.
  M:Portfolio.Resilience.Correlation.IdempotencyContext.Push(System.String)
    summary: Sets the idempotency key for the current async flow. Returns a disposable that restores the previous value on dispose - use in using blocks.
  M:Portfolio.Resilience.Correlation.IdempotencyContext.GenerateFromCorrelation
    summary: Generates a new idempotency key derived from the ambient correlation ID when one is present, or a fresh GUID otherwise. Suitable for call sites that do not supply an explicit key.
  T:Portfolio.Resilience.Correlation.TimeBudgetContext
    summary: Holds the total wall-clock deadline for the current pipeline call. Unlike per-attempt timeouts, the time budget spans the entire operation - every retry attempt, every hedge, and the initial call share one ceiling. Layers consult to decide whether they can start another attempt, wait for a delay, or run a hedge. Uses so the value flows through await boundaries and is isolated between concurrent calls. This class is static and not intended to be injected. The executor sets it; the policy builders read it.
  P:Portfolio.Resilience.Correlation.TimeBudgetContext.RemainingMs
    summary: The remaining wall-clock budget in milliseconds, or null if no budget scope is active. Can be zero or negative when the budget has already been exhausted.
  P:Portfolio.Resilience.Correlation.TimeBudgetContext.IsExhausted
    summary: True when a budget scope is active and the remaining time is at or below zero. False when no scope is active (budget is unbounded).
  M:Portfolio.Resilience.Correlation.TimeBudgetContext.RemainingOrMax
    summary: Returns the remaining budget when a scope is active, or when no scope is active. Convenience for layers that need a numeric ceiling without null checks.
  M:Portfolio.Resilience.Correlation.TimeBudgetContext.Push(System.Int32)
    summary: Sets a total wall-clock budget for the current async flow. The budget is converted to an absolute deadline at push time. Returns a disposable that restores the previous deadline on dispose - use in using blocks.
  T:Portfolio.Resilience.Errors.ErrorClassifier
    summary: Classifies an exception into a so that retry and circuit-breaker policies can decide how to react.
  M:Portfolio.Resilience.Errors.ErrorClassifier.Classify(System.Exception)
    summary: Classifies into an error category.
  T:Portfolio.Resilience.Errors.ResilienceErrorCategory
    summary: Classification of a failed resilience-wrapped operation. Shared across all language implementations per SPEC.md.
  F:Portfolio.Resilience.Errors.ResilienceErrorCategory.Unknown
    summary: Not yet classified.
  F:Portfolio.Resilience.Errors.ResilienceErrorCategory.Transient
    summary: Transient failure — retry may succeed (network blip, 5xx, DB failover).
  F:Portfolio.Resilience.Errors.ResilienceErrorCategory.Permanent
    summary: Permanent failure — retry will not help (4xx, validation, not-found).
  F:Portfolio.Resilience.Errors.ResilienceErrorCategory.CircuitOpen
    summary: Circuit is open. The operation was rejected before execution.
  F:Portfolio.Resilience.Errors.ResilienceErrorCategory.Timeout
    summary: Operation exceeded its timeout ceiling.
  F:Portfolio.Resilience.Errors.ResilienceErrorCategory.FallbackUsed
    summary: Primary failed, but a fallback produced a result. Reported at informational level.
  T:Portfolio.Resilience.Errors.ResilienceException
    summary: Thrown when a resilience-wrapped operation fails permanently (all retries exhausted, or circuit open, and no fallback provided).
  T:Portfolio.Resilience.Events.ResilienceEvent
    summary: A single structured event emitted by the resilience pipeline. Sinks receive instances of this and render them (JSON, OTel, Console, etc.). Field names are part of the cross-language contract in SPEC.md.
  P:Portfolio.Resilience.Events.ResilienceEvent.EventType
    summary: The kind of pipeline decision this event represents. See for the full set of values.
  P:Portfolio.Resilience.Events.ResilienceEvent.PolicyName
    summary: The name of the policy under which the operation ran. Matches the name passed to ExecuteAsync and the name registered with AddPolicy. Used to correlate events with a specific call site.
  P:Portfolio.Resilience.Events.ResilienceEvent.CorrelationId
    summary: The ambient correlation ID at the moment the event was emitted, or null if no correlation scope was active. Populated automatically by the executor from CorrelationContext.CurrentId. One correlation ID per logical request lets you reconstruct a full timeline across services.
  P:Portfolio.Resilience.Events.ResilienceEvent.TimestampUtc
    summary: The UTC timestamp when the event was created. Defaults to at construction time. Use this for chronological ordering when event delivery order is not guaranteed.
  P:Portfolio.Resilience.Events.ResilienceEvent.Attempt
    summary: The attempt number this event refers to, when applicable. For retry, hedge, and call-completion events, this is the 1-based attempt index. Null for events that do not relate to a specific attempt (for example CallStarted or CircuitOpened).
  P:Portfolio.Resilience.Events.ResilienceEvent.DurationMs
    summary: The wall-clock duration of the attempt or operation this event refers to, in milliseconds. Populated on CallSucceeded, CallFailed, and hedge-completion events. Null otherwise.
  P:Portfolio.Resilience.Events.ResilienceEvent.ErrorCategory
    summary: The resilience error category for failure-related events. Populated on CallFailed and other failure events. See for the possible values. Null on success events.
  P:Portfolio.Resilience.Events.ResilienceEvent.ErrorMessage
    summary: The human-readable error message for failure-related events. Already scrubbed by the configured IEventScrubber when LoggingOptions.ScrubSensitiveData is enabled. Null on success events.
  P:Portfolio.Resilience.Events.ResilienceEvent.ErrorType
    summary: The fully qualified type name of the exception that triggered the failure. Null on success events. Useful for grouping failures by exception type without parsing the error message.
  P:Portfolio.Resilience.Events.ResilienceEvent.Metadata
    summary: Additional structured fields specific to the event type. Keys and values are part of the cross-language contract in SPEC.md - for example delay_ms on retry events, or strategy on rate-limit rejections. Never null; an empty dictionary is used when no metadata is present. Values are scrubbed by the configured IEventScrubber when Logging.ScrubSensitiveData is enabled.
  T:Portfolio.Resilience.Events.ResilienceEventType
    summary: Canonical event types emitted by the resilience pipeline. Field names and semantics are defined in SPEC.md and shared by every language implementation.
  F:Portfolio.Resilience.Events.ResilienceEventType.CallStarted
    summary: An operation is about to be attempted.
  F:Portfolio.Resilience.Events.ResilienceEventType.RetryAttempted
    summary: A retry is about to run after a delay.
  F:Portfolio.Resilience.Events.ResilienceEventType.CallSucceeded
    summary: The operation returned successfully.
  F:Portfolio.Resilience.Events.ResilienceEventType.CallFailed
    summary: The operation failed (all retries exhausted, or non-retryable).
  F:Portfolio.Resilience.Events.ResilienceEventType.CircuitOpened
    summary: Circuit transitioned Closed -> Open.
  F:Portfolio.Resilience.Events.ResilienceEventType.CircuitClosed
    summary: Circuit transitioned HalfOpen -> Closed.
  F:Portfolio.Resilience.Events.ResilienceEventType.CircuitHalfOpened
    summary: Circuit transitioned Open -> HalfOpen.
  F:Portfolio.Resilience.Events.ResilienceEventType.FallbackUsed
    summary: The caller-provided fallback produced a value.
  F:Portfolio.Resilience.Events.ResilienceEventType.TimeoutBreached
    summary: The timeout ceiling fired.
  F:Portfolio.Resilience.Events.ResilienceEventType.RateLimited
    summary: A rate limiter rejected a call (no permit, or queue full/timeout).
  F:Portfolio.Resilience.Events.ResilienceEventType.BulkheadRejected
    summary: A bulkhead rejected a call (no concurrency slot, or queue full/timeout).
  F:Portfolio.Resilience.Events.ResilienceEventType.HedgeWon
    summary: A hedged attempt succeeded first in the race.
  F:Portfolio.Resilience.Events.ResilienceEventType.HedgeLost
    summary: A hedged attempt completed after the winner; its result was discarded.
  F:Portfolio.Resilience.Events.ResilienceEventType.HedgeCancelled
    summary: A hedged attempt was cancelled when the winner completed.
  T:Portfolio.Resilience.Extensions.ConfigurationExtensions
    summary: Loads resilience configuration from . Supports both JSON (appsettings.json) and environment-variable configuration.
  M:Portfolio.Resilience.Extensions.ConfigurationExtensions.LoadFromConfiguration(Portfolio.Resilience.Configuration.ResilienceBuilder,Microsoft.Extensions.Configuration.IConfiguration,System.String)
    summary: Loads policies and the default policy into the builder from configuration. Existing policies in the builder are preserved; configuration entries override on collision.
  T:Portfolio.Resilience.Extensions.ServiceCollectionExtensions
    summary: Registers the resilience library with the DI container. Call once during startup: builder.Services.AddPortfolioResilience(r => r .AddLogSink(new ConsoleLogSink()) .AddPolicy("auth-service", p => p.Timeout.TimeoutMs = 5000));
  M:Portfolio.Resilience.Extensions.ServiceCollectionExtensions.AddPortfolioResilience(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{Portfolio.Resilience.Configuration.ResilienceBuilder})
    summary: Registers all resilience services with the DI container.
  T:Portfolio.Resilience.HttpClient.HttpClientBuilderExtensions
    summary: Extends with the resilient handler. Attach the resilience pipeline to a named or typed HttpClient with one line: builder.Services .AddHttpClient("auth-service", c => c.BaseAddress = new Uri(url)) .AddResilientHandler("auth-service");
  M:Portfolio.Resilience.HttpClient.HttpClientBuilderExtensions.AddResilientHandler(Microsoft.Extensions.DependencyInjection.IHttpClientBuilder,System.String)
    summary: Adds a to the HttpClient's handler chain, routing every request through the resilience pipeline for using default handler options.
  M:Portfolio.Resilience.HttpClient.HttpClientBuilderExtensions.AddResilientHandler(Microsoft.Extensions.DependencyInjection.IHttpClientBuilder,System.String,System.Action{Portfolio.Resilience.Configuration.HttpClientOptions})
    summary: Adds a with configurable options.
  M:Portfolio.Resilience.HttpClient.HttpClientBuilderExtensions.AddStandardResilienceHandler(Microsoft.Extensions.DependencyInjection.IHttpClientBuilder,System.Action{Portfolio.Resilience.Configuration.PolicyDefinition})
    summary: Adds a that routes every request through the built-in standard policy. If no policy named standard is registered, one is created with safe defaults (retry + circuit + timeout).
  T:Portfolio.Resilience.HttpClient.HttpRequestSnapshot
    summary: Captures the immutable parts of an so that multiple retry attempts can each build a fresh request with the same method, headers, and body. Necessary because is single-use — its content stream is consumed on first send.
  M:Portfolio.Resilience.HttpClient.HttpRequestSnapshot.CaptureAsync(System.Net.Http.HttpRequestMessage,System.Threading.CancellationToken)
    summary: Captures the request's method, headers, and body.
  M:Portfolio.Resilience.HttpClient.HttpRequestSnapshot.BuildRequest(System.Uri)
    summary: Builds a fresh request with the captured method, headers, and body.
  T:Portfolio.Resilience.HttpClient.ResilientHttpMessageHandler
    summary: Sends HTTP requests through the resilience pipeline and adds the ambient idempotency key as a header on every attempt (primary and each retry). Non-success HTTP status codes (5xx, 408, 425, 429) are treated as failures and participate in retry and circuit accounting.
  M:Portfolio.Resilience.HttpClient.ResilientHttpMessageHandler.#ctor(Portfolio.Resilience.Abstractions.IResilienceExecutor,System.String)
    summary: Creates a handler with default options (Idempotency-Key header).
  M:Portfolio.Resilience.HttpClient.ResilientHttpMessageHandler.#ctor(Portfolio.Resilience.Abstractions.IResilienceExecutor,System.String,Portfolio.Resilience.Configuration.HttpClientOptions)
    summary: Creates a handler with explicit options.
  P:Portfolio.Resilience.HttpClient.ResilientHttpMessageHandler.PolicyName
    summary: The policy name used for every request sent through this handler.
  M:Portfolio.Resilience.HttpClient.ResilientHttpMessageHandler.SendAsync(System.Net.Http.HttpRequestMessage,System.Threading.CancellationToken)
  T:Portfolio.Resilience.Implementation.CircuitBreakerMonitor
    summary: Merges snapshots from zero or more sources. Useful when a service owns several circuit builders (one per subsystem) and wants a single aggregated view for health reporting.
  P:Portfolio.Resilience.Implementation.CircuitBreakerMonitor.SourceCount
    summary: Number of underlying monitors being aggregated.
  M:Portfolio.Resilience.Implementation.CircuitBreakerMonitor.Snapshot
  M:Portfolio.Resilience.Implementation.CircuitBreakerMonitor.Get(System.String)
  T:Portfolio.Resilience.Implementation.LatencyTracker
    summary: Exposes read-only latency snapshots. Delegates to for the actual windowed statistics.
  M:Portfolio.Resilience.Implementation.LatencyTracker.Snapshot
  M:Portfolio.Resilience.Implementation.LatencyTracker.Get(System.String)
  T:Portfolio.Resilience.Implementation.ResilienceEventEmitter
    summary: Centralizes construction of objects. Attaches the current correlation ID automatically, so every event emitted anywhere in the pipeline is traceable back to its originating request.
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.Emit(Portfolio.Resilience.Events.ResilienceEvent)
    summary: Emits a fully-formed event through the sink.
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitCallStarted(System.String)
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitRetryAttempted(System.String,System.Int32,System.Exception,System.Nullable{System.Double})
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitCallSucceeded(System.String,System.Double,System.Int32)
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitCallFailed(System.String,System.Exception,System.Int32,System.TimeSpan)
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitCircuitOpened(System.String,System.Int32,System.DateTime)
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitCircuitClosed(System.String)
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitCircuitHalfOpened(System.String)
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitFallbackUsed(System.String,System.String)
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitTimeoutBreached(System.String,System.Int32,System.Double)
    summary: Emits .
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitRateLimited(System.String,Portfolio.Resilience.Configuration.RateLimitStrategy,System.Int32,System.Nullable{System.Int32},System.Int32,System.Int32)
    summary: Emits when a rate limiter rejects a call (no permit available, or queue full/timeout).
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitBulkheadRejected(System.String,System.Int32,System.Int32,System.Int32,System.String)
    summary: Emits when a bulkhead rejects a call (no concurrency slot, queue full, or queue timeout).
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitHedgeWon(System.String,System.Int32,System.Double)
    summary: Emits when a hedged attempt succeeds first in the race.
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitHedgeLost(System.String,System.Int32,System.Double)
    summary: Emits when a hedged attempt completed after the winner; its result was discarded.
  M:Portfolio.Resilience.Implementation.ResilienceEventEmitter.EmitHedgeCancelled(System.String,System.Int32)
    summary: Emits when a hedged attempt was cancelled because another attempt won the race.
  T:Portfolio.Resilience.Implementation.ResilienceExecutor
    summary: Runs operations through the full resilience pipeline with structured logging, latency metrics, idempotency-key propagation, and time-budget enforcement.
  M:Portfolio.Resilience.Implementation.ResilienceExecutor.ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},System.String,System.Nullable{System.Int32},System.Threading.CancellationToken)
  M:Portfolio.Resilience.Implementation.ResilienceExecutor.ExecuteAsync(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task},System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task},System.String,System.Nullable{System.Int32},System.Threading.CancellationToken)
  T:Portfolio.Resilience.Implementation.ResiliencePolicyRegistry
    summary: Looks up the effective for a name. Unknown names resolve to with the Name overridden to the requested name.
  M:Portfolio.Resilience.Implementation.ResiliencePolicyRegistry.#ctor(Portfolio.Resilience.Configuration.ResilienceOptions,System.Action{System.String})
    summary: Creates a registry over the given options.
  M:Portfolio.Resilience.Implementation.ResiliencePolicyRegistry.Resolve(System.String)
    summary: Resolves the policy for . Returns a clone so callers cannot mutate shared state.
  P:Portfolio.Resilience.Implementation.ResiliencePolicyRegistry.KnownPolicies
    summary: Names of all explicitly-registered policies.
  T:Portfolio.Resilience.Middleware.ResilienceExceptionMiddlewareBase
    summary: Middleware that intercepts thrown from downstream handlers. Services inherit this class and implement to render an error response in their own shape.
  M:Portfolio.Resilience.Middleware.ResilienceExceptionMiddlewareBase.InvokeAsync(Microsoft.AspNetCore.Http.HttpContext)
    summary: Invoked by the ASP.NET Core pipeline. Catches and delegates to . Other exceptions propagate to the next handler in the pipeline.
  M:Portfolio.Resilience.Middleware.ResilienceExceptionMiddlewareBase.RenderErrorAsync(Microsoft.AspNetCore.Http.HttpContext,Portfolio.Resilience.Errors.ResilienceException)
    summary: Renders the error response for the given . Each service decides the status code, body shape, and content type. The X-Correlation-Id response header is set by the base class before this method is called.
  T:Portfolio.Resilience.Policies.BulkheadPolicyBuilder
    summary: Runs an async operation under a bulkhead. A bulkhead caps the number of operations that may run concurrently against a resource and bounds the number of callers waiting for a slot.
  M:Portfolio.Resilience.Policies.BulkheadPolicyBuilder.#ctor(Portfolio.Resilience.Implementation.ResilienceEventEmitter)
    summary: Creates a bulkhead builder.
  M:Portfolio.Resilience.Policies.BulkheadPolicyBuilder.ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.BulkheadOptions,System.Threading.CancellationToken)
    summary: Executes under the bulkhead for .
  M:Portfolio.Resilience.Policies.BulkheadPolicyBuilder.Portfolio#Resilience#Abstractions#IResiliencePolicy#ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
  T:Portfolio.Resilience.Policies.BulkheadPolicyBuilder.BulkheadState
    summary: Per-policy bulkhead state: a semaphore sized to the concurrency cap, plus a counter of active waiters.
  T:Portfolio.Resilience.Policies.CircuitPolicyBuilder
    summary: A per-policy circuit breaker. Thread-safe. Uses an injectable clock so tests can advance time without sleeping.
  M:Portfolio.Resilience.Policies.CircuitPolicyBuilder.ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.CircuitOptions,System.Threading.CancellationToken)
    summary: Executes under the circuit for . Throws with category without invoking the operation when the circuit is Open.
  M:Portfolio.Resilience.Policies.CircuitPolicyBuilder.Portfolio#Resilience#Abstractions#IResiliencePolicy#ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
  M:Portfolio.Resilience.Policies.CircuitPolicyBuilder.Circuit.TryEnter(Portfolio.Resilience.Configuration.CircuitOptions,System.DateTime)
    summary: Returns true if the caller may proceed. Performs time-based transitions (Open -> HalfOpen) as a side effect.
  T:Portfolio.Resilience.Policies.CompositePolicyBuilder
    summary: Runs an operation through the default resilience pipeline: Caller -> RateLimiter -> Bulkhead -> Hedging -> Retry -> Circuit -> Timeout -> Operation
  M:Portfolio.Resilience.Policies.CompositePolicyBuilder.#ctor(Portfolio.Resilience.Policies.RetryPolicyBuilder,Portfolio.Resilience.Policies.CircuitPolicyBuilder,Portfolio.Resilience.Policies.TimeoutPolicyBuilder,Portfolio.Resilience.Policies.RateLimiterPolicyBuilder,Portfolio.Resilience.Policies.BulkheadPolicyBuilder,Portfolio.Resilience.Policies.HedgingPolicyBuilder)
    summary: Creates a composite pipeline.
  P:Portfolio.Resilience.Policies.CompositePolicyBuilder.Circuit
    summary: Exposes the underlying circuit builder for health snapshots.
  M:Portfolio.Resilience.Policies.CompositePolicyBuilder.ExecuteAsync``1(System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
    summary: Executes through the default pipeline using the provided .
  T:Portfolio.Resilience.Policies.HedgingPolicyBuilder
    summary: Runs parallel hedged attempts of the same operation with a stagger delay between them. The first attempt to succeed wins the race; the others are cancelled (or allowed to complete, depending on ).
  T:Portfolio.Resilience.Policies.HedgingPolicyBuilder.DelayStrategy
    summary: Delay function. Defaults to . Overridable for tests so they do not actually sleep.
  M:Portfolio.Resilience.Policies.HedgingPolicyBuilder.#ctor(Portfolio.Resilience.Implementation.ResilienceEventEmitter,Portfolio.Resilience.Policies.HedgingPolicyBuilder.DelayStrategy)
    summary: Creates a hedging builder.
  M:Portfolio.Resilience.Policies.HedgingPolicyBuilder.ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.HedgingOptions,System.Threading.CancellationToken)
    summary: Executes with hedging per .
  M:Portfolio.Resilience.Policies.HedgingPolicyBuilder.Portfolio#Resilience#Abstractions#IResiliencePolicy#ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
  M:Portfolio.Resilience.Policies.HedgingPolicyBuilder.WaitForWinnerOrDelayAsync``1(System.Threading.Tasks.Task{``0}[],System.Int32,System.Int32,System.Threading.CancellationToken)
    summary: Waits for either (a) any currently-invoked attempt to succeed, or (b) the stagger delay to elapse. Returns the winner on success, or null if the delay elapsed without a winner.
  M:Portfolio.Resilience.Policies.HedgingPolicyBuilder.WaitForFirstSuccessOrAllFailAsync``1(System.Threading.Tasks.Task{``0}[],System.Threading.CancellationToken)
    summary: Waits for the first attempt among the given array to succeed. If all fail (or are cancelled), returns the failure list with a -1 winner index.
  M:Portfolio.Resilience.Policies.HedgingPolicyBuilder.CalculateDelayMs(System.Int32,Portfolio.Resilience.Configuration.HedgingOptions)
    summary: Delay before firing attempt (0-based). Attempt 0 = 0ms. Attempt 1 = DelayMs. Attempt 2 = DelayMs * 2 (if ExponentialBackoff) or DelayMs.
  M:Portfolio.Resilience.Policies.HedgingPolicyBuilder.BuildAggregateException(System.String,System.Exception[])
    summary: Builds the exception thrown when all attempts fail. Uses the first attempt's exception as the outer exception, preserving its type for catch clauses. Other attempts' failures are attached to .
  T:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder
    summary: Runs an async operation under a rate limiter. Four strategies are supported, each interpreting and differently. See docs/rate-limiter.md for the strategy-to-field matrix.
  T:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.DelayStrategy
    summary: Delay function. Defaults to . Overridable for tests so they do not actually sleep.
  M:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.#ctor(Portfolio.Resilience.Implementation.ResilienceEventEmitter,System.Func{System.DateTime},Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.DelayStrategy)
    summary: Creates a rate limiter builder.
  M:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.RateLimiterOptions,System.Threading.CancellationToken)
    summary: Executes under the rate limiter for .
  M:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.Portfolio#Resilience#Abstractions#IResiliencePolicy#ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
  T:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.AcquireResult
    summary: The result of an attempt to acquire a rate-limit permit.
  M:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.AcquireResult.#ctor(System.Boolean,System.Int32,System.String)
    summary: The result of an attempt to acquire a rate-limit permit.
  P:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.AcquireResult.Acquired
    summary: True if the call is permitted to proceed.
  P:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.AcquireResult.QueueDepth
    summary: The number of calls waiting at the moment of decision.
  P:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.AcquireResult.RejectionReason
    summary: One of "rejected_immediately", "queue_full", "queue_timeout", or null when acquired.
  M:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.AcquireResult.Accept
    summary: Permit acquired; caller may proceed.
  M:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.AcquireResult.Reject(System.Int32,System.String)
    summary: Call rejected; caller must not proceed.
  T:Portfolio.Resilience.Policies.RateLimiterPolicyBuilder.LimiterState
    summary: Per-policy rate limiter state. All four strategies share this container; only the fields relevant to the configured strategy are used. One lock () protects every strategy's mutations.
  T:Portfolio.Resilience.Policies.ResiliencePipeline
    summary: An ordered sequence of layers, executed outermost-first. Each layer wraps the next, and the innermost layer invokes the caller's operation.
  M:Portfolio.Resilience.Policies.ResiliencePipeline.#ctor(Portfolio.Resilience.Abstractions.IResiliencePolicy[])
    summary: Creates a pipeline from the given ordered layers. The first layer is outermost.
  M:Portfolio.Resilience.Policies.ResiliencePipeline.Wrap(Portfolio.Resilience.Abstractions.IResiliencePolicy[])
    summary: Creates a pipeline from the given ordered layers. Alias for the constructor, matching the fluent naming convention used by other resilience libraries.
  M:Portfolio.Resilience.Policies.ResiliencePipeline.WithPaymentSafeDefaults
    summary: Creates a pipeline with the payment-safe layer order: RateLimiter -> Bulkhead -> Circuit -> Hedging -> Retry -> Timeout -> Operation
  M:Portfolio.Resilience.Policies.ResiliencePipeline.WithPaymentSafeDefaults(Portfolio.Resilience.Policies.RateLimiterPolicyBuilder,Portfolio.Resilience.Policies.BulkheadPolicyBuilder,Portfolio.Resilience.Policies.CircuitPolicyBuilder,Portfolio.Resilience.Policies.HedgingPolicyBuilder,Portfolio.Resilience.Policies.RetryPolicyBuilder,Portfolio.Resilience.Policies.TimeoutPolicyBuilder)
    summary: Creates a pipeline with the payment-safe layer order, using the supplied layer instances. Any null argument is replaced with a fresh instance, so callers may supply only the layers they want to customize.
  P:Portfolio.Resilience.Policies.ResiliencePipeline.Layers
    summary: The ordered layers, outermost first.
  M:Portfolio.Resilience.Policies.ResiliencePipeline.ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
    summary: Executes through every layer, outermost first.
  T:Portfolio.Resilience.Policies.ResiliencePipelineBuilder
    summary: Fluent builder for a . Layers are added in order; the first added is outermost.
  M:Portfolio.Resilience.Policies.ResiliencePipelineBuilder.WithName(System.String)
    summary: Sets a human-readable name for the pipeline. Used for diagnostics and error messages. Optional.
  M:Portfolio.Resilience.Policies.ResiliencePipelineBuilder.Add(Portfolio.Resilience.Abstractions.IResiliencePolicy)
    summary: Appends a policy layer to the pipeline. Layers are applied outermost-first in the order they are added.
  M:Portfolio.Resilience.Policies.ResiliencePipelineBuilder.AddIf(System.Boolean,Portfolio.Resilience.Abstractions.IResiliencePolicy)
    summary: Appends a policy layer only when is true. Useful for configuration-driven pipelines that vary by environment.
  P:Portfolio.Resilience.Policies.ResiliencePipelineBuilder.Count
    summary: The current number of layers in the builder.
  P:Portfolio.Resilience.Policies.ResiliencePipelineBuilder.Name
    summary: The name set via , or null if not set.
  M:Portfolio.Resilience.Policies.ResiliencePipelineBuilder.Build
    summary: Builds an immutable from the configured layers.
  T:Portfolio.Resilience.Policies.RetryPolicyBuilder
    summary: Runs an async operation with retry and exponential backoff. Backoff formula: delay(n) = min(BaseDelayMs * 2^(n-1), MaxDelayMs) + jitter where n is the retry attempt number (1-based) and jitter = rand(0, JitterRatio * BaseDelayMs). Only exceptions classified as are retried. Permanent errors rethrow immediately. This prevents retrying validation failures and other terminal conditions.
  T:Portfolio.Resilience.Policies.RetryPolicyBuilder.DelayStrategy
    summary: Delay function. Defaults to . Overridable for tests so they do not actually sleep.
  M:Portfolio.Resilience.Policies.RetryPolicyBuilder.ExecuteAsync``1(System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.RetryOptions,System.Threading.CancellationToken)
    summary: Executes with retry per .
  M:Portfolio.Resilience.Policies.RetryPolicyBuilder.Portfolio#Resilience#Abstractions#IResiliencePolicy#ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
  M:Portfolio.Resilience.Policies.RetryPolicyBuilder.CalculateDelay(System.Int32,Portfolio.Resilience.Configuration.RetryOptions)
    summary: Computes the delay before retry (1-based). Formula: min(base * 2^(attempt-1), max) + rand(0, jitter_ratio * base).
  T:Portfolio.Resilience.Policies.TimeoutPolicyBuilder
    summary: Runs an async operation with a timeout ceiling. If the operation does not complete within the ceiling, its cancellation token is signaled and a with category is thrown.
  M:Portfolio.Resilience.Policies.TimeoutPolicyBuilder.ExecuteAsync``1(System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.TimeoutOptions,System.String,System.Threading.CancellationToken)
    summary: Executes with the timeout configured in .
  M:Portfolio.Resilience.Policies.TimeoutPolicyBuilder.Portfolio#Resilience#Abstractions#IResiliencePolicy#ExecuteAsync``1(System.String,System.Func{System.Threading.CancellationToken,System.Threading.Tasks.Task{``0}},Portfolio.Resilience.Configuration.PolicyDefinition,System.Threading.CancellationToken)
  T:Portfolio.Resilience.Sinks.CompositeLogSink
    summary: Forwards every to a set of child sinks. If a child sink throws, the exception is caught and logged (via the optional ) so the remaining sinks still receive the event.
  M:Portfolio.Resilience.Sinks.CompositeLogSink.#ctor(System.Collections.Generic.IEnumerable{Portfolio.Resilience.Abstractions.ILogSink},Microsoft.Extensions.Logging.ILogger{Portfolio.Resilience.Sinks.CompositeLogSink},Portfolio.Resilience.Abstractions.IEventScrubber)
    summary: Creates a composite sink from the provided children.
  P:Portfolio.Resilience.Sinks.CompositeLogSink.Count
    summary: Number of child sinks this composite forwards to.
  P:Portfolio.Resilience.Sinks.CompositeLogSink.HasScrubber
    summary: True when an is configured.
  M:Portfolio.Resilience.Sinks.CompositeLogSink.Emit(Portfolio.Resilience.Events.ResilienceEvent)
  T:Portfolio.Resilience.Sinks.CompositeMetricSink
    summary: Forwards every metric sample to a set of child sinks. If a child sink throws, the exception is caught and logged (via the optional ) so the remaining sinks still receive the sample.
  M:Portfolio.Resilience.Sinks.CompositeMetricSink.#ctor(System.Collections.Generic.IEnumerable{Portfolio.Resilience.Abstractions.IMetricSink},Microsoft.Extensions.Logging.ILogger{Portfolio.Resilience.Sinks.CompositeMetricSink})
    summary: Creates a composite metric sink from the provided children.
  P:Portfolio.Resilience.Sinks.CompositeMetricSink.Count
    summary: Number of child sinks this composite forwards to.
  M:Portfolio.Resilience.Sinks.CompositeMetricSink.RecordCall(System.String,System.TimeSpan,System.Boolean,System.Int32)
  T:Portfolio.Resilience.Sinks.ConsoleLogSink
    summary: Emits instances to as one compact JSON object per line. Safe for concurrent use.
  M:Portfolio.Resilience.Sinks.ConsoleLogSink.Emit(Portfolio.Resilience.Events.ResilienceEvent)
  T:Portfolio.Resilience.Sinks.DefaultPciScrubber
    summary: Default . Masks three pattern families that commonly appear in decline messages, validation errors, and provider echoes: PAN - primary account number: 13 to 19 consecutive digits, optionally separated by spaces or dashes.CVV/CVC - 3 or 4 digits adjacent to the tokens "cvv" or "cvc".SSN - US Social Security Number in the canonical ddd-dd-dddd format.
  F:Portfolio.Resilience.Sinks.DefaultPciScrubber.Mask
    summary: Replacement token used to redact matched patterns.
  M:Portfolio.Resilience.Sinks.DefaultPciScrubber.Scrub(Portfolio.Resilience.Events.ResilienceEvent)
  T:Portfolio.Resilience.Sinks.FileLogSink
    summary: Appends each to a daily rotating file as one compact JSON object per line (JSON Lines format). The file is rotated at midnight (UTC) and named resilience-YYYY-MM-DD.jsonl. Safe for concurrent use.
  M:Portfolio.Resilience.Sinks.FileLogSink.#ctor(System.String,System.String)
    summary: Creates a file sink that writes to .
  M:Portfolio.Resilience.Sinks.FileLogSink.Emit(Portfolio.Resilience.Events.ResilienceEvent)
  M:Portfolio.Resilience.Sinks.FileLogSink.EnsureWriterForToday
    summary: Ensures the underlying writer points at the file for today's UTC date.
  M:Portfolio.Resilience.Sinks.FileLogSink.Dispose
  T:Portfolio.Resilience.Sinks.InMemoryMetricSink
    summary: Keeps a rolling window of latency samples per policy and computes p50/p95/p99, error rate, and in-flight counts. Thread-safe. Window size is bounded (default 1000 samples). Older samples are discarded as new ones arrive. This is intentionally a fixed-size reservoir, not a time-windowed histogram — cheap and adequate for health endpoints.
  M:Portfolio.Resilience.Sinks.InMemoryMetricSink.RecordCall(System.String,System.TimeSpan,System.Boolean,System.Int32)
  M:Portfolio.Resilience.Sinks.InMemoryMetricSink.Snapshot
    summary: Returns snapshots for every policy that has recorded at least one call.
  M:Portfolio.Resilience.Sinks.InMemoryMetricSink.BeginInFlight(System.String)
    summary: Returns a snapshot for a single policy, or null if none exists.
  M:Portfolio.Resilience.Sinks.InMemoryMetricSink.EndInFlight(System.String)
    summary: Marks a call as no longer in-flight for the given policy.
  T:Portfolio.Resilience.Sinks.NullLogSink
    summary: A sink that intentionally discards every event. Use when a service has not yet configured logging, or in tests where log side-effects are undesirable.
  F:Portfolio.Resilience.Sinks.NullLogSink.Instance
    summary: Singleton instance — no state, safe to share.
  M:Portfolio.Resilience.Sinks.NullLogSink.Emit(Portfolio.Resilience.Events.ResilienceEvent)

SCRIPT COMPLETE: 2026-10-02T19:21:38
PS C:\Windows\system32>