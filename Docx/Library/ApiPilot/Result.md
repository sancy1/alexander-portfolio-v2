=== PACKAGE: apipilot.core v1.0.6 ===
XML: C:\Users\HP\.nuget\packages\apipilot.core\1.0.6\lib\net10.0\apipilot.core.xml
Total members: 204
name: T:ApiPilot.Core.Abstractions.IApiResponse
summary: Marker interface implemented by every ApiPilot response envelope, successful or not. Exposes only the two members common to every response so that middleware and handlers can inspect or forward responses generically.
name: P:ApiPilot.Core.Abstractions.IApiResponse.Success
summary: True for a successful response; false for an error response.
name: P:ApiPilot.Core.Abstractions.IApiResponse.Meta
summary: Non-business metadata attached to every response: the correlation ID, the server timestamp, and an optional dictionary of extra values the application has chosen to expose.
name: T:ApiPilot.Core.Abstractions.IApiResponseBuilder
summary: Contract for building ApiPilot success responses from application-owned data. The builder attaches the standard envelope, response category, optional message, and metadata to the caller-supplied payload. It does not create or calculate business data, and it does not decide HTTP status codes; that is the ASP.NET Core adapter's responsibility.
name: M:ApiPilot.Core.Abstractions.IApiResponseBuilder.NoContent(ApiPilot.Core.Metadata.ResponseMetadata,System.String)
summary: Builds a successful response without a payload. The typical use is a 204 No Content outcome after a successful state change.
name: M:ApiPilot.Core.Abstractions.IApiResponseBuilder.Ok`1(`0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
summary: Builds a successful response carrying a payload. The category defaults to Ok (HTTP 200).
name: M:ApiPilot.Core.Abstractions.IApiResponseBuilder.Created`1(`0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
summary: Builds a successful response representing a newly created resource. The category is Created (HTTP 201).
name: M:ApiPilot.Core.Abstractions.IApiResponseBuilder.Accepted`1(`0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
summary: Builds a successful response representing work accepted for processing. The category is Accepted (HTTP 202).
name: T:ApiPilot.Core.Configuration.ContentNegotiationOptions
summary: Mutable configuration for the ApiPilot content negotiation middleware. The defaults match the content negotiation section of SPEC.md: JSON only, the full wildcard accepted, missing Accept header acceptable, missing Content-Type on body-carrying methods rejected.
name: P:ApiPilot.Core.Configuration.ContentNegotiationOptions.AcceptableResponseMediaTypes
summary: The set of media types the middleware will serve in a response. Defaults to a single entry, application/json. Comparison is case-insensitive.
name: P:ApiPilot.Core.Configuration.ContentNegotiationOptions.AcceptWildcard
summary: Whether the full wildcard _/_ in the Accept header is treated as accepting any media type. Defaults to true, which matches the RFC 7231 convention that a client sending _/_ accepts anything the server can produce.
name: P:ApiPilot.Core.Configuration.ContentNegotiationOptions.AcceptableRequestMediaTypes
summary: The set of media types the middleware will accept in a request Content-Type header on body-carrying methods. Defaults to a single entry, application/json. Comparison is case-insensitive.
name: P:ApiPilot.Core.Configuration.ContentNegotiationOptions.AcceptMissingContentType
summary: Whether a request on a body-carrying method with no Content-Type header is accepted. Defaults to false, which rejects such requests with HTTP 415. Applications that accept requests without a Content-Type set this to true.
name: P:ApiPilot.Core.Configuration.ContentNegotiationOptions.BodyCarryingMethods
summary: The HTTP methods that are considered to carry a body and therefore require a Content-Type header. Defaults to POST, PUT, and PATCH. Comparison is case-insensitive. Applications that want DELETE (or other methods) treated as body-carrying add them here.
name: T:ApiPilot.Core.Errors.ApiError
summary: An immutable error object carrying a machine-readable code, a safe human-readable message, and an optional dictionary of field-level errors for validation failures.
name: P:ApiPilot.Core.Errors.ApiError.Code
summary: The machine-readable error code.
name: P:ApiPilot.Core.Errors.ApiError.Message
summary: A short, safe, human-readable summary of the error. Always non-null and non-empty.
name: P:ApiPilot.Core.Errors.ApiError.Fields
summary: Optional field-level errors, present only for validation failures. Keyed by field name; each value is the array of messages for that field. Null when the error has no fields. This shape matches the wire contract in SPEC.md.
name: M:ApiPilot.Core.Errors.ApiError.Create(ApiPilot.Core.Errors.ApiErrorCode,System.String)
summary: Creates an error without field-level details.
name: M:ApiPilot.Core.Errors.ApiError.Create(ApiPilot.Core.Errors.ApiErrorCode,System.String,System.Collections.Generic.IEnumerable{ApiPilot.Core.Errors.ApiErrorField})
summary: Creates an error, optionally carrying field-level details. The input field values are copied into a read-only dictionary keyed by field name; the value for each key is the array of messages. Duplicate field names are rejected.
name: T:ApiPilot.Core.Errors.ApiErrorCode
summary: An immutable, extensible identifier for an error condition. The string value carried by is the exact value that appears in the error envelope on the wire. Standard ApiPilot codes are exposed as static instances; applications may define additional codes through for domain-specific conditions.
name: P:ApiPilot.Core.Errors.ApiErrorCode.Code
summary: The wire value of the code. Always non-null and non-empty. Uppercase by construction.
name: M:ApiPilot.Core.Errors.ApiErrorCode.From(System.String)
summary: Creates a code from the given string. Null, empty, and whitespace values are rejected. The value is trimmed and uppercased so that "validation_error" and "VALIDATION_ERROR" produce the same code.
name: M:ApiPilot.Core.Errors.ApiErrorCode.ToString
summary: Returns the wire value of the code.
name: P:ApiPilot.Core.Errors.ApiErrorCode.ValidationError
summary: Validation failure. HTTP 400 or 422 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.AuthenticationRequired
summary: Authentication is required but missing. HTTP 401 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.Forbidden
summary: Authorization failure. HTTP 403 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.CsrfHeaderMissing
summary: Missing CSRF header. HTTP 403 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.CsrfTokenInvalid
summary: Invalid CSRF token. HTTP 403 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.CsrfTokenExpired
summary: Expired CSRF token. HTTP 403 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.CsrfOriginRejected
summary: Origin rejected by policy. HTTP 403 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.ResourceNotFound
summary: Resource not found. HTTP 404 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.Conflict
summary: Conflict with current resource state. HTTP 409 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.RateLimited
summary: Rate limit exceeded. HTTP 429 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.InternalError
summary: Unknown server-side failure. HTTP 500 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.ConfigurationError
summary: Startup configuration error. Not a response code; fails closed at boot.
name: P:ApiPilot.Core.Errors.ApiErrorCode.NotAcceptable
summary: The Accept header did not include any acceptable media type. HTTP 406 on the wire.
name: P:ApiPilot.Core.Errors.ApiErrorCode.UnsupportedMediaType
summary: The request Content-Type on a body-carrying method was not acceptable. HTTP 415 on the wire.
name: T:ApiPilot.Core.Errors.ApiErrorCodeJsonConverter
summary: Reads and writes as a plain JSON string. Without this converter the code would serialize as a nested object with a Code property, which does not match the ApiPilot wire contract in SPEC.md.
name: M:ApiPilot.Core.Errors.ApiErrorCodeJsonConverter.Read(System.Text.Json.Utf8JsonReader@,System.Type,System.Text.Json.JsonSerializerOptions)
name: M:ApiPilot.Core.Errors.ApiErrorCodeJsonConverter.Write(System.Text.Json.Utf8JsonWriter,ApiPilot.Core.Errors.ApiErrorCode,System.Text.Json.JsonSerializerOptions)
name: T:ApiPilot.Core.Errors.ApiErrorField
summary: An immutable pairing of a field name and the array of validation messages associated with that field. Used inside the fields dictionary of a validation error envelope.
name: P:ApiPilot.Core.Errors.ApiErrorField.Field
summary: The field name as it appears on the wire, for example "email" or "orders[0].email". Always non-null and non-empty.
name: P:ApiPilot.Core.Errors.ApiErrorField.Messages
summary: The validation messages for this field. Always non-null and contains at least one message. The collection is an immutable snapshot taken at construction.
name: M:ApiPilot.Core.Errors.ApiErrorField.Create(System.String,System.Collections.Generic.IEnumerable{System.String})
summary: Creates a field error from a field name and a collection of messages. The messages are copied into an immutable array. Null or empty arguments are rejected.
name: M:ApiPilot.Core.Errors.ApiErrorField.WithMessage(System.String,System.String)
summary: Creates a field error carrying a single message.
name: T:ApiPilot.Core.Errors.ApiErrorFieldsConverter
summary: Serializes and deserializes the dictionary with keys written and read verbatim, so the field key casing chosen by the application is not altered by the serializer DictionaryKeyPolicy.
name: M:ApiPilot.Core.Errors.ApiErrorFieldsConverter.Read(System.Text.Json.Utf8JsonReader@,System.Type,System.Text.Json.JsonSerializerOptions)
name: M:ApiPilot.Core.Errors.ApiErrorFieldsConverter.Write(System.Text.Json.Utf8JsonWriter,System.Collections.Generic.IReadOnlyDictionary{System.String,System.Collections.Generic.IReadOnlyList{System.String}},System.Text.Json.JsonSerializerOptions)
name: T:ApiPilot.Core.Errors.ErrorResponse
summary: The ApiPilot error response envelope. Success is always false. The Error property carries a stable, machine-readable code and a safe human-readable message. Optional field-level errors are carried inside the Error object. Meta always carries correlation and timestamp.
name: P:ApiPilot.Core.Errors.ErrorResponse.Success
summary: Always false. Error responses are the failure side of the envelope.
name: P:ApiPilot.Core.Errors.ErrorResponse.Error
summary: The error object: code, safe message, and optional field errors.
name: P:ApiPilot.Core.Errors.ErrorResponse.Meta
summary: Non-business metadata attached to every response: the correlation ID, the server timestamp, and optional extras.
name: M:ApiPilot.Core.Errors.ErrorResponse.#ctor(ApiPilot.Core.Errors.ApiError,ApiPilot.Core.Metadata.ResponseMetadata)
summary: Creates an error response envelope.
name: T:ApiPilot.Core.Errors.IApiErrorMapper
summary: Contract for mapping known exceptions to values. Implementations decide which exception types correspond to which codes and messages. Unrecognized exceptions return false; the caller is then responsible for producing a generic internal error and logging the exception safely.
name: M:ApiPilot.Core.Errors.IApiErrorMapper.TryMap(System.Exception,ApiPilot.Core.Errors.ApiError@)
summary: Attempts to map an exception to an .
name: T:ApiPilot.Core.Metadata.CorrelationIdValidator
summary: Validates incoming correlation identifiers against a configured regular expression pattern. The regex is compiled once at construction so that validation is cheap per call. A null or non-matching value is rejected.
name: M:ApiPilot.Core.Metadata.CorrelationIdValidator.#ctor(System.String)
summary: Creates a validator from a regular expression pattern. The pattern is compiled once. Invalid patterns throw from the regex compiler.
name: M:ApiPilot.Core.Metadata.CorrelationIdValidator.IsValid(System.String)
summary: Returns true when the value matches the validation pattern. A null value is always invalid.
name: T:ApiPilot.Core.Metadata.CorrelationInvalidIdPolicy
summary: The policy applied by the correlation middleware when an incoming correlation ID is present but fails validation. The default is Replace: the invalid value is discarded and a new ID is generated.
name: F:ApiPilot.Core.Metadata.CorrelationInvalidIdPolicy.Replace
summary: Discard the invalid incoming ID and generate a new one. This is the default and is safe for every deployment.
name: F:ApiPilot.Core.Metadata.CorrelationInvalidIdPolicy.Reject
summary: Reject the request with a VALIDATION_ERROR response. Use this when a malformed incoming ID indicates a misconfigured client and the request should not proceed.
name: F:ApiPilot.Core.Metadata.CorrelationInvalidIdPolicy.UseAsIs
summary: Use the invalid incoming ID as-is. The middleware logs a warning. Use this when the application has its own convention for accepting IDs that do not match the library pattern.
name: T:ApiPilot.Core.Metadata.CorrelationOptions
summary: Mutable configuration for correlation ID handling. Intended for binding from application configuration. The default values reflect the ApiPilot correlation contract documented in SPEC.md.
name: P:ApiPilot.Core.Metadata.CorrelationOptions.HeaderName
summary: The header name read from incoming requests and echoed on responses. Defaults to X-Request-Id.
name: P:ApiPilot.Core.Metadata.CorrelationOptions.EchoInResponseBody
summary: Whether the correlation ID is included in the response envelope meta.requestId. Defaults to true.
name: P:ApiPilot.Core.Metadata.CorrelationOptions.EchoInResponseHeader
summary: Whether the correlation ID is echoed in a response header. Defaults to true.
name: P:ApiPilot.Core.Metadata.CorrelationOptions.ValidateIncoming
summary: Whether incoming correlation IDs are validated against . When false, any non-null incoming value is used. Defaults to true.
name: P:ApiPilot.Core.Metadata.CorrelationOptions.ValidationPattern
summary: The regular expression pattern applied to incoming correlation IDs when validation is enabled. Defaults to 8 to 128 alphanumeric, underscore, or hyphen characters.
name: P:ApiPilot.Core.Metadata.CorrelationOptions.InvalidIncomingIdPolicy
summary: The policy applied when an incoming correlation ID is present but fails validation. Defaults to Replace, which discards the invalid value and generates a new one.
name: T:ApiPilot.Core.Metadata.DefaultCorrelationIdGenerator
summary: Default correlation ID generator. Produces a version 7 GUID in the standard hyphenated form. Version 7 GUIDs are time-ordered and unpredictable, which makes them well suited to log correlation and safe to expose in response metadata.
name: M:ApiPilot.Core.Metadata.DefaultCorrelationIdGenerator.NewId
name: T:ApiPilot.Core.Metadata.ICorrelationIdAccessor
summary: Read-only access to the correlation identifier for the current request. Implementations read from an ambient context such as HttpContext.Items or AsyncLocal. The concrete implementation lives in the ASP.NET Core adapter (Phase 1.6).
name: P:ApiPilot.Core.Metadata.ICorrelationIdAccessor.RequestId
summary: The correlation identifier for the current context, or null when no correlation ID has been established (for example, in code that runs outside an HTTP request).
name: T:ApiPilot.Core.Metadata.ICorrelationIdGenerator
summary: Produces new correlation identifiers. Implementations must be thread-safe because the generator is invoked once per request and requests may arrive concurrently.
name: M:ApiPilot.Core.Metadata.ICorrelationIdGenerator.NewId
summary: Returns a new correlation identifier. The value must be non-null and non-empty, and must satisfy the default validation pattern defined in unless the application widens that pattern.
name: T:ApiPilot.Core.Metadata.RequestMetadata
summary: Immutable metadata describing an incoming ApiPilot request. Populated by the ASP.NET Core adapter from the HttpContext and carried through the request lifetime for diagnostics and structured logging.
name: P:ApiPilot.Core.Metadata.RequestMetadata.RequestId
summary: The correlation identifier for this request. Read from the configured header if present and valid, otherwise generated.
name: P:ApiPilot.Core.Metadata.RequestMetadata.ReceivedAt
summary: The UTC instant at which the request was received by the server.
name: P:ApiPilot.Core.Metadata.RequestMetadata.Method
summary: The HTTP method (for example, GET, POST, PUT, PATCH, DELETE). Uppercase by convention. Empty string until the adapter sets it.
name: P:ApiPilot.Core.Metadata.RequestMetadata.Path
summary: The request path without the query string. Empty string until the adapter sets it.
name: P:ApiPilot.Core.Metadata.RequestMetadata.Empty
summary: A request metadata instance with the current UTC timestamp and empty string fields. Useful as a starting point in tests and as an internal default.
name: M:ApiPilot.Core.Metadata.RequestMetadata.WithRequestId(System.String)
summary: Returns a copy of this metadata with the request identifier replaced. The original instance is unchanged.
name: T:ApiPilot.Core.Metadata.ResponseMetadata
summary: Non-business metadata attached to every ApiPilot response envelope. Carries the request correlation ID, the server timestamp of response production, and an optional dictionary of extra values the application has chosen to expose.
name: P:ApiPilot.Core.Metadata.ResponseMetadata.RequestId
summary: The correlation identifier for the request that produced this response. Always present on real responses; the empty string is used only by the factory until the middleware assigns a real value.
name: P:ApiPilot.Core.Metadata.ResponseMetadata.Timestamp
summary: The UTC instant at which the response was produced. Captured by the middleware or builder that constructed the metadata.
name: P:ApiPilot.Core.Metadata.ResponseMetadata.Extra
summary: Optional application-defined metadata. Never null; the empty dictionary is returned when no extra values are provided so that consumers can iterate without null checks.
name: P:ApiPilot.Core.Metadata.ResponseMetadata.Empty
summary: A metadata instance with the current UTC timestamp, an empty request ID, and no extra values. Useful as a starting point in tests and as an internal default before correlation is applied.
name: M:ApiPilot.Core.Metadata.ResponseMetadata.WithRequestId(System.String)
summary: Returns a copy of this metadata with the request identifier replaced. The original instance is unchanged.
name: T:ApiPilot.Core.Pagination.FilterRequest
summary: An immutable set of filter criteria expressed as explicit key/value pairs. The library does not parse arbitrary filter expressions and does not translate filter strings into SQL or LINQ. The application interprets the pairs.
name: P:ApiPilot.Core.Pagination.FilterRequest.Empty
summary: The canonical empty filter request.
name: P:ApiPilot.Core.Pagination.FilterRequest.Pairs
summary: The filter pairs, keyed by filter name. Never null; may be empty.
name: M:ApiPilot.Core.Pagination.FilterRequest.Create(System.Collections.Generic.IEnumerable{System.Collections.Generic.KeyValuePair{System.String,System.String}})
summary: Creates a filter request from a sequence of key/value pairs. Keys must be non-null and non-empty. Values may be empty strings. Duplicate keys are rejected.
name: T:ApiPilot.Core.Pagination.PagedResult`1
    summary: An immutable wrapper pairing a page of items with its pagination metadata. Applications return a PagedResult from their query services; the response builder attaches the metadata to the response envelope.
  name: P:ApiPilot.Core.Pagination.PagedResult`1.Items
summary: The items on this page. Never null; may be empty. An immutable snapshot taken at construction.
name: P:ApiPilot.Core.Pagination.PagedResult`1.Pagination
    summary: The pagination metadata describing the position of this page within the full result set.
  name: M:ApiPilot.Core.Pagination.PagedResult`1.#ctor(System.Collections.Generic.IReadOnlyList{`0},ApiPilot.Core.Pagination.PaginationMetadata)
    summary: Creates a paginated result from a set of items and its pagination metadata. The item collection is defensively copied.
  name: T:ApiPilot.Core.Pagination.PagedResultBuilder
    summary: Builds a from a page of items and the dimensions that describe where the page sits in the full result set. The total item count is supplied by the caller; this builder does not query data sources.
  name: M:ApiPilot.Core.Pagination.PagedResultBuilder.From``1(System.Collections.Generic.IEnumerable{``0},System.Int32,System.Int32,System.Int32)
    summary: Creates a paged result. The items are copied into an immutable snapshot by the constructor.
  name: T:ApiPilot.Core.Pagination.PageRequest
    summary: A validated request for a page of results. Page numbers are 1-based. Instances can only be created through the factories, which enforce that the page and page size are within the configured bounds.
  name: P:ApiPilot.Core.Pagination.PageRequest.Page
    summary: The requested 1-based page number. Always at least 1.
  name: P:ApiPilot.Core.Pagination.PageRequest.PageSize
    summary: The requested number of items per page. Always at least 1 and no greater than the configured .
  name: M:ApiPilot.Core.Pagination.PageRequest.Create(System.Int32,System.Int32,ApiPilot.Core.Pagination.PaginationOptions)
    summary: Creates a page request from explicit page and page size values, validated against the given options.
  name: M:ApiPilot.Core.Pagination.PageRequest.FromQuery(System.Nullable{System.Int32},System.Nullable{System.Int32},ApiPilot.Core.Pagination.PaginationOptions)
    summary: Creates a page request from optional query values. Missing values are filled from the configured defaults: page 1 and .
  name: T:ApiPilot.Core.Pagination.PaginationMetadata
    summary: Immutable pagination metadata attached to a paginated response. Page numbers are 1-based. Derived values (TotalPages, HasNext, HasPrevious) are computed from the stored Page, PageSize, and TotalItems.
  name: P:ApiPilot.Core.Pagination.PaginationMetadata.Page
    summary: The current page number, 1-based.
  name: P:ApiPilot.Core.Pagination.PaginationMetadata.PageSize
    summary: The number of items per page.
  name: P:ApiPilot.Core.Pagination.PaginationMetadata.TotalItems
    summary: The total number of items across all pages.
  name: P:ApiPilot.Core.Pagination.PaginationMetadata.TotalPages
    summary: The total number of pages. Equals ceil(TotalItems / PageSize) with a minimum of 1 so that an empty collection still has a page 1.
  name: P:ApiPilot.Core.Pagination.PaginationMetadata.HasNext
    summary: True when there is a page after the current one.
  name: P:ApiPilot.Core.Pagination.PaginationMetadata.HasPrevious
    summary: True when there is a page before the current one.
  name: M:ApiPilot.Core.Pagination.PaginationMetadata.Create(System.Int32,System.Int32,System.Int32)
    summary: Creates pagination metadata. The arguments must satisfy: Page >= 1, PageSize >= 1, TotalItems >= 0.
  name: T:ApiPilot.Core.Pagination.PaginationOptions
    summary: Mutable configuration for pagination defaults and limits. This is a plain data holder intended for binding from application configuration (for example appsettings.json). Validation of the configured values happens in the ASP.NET Core options validation step, not here.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.DefaultPageSize
    summary: The page size used when a caller does not specify one. Defaults to 20. Must be at least 1 and no greater than when validated by the application.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.MaxPageSize
    summary: The maximum allowed page size. Requests for a larger page size are rejected by the application endpoint filter. Defaults to 100. Must be at least 1.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.StrictQueryValidation
    summary: When true, the ASP.NET Core pagination endpoint filter rejects requests that contain query parameters it does not recognize. Defaults to false, which passes unknown parameters through. This is the global default; individual endpoints can override it via PaginationMetadataAttribute.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.SuccessStatusCode
    summary: The HTTP status code used for a successful paginated response. Defaults to 200 (OK). Applications that follow RFC 7233 range semantics may set this to 206 (Partial Content) globally, or override it per endpoint via PaginationOverrides.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.ParameterNames
    summary: The names of the four control query parameters (page, page size, sort, direction). Defaults to the ApiPilot convention documented in SPEC.md. Applications that front different client conventions assign a custom QueryParameterNames instance here. The declared type is QueryParameterNames.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.PageNumberBase
    summary: The base for page numbering. 1 means the first page is page 1. 0 means the first page is page 0. Defaults to 1.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.SortDirectionParser
    summary: Optional parser for sort direction values. When null, the library accepts "asc" and "desc" case-insensitively (see SortDirectionExtensions.TryParseWireValue). Applications whose frontends use other direction tokens (for example, "ascending" or "+"/"-") supply their own parser here. The declared type is Func<string, SortDirection?>?.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.SortParser
    summary: Optional parser for the entire sort expression. Receives the sort field and the direction value separately and returns a SortRequest, or null when the expression cannot be parsed. When null, the library uses the default parser which requires a separate direction parameter. Applications whose frontends encode the direction in the field (for example, "-createdAt" for descending) supply their own parser here. The declared type is Func<string, string, SortRequest?>?.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.IsFilterParameter
    summary: Optional predicate that decides whether a query parameter is a filter. When null, the library treats any parameter not named by ParameterNames as a filter in lenient mode, and rejects it in strict mode. Applications that restrict filter keys to a known set supply their own predicate here. The declared type is Func<string, bool>?.
  name: P:ApiPilot.Core.Pagination.PaginationOptions.IntegerParser
    summary: Optional parser for integer query values (page and page size). When null, the library uses int.TryParse with NumberStyles.Integer and the invariant culture. Applications that accept other integer formats supply their own parser here. The declared type is Func<string, int?>?.
  name: T:ApiPilot.Core.Pagination.QueryParameterNames
    summary: Configurable names for the four control query parameters used by the pagination endpoint filter: the page number, the page size, the sort field, and the sort direction. Different frontends use different names for these parameters (for example, pageNumber and perPage for a legacy client, or offset and limit for a Rails-style API). This type is the Option D override point for query parameter names.
  name: P:ApiPilot.Core.Pagination.QueryParameterNames.Default
    summary: The default parameter names. This instance is shared and should not be mutated; applications that need different names create their own instance and assign it to PaginationOptions.ParameterNames.
  name: P:ApiPilot.Core.Pagination.QueryParameterNames.Page
    summary: The name of the page number parameter. Defaults to "page".
  name: P:ApiPilot.Core.Pagination.QueryParameterNames.PageSize
    summary: The name of the page size parameter. Defaults to "pageSize".
  name: P:ApiPilot.Core.Pagination.QueryParameterNames.Sort
    summary: The name of the sort field parameter. Defaults to "sort".
  name: P:ApiPilot.Core.Pagination.QueryParameterNames.Direction
    summary: The name of the sort direction parameter. Defaults to "direction".
  name: T:ApiPilot.Core.Pagination.QueryValidationResult
    summary: A discriminated result representing either a successful query validation or a validation failure. On success, carries the validated page, sort, and filter requests. On failure, carries the validation errors that prevented the query from being accepted.
  name: P:ApiPilot.Core.Pagination.QueryValidationResult.IsSuccess
    summary: True when the query was valid and the request objects are populated.
  name: P:ApiPilot.Core.Pagination.QueryValidationResult.Page
    summary: The validated page request. Non-null when is true; null otherwise.
  name: P:ApiPilot.Core.Pagination.QueryValidationResult.Sort
    summary: The validated sort request. May be null even when the query succeeds, indicating that no sort was requested. Null when is false.
  name: P:ApiPilot.Core.Pagination.QueryValidationResult.Filters
    summary: The validated filter request. Non-null when is true; null otherwise.
  name: P:ApiPilot.Core.Pagination.QueryValidationResult.Errors
    summary: The validation errors when the query was rejected. Non-null when is false; null otherwise.
  name: M:ApiPilot.Core.Pagination.QueryValidationResult.Success(ApiPilot.Core.Pagination.PageRequest,ApiPilot.Core.Pagination.SortRequest,ApiPilot.Core.Pagination.FilterRequest)
    summary: Produces a successful result carrying the validated requests.
  name: M:ApiPilot.Core.Pagination.QueryValidationResult.Failure(ApiPilot.Core.Validation.ValidationErrors)
    summary: Produces a failed result carrying validation errors.
  name: T:ApiPilot.Core.Pagination.SortRequest
    summary: A validated sort request describing the field to order by and the direction. The field name is not validated against an application allow-list; the application decides which sort fields are acceptable.
  name: P:ApiPilot.Core.Pagination.SortRequest.Field
    summary: The field to sort by. Non-null and non-empty.
  name: P:ApiPilot.Core.Pagination.SortRequest.Direction
    summary: The sort direction.
  name: M:ApiPilot.Core.Pagination.SortRequest.Create(System.String,ApiPilot.Core.Pagination.SortDirection)
    summary: Creates a sort request from a field name and direction.
  name: T:ApiPilot.Core.Pagination.SortDirection
    summary: The direction of a sort. Transport-neutral.
  name: F:ApiPilot.Core.Pagination.SortDirection.Ascending
    summary: Ascending order.
  name: F:ApiPilot.Core.Pagination.SortDirection.Descending
    summary: Descending order.
  name: T:ApiPilot.Core.Pagination.SortDirectionExtensions
    summary: Helpers for converting to and from the wire values used by query parameters. The wire uses "asc" and "desc".
  name: M:ApiPilot.Core.Pagination.SortDirectionExtensions.ToWireValue(ApiPilot.Core.Pagination.SortDirection)
    summary: Returns the wire value for the direction: "asc" or "desc".
  name: M:ApiPilot.Core.Pagination.SortDirectionExtensions.TryParseWireValue(System.String,ApiPilot.Core.Pagination.SortDirection@)
    summary: Attempts to parse a wire value into a sort direction. Accepts "asc" and "desc" case-insensitively. Returns false for any other input.
  name: T:ApiPilot.Core.Responses.ApiResponse
    summary: A successful ApiPilot response that carries no payload. Used for NoContent (204) and any other success case where the server has nothing to return to the client beyond the standard envelope and metadata.
  name: P:ApiPilot.Core.Responses.ApiResponse.Success
    summary: Always true for this type. Error responses are represented by a separate type.
  name: P:ApiPilot.Core.Responses.ApiResponse.Status
    summary: The transport-neutral category of the response. Used by the ASP.NET Core adapter to select an HTTP status code.
  name: P:ApiPilot.Core.Responses.ApiResponse.Message
    summary: An optional human-readable message. Null when the application does not provide one.
  name: P:ApiPilot.Core.Responses.ApiResponse.Meta
    summary: Non-business metadata attached to every response: the correlation ID, the server timestamp, and optional extras.
  name: M:ApiPilot.Core.Responses.ApiResponse.#ctor(ApiPilot.Core.Responses.ApiResponseStatus,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
    summary: Creates a successful response with the given category and metadata.
  name: T:ApiPilot.Core.Responses.DefaultApiResponseBuilder
    summary: Default implementation of . Stateless and thread-safe. One shared instance is sufficient for the lifetime of an application.
  name: M:ApiPilot.Core.Responses.DefaultApiResponseBuilder.NoContent(ApiPilot.Core.Metadata.ResponseMetadata,System.String)
  name: M:ApiPilot.Core.Responses.DefaultApiResponseBuilder.Ok``1(``0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
  name: M:ApiPilot.Core.Responses.DefaultApiResponseBuilder.Created``1(``0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
  name: M:ApiPilot.Core.Responses.DefaultApiResponseBuilder.Accepted``1(``0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
  name: T:ApiPilot.Core.Responses.ApiResponseBuilder
    summary: Static facade over the default . Provides an ergonomic, dependency-free way to build ApiPilot responses while keeping the same implementation that is registered for dependency injection. There is exactly one implementation; this facade simply exposes it statically for call sites that do not need to inject a builder instance.
  name: F:ApiPilot.Core.Responses.ApiResponseBuilder.Default
    summary: The shared default builder instance. Stateless and safe to reuse across threads and requests.
  name: M:ApiPilot.Core.Responses.ApiResponseBuilder.NoContent(ApiPilot.Core.Metadata.ResponseMetadata,System.String)
    summary: Builds a successful response without a payload. Delegates to ..
  name: M:ApiPilot.Core.Responses.ApiResponseBuilder.Ok``1(``0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
    summary: Builds a successful response carrying a payload. Delegates to ..
  name: M:ApiPilot.Core.Responses.ApiResponseBuilder.Created``1(``0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
    summary: Builds a successful response representing a newly created resource. Delegates to ..
  name: M:ApiPilot.Core.Responses.ApiResponseBuilder.Accepted``1(``0,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
    summary: Builds a successful response representing work accepted for processing. Delegates to ..
  name: T:ApiPilot.Core.Responses.ApiResponse`1
summary: A successful ApiPilot response that carries an application payload of type . This is the primary success type used by applications returning orders, products, customers, reports, search results, and any other JSON-serializable DTO.
name: P:ApiPilot.Core.Responses.ApiResponse`1.Success
    summary: Always true for this type. Error responses are represented by a separate type.
  name: P:ApiPilot.Core.Responses.ApiResponse`1.Data
summary: The application payload. May be null when the caller explicitly passes null or when the type argument itself is nullable.
name: P:ApiPilot.Core.Responses.ApiResponse`1.Status
    summary: The transport-neutral category of the response. Used by the ASP.NET Core adapter to select an HTTP status code.
  name: P:ApiPilot.Core.Responses.ApiResponse`1.Message
summary: An optional human-readable message. Null when the application does not provide one.
name: P:ApiPilot.Core.Responses.ApiResponse`1.Meta
    summary: Non-business metadata attached to every response: the correlation ID, the server timestamp, and optional extras.
  name: M:ApiPilot.Core.Responses.ApiResponse`1.#ctor(`0,ApiPilot.Core.Responses.ApiResponseStatus,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
    summary: Creates a successful response carrying the given payload.
  name: T:ApiPilot.Core.Responses.ApiResponseStatus
    summary: Transport-neutral category of an ApiPilot response. Core assigns a category when it builds a response; the ASP.NET Core adapter (Phase 1) maps the category to the corresponding HTTP status code. Core does not know about HTTP.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.Ok
    summary: A successful response carrying a payload or a message.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.Created
    summary: A resource was successfully created. The payload is the created resource.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.Accepted
    summary: The request was accepted for processing but not yet completed.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.NoContent
    summary: The request succeeded and there is no payload to return.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.BadRequest
    summary: The request was rejected because it was malformed or failed validation.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.Unauthorized
    summary: The request lacked valid authentication credentials.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.Forbidden
    summary: The authenticated caller was not permitted to perform the operation.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.NotFound
    summary: The requested resource was not found.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.Conflict
    summary: The request conflicts with the current state of the resource.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.Unprocessable
    summary: The request was well-formed but could not be processed.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.TooManyRequests
    summary: The caller exceeded an allowed rate of requests.
  name: F:ApiPilot.Core.Responses.ApiResponseStatus.ServerError
    summary: An unexpected server-side failure occurred.
  name: T:ApiPilot.Core.Responses.PagedApiResponse`1
summary: A successful ApiPilot response carrying a page of items and the pagination metadata that describes the page's position within the full result set. The wire shape matches the paginated envelope in SPEC.md: a flat data array alongside a pagination object, both as siblings of success and meta.
name: P:ApiPilot.Core.Responses.PagedApiResponse`1.Success
    summary: Always true for this type. Error responses are represented by a separate type.
  name: P:ApiPilot.Core.Responses.PagedApiResponse`1.Data
summary: The items on this page. Never null; may be empty. The wire shape is a flat JSON array.
name: P:ApiPilot.Core.Responses.PagedApiResponse`1.Pagination
    summary: The pagination metadata describing the position of this page within the full result set.
  name: P:ApiPilot.Core.Responses.PagedApiResponse`1.Meta
summary: Non-business metadata attached to every response: the correlation ID, the server timestamp, and optional extras.
name: M:ApiPilot.Core.Responses.PagedApiResponse`1.#ctor(System.Collections.Generic.IReadOnlyList{`0},ApiPilot.Core.Pagination.PaginationMetadata,ApiPilot.Core.Metadata.ResponseMetadata)
summary: Creates a paginated success response.
name: T:ApiPilot.Core.Validation.IValidationErrorSource
summary: A framework-neutral source of validation field errors. Implementations translate the results of an application validator (ASP.NET Core model state, a third-party validation framework, custom logic) into the ApiPilot error contract without depending on any specific validation framework.
name: M:ApiPilot.Core.Validation.IValidationErrorSource.GetErrors
summary: Produces the validation field errors from this source. The returned list may be empty. It must not contain null entries.
name: T:ApiPilot.Core.Validation.ValidationErrors
summary: An immutable, deterministic collection of validation field errors. Fields are sorted by name (ordinal, case-sensitive) and merged by field name. Messages within a merged field preserve first-occurrence order and are deduplicated. The collection is intended as the single source of truth for validation failures before they are wrapped into an ErrorResponse by ValidationResponseFactory.
name: P:ApiPilot.Core.Validation.ValidationErrors.Empty
summary: The canonical empty collection.
name: P:ApiPilot.Core.Validation.ValidationErrors.Fields
summary: The sorted, deduplicated list of field errors.
name: P:ApiPilot.Core.Validation.ValidationErrors.Count
summary: The number of unique field names in the collection.
name: P:ApiPilot.Core.Validation.ValidationErrors.IsEmpty
summary: True when the collection contains no field errors.
name: M:ApiPilot.Core.Validation.ValidationErrors.From(System.Collections.Generic.IEnumerable{ApiPilot.Core.Errors.ApiErrorField})
summary: Creates a collection from a sequence of field errors. Nulls and null entries are rejected. Fields are merged by name and sorted.
name: M:ApiPilot.Core.Validation.ValidationErrors.With(ApiPilot.Core.Errors.ApiErrorField)
summary: Returns a new collection with the additional field error merged in.
name: M:ApiPilot.Core.Validation.ValidationErrors.WithRange(System.Collections.Generic.IEnumerable{ApiPilot.Core.Errors.ApiErrorField})
summary: Returns a new collection with the additional field errors merged in.
name: T:ApiPilot.Core.Validation.ValidationResponseFactory
summary: Builds standard validation error responses. The factory aggregates the supplied field errors into a deterministic ValidationErrors, wraps them in an ApiError with code VALIDATION_ERROR, and produces an ErrorResponse with the supplied metadata.
name: F:ApiPilot.Core.Validation.ValidationResponseFactory.DefaultMessage
summary: The default message used when the caller does not supply one.
name: M:ApiPilot.Core.Validation.ValidationResponseFactory.FromFields(System.Collections.Generic.IEnumerable{ApiPilot.Core.Errors.ApiErrorField},ApiPilot.Core.Metadata.ResponseMetadata,System.String)
summary: Builds a validation error response from a collection of field errors.
name: M:ApiPilot.Core.Validation.ValidationResponseFactory.FromSource(ApiPilot.Core.Validation.IValidationErrorSource,ApiPilot.Core.Metadata.ResponseMetadata,System.String)
summary: Builds a validation error response from a validation error source.

=== PACKAGE: apipilot.aspnetcore v1.0.6 ===
XML: C:\Users\HP\.nuget\packages\apipilot.aspnetcore\1.0.6\lib\net10.0\apipilot.aspnetcore.xml
Total members: 261
name: T:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions
summary: Mutable configuration for the ApiPilot exception mapping middleware. Controls which exception types map to which errors and what information is logged and revealed. Defaults are safe: no exception type or message is revealed to clients for unknown exceptions, and known mappings use their documented safe messages.
name: P:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions.Mappings
summary: The ordered list of exception-to-code mappings. Defaults to . Applications can add, remove, or reorder entries. Order matters: the mapper matches the first entry whose ExceptionType is an instance of the thrown exception.
name: P:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions.IncludeExceptionTypeInLogs
summary: Whether to include the exception type name in log output for known mappings. Defaults to true. Type names are safe for server-side logs and useful for diagnosis.
name: P:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions.IncludeExceptionMessageInLogs
summary: Whether to include the exception message in log output. Defaults to true. Set to false for applications that process sensitive input where exception messages might contain that input.
name: P:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions.KnownExceptionLogLevel
summary: The log level used when the middleware logs an exception that has a known mapping (for example, ArgumentException or KeyNotFoundException). Defaults to Warning. These exceptions are expected outcomes.
name: P:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions.UnknownExceptionLogLevel
summary: The log level used when the middleware logs an exception that has no known mapping. Defaults to Error. These exceptions are unexpected failures that warrant attention.
name: P:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions.RevealExceptionTypeInResponse
summary: Whether to reveal the exception type name in the response body for unknown exceptions. Defaults to false. When true, the response body includes the exception type name in the error message. Intended only for internal APIs behind authentication. Never enable for public APIs.
name: P:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions.RevealExceptionMessageInResponse
summary: Whether to reveal the exception message in the response body for unknown exceptions. Defaults to false. When true, the response body uses the exception message instead of the generic internal error message. Intended only for internal APIs behind authentication.
name: P:ApiPilot.AspNetCore.Configuration.ApiExceptionOptions.ErrorCodeToStatusMap
summary: Optional overrides for the HTTP status code produced for a given error code. Keys are wire-format error codes (for example "VALIDATION_ERROR"); values are the HTTP status codes to use. When a code is not present in this dictionary, the built-in mapping is used; if the built-in mapping does not recognize the code either, the response falls back to 500.
name: T:ApiPilot.AspNetCore.Configuration.ApiExceptionOptionsValidator
summary: Validates the ApiExceptionOptions configuration at startup. Fails when the mapping list is empty, when any mapping carries a null exception type, a null error code, or an empty safe message, when any ErrorCodeToStatusMap value is outside 100..599, or when any ErrorCodeToStatusMap key is empty.
name: M:ApiPilot.AspNetCore.Configuration.ApiExceptionOptionsValidator.Validate(System.String,ApiPilot.AspNetCore.Configuration.ApiExceptionOptions)
name: T:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions
summary: Mutable configuration for JSON serialization of ApiPilot responses. Intended for binding from application configuration and for programmatic setup in Program.cs. Defaults match the wire contract documented in SPEC.md: camelCase properties, ISO 8601 dates, string enums, and null values written explicitly (data is never omitted).
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.EnumMode
summary: How enum values are serialized. Defaults to string form for readability and stability. Set to Number for a strict numeric wire contract.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.DateMode
summary: How date and time values are serialized. Defaults to ISO 8601.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.WriteIndented
summary: Whether JSON is written with indentation. Defaults to false for compact output. Enable during development for readable response bodies.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.PropertyNamingPolicy
summary: The naming policy for property names. Defaults to camelCase. Set to null to use PascalCase (the CLR default). The declared type is JsonNamingPolicy?.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.DictionaryKeyPolicy
summary: The naming policy for dictionary keys. Defaults to camelCase. Set to null to use the key as written. The declared type is JsonNamingPolicy?.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.DefaultIgnoreCondition
summary: When to ignore properties during serialization. Defaults to Never, which writes null values explicitly. This matches the ApiPilot contract that the data key is never omitted. The declared type is JsonIgnoreCondition.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.AllowTrailingCommas
summary: Whether trailing commas are allowed in incoming JSON. Defaults to false for strict input parsing.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.ReadCommentHandling
summary: How JSON comments in incoming input are handled. Defaults to Disallow for strict input parsing. The declared type is JsonCommentHandling.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions.MaxDepth
summary: The maximum depth allowed when reading or writing JSON. Defaults to 64, matching the System.Text.Json default. Set a positive integer to lower or raise the limit for deeply nested payloads.
name: T:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptionsValidator
summary: Validates the ApiPilotJsonOptions configuration at startup. Fails when MaxDepth is less than 1 or when any enum-typed property carries a value that is not a defined member of its enum.
name: M:ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptionsValidator.Validate(System.String,ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions)
name: T:ApiPilot.AspNetCore.Configuration.ApiPilotRateLimitOptionsValidator
summary: Validates the ApiPilotRateLimitOptions configuration at startup. Fails when StatusCode is outside 400-599 or when Message is null, empty, or whitespace.
name: M:ApiPilot.AspNetCore.Configuration.ApiPilotRateLimitOptionsValidator.Validate(System.String,ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitOptions)
name: T:ApiPilot.AspNetCore.Configuration.ApiPilotValidationOptions
summary: Mutable configuration for ApiPilot validation behavior. Intended for registration through the AddApiPilotValidation extension method. All properties have library defaults; applications only set what they need to override.
name: P:ApiPilot.AspNetCore.Configuration.ApiPilotValidationOptions.KeyTransform
summary: Overrides how field keys are normalized before being surfaced in the validation error response. When null (the default), the library uses FieldKeyNormalizer.Normalize, which converts PascalCase and other input key formats into camelCase with bracket notation preserved. Supply a delegate to replace the normalization entirely; to disable normalization, supply the identity function key => key.
name: T:ApiPilot.AspNetCore.Configuration.ContentNegotiationOptionsValidator
summary: Validates the ContentNegotiationOptions configuration at startup. Fails when the acceptable response or request media type sets are empty, when an entry is not a syntactically valid media type, when the body-carrying method set is empty, when an entry is not a valid HTTP method token, or when AcceptWildcard is false and the response media type set is empty.
name: M:ApiPilot.AspNetCore.Configuration.ContentNegotiationOptionsValidator.Validate(System.String,ApiPilot.Core.Configuration.ContentNegotiationOptions)
name: T:ApiPilot.AspNetCore.Configuration.CorrelationOptionsValidator
summary: Validates the CorrelationOptions configuration at startup. Fails when HeaderName is empty, when ValidationPattern is not a valid regular expression, or when InvalidIncomingIdPolicy is not a defined enum value.
name: M:ApiPilot.AspNetCore.Configuration.CorrelationOptionsValidator.Validate(System.String,ApiPilot.Core.Metadata.CorrelationOptions)
name: T:ApiPilot.AspNetCore.Configuration.PaginationOptionsValidator
summary: Validates the PaginationOptions configuration at startup. Fails when DefaultPageSize is less than 1, when MaxPageSize is less than 1, when DefaultPageSize exceeds MaxPageSize, when PageNumberBase is negative, when SuccessStatusCode is not a 2xx code, or when ParameterNames is null or contains an empty entry.
name: M:ApiPilot.AspNetCore.Configuration.PaginationOptionsValidator.Validate(System.String,ApiPilot.Core.Pagination.PaginationOptions)
name: T:ApiPilot.AspNetCore.Configuration.PaginationOverrides
summary: Partial overrides for the global PaginationOptions. Each property is nullable; null means the global value is used unchanged. Non-null values replace the corresponding global value for the endpoint the overrides apply to. This is the Option D override layer for pagination.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.DefaultPageSize
summary: The page size to use when the caller does not specify one. Null means the global DefaultPageSize applies.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.MaxPageSize
summary: The maximum allowed page size. Null means the global MaxPageSize applies.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.StrictQueryValidation
summary: Whether the pagination endpoint filter rejects unknown query parameters. Null means the global StrictQueryValidation applies.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.SuccessStatusCode
summary: The HTTP status code used for a successful paginated response. Null means the global SuccessStatusCode applies.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.ParameterNames
summary: The names of the four control query parameters. Null means the global ParameterNames applies.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.PageNumberBase
summary: The base for page numbering. Null means the global PageNumberBase applies.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.SortDirectionParser
summary: Optional parser for sort direction values. Null means the global SortDirectionParser applies (which may itself be null, in which case the library default is used).
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.SortParser
summary: Optional parser for the whole sort expression. Null means the global SortParser applies.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.IsFilterParameter
summary: Optional predicate for filter parameter recognition. Null means the global IsFilterParameter applies.
name: P:ApiPilot.AspNetCore.Configuration.PaginationOverrides.IntegerParser
summary: Optional parser for integer query values. Null means the global IntegerParser applies.
name: T:ApiPilot.AspNetCore.Configuration.PaginationResolver
summary: Resolves the effective pagination options for a request by layering endpoint-specific overrides on top of the global configuration.
name: M:ApiPilot.AspNetCore.Configuration.PaginationResolver.Resolve(ApiPilot.Core.Pagination.PaginationOptions,ApiPilot.AspNetCore.Configuration.PaginationOverrides)
summary: Applies overrides on top of the global options. When is null, the global instance is returned unchanged.
name: M:ApiPilot.AspNetCore.Configuration.PaginationResolver.MergeOverrides(ApiPilot.AspNetCore.Configuration.PaginationOverrides,ApiPilot.AspNetCore.Configuration.PaginationOverrides)
summary: Merges two sources of overrides into one. The fluent source carries the fluent-declared overrides (attached to the endpoint via the WithApiPilotPagination extension). The attribute source carries the attribute-declared overrides. For the primitive fields, the attribute wins because it is the more specific declaration on the action. For the delegate and object fields, the fluent source is the only one that can carry them (attributes cannot express delegates or nested objects), so the fluent value is used.
name: M:ApiPilot.AspNetCore.Configuration.PaginationResolver.FromAttribute(ApiPilot.AspNetCore.EndpointMetadata.PaginationMetadataAttribute)
summary: Converts a PaginationMetadataAttribute into a PaginationOverrides instance. Returns null when the attribute is null or when none of its values would override the global configuration.
name: T:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder
summary: A thin fluent orchestration layer over the per-concern ApiPilot registration extensions. Each Configure method delegates to the corresponding AddApiPilot extension and returns the same builder so that calls chain.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.#ctor(Microsoft.Extensions.DependencyInjection.IServiceCollection)
summary: Creates a builder around the given service collection. The constructor is internal because the entry point is the AddApiPilot extension method.
name: P:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.Services
summary: The underlying service collection. Exposed so that a caller can drop back to the IServiceCollection surface at any point in the chain.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.ConfigureCorrelation(System.Action{ApiPilot.Core.Metadata.CorrelationOptions})
summary: Registers the correlation options through the per-concern extension. The callback may be null, in which case the library defaults apply.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.ConfigurePagination(System.Action{ApiPilot.Core.Pagination.PaginationOptions})
summary: Registers the pagination options through the per-concern extension. The callback may be null, in which case the library defaults apply.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.ConfigureJson(System.Action{ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions})
summary: Registers the JSON serialization options through the per-concern extension. The callback may be null, in which case the library defaults apply.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.ConfigureExceptions(System.Action{ApiPilot.AspNetCore.Configuration.ApiExceptionOptions})
summary: Registers the exception handling options through the per-concern extension. The callback may be null, in which case the library defaults apply.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.ConfigureContentNegotiation(System.Action{ApiPilot.Core.Configuration.ContentNegotiationOptions})
summary: Registers the content negotiation options through the per-concern extension. The callback may be null, in which case the library defaults apply.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.ConfigureValidation(System.Action{ApiPilot.AspNetCore.Configuration.ApiPilotValidationOptions})
summary: Registers the validation options through the per-concern extension. The callback may be null, in which case the library defaults apply.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotBuilder.ConfigureRateLimitRejection(System.Action{ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitOptions})
summary: Registers the rate-limit rejection options through the per-concern extension. The callback may be null, in which case the library defaults apply.
name: T:ApiPilot.AspNetCore.DependencyInjection.ApiPilotServiceCollectionExtensions
summary: Extension methods for that configure ApiPilot validation options. Calling AddApiPilotValidation is optional: the [ApiPilotValidate] attribute works without any call because the framework supplies the options infrastructure in MVC hosts. Call this method only to customize the options.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotServiceCollectionExtensions.AddApiPilot(Microsoft.Extensions.DependencyInjection.IServiceCollection)
summary: Returns a fluent builder that orchestrates the per-concern ApiPilot registration extensions. Calling this method alone registers nothing; each concern is activated explicitly through a Configure\* call on the returned builder.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotServiceCollectionExtensions.AddApiPilotValidation(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.AspNetCore.Configuration.ApiPilotValidationOptions})
summary: Registers the ApiPilot validation options. When is non-null, it is applied to configure the options. When null, this method only ensures the options type is registered with the DI container so that any host can resolve it.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotServiceCollectionExtensions.AddApiPilotControllers(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.AspNetCore.Configuration.ApiPilotValidationOptions})
summary: Wires the ApiPilot validation envelope into MVC for controllers marked with [ApiController]. Replaces the default ProblemDetails response with the ApiPilot validation wire shape. Call this after AddControllers. Calling this is optional: controllers without [ApiController] use the [ApiPilotValidate] filter instead and do not need this registration.
name: M:ApiPilot.AspNetCore.DependencyInjection.ApiPilotServiceCollectionExtensions.AddApiPilotPagination(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.Core.Pagination.PaginationOptions})
summary: Registers the ApiPilot pagination options. Call this to customize the global PaginationOptions. Calling this is optional: the [WithApiPilotPagination] fluent extension and the [PaginationMetadata] attribute both work without any call, because ASP.NET Core supplies the options infrastructure.
name: T:ApiPilot.AspNetCore.Diagnostics.ApiPilotActivitySource
summary: The ApiPilot uses for tracing. The source is process-wide and is created once at class initialization.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotActivitySource.Name
summary: The stable name of the ApiPilot activity source.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotActivitySource.Version
summary: The version of the ApiPilot activity source.
name: P:ApiPilot.AspNetCore.Diagnostics.ApiPilotActivitySource.Source
summary: The process-wide activity source. Created once at class initialization and never disposed.
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotActivitySource.StartCsrfValidation(System.String)
summary: Starts an activity for CSRF validation. Returns null when no listener is interested. The only tag set on the activity is http.method.
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotActivitySource.StartExceptionMapping(System.String)
summary: Starts an activity for exception mapping. Returns null when no listener is interested. The only tag set on the activity is apipilot.error.code.
name: T:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents
summary: The stable event IDs ApiPilot uses for structured logging. Each constant names the component that owns the ID and the event it represents. Applications may key log filters on these values.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ExceptionMappedError
summary: Exception mapped to a response at LogLevel.Error.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ExceptionMappedWarning
summary: Exception mapped to a response at LogLevel.Warning.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ExceptionMappedInformation
summary: Exception mapped to a response at LogLevel.Information.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ExceptionMappedDebug
summary: Exception mapped to a response at LogLevel.Debug.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ExceptionMappedCritical
summary: Exception mapped to a response at LogLevel.Critical.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ExceptionMappedTrace
summary: Exception mapped to a response at LogLevel.Trace.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ExceptionAfterResponseStarted
summary: An exception occurred after the response had already started.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.CorrelationInvalidIdWarning
summary: An incoming correlation ID failed validation and was replaced.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.CorrelationInvalidIdRejected
summary: An incoming correlation ID failed validation and the request was rejected.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ContentNegotiationUnacceptableAccept
summary: The Accept header did not include an acceptable response media type (406).
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.ContentNegotiationUnsupportedMediaType
summary: The Content-Type header on a body-carrying method was not acceptable (415).
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.RateLimitRejected
summary: The rate-limit rejection adapter rejected a request.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.CsrfRejected
summary: The CSRF middleware rejected a request.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.CsrfTransitionBindingUnresolved
summary: The CSRF transition listener could not resolve the previous binding at logout.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.CsrfTransitionNoStore
summary: The CSRF transition listener ran without a registered rotation store.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.OriginRejected
summary: The Origin policy middleware rejected a request.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.FetchMetadataRejected
summary: The Fetch Metadata middleware rejected a request.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotLogEvents.SecurityDiagnosticsWarning
summary: The security diagnostics emitted a non-fatal startup warning.
name: T:ApiPilot.AspNetCore.Diagnostics.ApiPilotRedactionPolicy
summary: The named-field redaction rules used by ApiPilotSafeLogger. The policy operates on the NAME of a structured log entry or an HTTP header. A value whose name is in the redacted set is replaced with . A value whose name is not in the set passes through unchanged.
name: F:ApiPilot.AspNetCore.Diagnostics.ApiPilotRedactionPolicy.RedactedValue
summary: The literal value written in place of a redacted field.
name: P:ApiPilot.AspNetCore.Diagnostics.ApiPilotRedactionPolicy.RedactedNames
summary: The canonical set of names whose values are redacted. The set is read-only and the comparison is case-insensitive.
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotRedactionPolicy.RedactHeader(System.String,System.String)
summary: Redacts the value of a header whose name is in the redacted set. Returns for a matching name; otherwise returns the value unchanged. A null value becomes an empty string.
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotRedactionPolicy.RedactValue(System.String,System.String)
summary: Redacts a named value whose name is in the redacted set. Behaves identically to but takes an arbitrary value name rather than an HTTP header name.
name: T:ApiPilot.AspNetCore.Diagnostics.ApiPilotSafeLogger
summary: An decorator that redacts the values of structured state entries whose keys match .
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotSafeLogger.#ctor(Microsoft.Extensions.Logging.ILogger)
summary: Creates a decorator over the supplied inner logger.
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotSafeLogger.Wrap(Microsoft.Extensions.Logging.ILogger)
summary: Wraps an inner logger in an .
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotSafeLogger.BeginScope`1(`0)
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotSafeLogger.IsEnabled(Microsoft.Extensions.Logging.LogLevel)
name: M:ApiPilot.AspNetCore.Diagnostics.ApiPilotSafeLogger.Log`1(Microsoft.Extensions.Logging.LogLevel,Microsoft.Extensions.Logging.EventId,`0,System.Exception,System.Func{`0,System.Exception,System.String})
  name: T:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointExtensions
    summary: Fluent extension method that attaches the ApiPilot pagination endpoint filter to a minimal API endpoint and applies per-endpoint overrides on top of the global PaginationOptions.
  name: M:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointExtensions.WithApiPilotPagination`1(`0,System.Action{ApiPilot.AspNetCore.Configuration.PaginationOverrides})
    summary: Attaches the pagination filter to the endpoint and applies the supplied overrides on top of the global configuration.
  name: T:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointFilter
    summary: A minimal API endpoint filter that reads pagination query parameters, validates them against the effective options for the endpoint (global plus any per-endpoint overrides), and either short-circuits the pipeline with a standard VALIDATION_ERROR envelope or stores the validated PageRequest, SortRequest, and FilterRequest on the HttpContext for the endpoint handler to read.
  name: F:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointFilter.PageRequestKey
    summary: Key under which the validated PageRequest is stored.
  name: F:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointFilter.SortRequestKey
    summary: Key under which the validated SortRequest is stored.
  name: F:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointFilter.FilterRequestKey
    summary: Key under which the validated FilterRequest is stored.
  name: F:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointFilter.EffectiveOptionsKey
    summary: Key under which the effective PaginationOptions is stored.
  name: M:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointFilter.#ctor(Microsoft.Extensions.Options.IOptions{ApiPilot.Core.Pagination.PaginationOptions})
    summary: Creates the filter with the global pagination options.
  name: M:ApiPilot.AspNetCore.EndpointMetadata.PaginationEndpointFilter.InvokeAsync(Microsoft.AspNetCore.Http.EndpointFilterInvocationContext,Microsoft.AspNetCore.Http.EndpointFilterDelegate)
  name: T:ApiPilot.AspNetCore.EndpointMetadata.PaginationHttpContextExtensions
    summary: Extension methods on that retrieve the validated pagination requests stored by . Each method returns null when the filter did not run for the current request (for example, when pagination is not applied to the endpoint).
  name: M:ApiPilot.AspNetCore.EndpointMetadata.PaginationHttpContextExtensions.GetPageRequest(Microsoft.AspNetCore.Http.HttpContext)
    summary: Returns the validated PageRequest for the current request, or null when the pagination filter did not run.
  name: M:ApiPilot.AspNetCore.EndpointMetadata.PaginationHttpContextExtensions.GetSortRequest(Microsoft.AspNetCore.Http.HttpContext)
    summary: Returns the validated SortRequest for the current request, or null when no sort was requested or the pagination filter did not run.
  name: M:ApiPilot.AspNetCore.EndpointMetadata.PaginationHttpContextExtensions.GetFilterRequest(Microsoft.AspNetCore.Http.HttpContext)
    summary: Returns the validated FilterRequest for the current request, or null when the pagination filter did not run.
  name: M:ApiPilot.AspNetCore.EndpointMetadata.PaginationHttpContextExtensions.GetEffectivePaginationOptions(Microsoft.AspNetCore.Http.HttpContext)
    summary: Returns the effective PaginationOptions resolved for the current request (global defaults plus any endpoint overrides), or null when the pagination filter did not run.
  name: T:ApiPilot.AspNetCore.EndpointMetadata.PaginationMetadataAttribute
    summary: Applies per-endpoint pagination overrides on top of the global PaginationOptions. Apply to a controller action, a controller class, or a minimal API endpoint (via WithMetadata). Unset properties fall through to the global configuration.
  name: P:ApiPilot.AspNetCore.EndpointMetadata.PaginationMetadataAttribute.DefaultPageSize
    summary: The page size to use when the caller does not specify one. -1 means the global DefaultPageSize applies.
  name: P:ApiPilot.AspNetCore.EndpointMetadata.PaginationMetadataAttribute.MaxPageSize
    summary: The maximum allowed page size. -1 means the global MaxPageSize applies.
  name: P:ApiPilot.AspNetCore.EndpointMetadata.PaginationMetadataAttribute.StrictQueryValidation
    summary: Whether the pagination endpoint filter rejects unknown query parameters. False (the default) leaves the global StrictQueryValidation unchanged. Setting true overrides the global value to true.
  name: P:ApiPilot.AspNetCore.EndpointMetadata.PaginationMetadataAttribute.SuccessStatusCode
    summary: The HTTP status code used for a successful paginated response. -1 means the global SuccessStatusCode applies.
  name: P:ApiPilot.AspNetCore.EndpointMetadata.PaginationMetadataAttribute.PageNumberBase
    summary: The base for page numbering. 1 means the first page is page 1; 0 means the first page is page 0. -1 means the global PageNumberBase applies.
  name: T:ApiPilot.AspNetCore.EndpointMetadata.TriState
    summary: A three-state value for attribute properties that must distinguish between "not set" and an explicit boolean value. C# attributes cannot carry nullable value types; this enum provides the missing "unset" state so that an unset attribute property does not override a global default, while an explicit false or true does.
  name: F:ApiPilot.AspNetCore.EndpointMetadata.TriState.Unset
    summary: The property was not set. The global configuration value applies unchanged.
  name: F:ApiPilot.AspNetCore.EndpointMetadata.TriState.False
    summary: The property was explicitly set to false. Overrides a global true.
  name: F:ApiPilot.AspNetCore.EndpointMetadata.TriState.True
    summary: The property was explicitly set to true. Overrides a global false.
  name: T:ApiPilot.AspNetCore.ExceptionHandling.DefaultApiExceptionMapper
    summary: The default . Walks the configured mapping list in order, matches the first entry whose exception type is an instance of the thrown exception, and produces an using either the entry's safe message or the exception's own message. Exceptions with no matching entry fall back to a generic internal error unless the options explicitly reveal the exception type or message.
  name: M:ApiPilot.AspNetCore.ExceptionHandling.DefaultApiExceptionMapper.#ctor(Microsoft.Extensions.Options.IOptions{ApiPilot.AspNetCore.Configuration.ApiExceptionOptions})
    summary: Creates a mapper that uses the given options.
  name: M:ApiPilot.AspNetCore.ExceptionHandling.DefaultApiExceptionMapper.Map(System.Exception,Microsoft.AspNetCore.Http.HttpContext)
  name: T:ApiPilot.AspNetCore.ExceptionHandling.IApiExceptionMapper
    summary: Maps exceptions to values in the ASP.NET Core pipeline. Unlike the transport-neutral from ApiPilot.Core, this interface receives the current so implementations can consider request-specific context. Every exception must produce an error; unknown exceptions fall back to a generic internal error with a safe message.
  name: M:ApiPilot.AspNetCore.ExceptionHandling.IApiExceptionMapper.Map(System.Exception,Microsoft.AspNetCore.Http.HttpContext)
    summary: Maps the given exception to an . The returned error must carry a stable code and a message that never contains stack traces, cryptographic details, or other internal information.
  name: T:ApiPilot.AspNetCore.ExceptionHandling.KnownExceptionType
    summary: Describes a mapping from a CLR exception type to an and a safe default message. When is true, the exception's own message is used instead of the safe default. That flag should only be true when the exception message is known to be safe for client consumption.
  name: M:ApiPilot.AspNetCore.ExceptionHandling.KnownExceptionType.#ctor(System.Type,ApiPilot.Core.Errors.ApiErrorCode,System.String,System.Boolean)
    summary: Describes a mapping from a CLR exception type to an and a safe default message. When is true, the exception's own message is used instead of the safe default. That flag should only be true when the exception message is known to be safe for client consumption.
  name: P:ApiPilot.AspNetCore.ExceptionHandling.KnownExceptionType.ExceptionType
    summary: The CLR type to match.
  name: P:ApiPilot.AspNetCore.ExceptionHandling.KnownExceptionType.Code
    summary: The error code to associate with this exception type.
  name: P:ApiPilot.AspNetCore.ExceptionHandling.KnownExceptionType.SafeMessage
    summary: A safe default message used on the wire.
  name: P:ApiPilot.AspNetCore.ExceptionHandling.KnownExceptionType.IncludeExceptionMessage
    summary: Whether to use the exception message instead of the safe default.
  name: T:ApiPilot.AspNetCore.ExceptionHandling.KnownExceptionTypes
    summary: The set of exception types that ApiPilot maps by default. Applications can extend this list through ApiExceptionOptions.AddMapping. The order of the list matters: more specific types must come before less specific ones, because matching walks the list top to bottom.
  name: P:ApiPilot.AspNetCore.ExceptionHandling.KnownExceptionTypes.Default
    summary: The default mapping table. ArgumentNullException is listed before ArgumentException because the former derives from the latter. The full default mapping, walked top to bottom until the first match: ArgumentNullException to VALIDATION_ERROR (400)ArgumentException to VALIDATION_ERROR (400)KeyNotFoundException to RESOURCE_NOT_FOUND (404)UnauthorizedAccessException to FORBIDDEN (403)InvalidOperationException to CONFLICT (409)any other exception to INTERNAL_ERROR (500) The error-code-to-status mapping may be overridden per application through ApiExceptionOptions.ErrorCodeToStatusMap.
  name: T:ApiPilot.AspNetCore.Middleware.ApiPilotContentNegotiationExtensions
    summary: Extension methods that register the ApiPilot content negotiation middleware and its options.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotContentNegotiationExtensions.AddApiPilotContentNegotiation(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.Core.Configuration.ContentNegotiationOptions})
    summary: Registers the content negotiation options.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotContentNegotiationExtensions.UseApiPilotContentNegotiation(Microsoft.AspNetCore.Builder.IApplicationBuilder)
    summary: Adds the content negotiation middleware to the pipeline. Place this after the correlation and exception middleware.
  name: T:ApiPilot.AspNetCore.Middleware.ApiPilotContentNegotiationMiddleware
    summary: Rejects requests whose Accept header does not include an acceptable response media type with HTTP 406, and requests whose Content-Type header on a body-carrying method is not acceptable with HTTP 415. Both responses use the standard ApiPilot error envelope.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotContentNegotiationMiddleware.#ctor(Microsoft.AspNetCore.Http.RequestDelegate,Microsoft.Extensions.Options.IOptions{ApiPilot.Core.Configuration.ContentNegotiationOptions},Microsoft.Extensions.Logging.ILogger{ApiPilot.AspNetCore.Middleware.ApiPilotContentNegotiationMiddleware},ApiPilot.Core.Metadata.ICorrelationIdAccessor)
    summary: Creates the middleware.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotContentNegotiationMiddleware.InvokeAsync(Microsoft.AspNetCore.Http.HttpContext)
  name: T:ApiPilot.AspNetCore.Middleware.ApiPilotCorrelationExtensions
    summary: Extension methods that register the ApiPilot correlation middleware and its supporting services.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotCorrelationExtensions.AddApiPilotCorrelation(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.Core.Metadata.CorrelationOptions})
    summary: Registers the correlation options, the default generator, the HttpContext-based accessor, and the HttpContextAccessor if needed.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotCorrelationExtensions.UseApiPilotCorrelation(Microsoft.AspNetCore.Builder.IApplicationBuilder)
    summary: Adds the correlation middleware to the pipeline. Place this early, before any middleware that needs the correlation ID.
  name: T:ApiPilot.AspNetCore.Middleware.ApiPilotCorrelationMiddleware
    summary: Reads the incoming correlation ID from the configured header, validates it, generates a replacement when required, stores the effective ID on the HttpContext, echoes it in the response header when configured, and calls the next middleware.
  name: F:ApiPilot.AspNetCore.Middleware.ApiPilotCorrelationMiddleware.CorrelationIdKey
    summary: The HttpContext.Items key under which the effective correlation ID is stored for the duration of the request.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotCorrelationMiddleware.#ctor(Microsoft.AspNetCore.Http.RequestDelegate,Microsoft.Extensions.Options.IOptions{ApiPilot.Core.Metadata.CorrelationOptions},ApiPilot.Core.Metadata.ICorrelationIdGenerator,Microsoft.Extensions.Logging.ILogger{ApiPilot.AspNetCore.Middleware.ApiPilotCorrelationMiddleware})
    summary: Creates the middleware.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotCorrelationMiddleware.InvokeAsync(Microsoft.AspNetCore.Http.HttpContext)
    summary: Executes the middleware. See the class summary for the exact behavior at each step.
  name: T:ApiPilot.AspNetCore.Middleware.ApiPilotExceptionExtensions
    summary: Extension methods that register the ApiPilot exception middleware and its supporting services.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotExceptionExtensions.AddApiPilotExceptions(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.AspNetCore.Configuration.ApiExceptionOptions})
    summary: Registers the exception mapper, the options object, and everything needed by the exception middleware. When is provided, it runs against a fresh options instance before registration.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotExceptionExtensions.UseApiPilotExceptions(Microsoft.AspNetCore.Builder.IApplicationBuilder)
    summary: Adds the exception middleware to the pipeline. Place this early in the pipeline, immediately after any security middleware that must run before business logic.
  name: T:ApiPilot.AspNetCore.Middleware.ApiPilotExceptionMiddleware
    summary: Catches exceptions that escape the endpoint pipeline, maps them to a safe , logs safely, and writes the standard envelope to the HTTP response. The HTTP status is derived from the mapped error code.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotExceptionMiddleware.#ctor(Microsoft.AspNetCore.Http.RequestDelegate,ApiPilot.AspNetCore.ExceptionHandling.IApiExceptionMapper,Microsoft.Extensions.Options.IOptions{ApiPilot.AspNetCore.Configuration.ApiExceptionOptions},Microsoft.Extensions.Logging.ILogger{ApiPilot.AspNetCore.Middleware.ApiPilotExceptionMiddleware},ApiPilot.Core.Metadata.ICorrelationIdAccessor,Microsoft.Extensions.Options.IOptions{ApiPilot.Core.Metadata.CorrelationOptions})
    summary: Creates the middleware.
  name: M:ApiPilot.AspNetCore.Middleware.ApiPilotExceptionMiddleware.InvokeAsync(Microsoft.AspNetCore.Http.HttpContext)
    summary: Executes the middleware. If a downstream exception is thrown and the response has not yet started, a mapped error response is written. If the response has already started, the exception is rethrown and the connection is aborted by the runtime.
  name: T:ApiPilot.AspNetCore.Middleware.CorrelationEnvelope
    summary: Resolves the request ID that is written into an error envelope, applying the correlation-accessor preference and the rule.
  name: M:ApiPilot.AspNetCore.Middleware.CorrelationEnvelope.ResolveRequestId(Microsoft.AspNetCore.Http.HttpContext,ApiPilot.Core.Metadata.ICorrelationIdAccessor,Microsoft.Extensions.Options.IOptions{ApiPilot.Core.Metadata.CorrelationOptions})
    summary: Resolves the request ID for the response body. Returns the correlation accessor ID when one is available, falling back to . Returns the empty string when is false.
  name: T:ApiPilot.AspNetCore.Middleware.HttpContextCorrelationIdAccessor
    summary: Reads the correlation ID stored on the current HttpContext by . Returns null when there is no current HttpContext or when the middleware did not run for the request.
  name: M:ApiPilot.AspNetCore.Middleware.HttpContextCorrelationIdAccessor.#ctor(Microsoft.AspNetCore.Http.IHttpContextAccessor)
    summary: Creates the accessor.
  name: P:ApiPilot.AspNetCore.Middleware.HttpContextCorrelationIdAccessor.RequestId
  name: T:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiExtensions
    summary: Registers the OpenAPI options and maps the OpenAPI document endpoint.
  name: M:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiExtensions.AddApiPilotOpenApi(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions})
    summary: Registers the OpenAPI options through the standard options pipeline, wires startup validation, and returns the service collection for chaining.
  name: M:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiExtensions.MapApiPilotOpenApi(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)
    summary: Maps a GET endpoint that returns the OpenAPI document at the configured path. The path is read from ApiPilotOpenApiOptions.DocumentPath.
  name: T:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions
    summary: The overridable surface for the repository-owned OpenAPI document. Every property has a sensible default and may be replaced by the application.
  name: P:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions.DocumentPath
    summary: The route path at which the OpenAPI document is served. Defaults to /openapi/v1.json. Must be an absolute route path (starting with a forward slash).
  name: P:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions.DocumentTitle
    summary: The document title written into the info object. Must not be null, empty, or whitespace. Defaults to ApiPilot API.
  name: P:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions.DocumentVersion
    summary: The document version written into the info object. Must not be null, empty, or whitespace. Defaults to 1.0.0.
  name: P:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions.IncludeErrorSchemas
    summary: When true, the standard error and validation schemas are included in the generated document. Defaults to true. Applications that do not want the error schemas in a public document set this to false.
  name: P:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions.IncludePaginationSchema
    summary: When true, the pagination schema is included in the generated document. Defaults to true.
  name: T:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptionsValidator
    summary: Validates the ApiPilotOpenApiOptions configuration at startup. Fails when the document title or version is null, empty, or whitespace, or when the document path is not an absolute route path.
  name: M:ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptionsValidator.Validate(System.String,ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions)
  name: T:ApiPilot.AspNetCore.OpenApi.ApiPilotSchemaDocument
    summary: Builds the OpenAPI document skeleton: the openapi version string, the info object, an empty paths object (the emitter fills it), and the components.schemas section derived from the options and StandardErrorSchema.
  name: F:ApiPilot.AspNetCore.OpenApi.ApiPilotSchemaDocument.OpenApiVersion
    summary: The OpenAPI specification version emitted in the document.
  name: M:ApiPilot.AspNetCore.OpenApi.ApiPilotSchemaDocument.Build(ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions)
    summary: Builds the document skeleton for the given options. The paths object is empty; the emitter adds path items.
  name: T:ApiPilot.AspNetCore.OpenApi.ApiPilotSchemaEmitter
    summary: Emits an OpenAPI 3.0.3 document from the framework ApiExplorer descriptors. The document envelope is built by ; this class adds the paths.
  name: F:ApiPilot.AspNetCore.OpenApi.ApiPilotSchemaEmitter.s_supportedMethods
    summary: The set of HTTP methods OpenAPI 3.0.3 recognizes as path-item operations. A method outside this set is represented through a vendor extension rather than emitted as an operation.
  name: M:ApiPilot.AspNetCore.OpenApi.ApiPilotSchemaEmitter.BuildDocument(Microsoft.AspNetCore.Mvc.ApiExplorer.IApiDescriptionGroupCollectionProvider,ApiPilot.AspNetCore.OpenApi.ApiPilotOpenApiOptions)
    summary: Builds the full OpenAPI document from the descriptors and options.
  name: T:ApiPilot.AspNetCore.OpenApi.StandardErrorSchema
    summary: The canonical error-response schema for the ApiPilot wire contract, derived from SPEC.md. Exposes the error envelope schema and its nested error-object schema as JsonObject values that the emitter composes into components.schemas.
  name: F:ApiPilot.AspNetCore.OpenApi.StandardErrorSchema.EnvelopeSchemaName
    summary: The name under which the error envelope schema is published in components.schemas.
  name: F:ApiPilot.AspNetCore.OpenApi.StandardErrorSchema.ErrorObjectSchemaName
    summary: The name under which the nested error object schema is published in components.schemas.
  name: F:ApiPilot.AspNetCore.OpenApi.StandardErrorSchema.FieldMapSchemaName
    summary: The name under which the field map schema is published in components.schemas.
  name: M:ApiPilot.AspNetCore.OpenApi.StandardErrorSchema.BuildEnvelopeSchema
    summary: Builds the error envelope schema: success (always false), error, and meta. Only success and error are required.
  name: M:ApiPilot.AspNetCore.OpenApi.StandardErrorSchema.BuildErrorObjectSchema
    summary: Builds the nested error object schema: code, message, and an optional fields map. Code and message are required.
  name: M:ApiPilot.AspNetCore.OpenApi.StandardErrorSchema.BuildFieldMapSchema
    summary: Builds the field map schema: an object whose values are arrays of message strings. Present only for validation failures.
  name: T:ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitExtensions
    summary: Registers the rate-limit rejection options and their startup validator. Call this to customize . The registration is fail-closed: an invalid option value prevents the host from starting.
  name: M:ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitExtensions.AddApiPilotRateLimitRejection(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitOptions})
    summary: Registers through the standard options pipeline, wires startup validation, and returns the service collection for chaining.
  name: T:ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitOptions
    summary: The overridable surface for the ApiPilot rate-limit rejection. Every property has a sensible default and may be replaced by the application.
  name: P:ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitOptions.StatusCode
    summary: The HTTP status code written for a rate-limit rejection. Defaults to 429 (Too Many Requests), the SPEC.md mapping for RATE_LIMITED. Must be in the range 400-599.
  name: P:ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitOptions.Message
    summary: The safe message written in the error envelope. Defaults to a fixed ApiPilot string. SPEC.md defines no normative message for RATE_LIMITED, so this is an ApiPilot default, not a wire contract. Must not be null, empty, or whitespace.
  name: P:ApiPilot.AspNetCore.RateLimiting.ApiPilotRateLimitOptions.EmitRetryAfter
    summary: When true, a Retry-After header is emitted if (and only if) the platform rate-limit lease supplies Retry-After metadata. ApiPilot never invents a Retry-After value. Defaults to true.
  name: T:ApiPilot.AspNetCore.RateLimiting.RateLimitDiagnosticsHook
    summary: The rate-limiter OnRejected handler. Writes the standard RATE_LIMITED error envelope through , emits the apipilot.ratelimit.rejected metric and a sanitized structured log event, and passes through a platform-supplied Retry-After value.
  name: M:ApiPilot.AspNetCore.RateLimiting.RateLimitDiagnosticsHook.HandleAsync(Microsoft.AspNetCore.RateLimiting.OnRejectedContext,System.Threading.CancellationToken)
    summary: Handles a rate-limiter rejection. Writes the standard error envelope and emits the diagnostics. Assign this method to RateLimiterOptions.OnRejected.
  name: T:ApiPilot.AspNetCore.RateLimiting.RateLimitReasonCodes
    summary: The stable reason-code constants used as the reason tag value on the apipilot.ratelimit.rejected metric. These are diagnostic codes, not wire error codes. The wire error code is RATE_LIMITED.
  name: F:ApiPilot.AspNetCore.RateLimiting.RateLimitReasonCodes.None
    summary: No specific reason was supplied by the platform lease.
  name: F:ApiPilot.AspNetCore.RateLimiting.RateLimitReasonCodes.LimitExceeded
    summary: The configured permit limit was exceeded.
  name: F:ApiPilot.AspNetCore.RateLimiting.RateLimitReasonCodes.QueueLimit
    summary: The configured queue limit was exceeded.
  name: F:ApiPilot.AspNetCore.RateLimiting.RateLimitReasonCodes.Unknown
    summary: A denial reason that ApiPilot does not recognize.
  name: T:ApiPilot.AspNetCore.Results.ApiPilotResultsExtensions
    summary: Extension methods that convert ApiPilot responses into values suitable for returning from ASP.NET Core minimal API endpoints.
  name: M:ApiPilot.AspNetCore.Results.ApiPilotResultsExtensions.ToResult(ApiPilot.Core.Responses.ApiResponse)
    summary: Converts a non-generic response into an .
  name: M:ApiPilot.AspNetCore.Results.ApiPilotResultsExtensions.ToResult`1(ApiPilot.Core.Responses.ApiResponse{`0})
    summary: Converts a generic response into an .
  name: M:ApiPilot.AspNetCore.Results.ApiPilotResultsExtensions.ToResult(ApiPilot.Core.Errors.ErrorResponse)
    summary: Converts an error response into an . The HTTP status code is derived from the error code using the ApiPilot error code table.
  name: M:ApiPilot.AspNetCore.Results.ApiPilotResultsExtensions.ToPagedResult`1(ApiPilot.Core.Pagination.PagedResult{`0},ApiPilot.Core.Metadata.ResponseMetadata)
    summary: Converts a paged result plus response metadata into an carrying the standard paginated envelope.
  name: M:ApiPilot.AspNetCore.Results.ApiPilotResultsExtensions.ToResult`1(ApiPilot.Core.Responses.PagedApiResponse{``0})
    summary: Converts a paginated response into an . This overload mirrors the ToResult extension on ApiResponse and ApiResponse<T> for call sites that already hold the envelope.
  name: T:ApiPilot.AspNetCore.Results.ApiResponseHttpMapper
    summary: Maps the transport-neutral enum from ApiPilot.Core to the corresponding HTTP status code. This is the single place in ApiPilot where the core categories are translated to HTTP.
  name: M:ApiPilot.AspNetCore.Results.ApiResponseHttpMapper.Map(ApiPilot.Core.Responses.ApiResponseStatus)
    summary: Returns the HTTP status code for the given response category.
  name: T:ApiPilot.AspNetCore.Results.ApiResponseResult
    summary: An that writes a non-generic envelope to the HTTP response. Used for NoContent and any other success case that carries no payload.
  name: P:ApiPilot.AspNetCore.Results.ApiResponseResult.Response
    summary: The wrapped response. Exposed internally for test inspection.
  name: M:ApiPilot.AspNetCore.Results.ApiResponseResult.#ctor(ApiPilot.Core.Responses.ApiResponse)
    summary: Creates a result from the given non-generic response.
  name: M:ApiPilot.AspNetCore.Results.ApiResponseResult.ExecuteAsync(Microsoft.AspNetCore.Http.HttpContext)
  name: T:ApiPilot.AspNetCore.Results.ApiResponseResult`1
    summary: An that writes a generic envelope to the HTTP response. The payload is serialized using the minimal API JSON options configured through AddApiPilotJson.
  name: P:ApiPilot.AspNetCore.Results.ApiResponseResult`1.Response
    summary: The wrapped response. Exposed internally for test inspection.
  name: M:ApiPilot.AspNetCore.Results.ApiResponseResult`1.#ctor(ApiPilot.Core.Responses.ApiResponse{`0})
    summary: Creates a result from the given response.
  name: M:ApiPilot.AspNetCore.Results.ApiResponseResult`1.ExecuteAsync(Microsoft.AspNetCore.Http.HttpContext)
  name: T:ApiPilot.AspNetCore.Results.ErrorResponseResult
    summary: An that writes an to the HTTP response. The HTTP status code is derived from the error code using the ApiPilot error code table documented in SPEC.md.
  name: P:ApiPilot.AspNetCore.Results.ErrorResponseResult.Response
    summary: The wrapped error response. Exposed internally for test inspection.
  name: M:ApiPilot.AspNetCore.Results.ErrorResponseResult.#ctor(ApiPilot.Core.Errors.ErrorResponse,ApiPilot.AspNetCore.Configuration.ApiExceptionOptions)
    summary: Creates a result from the given error response.
  name: M:ApiPilot.AspNetCore.Results.ErrorResponseResult.ExecuteAsync(Microsoft.AspNetCore.Http.HttpContext)
  name: M:ApiPilot.AspNetCore.Results.ErrorResponseResult.ExecuteResultAsync(Microsoft.AspNetCore.Mvc.ActionContext)
  name: T:ApiPilot.AspNetCore.Results.PagedResponseResult`1
    summary: An and that writes a envelope to the HTTP response. The HTTP status is read from the effective pagination options resolved for the request (global plus per-endpoint overrides), falling back to the globally configured (default 200) when the pagination filter did not run. The envelope is serialized with the shared Microsoft.AspNetCore.Http.Json.JsonOptions configuration applied by AddApiPilotJson, for both the IResult and IActionResult entry points.
  name: P:ApiPilot.AspNetCore.Results.PagedResponseResult`1.Response
    summary: The wrapped response. Exposed internally for test inspection.
  name: M:ApiPilot.AspNetCore.Results.PagedResponseResult`1.#ctor(ApiPilot.Core.Responses.PagedApiResponse{`0})
    summary: Creates a result from the given paginated response.
  name: M:ApiPilot.AspNetCore.Results.PagedResponseResult`1.ExecuteAsync(Microsoft.AspNetCore.Http.HttpContext)
  name: M:ApiPilot.AspNetCore.Results.PagedResponseResult`1.ExecuteResultAsync(Microsoft.AspNetCore.Mvc.ActionContext)
  name: T:ApiPilot.AspNetCore.Serialization.DateSerializationMode
    summary: How date and time values are serialized in ApiPilot JSON responses.
  name: F:ApiPilot.AspNetCore.Serialization.DateSerializationMode.Iso8601
    summary: Dates are serialized as ISO 8601 strings, for example "2026-09-21T14:30:00Z" for DateTimeOffset, or "2026-09-21T14:30:00" for DateTime. This is the default. It is unambiguous, timezone-aware, and readable.
  name: F:ApiPilot.AspNetCore.Serialization.DateSerializationMode.UnixTimeSeconds
    summary: Dates are serialized as Unix epoch seconds (integer). Some clients and some legacy systems prefer this form. It is compact but less readable and it loses sub-second precision.
  name: T:ApiPilot.AspNetCore.Serialization.EnumSerializationMode
    summary: How enum values are serialized in ApiPilot JSON responses.
  name: F:ApiPilot.AspNetCore.Serialization.EnumSerializationMode.AsString
    summary: Enums are serialized as their names, for example "Confirmed". This is the default. It is more readable and it is stable if the underlying enum ordinals change over time.
  name: F:ApiPilot.AspNetCore.Serialization.EnumSerializationMode.Number
    summary: Enums are serialized as their underlying integer values, for example 0. Use this when a strict numeric wire contract is required.
  name: T:ApiPilot.AspNetCore.Serialization.JsonSerializationExtensions
    summary: Extension methods that configure ApiPilot JSON conventions on the ASP.NET Core JSON serializers. Two overloads are provided: one for applications that use MVC controllers and one for applications that use minimal APIs only. Both register the ApiPilot JSON options through the standard options pipeline so the configuration reaches every consumer, and both configure the minimal API JSON serializer because that is where HTTP responses are serialized for both models.
  name: M:ApiPilot.AspNetCore.Serialization.JsonSerializationExtensions.AddApiPilotJson(Microsoft.Extensions.DependencyInjection.IMvcBuilder,System.Action{ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions})
    summary: Applies ApiPilot JSON conventions through the MVC builder. This overload registers the options through the service collection and additionally configures the MVC JSON serializer. When is provided, it runs through the options pipeline so the configured instance is the one every consumer resolves.
  name: M:ApiPilot.AspNetCore.Serialization.JsonSerializationExtensions.AddApiPilotJson(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions})
    summary: Applies ApiPilot JSON conventions directly to the service collection. This overload is appropriate for applications that use only minimal APIs, which do not have an MVC builder. It registers the options through the standard options pipeline and configures the minimal API JSON serializer to read from the pipeline. When is provided, it runs through the pipeline so the configured instance is the one every consumer resolves.
  name: T:ApiPilot.AspNetCore.Serialization.JsonSerializerConfigurator
    summary: Applies ApiPilot JSON conventions from an instance to a instance. The method is idempotent with respect to converter registration: calling it more than once with the same options does not add duplicate converters.
  name: M:ApiPilot.AspNetCore.Serialization.JsonSerializerConfigurator.Configure(System.Text.Json.JsonSerializerOptions,ApiPilot.AspNetCore.Configuration.ApiPilotJsonOptions)
    summary: Applies the given options to the target serializer options. The target is mutated in place. Converters are registered only if an instance of the same converter type is not already present.
  name: T:ApiPilot.AspNetCore.Serialization.UnixSecondsDateTimeConverter
    summary: Serializes as Unix epoch seconds (a JSON number). Reading converts the number back to a UTC DateTime. Sub-second precision is lost; use ISO 8601 (the default) when millisecond precision matters.
  name: M:ApiPilot.AspNetCore.Serialization.UnixSecondsDateTimeConverter.Read(System.Text.Json.Utf8JsonReader@,System.Type,System.Text.Json.JsonSerializerOptions)
  name: M:ApiPilot.AspNetCore.Serialization.UnixSecondsDateTimeConverter.Write(System.Text.Json.Utf8JsonWriter,System.DateTime,System.Text.Json.JsonSerializerOptions)
  name: T:ApiPilot.AspNetCore.Serialization.UnixSecondsDateTimeOffsetConverter
    summary: Serializes as Unix epoch seconds (a JSON number). Reading converts the number back to a UTC DateTimeOffset. Sub-second precision is lost; use ISO 8601 (the default) when millisecond precision matters.
  name: M:ApiPilot.AspNetCore.Serialization.UnixSecondsDateTimeOffsetConverter.Read(System.Text.Json.Utf8JsonReader@,System.Type,System.Text.Json.JsonSerializerOptions)
  name: M:ApiPilot.AspNetCore.Serialization.UnixSecondsDateTimeOffsetConverter.Write(System.Text.Json.Utf8JsonWriter,System.DateTimeOffset,System.Text.Json.JsonSerializerOptions)
  name: T:ApiPilot.AspNetCore.Validation.ApiPilotInvalidModelStateResponseFactory
    summary: Produces the standard ApiPilot validation envelope when MVC has already determined that ModelState is invalid for a controller marked with [ApiController]. Wired into ApiBehaviorOptions by AddApiPilotControllers.
  name: M:ApiPilot.AspNetCore.Validation.ApiPilotInvalidModelStateResponseFactory.Create(Microsoft.AspNetCore.Mvc.ActionContext)
    summary: Builds the validation envelope for the given ActionContext. This is the method that is assigned to ApiBehaviorOptions.InvalidModelStateResponseFactory.
  name: T:ApiPilot.AspNetCore.Validation.ApiPilotValidateAttribute
    summary: Applies the ApiPilot validation filter to a controller action or to every action in a controller. The filter checks ModelState before the action runs and, when the model state is invalid, writes a standard VALIDATION_ERROR envelope without invoking the action.
  name: M:ApiPilot.AspNetCore.Validation.ApiPilotValidateAttribute.#ctor
    summary: Creates the attribute. The framework resolves the underlying filter from DI on each request.
  name: T:ApiPilot.AspNetCore.Validation.ApiPilotValidationEndpointFilter
    summary: A minimal API endpoint filter that runs an application-supplied validation callback before the endpoint handler. If the callback returns one or more field errors, the filter short-circuits the pipeline and writes a standard VALIDATION_ERROR envelope. If the callback returns an empty list, the handler runs normally.
  name: M:ApiPilot.AspNetCore.Validation.ApiPilotValidationEndpointFilter.#ctor(System.Func{Microsoft.AspNetCore.Http.HttpContext,System.Collections.Generic.IReadOnlyList{ApiPilot.Core.Errors.ApiErrorField}})
    summary: Creates a filter with the given validation callback.
  name: M:ApiPilot.AspNetCore.Validation.ApiPilotValidationEndpointFilter.InvokeAsync(Microsoft.AspNetCore.Http.EndpointFilterInvocationContext,Microsoft.AspNetCore.Http.EndpointFilterDelegate)
  name: T:ApiPilot.AspNetCore.Validation.ApiPilotValidationEndpointExtensions
    summary: Extension methods that attach the ApiPilot validation filter to a minimal API route handler. Two forms are provided: a raw callback that returns ApiErrorField values directly, and a convenience callback that returns raw key/message pairs and is normalized using the configured KeyTransform from ApiPilotValidationOptions.
  name: M:ApiPilot.AspNetCore.Validation.ApiPilotValidationEndpointExtensions.WithApiPilotValidation``1(`0,System.Func{Microsoft.AspNetCore.Http.HttpContext,System.Collections.Generic.IReadOnlyList{ApiPilot.Core.Errors.ApiErrorField}})
    summary: Attaches a validation filter using a callback that returns ApiErrorField values. The callback receives the HttpContext and returns field errors, or an empty list when the request is valid. Key transformation, if any, is the responsibility of the callback.
  name: M:ApiPilot.AspNetCore.Validation.ApiPilotValidationEndpointExtensions.WithApiPilotValidation`1(``0,System.Func{Microsoft.AspNetCore.Http.HttpContext,System.Collections.Generic.IReadOnlyDictionary{System.String,System.Collections.Generic.IReadOnlyList{System.String}}})
summary: Attaches a validation filter using a callback that returns raw key to messages pairs. The keys are normalized using the KeyTransform configured in ApiPilotValidationOptions, falling back to FieldKeyNormalizer.Normalize when no transform is configured.
name: T:ApiPilot.AspNetCore.Validation.ApiPilotValidationFilter
summary: MVC action filter that checks ModelState before the action runs. When the model state is invalid, the filter short-circuits the pipeline and writes a standard VALIDATION_ERROR envelope. Field keys are normalized using the transform configured in ApiPilotValidationOptions, or the default FieldKeyNormalizer when no transform was configured.
name: M:ApiPilot.AspNetCore.Validation.ApiPilotValidationFilter.#ctor(Microsoft.Extensions.Options.IOptions{ApiPilot.AspNetCore.Configuration.ApiPilotValidationOptions},Microsoft.Extensions.Options.IOptions{ApiPilot.AspNetCore.Configuration.ApiExceptionOptions},Microsoft.Extensions.Options.IOptions{ApiPilot.Core.Metadata.CorrelationOptions})
summary: Creates the filter, resolving the effective key transform once.
name: M:ApiPilot.AspNetCore.Validation.ApiPilotValidationFilter.OnActionExecuting(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext)
name: M:ApiPilot.AspNetCore.Validation.ApiPilotValidationFilter.OnActionExecuted(Microsoft.AspNetCore.Mvc.Filters.ActionExecutedContext)
name: T:ApiPilot.AspNetCore.Validation.FieldKeyNormalizer
summary: Default key normalizer for validation field names. Converts the various key formats produced by ASP.NET Core model binding into a single canonical form: lowercase camelCase segments, index notation preserved in brackets.
name: M:ApiPilot.AspNetCore.Validation.FieldKeyNormalizer.Normalize(System.String)
summary: Normalizes a field key into camelCase with bracket-preserved indices.
name: T:ApiPilot.AspNetCore.Validation.ModelStateAdapter
summary: Converts entries into a list of values suitable for the ApiPilot validation response. Fields whose transformed keys collide are merged, and the result is sorted ordinally by key.
name: M:ApiPilot.AspNetCore.Validation.ModelStateAdapter.ToErrors(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary)
summary: Converts the model state to a list of field errors using the default key normalizer. This is equivalent to calling the two-argument overload with a null key transform.
name: M:ApiPilot.AspNetCore.Validation.ModelStateAdapter.ToErrors(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary,System.Func{System.String,System.String})
summary: Converts the model state to a list of field errors. When is null, the default camelCase normalizer is used. The transform receives the raw ModelState key and returns the key that appears in the response.
name: T:ApiPilot.AspNetCore.Validation.ValidationKeyTransforms
summary: Resolves the effective field key transform from ApiPilotValidationOptions. This is the single source of truth for the precedence rule: the configured KeyTransform when present, otherwise the default FieldKeyNormalizer.Normalize. Every ApiPilot validation entry point resolves the transform through this helper so that the two paths (action filter and [ApiController] response factory) cannot drift.
name: M:ApiPilot.AspNetCore.Validation.ValidationKeyTransforms.Resolve(ApiPilot.AspNetCore.Configuration.ApiPilotValidationOptions)
summary: Returns the effective key transform for the given options.

=== PACKAGE: apipilot.security v1.0.6 ===
XML: C:\Users\HP\.nuget\packages\apipilot.security\1.0.6\lib\net10.0\apipilot.security.xml
Total members: 283
name: T:ApiPilot.Security.Configuration.CookieProfileOptionsValidator
summary: Validates the CookieProfileOptions configuration at startup. Fails when the NamePrefix is not one of the defined prefixes, when the effective name of any profile is empty or contains a character forbidden by RFC 6265, when a Path is empty or does not start with a slash, when a Domain is set but not a valid hostname, when a SameSite value is not a defined member, when SameSite=None is set without Secure, or when the RFC 6265bis prefix rules are violated.
name: M:ApiPilot.Security.Configuration.CookieProfileOptionsValidator.Validate(System.String,ApiPilot.Security.Cookies.CookieProfileOptions)
name: T:ApiPilot.Security.Configuration.CsrfOptionsValidator
summary: Validates the CsrfOptions configuration at startup. Fails when the header name is empty, when the bootstrap path is empty or does not start with a slash, when the missing-header code is empty, when the protected-methods set is empty, or when the CodeMapping does not cover every non-Ok CsrfTokenParseResult member.
name: M:ApiPilot.Security.Configuration.CsrfOptionsValidator.Validate(System.String,ApiPilot.Security.Csrf.CsrfOptions)
name: T:ApiPilot.Security.Configuration.FetchMetadataOptionsValidator
summary: Validates the FetchMetadataOptions configuration at startup. When the profile is Off the inner checks are skipped; the policy is disabled. When the profile is Compat or Strict, the allow-lists must not be empty and the profile must be a defined member. Under Strict, cross-site must not be in AllowedSiteValues.
name: M:ApiPilot.Security.Configuration.FetchMetadataOptionsValidator.Validate(System.String,ApiPilot.Security.Origin.FetchMetadataOptions)
name: T:ApiPilot.Security.Configuration.OriginPolicyOptionsValidator
summary: Validates the OriginPolicyOptions configuration at startup. Fails when the policy is enabled and no request could ever pass, when a configured origin is malformed, when the match mode is SameSite (not implemented), or when the rejection code is empty.
name: M:ApiPilot.Security.Configuration.OriginPolicyOptionsValidator.Validate(System.String,ApiPilot.Security.Origin.OriginPolicyOptions)
name: T:ApiPilot.Security.Cookies.ApiPilotCookiesExtensions
summary: Service collection extensions that register the cookie profile options and the startup validator.
name: M:ApiPilot.Security.Cookies.ApiPilotCookiesExtensions.AddApiPilotCookies(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.Security.Cookies.CookieProfileOptions})
summary: Registers the cookie profile options and the startup validator.
name: T:ApiPilot.Security.Cookies.AuthenticationCookieProfile
summary: The default authentication and session cookie profiles. Both set Secure, HttpOnly, and a narrow SameSite value. The authentication profile uses SameSite=Lax so top-level navigations carry the cookie. The session profile uses SameSite=Strict for the strongest same-site restriction.
name: P:ApiPilot.Security.Cookies.AuthenticationCookieProfile.Default
summary: The default authentication cookie profile. Secure, HttpOnly, SameSite=Lax, Path=/, no Domain (host-only). The base name is "auth"; the effective name is NamePrefix + "auth".
name: P:ApiPilot.Security.Cookies.AuthenticationCookieProfile.SessionDefault
summary: The default session cookie profile. Secure, HttpOnly, SameSite=Strict, Path=/, no Domain (host-only). The base name is "session"; the effective name is NamePrefix + "session".
name: T:ApiPilot.Security.Cookies.CookieProfile
summary: A value object describing a cookie profile. The profile carries the base name without a prefix, the two security flags, the SameSite value, the path, and the optional domain. It does not carry the cookie value and is never used to set a cookie. ApiPilot validates the profile; the application applies it to its own cookie configuration.
name: P:ApiPilot.Security.Cookies.CookieProfile.Name
summary: The base cookie name, without any prefix. Must be non-empty and must not contain any of the characters that RFC 6265 forbids in a cookie name (",", ";", space, double quote, backslash, or a control character).
name: P:ApiPilot.Security.Cookies.CookieProfile.Secure
summary: Whether the cookie is marked Secure. When true, the browser sends the cookie only over HTTPS. Required for cookies whose effective name starts with **Host- or **Secure-, and required when SameSite is None.
name: P:ApiPilot.Security.Cookies.CookieProfile.HttpOnly
summary: Whether the cookie is marked HttpOnly. When true, browser JavaScript cannot read the cookie value. Required for cookies that carry a credential. When false, the value is readable by any script on the origin and is exposed to XSS.
name: P:ApiPilot.Security.Cookies.CookieProfile.SameSite
summary: The SameSite attribute value. See CookieSameSite for the defined values and their trade-offs.
name: P:ApiPilot.Security.Cookies.CookieProfile.Path
summary: The cookie path. Must be non-empty and must start with a slash. Defaults to "/" which is the widest possible scope. Choose the narrowest path that serves the cookie purpose.
name: P:ApiPilot.Security.Cookies.CookieProfile.Domain
summary: The cookie domain. When null, the cookie is host-only, which is the strongest setting. When set, the value must be a valid hostname without a scheme, path, port, or whitespace.
name: T:ApiPilot.Security.Cookies.CookieProfileOptions
summary: Options that carry the cookie profiles the host validates at startup. Every profile is validated against the security contract in SPEC.md. An invalid profile fails the host startup.
name: P:ApiPilot.Security.Cookies.CookieProfileOptions.NamePrefix
summary: The prefix applied to every cookie name. Defaults to the empty string (no prefix). The defined values are "", "**Host-", and "**Secure-". Other values are rejected at startup.
name: P:ApiPilot.Security.Cookies.CookieProfileOptions.AuthenticationProfile
summary: The authentication cookie profile. Defaults to Secure, HttpOnly, SameSite=Lax, Path=/. An application that needs different values replaces the profile.
name: P:ApiPilot.Security.Cookies.CookieProfileOptions.SessionProfile
summary: The session cookie profile. Defaults to Secure, HttpOnly, SameSite=Strict, Path=/. An application that needs different values replaces the profile.
name: P:ApiPilot.Security.Cookies.CookieProfileOptions.CsrfProfile
summary: The CSRF double-submit cookie profile. Defaults to Secure, HttpOnly=false (readable by JavaScript), SameSite=Lax. The profile is only meaningful when the application uses the double-submit pattern. Applications that hold the CSRF token in memory do not set this profile.
name: T:ApiPilot.Security.Cookies.CookieProfileValidator
summary: Validates a single cookie profile against the security contract in SPEC.md. The validator is a pure function. It adds a failure message for each violated rule to the caller-supplied list and never throws for a validation failure.
name: M:ApiPilot.Security.Cookies.CookieProfileValidator.Validate(System.String,ApiPilot.Security.Cookies.CookieProfile,System.Collections.Generic.IList{System.String})
summary: Validates the profile against the effective name. The effective name is the composed CookieProfileOptions.NamePrefix + the profile Name.
name: T:ApiPilot.Security.Cookies.CookieSameSite
summary: The SameSite attribute value for a cookie profile. Mirrors the three values defined by RFC 6265bis. ApiPilot defines its own enum so the profile value object does not depend on the ASP.NET Core SameSiteMode type. The application converts at apply time.
name: F:ApiPilot.Security.Cookies.CookieSameSite.Unspecified
summary: The SameSite attribute is not set. Some older clients default to Lax when the attribute is absent; others treat the cookie as cross-site. The setting is not recommended and is not the default for any ApiPilot profile.
name: F:ApiPilot.Security.Cookies.CookieSameSite.Lax
summary: The browser sends the cookie on same-site requests and on top-level cross-site navigations. The default for the authentication cookie profile.
name: F:ApiPilot.Security.Cookies.CookieSameSite.Strict
summary: The browser sends the cookie only on same-site requests. The default for the session cookie profile. The strongest of the three values, but it can break cross-site redirect flows.
name: F:ApiPilot.Security.Cookies.CookieSameSite.None
summary: The browser sends the cookie on same-site and cross-site requests. The value requires Secure=true. The weakest of the three values and the reason the validator exists.
name: T:ApiPilot.Security.Cookies.CsrfCookieProfile
summary: The default CSRF double-submit cookie profile. The profile is provided for applications whose legacy clients cannot hold a CSRF request token in memory and must rely on the double-submit pattern. Applications that use the in-memory CSRF token (the primary API in this library) do not need a CSRF cookie at all.
name: P:ApiPilot.Security.Cookies.CsrfCookieProfile.Default
summary: The default CSRF double-submit cookie profile. Secure, HttpOnly=false (readable by JavaScript), SameSite=Lax, Path=/, no Domain (host-only). The base name is "csrf"; the effective name is NamePrefix + "csrf".
name: T:ApiPilot.Security.Cookies.HostPrefixValidator
summary: Validates the RFC 6265bis prefix rules on a cookie name. The effective name is the NamePrefix from CookieProfileOptions composed with the base Name from the profile. This class validates the effective name and the profile attributes together, not the prefix in isolation.
name: F:ApiPilot.Security.Cookies.HostPrefixValidator.HostPrefix
summary: The RFC 6265bis **Host- prefix.
name: F:ApiPilot.Security.Cookies.HostPrefixValidator.SecurePrefix
summary: The RFC 6265bis **Secure- prefix.
name: M:ApiPilot.Security.Cookies.HostPrefixValidator.Validate(System.String,ApiPilot.Security.Cookies.CookieProfile,System.Collections.Generic.IList{System.String})
summary: Validates the prefix rules on the effective name and the profile attributes. Adds a failure message for each violated rule to the failures list.
name: M:ApiPilot.Security.Cookies.HostPrefixValidator.IsDefinedPrefix(System.String)
summary: Returns true when the given prefix is one of the defined prefixes or the empty string. Used by the options validator to reject unknown prefixes.
name: T:ApiPilot.Security.Csrf.ApiPilotSkipCsrfAttribute
summary: Marks an endpoint as exempt from CSRF protection. The endpoint bypasses the middleware regardless of the request method and the global ProtectedMethods set. The attribute is ignored when [ApiPilotRequireCsrf] is also present; Require wins.
name: M:ApiPilot.Security.Csrf.ApiPilotSkipCsrfAttribute.PopulateMetadata(System.Reflection.MethodInfo,Microsoft.AspNetCore.Builder.EndpointBuilder)
name: T:ApiPilot.Security.Csrf.ApiPilotRequireCsrfAttribute
summary: Marks an endpoint as explicitly protected by CSRF validation. The endpoint is enforced regardless of the request method, the global ProtectedMethods set, and any [ApiPilotSkipCsrf] attribute. This makes [ApiPilotRequireCsrf] on a safe method (for example GET) enforce protection.
name: M:ApiPilot.Security.Csrf.ApiPilotRequireCsrfAttribute.PopulateMetadata(System.Reflection.MethodInfo,Microsoft.AspNetCore.Builder.EndpointBuilder)
name: T:ApiPilot.Security.Csrf.CsrfBindingFailureReason
summary: The reason a CSRF binding could not be resolved for the current request. A binding failure is a normal, expected outcome. The library never silently generates an anonymous binding; a failure here means the protected request cannot be validated, so the request is rejected with the appropriate error code.
name: F:ApiPilot.Security.Csrf.CsrfBindingFailureReason.None
summary: No binding failure occurred. This value is not returned by a provider; it exists so that the enum has an explicit success value and so that default-constructed reason values are meaningful.
name: F:ApiPilot.Security.Csrf.CsrfBindingFailureReason.NoSubject
summary: The current request is not authenticated and has no stable subject claim. Pre-auth issuance is only possible when the application configured a pre-auth binding source; without one, no binding can be produced for an unauthenticated request.
name: F:ApiPilot.Security.Csrf.CsrfBindingFailureReason.NoSession
summary: The current request has no established session. A server-managed session is a valid binding source only after the session has been established; a request-scoped placeholder would not survive across the issuance request and the validation request, so it is not used.
name: F:ApiPilot.Security.Csrf.CsrfBindingFailureReason.NoConfiguredSource
summary: No binding source is available and no pre-auth source is configured. This is the fail-closed default for an unauthenticated request when the application has not opted in to pre-auth issuance.
name: F:ApiPilot.Security.Csrf.CsrfBindingFailureReason.ProviderFailure
summary: A configured binding source ran but failed to produce a value. This includes a custom ICsrfBindingProvider that returned false and a pre-auth source delegate that returned null or an empty value.
name: T:ApiPilot.Security.Csrf.CsrfBindingProvider
summary: The default CSRF binding provider. Resolves a stable, non-secret binding from the current request using a fixed resolution order: subject claim, session, then the configured pre-authentication source. When no source produces a binding, the provider returns false with a specific failure reason. It never generates a binding silently.
name: M:ApiPilot.Security.Csrf.CsrfBindingProvider.#ctor(ApiPilot.Security.Csrf.CsrfOptions)
summary: Creates the provider.
name: M:ApiPilot.Security.Csrf.CsrfBindingProvider.TryGetBinding(Microsoft.AspNetCore.Http.HttpContext,System.String@,ApiPilot.Security.Csrf.CsrfBindingFailureReason@)
name: T:ApiPilot.Security.Csrf.CsrfBootstrapEndpoint
summary: The handler logic for the CSRF bootstrap endpoint. The endpoint is a GET that returns { "token": "..." } in the response body. It issues a fresh token bound to the current request's binding. When no binding can be resolved, the endpoint responds with the standard ApiPilot error envelope and HTTP 403.
name: M:ApiPilot.Security.Csrf.CsrfBootstrapEndpoint.HandleAsync(Microsoft.AspNetCore.Http.HttpContext,ApiPilot.Security.Csrf.ICsrfService,ApiPilot.Security.Csrf.CsrfBootstrapOptions,ApiPilot.Core.Metadata.ICorrelationIdAccessor)
summary: Handles a GET request to the bootstrap path.
name: T:ApiPilot.Security.Csrf.CsrfBootstrapResponse
summary: The wire shape of the CSRF bootstrap response. A bare object with a single token string. The shape is fixed by SPEC.md. The property name is pinned with JsonPropertyName so the wire output does not depend on any naming policy the serializer happens to apply.
name: M:ApiPilot.Security.Csrf.CsrfBootstrapResponse.#ctor(System.String)
summary: Creates a bootstrap response.
name: P:ApiPilot.Security.Csrf.CsrfBootstrapResponse.Token
summary: The CSRF request token. Pinned to the lowercase wire key "token".
name: T:ApiPilot.Security.Csrf.CsrfBootstrapJsonContext
summary: Source-generated JSON context for the bootstrap response. Avoids reflection-based serialization on the hot path.
name: P:ApiPilot.Security.Csrf.CsrfBootstrapJsonContext.CsrfBootstrapResponse
summary: Defines the source generated JSON serialization contract metadata for a given type.
name: P:ApiPilot.Security.Csrf.CsrfBootstrapJsonContext.String
summary: Defines the source generated JSON serialization contract metadata for a given type.
name: P:ApiPilot.Security.Csrf.CsrfBootstrapJsonContext.Default
summary: The default associated with a default instance.
name: P:ApiPilot.Security.Csrf.CsrfBootstrapJsonContext.GeneratedSerializerOptions
summary: The source-generated options associated with this context.
name: M:ApiPilot.Security.Csrf.CsrfBootstrapJsonContext.#ctor
name: M:ApiPilot.Security.Csrf.CsrfBootstrapJsonContext.#ctor(System.Text.Json.JsonSerializerOptions)
name: M:ApiPilot.Security.Csrf.CsrfBootstrapJsonContext.GetTypeInfo(System.Type)
name: T:ApiPilot.Security.Csrf.CsrfBootstrapExtensions
summary: Endpoint routing extensions that register the CSRF bootstrap endpoint. The endpoint is a GET that responds with a bare { "token": "..." } body. The path is taken from CsrfOptions.BootstrapPath.
name: M:ApiPilot.Security.Csrf.CsrfBootstrapExtensions.MapApiPilotCsrf(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)
summary: Maps the CSRF bootstrap endpoint on the configured path.
name: T:ApiPilot.Security.Csrf.CsrfBootstrapOptions
summary: Bootstrap endpoint configuration. Two Option D points: the cache control header value and whether the endpoint is enabled. The response property name and the response shape are fixed by SPEC.md and are not overridable.
name: P:ApiPilot.Security.Csrf.CsrfBootstrapOptions.CacheControl
summary: The Cache-Control header value set on the bootstrap response. Defaults to "no-store" so that intermediaries do not cache the token. An application that has a specific cache policy for the endpoint sets a different value.
name: P:ApiPilot.Security.Csrf.CsrfBootstrapOptions.Enabled
summary: Whether the bootstrap endpoint is enabled. Defaults to true. When false, MapApiPilotCsrf registers nothing.
name: T:ApiPilot.Security.Csrf.CsrfPolicy
summary: The endpoint-level CSRF policy. Set by the [ApiPilotSkipCsrf] and [ApiPilotRequireCsrf] attributes and read by the middleware. The precedence rule is: Require beats Skip beats the global ProtectedMethods set.
name: F:ApiPilot.Security.Csrf.CsrfPolicy.UseGlobal
summary: The endpoint uses the global policy. This is the default when no attribute is present. A protected method is enforced, a safe method passes through.
name: F:ApiPilot.Security.Csrf.CsrfPolicy.Require
summary: The endpoint is explicitly protected. Enforced regardless of the request method, the global ProtectedMethods set, and any [ApiPilotSkipCsrf] attribute. This makes [ApiPilotRequireCsrf] on a safe method (for example GET) enforce protection.
name: F:ApiPilot.Security.Csrf.CsrfPolicy.Skip
summary: The endpoint is explicitly exempt. Bypassed regardless of the request method and the global ProtectedMethods set. Ignored when [ApiPilotRequireCsrf] is also present.
name: T:ApiPilot.Security.Csrf.CsrfEndpointMetadata
summary: The endpoint metadata attached by the CSRF protection attributes. The middleware reads the metadata from the endpoint and applies the policy. Only one instance is meaningful per endpoint; the last attribute wins when both are present, which is the Require policy.
name: M:ApiPilot.Security.Csrf.CsrfEndpointMetadata.#ctor(ApiPilot.Security.Csrf.CsrfPolicy)
summary: The endpoint metadata attached by the CSRF protection attributes. The middleware reads the metadata from the endpoint and applies the policy. Only one instance is meaningful per endpoint; the last attribute wins when both are present, which is the Require policy.
name: P:ApiPilot.Security.Csrf.CsrfEndpointMetadata.Policy
summary: The endpoint CSRF policy.
name: T:ApiPilot.Security.Csrf.CsrfEndpointPolicyResolver
summary: Resolves the effective for an endpoint by reading both the canonical record and the attribute instances the framework attaches to endpoint metadata. Applied consistently by the CSRF, Origin, and Fetch Metadata middleware.
name: M:ApiPilot.Security.Csrf.CsrfEndpointPolicyResolver.Resolve(Microsoft.AspNetCore.Http.HttpContext)
summary: Resolves the effective CSRF policy for the endpoint on the given HttpContext. Returns when there is no endpoint or no matching metadata.
name: T:ApiPilot.Security.Csrf.CsrfMiddleware
summary: Enforces CSRF protection on state-changing requests. The middleware runs after authentication so that the CSRF binding is the authenticated subject. It reads the token from the configured header, validates it through ICsrfService, and writes the standard ApiPilot error envelope on failure.
name: M:ApiPilot.Security.Csrf.CsrfMiddleware.#ctor(Microsoft.AspNetCore.Http.RequestDelegate,ApiPilot.Security.Csrf.ICsrfService,Microsoft.Extensions.Options.IOptions{ApiPilot.Security.Csrf.CsrfOptions},Microsoft.Extensions.Logging.ILogger{ApiPilot.Security.Csrf.CsrfMiddleware},ApiPilot.Core.Metadata.ICorrelationIdAccessor,Microsoft.Extensions.Options.IOptions{ApiPilot.Core.Metadata.CorrelationOptions})
summary: Creates the middleware.
name: M:ApiPilot.Security.Csrf.CsrfMiddleware.InvokeAsync(Microsoft.AspNetCore.Http.HttpContext)
summary: Executes the middleware. Reads the endpoint policy and the request method; short-circuits when the request is exempt; validates the token otherwise.
name: T:ApiPilot.Security.Csrf.CsrfMiddlewareExtensions
summary: Application builder extensions that add the CSRF protection middleware to the pipeline.
name: M:ApiPilot.Security.Csrf.CsrfMiddlewareExtensions.UseApiPilotCsrfProtection(Microsoft.AspNetCore.Builder.IApplicationBuilder)
summary: Adds the CSRF protection middleware to the pipeline.
name: T:ApiPilot.Security.Csrf.CsrfRotationPolicy
summary: The rotation policy for the CSRF service. The policy decides when a new token is issued for the same binding without an explicit application call to RotateAsync.
name: F:ApiPilot.Security.Csrf.CsrfRotationPolicy.OnBootstrap
summary: A new bootstrap request issues a fresh token and records a rotation marker. This is the default. Every call to the bootstrap endpoint rotates.
name: F:ApiPilot.Security.Csrf.CsrfRotationPolicy.OnWindow
summary: A new token is issued only when the previous token is within a configurable window of expiry. Applications that want to avoid rotating on every bootstrap call use this policy.
name: F:ApiPilot.Security.Csrf.CsrfRotationPolicy.Never
summary: Tokens are never rotated automatically. Only an explicit RotateAsync call rotates. Applications that control rotation externally use this policy.
name: T:ApiPilot.Security.Csrf.CsrfRotationRequirement
summary: The rotation requirement. Decides whether the host refuses to start when no ICsrfRotationStore is registered.
name: F:ApiPilot.Security.Csrf.CsrfRotationRequirement.Optional
summary: Rotation is optional. When no store is registered, RotateAsync issues a new token and reports that the previous token remains valid until natural expiry. This is the default.
name: F:ApiPilot.Security.Csrf.CsrfRotationRequirement.Required
summary: Rotation is required. The host fails at startup when no ICsrfRotationStore is registered. An application that enables this setting asserts that token rotation must actually invalidate the previous token.
name: T:ApiPilot.Security.Csrf.CsrfOptions
summary: Service-level configuration for the CSRF service and middleware. The defaults match the security contract in SPEC.md. Every property is an Option D override point.
name: P:ApiPilot.Security.Csrf.CsrfOptions.HeaderName
summary: The header name the middleware reads for the CSRF token. Defaults to X-CSRF-TOKEN.
name: P:ApiPilot.Security.Csrf.CsrfOptions.RotationPolicy
summary: The rotation policy. Defaults to OnBootstrap.
name: P:ApiPilot.Security.Csrf.CsrfOptions.RotationRequirement
summary: The rotation requirement. Defaults to Optional. When Required, the host fails at startup unless an ICsrfRotationStore is registered.
name: P:ApiPilot.Security.Csrf.CsrfOptions.BootstrapPath
summary: The bootstrap endpoint path. Defaults to /api/csrf. The middleware exempts this path from CSRF protection so the client can obtain a token before it has one.
name: P:ApiPilot.Security.Csrf.CsrfOptions.MissingHeaderCode
summary: The public wire code for a missing CSRF header. Defaults to CSRF_HEADER_MISSING. This mapping is separate from CodeMapping because a missing header is a pre-parse outcome and has no CsrfTokenParseResult value.
name: P:ApiPilot.Security.Csrf.CsrfOptions.CodeMapping
summary: The mapping from an internal CsrfTokenParseResult value to the public wire code the middleware writes. The defaults match the wire contract in SPEC.md. An application may replace or extend the mapping to suit its clients.
name: P:ApiPilot.Security.Csrf.CsrfOptions.PreAuthBindingSource
summary: An optional delegate the application sets to enable pre-authentication issuance. The delegate receives the current HttpContext and returns a stable binding, or null when it cannot produce one. When this is null, an unauthenticated request with no stable subject claim has no binding and cannot receive a token. The declared type is Func<HttpContext, string?>?.
name: P:ApiPilot.Security.Csrf.CsrfOptions.ProtectedMethods
summary: The HTTP methods the middleware protects. Defaults to POST, PUT, PATCH, and DELETE. Comparison is case-insensitive. Safe methods (GET, HEAD, OPTIONS, TRACE) are never protected by the global set; an endpoint that needs protection on a safe method uses the [ApiPilotRequireCsrf] attribute, which overrides this set.
name: P:ApiPilot.Security.Csrf.CsrfOptions.ExemptPaths
summary: Paths exempt from CSRF protection in addition to the bootstrap path. Defaults to empty. The middleware evaluates the effective exemption set on each request as ExemptPaths plus the current CsrfOptions.BootstrapPath. Because the bootstrap path is read at request time, a later change to BootstrapPath is honored without re-registering anything.
name: P:ApiPilot.Security.Csrf.CsrfOptions.ExemptPredicate
summary: An optional predicate that decides whether a request is exempt from CSRF protection. When null, only ExemptPaths and the bootstrap path are exempt. When set, a true return from the predicate exempts the request regardless of path. The predicate is evaluated after the path check; a path-exempt request never invokes the predicate.
name: T:ApiPilot.Security.Csrf.CsrfService
summary: The default CSRF service. Composes the signer, the binding provider, and an optional rotation store. The service is the public entry point for issuance, validation, and rotation.
name: M:ApiPilot.Security.Csrf.CsrfService.#ctor(ApiPilot.Security.Csrf.ICsrfTokenSigner,ApiPilot.Security.Csrf.ICsrfBindingProvider,ApiPilot.Security.Csrf.CsrfOptions,ApiPilot.Security.Csrf.CsrfTokenOptions,Microsoft.Extensions.Logging.ILogger{ApiPilot.Security.Csrf.CsrfService},ApiPilot.Security.Csrf.ICsrfRotationStore)
summary: Creates the service.
name: M:ApiPilot.Security.Csrf.CsrfService.IssueAsync(Microsoft.AspNetCore.Http.HttpContext,System.Threading.CancellationToken)
name: M:ApiPilot.Security.Csrf.CsrfService.ValidateAsync(Microsoft.AspNetCore.Http.HttpContext,System.String,System.Threading.CancellationToken)
name: M:ApiPilot.Security.Csrf.CsrfService.RotateAsync(Microsoft.AspNetCore.Http.HttpContext,System.Threading.CancellationToken)
name: T:ApiPilot.Security.Csrf.CsrfServiceExtensions
summary: Service collection extensions that register the CSRF service stack: the token options, the service options, the bootstrap endpoint options, the token signer, the binding provider, the CSRF service, and (optionally) the rotation store.
name: M:ApiPilot.Security.Csrf.CsrfServiceExtensions.AddApiPilotCsrf(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.Security.Csrf.CsrfOptions},System.Action{ApiPilot.Security.Csrf.CsrfTokenOptions},System.Action{ApiPilot.Security.Csrf.CsrfBootstrapOptions})
summary: Registers the CSRF service stack.
name: T:ApiPilot.Security.Csrf.CsrfToken
summary: The CSRF request token. The token is an opaque string on the wire. It is produced by the configured signer and consumed by the validation path. The value object carries the string, enforces non-null and non-empty, and redacts itself in any log output.
name: P:ApiPilot.Security.Csrf.CsrfToken.Value
summary: The wire value of the token. Non-null, non-empty. This is the string the client sends in the configured header.
name: M:ApiPilot.Security.Csrf.CsrfToken.From(System.String)
summary: Creates a token from the given wire value. Null, empty, and whitespace values are rejected.
name: M:ApiPilot.Security.Csrf.CsrfToken.ToString
summary: Returns a fixed placeholder, never the wire value. This prevents accidental logging of a CSRF token through string interpolation or a default ToString call.
name: T:ApiPilot.Security.Csrf.CsrfTokenFormat
summary: The plaintext payload format for a CSRF token. The payload is the value handed to Data Protection for signing. It is a three-part pipe-delimited string: issuedAtUnixSeconds | randomBase64Url | bindingFingerprint The payload format is independent of the wire format. The wire token is whatever Data Protection produces from this payload. The wire format is opaque and is never parsed by this library.
name: F:ApiPilot.Security.Csrf.CsrfTokenFormat.Delimiter
summary: The delimiter used between the three payload parts. The value is a single pipe character.
name: M:ApiPilot.Security.Csrf.CsrfTokenFormat.Encode(System.DateTimeOffset,System.String,System.String)
summary: Encodes the three payload parts into the plaintext string that Data Protection will protect. The issuedAt value is written as a decimal integer in the invariant culture.
name: M:ApiPilot.Security.Csrf.CsrfTokenFormat.TryDecode(System.String,System.DateTimeOffset@,System.String@,System.String@)
summary: Attempts to decode a plaintext payload produced by . Returns true when the payload is structurally valid and every part can be parsed. Returns false otherwise; the caller maps a false return to or to a more specific reason after further checks.
name: T:ApiPilot.Security.Csrf.CsrfTokenOptions
summary: Mutable configuration for CSRF token signing and validation. The defaults match the security contract in SPEC.md. Every property is an Option D override point: an application changes the value without forking the library.
name: P:ApiPilot.Security.Csrf.CsrfTokenOptions.ProtectionPurpose
summary: The Data Protection purpose string. Defaults to the v1 purpose documented in SPEC.md. Two instances of an application must use the same purpose for their tokens to validate against each other. An application that changes the purpose invalidates every existing token.
name: P:ApiPilot.Security.Csrf.CsrfTokenOptions.TokenEntropyBytes
summary: The number of random bytes placed in the token payload. Defaults to 32. The bytes are produced by the platform cryptographic random number generator and are base64url-encoded into the payload. A value below 16 weakens the token's uniqueness guarantee and is rejected by the startup validator.
name: P:ApiPilot.Security.Csrf.CsrfTokenOptions.TokenLifetime
summary: The token lifetime. A token whose issue time plus this lifetime is before the current time is rejected as expired. Defaults to two hours.
name: P:ApiPilot.Security.Csrf.CsrfTokenOptions.TimeProvider
summary: The clock used to determine the current time for issue and expiry checks. Defaults to the system clock. Tests substitute a fixed or advancing clock for determinism.
name: T:ApiPilot.Security.Csrf.CsrfTokenParseResult
summary: The outcome of a CSRF token validation attempt. A token either parses and validates, or fails for one of five specific reasons. The reason is logged server-side. It is never returned to the client in the response body; the client sees the general error code documented in SPEC.md.
name: F:ApiPilot.Security.Csrf.CsrfTokenParseResult.Ok
summary: The token was well-formed, its signature verified, it was issued within its lifetime, and its binding matched the current request.
name: F:ApiPilot.Security.Csrf.CsrfTokenParseResult.Malformed
summary: The token could not be decoded. The signature may have been valid but the plaintext did not carry the expected structure. This can occur if a token from a different producer is presented, or if the payload format has changed without a purpose-version bump.
name: F:ApiPilot.Security.Csrf.CsrfTokenParseResult.WrongVersion
summary: The token was produced for a different version of the CSRF token format. Reserved for a future version. In v1 this reason is not produced by the default signer; it exists so that the enum surface is stable and a future v2 signer can use it without adding a new member.
name: F:ApiPilot.Security.Csrf.CsrfTokenParseResult.InvalidSignature
summary: The token's signature did not verify. This covers tampering, a token from a different Data Protection key ring, an expired key, and any other integrity failure that Data Protection reports as a CryptographicException. The reason for the failure is not distinguished, and no cryptographic detail is exposed.
name: F:ApiPilot.Security.Csrf.CsrfTokenParseResult.Expired
summary: The token parsed and its signature verified, but its issue time plus its lifetime is before the current time. The token is expired and must not be accepted.
name: F:ApiPilot.Security.Csrf.CsrfTokenParseResult.WrongSession
summary: The token parsed and its signature verified and it is within its lifetime, but its binding does not match the current request. This is the cross-session replay case. The reason is logged but the client sees only the general CSRF error code.
name: F:ApiPilot.Security.Csrf.CsrfTokenParseResult.Rotated
summary: The token was well-formed and its signature verified, but a rotation marker recorded for its binding is newer than the token's issue time. The token is no longer the current token for its binding and is rejected.
name: F:ApiPilot.Security.Csrf.CsrfTokenParseResult.BindingMissing
summary: The current request has no resolvable binding for CSRF validation. This is a pre-signature outcome: the request could not produce a binding, so no token could be validated. The reason is logged server-side; the client sees the code selected by CsrfOptions.CodeMapping, which defaults to CSRF_TOKEN_INVALID for this reason.
name: T:ApiPilot.Security.Csrf.CsrfTokenValidateOutcome
summary: The outcome of a signer validation. Carries the internal parse reason and, on success, the token issue time. The issue time is needed by the service to compare against a rotation marker.
name: P:ApiPilot.Security.Csrf.CsrfTokenValidateOutcome.Reason
summary: The internal parse reason.
name: P:ApiPilot.Security.Csrf.CsrfTokenValidateOutcome.IssuedAtUtc
summary: The token issue time, or null when the reason is not Ok.
name: M:ApiPilot.Security.Csrf.CsrfTokenValidateOutcome.Success(System.DateTimeOffset)
summary: Creates a success outcome with the given issue time.
name: M:ApiPilot.Security.Csrf.CsrfTokenValidateOutcome.Failure(ApiPilot.Security.Csrf.CsrfTokenParseResult)
summary: Creates a failure outcome with the given reason and no issue time.
name: T:ApiPilot.Security.Csrf.DefaultCsrfTransitionListener
summary: The default CSRF transition listener. Composes over the CSRF service and the binding provider. Login issues a fresh token for the new binding. Logout clears the rotation marker for the previous binding when a store is registered.
name: M:ApiPilot.Security.Csrf.DefaultCsrfTransitionListener.#ctor(ApiPilot.Security.Csrf.ICsrfService,ApiPilot.Security.Csrf.ICsrfBindingProvider,Microsoft.Extensions.Logging.ILogger{ApiPilot.Security.Csrf.DefaultCsrfTransitionListener},ApiPilot.Security.Csrf.ICsrfRotationStore)
summary: Creates the listener.
name: M:ApiPilot.Security.Csrf.DefaultCsrfTransitionListener.OnLoginAsync(Microsoft.AspNetCore.Http.HttpContext,System.Threading.CancellationToken)
name: M:ApiPilot.Security.Csrf.DefaultCsrfTransitionListener.OnLogoutAsync(Microsoft.AspNetCore.Http.HttpContext,System.Threading.CancellationToken)
name: M:ApiPilot.Security.Csrf.DefaultCsrfTransitionListener.OnLogoutAsync(System.String,System.Threading.CancellationToken)
name: T:ApiPilot.Security.Csrf.CsrfTransitionExtensions
summary: Service collection extensions that register the default CSRF transition listener. Use this extension when the application wants the default listener without replacing it.
name: M:ApiPilot.Security.Csrf.CsrfTransitionExtensions.AddApiPilotCsrfTransitionListener(Microsoft.Extensions.DependencyInjection.IServiceCollection)
summary: Registers the default CSRF transition listener if one is not already registered.
name: T:ApiPilot.Security.Csrf.CsrfValidationContext
summary: Per-request inputs for CSRF token validation. The context is constructed by the caller (the middleware in Phase 2.4, or an application that composes the service directly). The context is immutable.
name: P:ApiPilot.Security.Csrf.CsrfValidationContext.Binding
summary: The resolved binding for the current request, or null when the binding could not be resolved. Exactly one of Binding and BindingFailure is non-null on a well-formed context.
name: P:ApiPilot.Security.Csrf.CsrfValidationContext.BindingFailure
summary: The reason the binding could not be resolved, or None when the binding was resolved. Exactly one of Binding and BindingFailure is non-null on a well-formed context.
name: P:ApiPilot.Security.Csrf.CsrfValidationContext.RawHeaderValue
summary: The raw value of the CSRF header as received from the client, or null when the header was absent. An empty string is a present header with an empty value and is treated as malformed; null is treated as a missing header by the middleware.
name: M:ApiPilot.Security.Csrf.CsrfValidationContext.WithBinding(System.String,System.String)
summary: Creates a context with a resolved binding.
name: M:ApiPilot.Security.Csrf.CsrfValidationContext.WithoutBinding(ApiPilot.Security.Csrf.CsrfBindingFailureReason,System.String)
summary: Creates a context with an unresolved binding.
name: T:ApiPilot.Security.Csrf.CsrfValidationResult
summary: The outcome of a CSRF validation attempt. Pairs the internal parse reason with the public wire code the middleware will emit. The two are separate so that the internal reason can be logged and the public code can be configured independently.
name: P:ApiPilot.Security.Csrf.CsrfValidationResult.Reason
summary: The internal parse reason. Ok on success; a specific reason otherwise. The reason is logged server-side and is never returned to the client directly.
name: P:ApiPilot.Security.Csrf.CsrfValidationResult.PublicCode
summary: The public wire code the middleware will emit. Empty when the result is Ok. A non-empty code is one of the values chosen by CsrfOptions.CodeMapping or CsrfOptions.MissingHeaderCode.
name: P:ApiPilot.Security.Csrf.CsrfValidationResult.IsSuccess
summary: True when the result represents a successful validation.
name: M:ApiPilot.Security.Csrf.CsrfValidationResult.Success
summary: Creates a successful result. The public code is empty.
name: M:ApiPilot.Security.Csrf.CsrfValidationResult.Failure(ApiPilot.Security.Csrf.CsrfTokenParseResult,System.String)
summary: Creates a failure result with the given internal reason and public code.
name: T:ApiPilot.Security.Csrf.DataProtectionCsrfTokenSigner
summary: The default CSRF token signer. Uses ASP.NET Core Data Protection as the cryptographic authority. The library does not implement its own HMAC, MAC comparison, or key management; it hands a plaintext payload to IDataProtector.Protect and reads the plaintext back with IDataProtector.Unprotect.
name: M:ApiPilot.Security.Csrf.DataProtectionCsrfTokenSigner.#ctor(Microsoft.AspNetCore.DataProtection.IDataProtectionProvider,ApiPilot.Security.Csrf.CsrfTokenOptions)
summary: Creates a signer that uses the given data protection provider and options. The provider is asked for a protector with the configured purpose. All tokens produced by this signer are protected under that purpose.
name: M:ApiPilot.Security.Csrf.DataProtectionCsrfTokenSigner.Sign(System.String)
name: M:ApiPilot.Security.Csrf.DataProtectionCsrfTokenSigner.TryValidate(ApiPilot.Security.Csrf.CsrfToken,System.String)
name: M:ApiPilot.Security.Csrf.DataProtectionCsrfTokenSigner.ValidateWithMetadata(ApiPilot.Security.Csrf.CsrfToken,System.String)
name: T:ApiPilot.Security.Csrf.ICsrfBindingProvider
summary: Resolves the stable session binding for a CSRF token. The binding is a non-secret identifier that is stable for the same security session across requests and changes when the session changes (login, logout, session teardown).
name: M:ApiPilot.Security.Csrf.ICsrfBindingProvider.TryGetBinding(Microsoft.AspNetCore.Http.HttpContext,System.String@,ApiPilot.Security.Csrf.CsrfBindingFailureReason@)
summary: Attempts to resolve the stable binding for the current request.
name: T:ApiPilot.Security.Csrf.ICsrfRotationStore
summary: A server-side store for CSRF rotation markers. A rotation marker is the UTC timestamp of the last rotation for a binding. A token whose issue time is before the marker is rejected with .
name: M:ApiPilot.Security.Csrf.ICsrfRotationStore.GetRotationMarkerAsync(System.String,System.Threading.CancellationToken)
summary: Reads the rotation marker for the given binding.
name: M:ApiPilot.Security.Csrf.ICsrfRotationStore.SetRotationMarkerAsync(System.String,System.DateTimeOffset,System.Threading.CancellationToken)
summary: Records a rotation marker for the given binding. Any previously recorded marker for the binding is replaced.
name: M:ApiPilot.Security.Csrf.ICsrfRotationStore.ClearRotationMarkerAsync(System.String,System.Threading.CancellationToken)
summary: Clears the rotation marker for the given binding. Called on logout or session teardown. A no-op when no marker is present.
name: T:ApiPilot.Security.Csrf.ICsrfService
summary: The CSRF issuance, validation, and rotation service. The service is the public entry point for CSRF operations. It resolves the binding for the current request, calls the signer to produce or verify a token, and consults the rotation store when one is registered.
name: M:ApiPilot.Security.Csrf.ICsrfService.IssueAsync(Microsoft.AspNetCore.Http.HttpContext,System.Threading.CancellationToken)
summary: Issues a fresh CSRF token bound to the current request's binding. Returns null when no binding can be resolved for the request.
name: M:ApiPilot.Security.Csrf.ICsrfService.ValidateAsync(Microsoft.AspNetCore.Http.HttpContext,System.String,System.Threading.CancellationToken)
summary: Validates the given header value against the current request's binding. Never throws for an invalid token; a failure is a normal result.
name: M:ApiPilot.Security.Csrf.ICsrfService.RotateAsync(Microsoft.AspNetCore.Http.HttpContext,System.Threading.CancellationToken)
summary: Rotates the token for the current request's binding. When a rotation store is registered, records a rotation marker so that previous tokens for the same binding are rejected. When no store is registered, issues a fresh token and the previous token remains valid until natural expiry.
name: T:ApiPilot.Security.Csrf.ICsrfTokenSigner
summary: The CSRF token signing and validation abstraction. The default implementation uses ASP.NET Core Data Protection. An application with its own cryptographic infrastructure (an HSM, a KMS, a custom Data Protection purpose layout) replaces this service through dependency injection.
name: M:ApiPilot.Security.Csrf.ICsrfTokenSigner.Sign(System.String)
summary: Issues a new CSRF token bound to the given session binding.
name: M:ApiPilot.Security.Csrf.ICsrfTokenSigner.TryValidate(ApiPilot.Security.Csrf.CsrfToken,System.String)
summary: Validates a token against the given session binding. Returns a result that identifies the outcome. Never throws for an invalid token; a malformed or invalid token is a normal result, not an exception.
name: M:ApiPilot.Security.Csrf.ICsrfTokenSigner.ValidateWithMetadata(ApiPilot.Security.Csrf.CsrfToken,System.String)
summary: Validates a token and returns both the reason and, on success, the token issue time. The issue time is needed by services that consult a rotation marker; the plain TryValidate method discards it. Implementations that produce Ok must populate IssuedAtUtc.
name: T:ApiPilot.Security.Csrf.ICsrfTransitionListener
summary: A listener the application calls at authentication transitions to keep the CSRF state consistent. The library never hooks ASP.NET Core Identity, SignInManager, or any authentication framework directly. The application calls OnLoginAsync after its authentication flow completes and OnLogoutAsync before its session state ends.
name: M:ApiPilot.Security.Csrf.ICsrfTransitionListener.OnLoginAsync(Microsoft.AspNetCore.Http.HttpContext,System.Threading.CancellationToken)
summary: Called after the application authenticates a user. Issues a fresh CSRF token bound to the new authenticated subject.
name: M:ApiPilot.Security.Csrf.ICsrfTransitionListener.OnLogoutAsync(Microsoft.AspNetCore.Http.HttpContext,System.Threading.CancellationToken)
summary: Called before the application clears the authenticated session. Resolves the binding from the current context and clears the rotation marker for that binding when a store is registered.
name: M:ApiPilot.Security.Csrf.ICsrfTransitionListener.OnLogoutAsync(System.String,System.Threading.CancellationToken)
summary: Called at logout with the binding captured before the application cleared session state. Clears the rotation marker for that binding when a store is registered. Use this overload when the session is cleared before the logout handler runs.
name: T:ApiPilot.Security.DataProtection.ApiPilotDataProtectionExtensions
summary: Registers and applies the ApiPilot Data Protection configuration. The extension augments the application's existing Data Protection services; it never replaces them.
name: M:ApiPilot.Security.DataProtection.ApiPilotDataProtectionExtensions.AddApiPilotDataProtection(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions})
summary: Registers the ApiPilot Data Protection configuration.
name: T:ApiPilot.Security.DataProtection.IDataProtectionStartupDiagnostics
summary: A marker interface for the startup diagnostics component. The diagnostics component is resolved at startup to emit the development-only warning when applicable.
name: M:ApiPilot.Security.DataProtection.IDataProtectionStartupDiagnostics.Emit
summary: Emits the startup diagnostics. Called once at host startup.
name: T:ApiPilot.Security.DataProtection.DataProtectionStartupDiagnostics
summary: The default startup diagnostics. Emits the development-only warning when the application has not configured persistent key storage.
name: M:ApiPilot.Security.DataProtection.DataProtectionStartupDiagnostics.#ctor(ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions,Microsoft.Extensions.Logging.ILogger{ApiPilot.Security.DataProtection.DataProtectionStartupDiagnostics},System.Collections.Generic.IEnumerable{Microsoft.Extensions.Options.IValidateOptions{ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions}})
summary: Creates the diagnostics component.
name: M:ApiPilot.Security.DataProtection.DataProtectionStartupDiagnostics.Emit
name: T:ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions
summary: Configuration for the ApiPilot Data Protection layer. Separate from CsrfTokenOptions: this type governs how the Data Protection keys are stored and shared; CsrfTokenOptions governs the CSRF token lifetime and payload.
name: P:ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions.ApplicationName
summary: The Data Protection application name. Defaults to null, which means the framework default (the entry assembly name) is used. Two instances of an application must use the same application name to validate each other's protected payloads.
name: P:ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions.KeyLifetime
summary: The Data Protection key lifetime. Defaults to null, which means the framework default (90 days) is used. This is NOT the CSRF token lifetime. See CsrfTokenOptions.TokenLifetime for that.
name: P:ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions.MultiInstance
summary: Whether the application runs multiple instances behind a load balancer. Defaults to false. When true, the application must configure a shared or persistent key ring through the KeyStorage delegate; otherwise startup fails with a configuration error.
name: P:ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions.KeyStorage
summary: The delegate that configures the application's Data Protection builder for shared or persistent key storage. Defaults to null. The delegate receives the IDataProtectionBuilder; the application calls PersistKeysToFileSystem, PersistKeysToDbContext, or any other persistence method it needs.
name: P:ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions.KeyStorageConfigured
summary: Set by the ApiPilot extension when the KeyStorage delegate is invoked. This records that the delegate ran; it does not record whether the delegate configured a persistent store. The startup validator uses this flag to enforce the documented contract: when MultiInstance is true, the application must have supplied a KeyStorage delegate through the approved ApiPilot registration path.
name: T:ApiPilot.Security.DataProtection.DataProtectionStartupHostedService
summary: Emits the Data Protection startup diagnostics once at host startup. The service is registered by AddApiPilotDataProtection. The diagnostics component decides whether a warning is appropriate; the hosted service only calls Emit.
name: M:ApiPilot.Security.DataProtection.DataProtectionStartupHostedService.#ctor(ApiPilot.Security.DataProtection.IDataProtectionStartupDiagnostics)
summary: Creates the hosted service.
name: M:ApiPilot.Security.DataProtection.DataProtectionStartupHostedService.StartAsync(System.Threading.CancellationToken)
name: M:ApiPilot.Security.DataProtection.DataProtectionStartupHostedService.StopAsync(System.Threading.CancellationToken)
name: T:ApiPilot.Security.DataProtection.DevelopmentOnlyWarning
summary: Emits a one-shot warning when the in-memory Data Protection key ring is used. The warning is informational: the in-memory key ring is acceptable for single-instance development but unsuitable for multi-instance deployments. The warning fires only once per process.
name: M:ApiPilot.Security.DataProtection.DevelopmentOnlyWarning.WarnOnce(Microsoft.Extensions.Logging.ILogger)
summary: Emits the warning if it has not already been emitted in this process.
name: T:ApiPilot.Security.DataProtection.InstanceSafetyValidator
summary: Validates the ApiPilotDataProtectionOptions configuration at startup. Fails closed when MultiInstance is true and no KeyStorage delegate was configured through the approved ApiPilot registration path.
name: M:ApiPilot.Security.DataProtection.InstanceSafetyValidator.Validate(System.String,ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions)
name: T:ApiPilot.Security.DataProtection.SharedKeyConfiguration
summary: Applies the effective ApiPilot Data Protection options to an existing IDataProtectionBuilder. The helper does not add the Data Protection services itself; the application is the authority for that. The helper augments the application's configuration with the ApiPilot options when the corresponding property is set.
name: M:ApiPilot.Security.DataProtection.SharedKeyConfiguration.Apply(Microsoft.AspNetCore.DataProtection.IDataProtectionBuilder,ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions)
summary: Applies the effective options to the builder.
name: T:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters
summary: The CSRF counters and histograms. The meter is named ApiPilot. Applications consume the instruments through the platform MeterListener abstraction.
name: F:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.MeterName
summary: The stable name of the ApiPilot meter.
name: F:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.MeterVersion
summary: The version of the ApiPilot meter.
name: M:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.#ctor
summary: Creates the counters and the underlying meter.
name: M:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.TokenIssued
summary: Records a successful token issuance.
name: M:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.ValidationSucceeded
summary: Records a successful token validation.
name: M:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.ValidationFailed(System.String)
summary: Records a failed token validation with the internal reason as a tag value.
name: M:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.TokenRotated
summary: Records a token rotation.
name: M:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.RecordValidationDuration(System.Double)
summary: Records the duration of a validation call.
name: M:ApiPilot.Security.Diagnostics.ApiPilotCsrfCounters.Dispose
name: T:ApiPilot.Security.Diagnostics.ApiPilotCsrfObservabilityExtensions
summary: Registers the CSRF metrics surface. Call this extension to opt in to the counters and histograms emitted by .
name: M:ApiPilot.Security.Diagnostics.ApiPilotCsrfObservabilityExtensions.AddApiPilotCsrfObservability(Microsoft.Extensions.DependencyInjection.IServiceCollection)
summary: Registers as a singleton.
name: T:ApiPilot.Security.Diagnostics.ApiPilotSecurityDiagnostics
summary: The public security diagnostics surface. A DI service that reports the state of the security configuration. The surface has no endpoint; it is resolved from the container by application code or by the SecurityDiagnosticsHostedService at startup.
name: M:ApiPilot.Security.Diagnostics.ApiPilotSecurityDiagnostics.#ctor(ApiPilot.Security.DataProtection.ApiPilotDataProtectionOptions)
summary: Creates the diagnostics surface.
name: M:ApiPilot.Security.Diagnostics.ApiPilotSecurityDiagnostics.GetDiagnostics
summary: Returns the current non-fatal diagnostics.
name: M:ApiPilot.Security.Diagnostics.ApiPilotSecurityDiagnostics.Emit(System.Action{ApiPilot.Security.Diagnostics.SecurityDiagnostic})
summary: Emits every non-fatal diagnostic through the logger.
name: T:ApiPilot.Security.Diagnostics.SecurityDiagnosticLevel
summary: The severity of a security diagnostic.
name: F:ApiPilot.Security.Diagnostics.SecurityDiagnosticLevel.Warning
summary: The condition is a warning. The host has started. The operator should review the configuration.
name: F:ApiPilot.Security.Diagnostics.SecurityDiagnosticLevel.Fatal
summary: The condition is fatal. The host has not started. This level is reserved for the fail-closed path; it is not produced by ApiPilotSecurityDiagnostics, which reports only non-fatal conditions.
name: T:ApiPilot.Security.Diagnostics.SecurityDiagnostic
summary: A single security diagnostic.
name: M:ApiPilot.Security.Diagnostics.SecurityDiagnostic.#ctor(System.String,ApiPilot.Security.Diagnostics.SecurityDiagnosticLevel,System.String)
summary: A single security diagnostic.
name: P:ApiPilot.Security.Diagnostics.SecurityDiagnostic.Code
summary: The internal diagnostic code (SEC or SECW).
name: P:ApiPilot.Security.Diagnostics.SecurityDiagnostic.Level
summary: The severity.
name: P:ApiPilot.Security.Diagnostics.SecurityDiagnostic.Message
summary: The non-secret, human-readable description.
name: T:ApiPilot.Security.Diagnostics.ApiPilotSecurityDiagnosticsExtensions
summary: Registers the ApiPilot security diagnostics. Call this after the other AddApiPilot\* security extensions so the diagnostics can verify their registrations.
name: M:ApiPilot.Security.Diagnostics.ApiPilotSecurityDiagnosticsExtensions.AddApiPilotSecurityDiagnostics(Microsoft.Extensions.DependencyInjection.IServiceCollection)
summary: Registers the diagnostics surface, the registration checker, and the startup hosted service.
name: T:ApiPilot.Security.Diagnostics.DiagnosticCodes
summary: Internal structured log identifiers for the security diagnostics. The codes are used only in server-side log lines. They are never exposed on the wire and are not part of the error code table in SPEC.md. A code is a stable identifier for a specific diagnostic condition, not an HTTP status or a client-visible value.
name: F:ApiPilot.Security.Diagnostics.DiagnosticCodes.InMemoryKeyRing
summary: The Data Protection layer is using the in-memory key ring. Non-fatal. Warning only. Emitted when MultiInstance is false and no KeyStorage delegate was supplied.
name: F:ApiPilot.Security.Diagnostics.DiagnosticCodes.RotationStoreMissing
summary: The CSRF rotation requirement is Required but no ICsrfRotationStore is registered. Fatal. The host refuses to start.
name: F:ApiPilot.Security.Diagnostics.DiagnosticCodes.ValidatorMissing
summary: An expected security validator is not registered in the container. Fatal. The host refuses to start, because a missing validator means an entire options type is unvalidated.
name: F:ApiPilot.Security.Diagnostics.DiagnosticCodes.OptionsWithoutValidator
summary: A security options type is registered but its validator is not. Fatal. The host refuses to start.
name: T:ApiPilot.Security.Diagnostics.SecurityConfigurationValidator
summary: Verifies that the expected security validators are resolvable from the container. The class does not run validation; the ValidateOnStart hook does that. This class reports whether the validators are present, so an operator can see a missing validator before a misconfiguration slips through.
name: M:ApiPilot.Security.Diagnostics.SecurityConfigurationValidator.#ctor(System.IServiceProvider)
summary: Creates the checker.
name: M:ApiPilot.Security.Diagnostics.SecurityConfigurationValidator.GetDiagnostics
summary: Returns the diagnostics for the current registration state. A missing validator produces a SecurityDiagnostic with the ValidatorMissing code and the Fatal level.
name: T:ApiPilot.Security.Diagnostics.SecurityDiagnosticsHostedService
summary: Emits the security diagnostics at host startup. The service runs after ValidateOnStart has enforced every fatal option failure. Its remaining responsibility is to verify that the expected validators are registered and to emit the non-fatal warnings.
name: M:ApiPilot.Security.Diagnostics.SecurityDiagnosticsHostedService.#ctor(ApiPilot.Security.Diagnostics.SecurityConfigurationValidator,ApiPilot.Security.Diagnostics.ApiPilotSecurityDiagnostics,Microsoft.Extensions.Logging.ILogger{ApiPilot.Security.Diagnostics.SecurityDiagnosticsHostedService})
summary: Creates the hosted service.
name: M:ApiPilot.Security.Diagnostics.SecurityDiagnosticsHostedService.StartAsync(System.Threading.CancellationToken)
name: M:ApiPilot.Security.Diagnostics.SecurityDiagnosticsHostedService.StopAsync(System.Threading.CancellationToken)
name: T:ApiPilot.Security.Origin.FetchMetadataEvaluator
summary: Evaluates the Fetch Metadata headers under the configured profile. The evaluator is a pure function: it reads the two headers from the request and returns a decision with a reason.
name: M:ApiPilot.Security.Origin.FetchMetadataEvaluator.IsRequestAcceptable(Microsoft.AspNetCore.Http.HttpContext,ApiPilot.Security.Origin.FetchMetadataOptions,System.String@)
summary: Applies the profile to the current request. Returns true when the request should proceed.
name: T:ApiPilot.Security.Origin.FetchMetadataMiddleware
summary: Applies the Fetch Metadata policy to protected requests. The middleware runs after the Origin policy and passes through on safe methods. On protected methods it evaluates the Sec-Fetch-Site and Sec-Fetch-Mode headers and rejects a disallowed value with a 403.
name: M:ApiPilot.Security.Origin.FetchMetadataMiddleware.#ctor(Microsoft.AspNetCore.Http.RequestDelegate,Microsoft.Extensions.Options.IOptions{ApiPilot.Security.Origin.FetchMetadataOptions},Microsoft.Extensions.Options.IOptions{ApiPilot.Security.Csrf.CsrfOptions},Microsoft.Extensions.Logging.ILogger{ApiPilot.Security.Origin.FetchMetadataMiddleware},ApiPilot.Core.Metadata.ICorrelationIdAccessor)
summary: Creates the middleware.
name: M:ApiPilot.Security.Origin.FetchMetadataMiddleware.InvokeAsync(Microsoft.AspNetCore.Http.HttpContext)
summary: Executes the middleware. Resolves the endpoint policy and the request method; passes through when the request is not enforced; evaluates Fetch Metadata otherwise.
name: T:ApiPilot.Security.Origin.FetchMetadataMiddlewareExtensions
summary: Service collection and application builder extensions for the Fetch Metadata policy. The service registration wires the options and the startup validator. The pipeline extension adds the middleware.
name: M:ApiPilot.Security.Origin.FetchMetadataMiddlewareExtensions.AddApiPilotFetchMetadata(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.Security.Origin.FetchMetadataOptions})
summary: Registers the Fetch Metadata options and the startup validator.
name: M:ApiPilot.Security.Origin.FetchMetadataMiddlewareExtensions.UseApiPilotFetchMetadata(Microsoft.AspNetCore.Builder.IApplicationBuilder)
summary: Adds the Fetch Metadata middleware to the pipeline.
name: T:ApiPilot.Security.Origin.FetchMetadataOptions
summary: Configuration for the Fetch Metadata policy. The policy is defense-in-depth. It supplements the Origin policy and the CSRF check. It is not a replacement for either.
name: P:ApiPilot.Security.Origin.FetchMetadataOptions.Profile
summary: The enforcement profile. Defaults to Off. See FetchMetadataProfile for the three values and their behavior.
name: P:ApiPilot.Security.Origin.FetchMetadataOptions.AllowedSiteValues
summary: The Sec-Fetch-Site values that are permitted on protected methods. Defaults to same-origin, same-site, and none. The value cross-site is not in the default set because it is the value the policy exists to reject. An application that has a legitimate cross-site flow adds the value explicitly.
name: P:ApiPilot.Security.Origin.FetchMetadataOptions.AllowedModeValues
summary: The Sec-Fetch-Mode values that are permitted on protected methods when the header is present. Defaults to cors, same-origin, and navigate. The values no-cors and websocket are not in the default set.
name: P:ApiPilot.Security.Origin.FetchMetadataOptions.AllowMissingHeaders
summary: Whether a missing or malformed Sec-Fetch-Site header is permitted. Defaults to true. The setting is only consulted when the header is absent or malformed. It never overrides an explicitly present disallowed value.
name: T:ApiPilot.Security.Origin.FetchMetadataProfile
summary: The Fetch Metadata enforcement profile. Off is the default and the compatibility path. Compat allows a missing Sec-Fetch-Site header so older clients continue to work. Strict rejects a disallowed Sec-Fetch-Site value on protected methods.
name: F:ApiPilot.Security.Origin.FetchMetadataProfile.Off
summary: The Fetch Metadata policy is disabled. The middleware passes every request through regardless of the Sec-Fetch-Site header. This is the default and the compatibility path.
name: F:ApiPilot.Security.Origin.FetchMetadataProfile.Compat
summary: The policy enforces the Sec-Fetch-Site check when the header is present and well-formed. A missing or malformed header is permitted (subject to the AllowMissingHeaders option). This profile is the middle ground: strong clients get the protection; older clients continue to work.
name: F:ApiPilot.Security.Origin.FetchMetadataProfile.Strict
summary: The policy enforces the Sec-Fetch-Site check strictly. A disallowed value is always rejected. A missing or malformed header is rejected unless AllowMissingHeaders is true. This is the strongest profile and the one recommended for modern applications.
name: T:ApiPilot.Security.Origin.OriginMatchMode
summary: The origin comparison mode for the Origin policy. The default is Exact. AnyPortSameHost relaxes the port check. SameSite is not implemented in this phase and is treated as a non-match.
name: F:ApiPilot.Security.Origin.OriginMatchMode.Exact
summary: The request Origin must match an allowed origin by scheme, host (case-insensitive), and port. Missing ports are normalized to the scheme default (443 for https, 80 for http). This is the default and the strictest mode.
name: F:ApiPilot.Security.Origin.OriginMatchMode.AnyPortSameHost
summary: The request Origin must match an allowed origin by scheme and host (case-insensitive). The port is ignored. Applications whose clients access the same host on multiple ports use this mode.
name: F:ApiPilot.Security.Origin.OriginMatchMode.SameSite
summary: The request Origin must share a registrable domain (eTLD+1) with an allowed origin. This mode is NOT implemented in this phase. The validator treats it as a non-match. The mode exists in the enum so the surface is stable; a future phase that bundles a public suffix mechanism can implement it without changing the enum.
name: T:ApiPilot.Security.Origin.OriginMiddleware
summary: Applies the defense-in-depth Origin policy to protected requests. The middleware runs before CSRF protection and passes through on safe methods. On protected methods it compares the request Origin against the allow-list and rejects a non-matching origin with the configured rejection code.
name: M:ApiPilot.Security.Origin.OriginMiddleware.#ctor(Microsoft.AspNetCore.Http.RequestDelegate,Microsoft.Extensions.Options.IOptions{ApiPilot.Security.Origin.OriginPolicyOptions},Microsoft.Extensions.Options.IOptions{ApiPilot.Security.Csrf.CsrfOptions},Microsoft.Extensions.Logging.ILogger{ApiPilot.Security.Origin.OriginMiddleware},ApiPilot.Core.Metadata.ICorrelationIdAccessor)
summary: Creates the middleware.
name: M:ApiPilot.Security.Origin.OriginMiddleware.InvokeAsync(Microsoft.AspNetCore.Http.HttpContext)
summary: Executes the middleware. Resolves the endpoint policy and the request method; passes through when the request is not enforced; checks the Origin otherwise.
name: T:ApiPilot.Security.Origin.OriginMiddlewareExtensions
summary: Service collection and application builder extensions for the Origin policy. The service registration wires the options and the startup validator. The pipeline extension adds the middleware.
name: M:ApiPilot.Security.Origin.OriginMiddlewareExtensions.AddApiPilotOriginPolicy(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Action{ApiPilot.Security.Origin.OriginPolicyOptions})
summary: Registers the Origin policy options and the startup validator.
name: M:ApiPilot.Security.Origin.OriginMiddlewareExtensions.UseApiPilotOriginPolicy(Microsoft.AspNetCore.Builder.IApplicationBuilder)
summary: Adds the Origin policy middleware to the pipeline.
name: T:ApiPilot.Security.Origin.OriginPolicyOptions
summary: Configuration for the defense-in-depth Origin policy. The policy runs on protected methods and rejects a request whose Origin does not match an allowed origin. The policy is not a replacement for CSRF protection. It is a supplementary check.
name: P:ApiPilot.Security.Origin.OriginPolicyOptions.Enabled
summary: Whether the Origin policy is enabled. Defaults to true. When false, the middleware passes every request through and the startup validator does not check the configuration.
name: P:ApiPilot.Security.Origin.OriginPolicyOptions.AllowedOrigins
summary: The set of allowed origins. Each entry is an origin string of the form scheme://host[:port]. Comparison is case-insensitive on the scheme and host, and normalizes the port to the scheme default when absent. The set is case-sensitive by structure because the origin syntax uses lowercase by convention.
name: P:ApiPilot.Security.Origin.OriginPolicyOptions.AllowSameOrigin
summary: Whether a present Origin that matches the request's own origin is permitted without being in AllowedOrigins. Defaults to true. This is independent of AllowMissingOrigin.
name: P:ApiPilot.Security.Origin.OriginPolicyOptions.AllowMissingOrigin
summary: Whether a missing Origin header is permitted. Defaults to true. The default matches the practice of modern browsers that omit the header on same-origin requests. An application that wants the Origin policy to reject a missing Origin on protected methods sets this to false.
name: P:ApiPilot.Security.Origin.OriginPolicyOptions.AllowRefererFallback
summary: Whether the Referer fallback is enabled. Defaults to false. When true and the Origin header is absent, the Referer is parsed and its origin is compared against AllowedOrigins. The fallback is opt-in because the Referer header is less reliable than Origin.
name: P:ApiPilot.Security.Origin.OriginPolicyOptions.MatchMode
summary: The origin comparison mode. Defaults to Exact (scheme, host, and normalized port must match). See OriginMatchMode for the defined values.
name: P:ApiPilot.Security.Origin.OriginPolicyOptions.RejectionCode
summary: The public wire code for a rejected origin. Defaults to CSRF_ORIGIN_REJECTED, matching SPEC.md. Applications that use a different code override it.
name: T:ApiPilot.Security.Origin.OriginValidator
summary: The RFC 6454 origin comparison. Parses an origin string of the form scheme://host[:port] into a normalized tuple and compares two origins by scheme, host, and normalized port.
name: M:ApiPilot.Security.Origin.OriginValidator.TryParseOrigin(System.String,ApiPilot.Security.Origin.OriginParts@)
summary: Attempts to parse an origin string into its normalized parts.
name: M:ApiPilot.Security.Origin.OriginValidator.OriginMatches(System.String,System.String,ApiPilot.Security.Origin.OriginMatchMode)
summary: Compares two origin strings using the given mode. Returns false when either string is malformed.
name: M:ApiPilot.Security.Origin.OriginValidator.IsRequestOriginAcceptable(Microsoft.AspNetCore.Http.HttpContext,ApiPilot.Security.Origin.OriginPolicyOptions,System.String@)
summary: Applies the Origin policy to the current request. Returns true when the request should proceed. Returns false with a reason string suitable for a log line when the request is rejected.
name: T:ApiPilot.Security.Origin.OriginParts
summary: The parsed parts of an origin: scheme, host, and normalized port. The port is 0 when the scheme has no defined default.
name: M:ApiPilot.Security.Origin.OriginParts.#ctor(System.String,System.String,System.Int32)
summary: The parsed parts of an origin: scheme, host, and normalized port. The port is 0 when the scheme has no defined default.
name: P:ApiPilot.Security.Origin.OriginParts.Scheme
summary: The lowercased scheme.
name: P:ApiPilot.Security.Origin.OriginParts.Host
summary: The lowercased host.
name: P:ApiPilot.Security.Origin.OriginParts.Port
summary: The normalized port, or 0 for an undefined default.

PS C:\Windows\system32> Write-Host ('SCRIPT COMPLETE: ' + (Get-Date).ToString('s'))
SCRIPT COMPLETE: 2026-10-02T18:35:51
PS C:\Windows\system32>
