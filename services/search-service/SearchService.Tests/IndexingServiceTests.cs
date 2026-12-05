using SearchService.Domain.Entities;
using SearchService.Infrastructure.Services;
using Xunit;

namespace SearchService.Tests;

public class IndexingServiceTests
{
    private static (IndexingService service, FakeSearchDocumentRepository docs, FakeOutboxRepository outbox, FakeContentTypeRepository contentTypes, FakeIndexingAdapter adapter) CreateSut()
    {
        var docs = new FakeSearchDocumentRepository();
        var outbox = new FakeOutboxRepository();
        var contentTypes = new FakeContentTypeRepository();
        var adapter = new FakeIndexingAdapter();
        var service = new IndexingService(docs, outbox, contentTypes, new[] { adapter });
        return (service, docs, outbox, contentTypes, adapter);
    }

    [Fact]
    public async Task IndexDocumentAsync_AddsNewDocument()
    {
        var (service, docs, _, _, _) = CreateSut();
        var doc = new SearchDocument { EntityType = "fake", EntityId = Guid.NewGuid(), Title = "T" };

        await service.IndexDocumentAsync(doc);

        Assert.Single(docs.Documents);
    }

    [Fact]
    public async Task IndexDocumentAsync_UpdatesExistingDocument()
    {
        var (service, docs, _, _, _) = CreateSut();
        var entityId = Guid.NewGuid();
        await service.IndexDocumentAsync(new SearchDocument { EntityType = "fake", EntityId = entityId, Title = "Old" });
        await service.IndexDocumentAsync(new SearchDocument { EntityType = "fake", EntityId = entityId, Title = "New" });

        Assert.Single(docs.Documents);
        Assert.Equal("New", docs.Documents[0].Title);
    }

    [Fact]
    public async Task IndexFromPayloadAsync_UsesAdapter()
    {
        var (service, docs, _, _, adapter) = CreateSut();

        await service.IndexFromPayloadAsync("fake", Guid.NewGuid(), "{\"id\":1}");

        Assert.Equal(1, adapter.ExtractCallCount);
        Assert.Single(docs.Documents);
    }

    [Fact]
    public async Task IndexFromPayloadAsync_ThrowsForUnknownEntityType()
    {
        var (service, _, _, _, _) = CreateSut();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.IndexFromPayloadAsync("unknown", Guid.NewGuid(), "{}"));
    }

    [Fact]
    public async Task RemoveDocumentAsync_DeletesByEntity()
    {
        var (service, docs, _, _, _) = CreateSut();
        var entityId = Guid.NewGuid();
        await service.IndexDocumentAsync(new SearchDocument { EntityType = "fake", EntityId = entityId, Title = "T" });

        await service.RemoveDocumentAsync("fake", entityId);

        Assert.Empty(docs.Documents);
    }

    [Fact]
    public async Task ReindexDocumentAsync_ReplaysOutboxMessages()
    {
        var (service, docs, outbox, _, adapter) = CreateSut();
        var entityId = Guid.NewGuid();
        outbox.Messages.Add(new SearchIndexOutbox
        {
            EntityType = "fake",
            EntityId = entityId,
            Operation = "create",
            Payload = "{\"id\":1}",
            Status = "completed"
        });

        await service.ReindexDocumentAsync("fake", entityId);

        Assert.Equal(1, adapter.ExtractCallCount);
        Assert.Single(docs.Documents);
        Assert.Equal("completed", outbox.Messages[0].Status);
    }

    [Fact]
    public async Task ReindexDocumentAsync_DeleteOperationRemovesDocument()
    {
        var (service, docs, outbox, _, _) = CreateSut();
        var entityId = Guid.NewGuid();
        await service.IndexDocumentAsync(new SearchDocument { EntityType = "fake", EntityId = entityId, Title = "T" });
        outbox.Messages.Add(new SearchIndexOutbox
        {
            EntityType = "fake",
            EntityId = entityId,
            Operation = "delete",
            Status = "completed"
        });

        await service.ReindexDocumentAsync("fake", entityId);

        Assert.Empty(docs.Documents);
    }

    [Fact]
    public async Task ReindexCategoryAsync_FiltersByContentTypeCategory()
    {
        var (service, docs, outbox, contentTypes, adapter) = CreateSut();
        contentTypes.ContentTypes.Add(new SearchContentType
        {
            ServiceName = "fake-service",
            EntityType = "fake",
            Category = "projects",
            TypeLabel = "Fake",
            IsActive = true
        });
        outbox.Messages.Add(new SearchIndexOutbox
        {
            EntityType = "fake",
            EntityId = Guid.NewGuid(),
            Operation = "create",
            Payload = "{}",
            Status = "completed"
        });

        await service.ReindexCategoryAsync("projects");

        Assert.Equal(1, adapter.ExtractCallCount);
        Assert.Single(docs.Documents);
    }

    [Fact]
    public async Task ReindexCategoryAsync_NoMatchingCategory_DoesNothing()
    {
        var (service, docs, outbox, _, adapter) = CreateSut();
        outbox.Messages.Add(new SearchIndexOutbox
        {
            EntityType = "fake",
            EntityId = Guid.NewGuid(),
            Operation = "create",
            Payload = "{}",
            Status = "completed"
        });

        await service.ReindexCategoryAsync("nonexistent");

        Assert.Equal(0, adapter.ExtractCallCount);
        Assert.Empty(docs.Documents);
    }

    [Fact]
    public async Task FailedOutboxMessage_MarksFailedAndIncrementsRetry()
    {
        var (service, _, outbox, _, _) = CreateSut();
        outbox.Messages.Add(new SearchIndexOutbox
        {
            EntityType = "unknown",
            EntityId = Guid.NewGuid(),
            Operation = "create",
            Payload = "{}",
            Status = "pending"
        });

        await service.ReindexAllAsync();

        Assert.Equal("failed", outbox.Messages[0].Status);
        Assert.Equal(1, outbox.Messages[0].RetryCount);
        Assert.NotNull(outbox.Messages[0].LastError);
    }
}
