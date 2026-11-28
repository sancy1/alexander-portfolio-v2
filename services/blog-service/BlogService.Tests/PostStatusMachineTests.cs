// File: BlogService.Tests/PostStatusMachineTests.cs
// Purpose: S07 unit tests — legal/illegal post status transitions.

using BlogService.Domain.Entities;
using BlogService.Domain.Services;
using FluentAssertions;

namespace BlogService.Tests;

public sealed class PostStatusMachineTests
{
    [Theory]
    [InlineData("draft", "scheduled")]
    [InlineData("draft", "published")]
    [InlineData("draft", "archived")]
    [InlineData("scheduled", "published")]
    [InlineData("scheduled", "draft")]
    [InlineData("scheduled", "archived")]
    [InlineData("published", "archived")]
    [InlineData("published", "draft")]       // unpublish
    [InlineData("archived", "draft")]
    [InlineData("archived", "published")]   // republish
    public void Legal_Transitions_Allowed(string from, string to)
    {
        PostStatusMachine.CanTransition(from, to).Should().BeTrue();
        PostStatusMachine.EnsureTransition(from, to).Should().Be(to);
    }

    [Theory]
    [InlineData("draft", "draft")]
    [InlineData("scheduled", "scheduled")]
    [InlineData("published", "published")]
    [InlineData("archived", "archived")]
    public void Same_Status_Is_NoOp(string status, string same)
    {
        PostStatusMachine.CanTransition(status, same).Should().BeTrue();
    }

    [Theory]
    [InlineData("published", "scheduled")]  // cannot re-schedule a live post
    [InlineData("draft", "nonexistent")]
    [InlineData("bogus", "draft")]
    public void Illegal_Transitions_Rejected(string from, string to)
    {
        PostStatusMachine.CanTransition(from, to).Should().BeFalse();
        var act = () => PostStatusMachine.EnsureTransition(from, to);
        act.Should().Throw<InvalidPostTransitionException>();
    }
}
