// File: BlogService.Tests/S38ScheduledPublishingTests.cs
// layer:    Tests
// purpose:  S38 — status machine guards for scheduled publishing.

using BlogService.Domain.Entities;
using BlogService.Domain.Services;
using FluentAssertions;

namespace BlogService.Tests;

public sealed class S38ScheduledPublishingTests
{
    [Fact]
    public void Draft_To_Scheduled_Is_Legal()
    {
        PostStatusMachine.CanTransition(PostStatus.Draft, PostStatus.Scheduled).Should().BeTrue();
    }

    [Fact]
    public void Scheduled_To_Published_Is_Legal()
    {
        PostStatusMachine.CanTransition(PostStatus.Scheduled, PostStatus.Published).Should().BeTrue();
    }

    [Fact]
    public void Scheduled_To_Draft_Cancel_Is_Legal()
    {
        PostStatusMachine.CanTransition(PostStatus.Scheduled, PostStatus.Draft).Should().BeTrue();
    }

    [Fact]
    public void Published_To_Scheduled_Is_Illegal()
    {
        PostStatusMachine.CanTransition(PostStatus.Published, PostStatus.Scheduled).Should().BeFalse();
    }

    [Fact]
    public void Same_Status_Is_Allowed_NoOp()
    {
        // Exactly-once guard relies on same-status being a legal no-op.
        PostStatusMachine.CanTransition(PostStatus.Published, PostStatus.Published).Should().BeTrue();
        PostStatusMachine.EnsureTransition(PostStatus.Published, PostStatus.Published).Should().Be(PostStatus.Published);
    }

    [Fact]
    public void Draft_To_Archived_Is_Legal()
    {
        PostStatusMachine.CanTransition(PostStatus.Draft, PostStatus.Archived).Should().BeTrue();
    }

    [Fact]
    public void Archived_To_Published_Replay_Is_Legal()
    {
        PostStatusMachine.CanTransition(PostStatus.Archived, PostStatus.Published).Should().BeTrue();
    }

    [Fact]
    public void ScheduledPubStatus_Constants()
    {
        ScheduledPubStatus.Scheduled.Should().Be("scheduled");
        ScheduledPubStatus.Published.Should().Be("published");
        ScheduledPubStatus.Cancelled.Should().Be("cancelled");
        ScheduledPubStatus.Failed.Should().Be("failed");
    }
}
