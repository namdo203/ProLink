namespace ProLink.Ihm.Models;

public enum ConnectionStatus
{
    None,
    Pending,
    Received,
    Connected
}

public enum InvitationState
{
    Pending,
    Accepted,
    Declined
}

public sealed class ProfessionalMember
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required string Headline { get; set; }
    public required string Location { get; set; }
    public required string AvatarUrl { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? CoverUrl { get; set; }
    public string About { get; set; } = string.Empty;
    public List<string> Skills { get; set; } = [];
    public List<string> Experience { get; set; } = [];
    public List<string> Education { get; set; } = [];
    public string Initials => string.Join("", Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(part => part[0]));
}

public sealed class FeedPost
{
    public required string Id { get; init; }
    public required string AuthorId { get; init; }
    public required string Text { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public int InitialLikeCount { get; set; }
    public HashSet<string> LikedBy { get; set; } = [];
    public List<PostComment> Comments { get; set; } = [];
}

public sealed record PostComment(string Id, string AuthorId, string Text, DateTime CreatedAt);

public sealed class DemoNotification
{
    public required string Id { get; init; }
    public required string RecipientId { get; init; }
    public required string ActorId { get; init; }
    public required string Text { get; init; }
    public required string Type { get; init; }
    public string? Target { get; set; }
    public string? RelatedId { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public bool IsRead { get; set; }
}

public sealed class LocalConversation
{
    public required string Id { get; init; }
    public List<string> ParticipantIds { get; set; } = [];
    public List<LocalMessage> Messages { get; set; } = [];
}

public sealed class LocalMessage
{
    public required string Id { get; init; }
    public required string ConversationId { get; init; }
    public required string SenderId { get; init; }
    public required string RecipientId { get; init; }
    public required string Text { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.Now;
}

public sealed class ConnectionInvitation
{
    public required string Id { get; init; }
    public required string SenderId { get; init; }
    public required string RecipientId { get; init; }
    public InvitationState State { get; set; } = InvitationState.Pending;
    public DateTime CreatedAt { get; init; } = DateTime.Now;
}

public sealed class DemoAccount
{
    public required string UserId { get; init; }
    public required string Email { get; init; }
    public required string PasswordHash { get; init; }
}

public sealed class DemoDataStore
{
    public List<ProfessionalMember> Members { get; set; } = [];
    public List<DemoAccount> Accounts { get; set; } = [];
    public List<ConnectionInvitation> Invitations { get; set; } = [];
    public List<FeedPost> Posts { get; set; } = [];
    public List<DemoNotification> Notifications { get; set; } = [];
    public List<LocalConversation> Conversations { get; set; } = [];
}
