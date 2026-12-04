using ProLink.Ihm.Models;

namespace ProLink.Ihm.Services;

public interface IDemoDataService
{
    event Action? StateChanged;
    bool IsInitialized { get; }
    bool IsAuthenticated { get; }
    ProfessionalMember CurrentUser { get; }
    IReadOnlyList<ProfessionalMember> Members { get; }
    IReadOnlyList<FeedPost> Posts { get; }
    IReadOnlyList<DemoNotification> Notifications { get; }
    IReadOnlyList<LocalConversation> Conversations { get; }
    int UnreadNotificationCount { get; }
    IEnumerable<ProfessionalMember> SuggestedMembers { get; }
    Task InitializeAsync();
    Task<bool> RegisterAccountAsync(string name, string email, string password);
    Task<bool> LoginAsync(string email, string password);
    Task LogoutAsync();
    Task SaveProfileAsync();
    ProfessionalMember GetMember(string id);
    ProfessionalMember GetOtherParticipant(LocalConversation conversation);
    ConnectionStatus GetConnectionStatus(string memberId);
    Task SendInvitationAsync(string memberId);
    Task AcceptInvitationAsync(string memberId);
    Task DeclineInvitationAsync(string memberId);
    Task ToggleLikeAsync(FeedPost post);
    Task AddPostAsync(string text, string? imageUrl = null);
    Task AddCommentAsync(FeedPost post, string text);
    Task<LocalConversation> GetOrCreateConversationAsync(string memberId);
    Task SendMessageAsync(LocalConversation conversation, string text);
    Task MarkNotificationReadAsync(DemoNotification notification);
    Task MarkAllNotificationsReadAsync();
}
