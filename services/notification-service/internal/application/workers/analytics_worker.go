// File: internal/application/workers/analytics_worker.go
package workers

import (
	"context"
	"time"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// AnalyticsRepositoryInterface defines analytics operations
type AnalyticsRepositoryInterface interface {
	AggregateDaily(ctx context.Context, date time.Time) error
	UpdateUniqueUsers(ctx context.Context, date time.Time) error
	CalculateReadRates(ctx context.Context, date time.Time) error
}

// AnalyticsWorker aggregates daily notification metrics
type AnalyticsWorker struct {
	analyticsRepo AnalyticsRepositoryInterface
	runTime       time.Time
}

// NewAnalyticsWorker creates a new analytics worker instance
func NewAnalyticsWorker(analyticsRepo AnalyticsRepositoryInterface) *AnalyticsWorker {
	return &AnalyticsWorker{
		analyticsRepo: analyticsRepo,
		runTime:       time.Date(0, 0, 0, 1, 0, 0, 0, time.UTC), // 1 AM UTC
	}
}

// Start begins the analytics aggregation loop (runs daily at 1 AM UTC)
func (w *AnalyticsWorker) Start(ctx context.Context) {
	logger.Info("Analytics aggregator started - will run daily at 1 AM UTC")
	for {
		now := time.Now().UTC()
		nextRun := time.Date(now.Year(), now.Month(), now.Day(), w.runTime.Hour(), w.runTime.Minute(), 0, 0, time.UTC)
		if now.After(nextRun) {
			nextRun = nextRun.Add(24 * time.Hour)
		}
		waitDuration := nextRun.Sub(now)

		logger.Debug("Analytics aggregator sleeping until next run",
			zap.Duration("wait", waitDuration),
			zap.Time("next_run", nextRun))

		select {
		case <-ctx.Done():
			logger.Info("Analytics aggregator stopping")
			return
		case <-time.After(waitDuration):
			w.aggregate(ctx)
		}
	}
}

// aggregate performs the daily aggregation
func (w *AnalyticsWorker) aggregate(ctx context.Context) {
	yesterday := time.Now().UTC().AddDate(0, 0, -1)
	logger.Info("Running analytics aggregation cycle", zap.Time("date", yesterday))

	// Stage 1: Aggregate general daily totals
	if err := w.analyticsRepo.AggregateDaily(ctx, yesterday); err != nil {
		logger.Error("Failed to aggregate daily analytics records", zap.Error(err))
	}

	// Grace check before kicking off subsequent long-running updates
	select {
	case <-ctx.Done():
		logger.Warn("Analytics worker cut short during database batch processing via context signal")
		return
	default:
	}

	// Stage 2: Update unique user counts
	if err := w.analyticsRepo.UpdateUniqueUsers(ctx, yesterday); err != nil {
		logger.Error("Failed to update unique users tracking", zap.Error(err))
	}

	select {
	case <-ctx.Done():
		logger.Warn("Analytics worker cut short during database batch processing via context signal")
		return
	default:
	}

	// Stage 3: Calculate reading metrics rates
	if err := w.analyticsRepo.CalculateReadRates(ctx, yesterday); err != nil {
		logger.Error("Failed to calculate read rates metrics", zap.Error(err))
	}

	logger.Info("Analytics aggregation completed successfully", zap.Time("date", yesterday))
}