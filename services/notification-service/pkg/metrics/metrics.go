// File: pkg/metrics/metrics.go
package metrics

import (
	"github.com/prometheus/client_golang/prometheus"
	"github.com/prometheus/client_golang/prometheus/promauto"
)

// Metrics struct holds all Prometheus metrics
type Metrics struct {
	// Counter metrics
	NotificationsConsumed   *prometheus.CounterVec
	NotificationsCreated    *prometheus.CounterVec
	ErrorsTotal            *prometheus.CounterVec
	RabbitMQPublishSuccess *prometheus.CounterVec
	RabbitMQPublishFailed  *prometheus.CounterVec
	RedisHits              prometheus.Counter
	RedisMisses            prometheus.Counter

	// Histogram metrics
	NotificationProcessingDuration *prometheus.HistogramVec
	HTTPRequestDuration            *prometheus.HistogramVec
	DatabaseQueryDuration          *prometheus.HistogramVec
	KafkaReadDuration              *prometheus.HistogramVec

	// Gauge metrics
	ActiveWebSocketConnections prometheus.Gauge
	KafkaConsumerLag           prometheus.Gauge
	OutboxQueueSize           prometheus.Gauge
}

// NewMetrics creates and registers all Prometheus metrics
func NewMetrics() *Metrics {
	m := &Metrics{
		// Counters
		NotificationsConsumed: promauto.NewCounterVec(
			prometheus.CounterOpts{
				Name: "notifications_consumed_total",
				Help: "Total number of Kafka messages consumed",
			},
			[]string{"source_service", "event_type"},
		),
		NotificationsCreated: promauto.NewCounterVec(
			prometheus.CounterOpts{
				Name: "notifications_created_total",
				Help: "Total number of notifications created",
			},
			[]string{"notification_type", "priority"},
		),
		ErrorsTotal: promauto.NewCounterVec(
			prometheus.CounterOpts{
				Name: "errors_total",
				Help: "Total number of errors by type",
			},
			[]string{"error_type", "operation"},
		),
		RabbitMQPublishSuccess: promauto.NewCounterVec(
			prometheus.CounterOpts{
				Name: "rabbitmq_publish_success_total",
				Help: "Total number of successful RabbitMQ publishes",
			},
			[]string{"exchange", "routing_key"},
		),
		RabbitMQPublishFailed: promauto.NewCounterVec(
			prometheus.CounterOpts{
				Name: "rabbitmq_publish_failed_total",
				Help: "Total number of failed RabbitMQ publishes",
			},
			[]string{"exchange", "routing_key"},
		),
		RedisHits: promauto.NewCounter(
			prometheus.CounterOpts{
				Name: "redis_hits_total",
				Help: "Total number of Redis cache hits",
			},
		),
		RedisMisses: promauto.NewCounter(
			prometheus.CounterOpts{
				Name: "redis_misses_total",
				Help: "Total number of Redis cache misses",
			},
		),

		// Histograms
		NotificationProcessingDuration: promauto.NewHistogramVec(
			prometheus.HistogramOpts{
				Name:    "notification_processing_duration_seconds",
				Help:    "Duration of notification processing in seconds",
				Buckets: prometheus.DefBuckets,
			},
			[]string{"source_service", "event_type"},
		),
		HTTPRequestDuration: promauto.NewHistogramVec(
			prometheus.HistogramOpts{
				Name:    "http_request_duration_seconds",
				Help:    "Duration of HTTP requests in seconds",
				Buckets: prometheus.DefBuckets,
			},
			[]string{"method", "path", "status"},
		),
		DatabaseQueryDuration: promauto.NewHistogramVec(
			prometheus.HistogramOpts{
				Name:    "database_query_duration_seconds",
				Help:    "Duration of database queries in seconds",
				Buckets: prometheus.DefBuckets,
			},
			[]string{"operation", "table"},
		),
		KafkaReadDuration: promauto.NewHistogramVec(
			prometheus.HistogramOpts{
				Name:    "kafka_read_duration_seconds",
				Help:    "Duration of Kafka read operations in seconds",
				Buckets: prometheus.DefBuckets,
			},			[]string{"topic", "partition"},
		),

		// Gauges
		ActiveWebSocketConnections: promauto.NewGauge(
			prometheus.GaugeOpts{
				Name: "active_websocket_connections",
				Help: "Current number of active WebSocket connections",
			},
		),
		KafkaConsumerLag: promauto.NewGauge(
			prometheus.GaugeOpts{
				Name: "kafka_consumer_lag",
				Help: "Current Kafka consumer lag",
			},
		),
		OutboxQueueSize: promauto.NewGauge(
			prometheus.GaugeOpts{
				Name: "outbox_queue_size",
				Help: "Current number of pending outbox messages",
			},
		),
	}
	return m
}

// Global metrics instance
var globalMetrics *Metrics

// Init initializes the global metrics instance
func Init() *Metrics {
	if globalMetrics == nil {
		globalMetrics = NewMetrics()
	}
	return globalMetrics
}

// Get returns the global metrics instance
func Get() *Metrics {
	if globalMetrics == nil {
		return Init()
	}
	return globalMetrics
}