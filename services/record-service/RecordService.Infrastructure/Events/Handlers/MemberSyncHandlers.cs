// filepath: RecordService.Infrastructure/Events/Handlers/MemberSyncHandlers.cs
// layer:    Infrastructure / Events / Handlers
// purpose:  IEventHandler implementations mapping auth user lifecycle events to
//           MemberSyncService actions. One handler per event type (registry contract).

using RecordService.Application.Interfaces.Events;
using RecordService.Domain.Entities;
using RecordService.Infrastructure.Services;

namespace RecordService.Infrastructure.Events.Handlers;

/// <summary>The lifecycle action a member-sync handler applies.</summary>
public enum MemberSyncAction
{
    /// <summary>Create or refresh the member; status active.</summary>
    UpsertActive,
    /// <summary>Soft-deleted account; status suspended.</summary>
    MarkSuspended,
    /// <summary>Permanently deleted account; status deleted.</summary>
    MarkDeleted
}

/// <summary>
/// Base for member-sync handlers. Holds the sync service; subclasses declare their
/// EventType and choose the sync action.
/// </summary>
public abstract class MemberSyncHandlerBase : IEventHandler
{
    private readonly MemberSyncService _sync;

    /// <summary>Creates the handler.</summary>
    protected MemberSyncHandlerBase(MemberSyncService sync) => _sync = sync;

    /// <inheritdoc />
    public abstract string EventType { get; }

    /// <summary>The sync action this handler applies to the member projection.</summary>
    protected abstract MemberSyncAction Action { get; }

    /// <inheritdoc />
    public Task HandleAsync(InboxMessage message, CancellationToken ct = default)
        => Action switch
        {
            MemberSyncAction.UpsertActive => _sync.UpsertActiveAsync(message.Payload, ct),
            MemberSyncAction.MarkSuspended => _sync.MarkSuspendedAsync(message.Payload, ct),
            MemberSyncAction.MarkDeleted => _sync.MarkDeletedAsync(message.Payload, ct),
            _ => throw new InvalidOperationException($"Unknown member sync action: {Action}")
        };
}

/// <summary>social.user.registered — new member, status active.</summary>
public sealed class SocialUserRegisteredHandler : MemberSyncHandlerBase
{
    /// <summary>Creates the handler.</summary>
    public SocialUserRegisteredHandler(MemberSyncService sync) : base(sync) { }
    /// <inheritdoc />
    public override string EventType => "social.user.registered";
    /// <inheritdoc />
    protected override MemberSyncAction Action => MemberSyncAction.UpsertActive;
}

/// <summary>social.user.loggedin — ensure member exists and is active.</summary>
public sealed class SocialUserLoggedInHandler : MemberSyncHandlerBase
{
    /// <summary>Creates the handler.</summary>
    public SocialUserLoggedInHandler(MemberSyncService sync) : base(sync) { }
    /// <inheritdoc />
    public override string EventType => "social.user.loggedin";
    /// <inheritdoc />
    protected override MemberSyncAction Action => MemberSyncAction.UpsertActive;
}

/// <summary>social.user.profile_updated — refresh profile fields, keep active.</summary>
public sealed class SocialUserProfileUpdatedHandler : MemberSyncHandlerBase
{
    /// <summary>Creates the handler.</summary>
    public SocialUserProfileUpdatedHandler(MemberSyncService sync) : base(sync) { }
    /// <inheritdoc />
    public override string EventType => "social.user.profile_updated";
    /// <inheritdoc />
    protected override MemberSyncAction Action => MemberSyncAction.UpsertActive;
}

/// <summary>social.user.soft_deleted — account deactivated; status suspended.</summary>
public sealed class SocialUserSoftDeletedHandler : MemberSyncHandlerBase
{
    /// <summary>Creates the handler.</summary>
    public SocialUserSoftDeletedHandler(MemberSyncService sync) : base(sync) { }
    /// <inheritdoc />
    public override string EventType => "social.user.soft_deleted";
    /// <inheritdoc />
    protected override MemberSyncAction Action => MemberSyncAction.MarkSuspended;
}

/// <summary>social.user.permanently_deleted — terminal; status deleted.</summary>
public sealed class SocialUserPermanentlyDeletedHandler : MemberSyncHandlerBase
{
    /// <summary>Creates the handler.</summary>
    public SocialUserPermanentlyDeletedHandler(MemberSyncService sync) : base(sync) { }
    /// <inheritdoc />
    public override string EventType => "social.user.permanently_deleted";
    /// <inheritdoc />
    protected override MemberSyncAction Action => MemberSyncAction.MarkDeleted;
}
