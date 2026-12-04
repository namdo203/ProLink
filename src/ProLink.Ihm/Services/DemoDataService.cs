using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.JSInterop;
using ProLink.Ihm.Models;

namespace ProLink.Ihm.Services;

public sealed class DemoDataService(IJSRuntime jsRuntime) : IDemoDataService
{
    private const string DataStorageKey = "prolink.shared.v1";
    private const string SessionStorageKey = "prolink.session.v1";
    private const string DefaultAvatarUrl = "/images/avatar-default.svg";
    private const string DefaultCoverUrl = "/images/profile-cover.svg";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly Dictionary<string, (string Avatar, string Cover)> DemoProfileImages = new(StringComparer.Ordinal)
    {
        ["thomas-martin"] = ("photo-1560250097-0b93528c311a", "photo-1518005020951-eccb494ad742"),
        ["sophie-bernard"] = ("photo-1494790108377-be9c29b29330", "photo-1497366754035-f200968a6e72"),
        ["thomas"] = ("photo-1500648767791-00dcc994a43e", "photo-1497366216548-37526070297c"),
        ["amelie"] = ("photo-1534528741775-53994a69daeb", "photo-1497366811353-6870744d04b2"),
        ["sophie"] = ("photo-1544005313-94ddf0286df2", "photo-1497366412874-3415097a27e7"),
        ["marc"] = ("photo-1506794778202-cad84cf45f1d", "photo-1524758631624-e2822e304c36"),
        ["laura"] = ("photo-1488426862026-3ee34a7d66df", "photo-1497366858526-0766cadbe8fa"),
        ["nicolas"] = ("photo-1519085360753-af0119f7cbe7", "photo-1521737711867-e3b97375f902"),
        ["elodie"] = ("photo-1508214751196-bcfd4ca60f91", "photo-1517245386807-bb43f82c33c4"),
        ["fabien"] = ("photo-1684919556999-a42d37ffccc1", "photo-1504384308090-c894fdcc538d"),
        ["rose"] = ("photo-1524504388940-b1c1722653e1", "photo-1522071820081-009f0129c71c")
    };
    private DemoDataStore data = new();
    private string? currentUserId;

    public event Action? StateChanged;

    public bool IsInitialized { get; private set; }
    public bool IsAuthenticated => currentUserId is not null;
    public ProfessionalMember CurrentUser => GetMember(currentUserId ?? throw new InvalidOperationException("Aucun compte n’est connecté."));
    public IReadOnlyList<ProfessionalMember> Members => data.Members.Where(member => member.Id != currentUserId).ToList();
    public IReadOnlyList<FeedPost> Posts => data.Posts;
    public IReadOnlyList<DemoNotification> Notifications => IsAuthenticated
        ? data.Notifications.Where(notification => notification.RecipientId == currentUserId).OrderByDescending(notification => notification.CreatedAt).ToList()
        : [];
    public IReadOnlyList<LocalConversation> Conversations => IsAuthenticated
        ? data.Conversations.Where(conversation => conversation.ParticipantIds.Contains(currentUserId!))
            .OrderByDescending(conversation => conversation.Messages.LastOrDefault()?.CreatedAt ?? DateTime.MinValue).ToList()
        : [];
    public int UnreadNotificationCount => Notifications.Count(notification => !notification.IsRead);
    public IEnumerable<ProfessionalMember> SuggestedMembers => Members.Where(member => GetConnectionStatus(member.Id) == ConnectionStatus.None);

    public async Task InitializeAsync()
    {
        if (IsInitialized)
            return;

        // Chaque lancement de l’application repart des données de démonstration.
        data = CreateSeedData();
        currentUserId = null;

        await SaveDataAsync();
        await jsRuntime.InvokeVoidAsync("prolinkStorage.remove", SessionStorageKey);

        IsInitialized = true;
        NotifyStateChanged();
    }

    public async Task<bool> RegisterAccountAsync(string name, string email, string password)
    {
        EnsureInitialized();
        var normalizedEmail = email.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(normalizedEmail) ||
            string.IsNullOrWhiteSpace(password) || data.Accounts.Any(account => account.Email.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase)))
            return false;

        var userId = Guid.NewGuid().ToString("N");
        data.Members.Add(new ProfessionalMember
        {
            Id = userId,
            Name = name.Trim(),
            Email = normalizedEmail,
            Headline = "Membre ProLink",
            Location = "France",
            AvatarUrl = DefaultAvatarUrl,
            CoverUrl = DefaultCoverUrl,
            About = string.Empty
        });
        data.Accounts.Add(new DemoAccount { UserId = userId, Email = normalizedEmail, PasswordHash = HashPassword(password) });
        await SaveDataAsync();
        NotifyStateChanged();
        return true;
    }

    public async Task<bool> LoginAsync(string email, string password)
    {
        EnsureInitialized();
        var account = data.Accounts.FirstOrDefault(candidate => candidate.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase));
        if (account is null || account.PasswordHash != HashPassword(password))
            return false;

        currentUserId = account.UserId;
        await SaveSessionAsync();
        NotifyStateChanged();
        return true;
    }

    public async Task LogoutAsync()
    {
        EnsureInitialized();
        await jsRuntime.InvokeVoidAsync("prolinkStorage.remove", SessionStorageKey);
        currentUserId = null;
        NotifyStateChanged();
    }

    public async Task SaveProfileAsync()
    {
        EnsureAuthenticated();
        await SaveDataAsync();
        NotifyStateChanged();
    }

    public ProfessionalMember GetMember(string id) =>
        data.Members.FirstOrDefault(member => member.Id == id)
        ?? throw new ArgumentException($"Le membre « {id} » n’existe pas.", nameof(id));

    public ProfessionalMember GetOtherParticipant(LocalConversation conversation)
    {
        EnsureAuthenticated();
        var participantId = conversation.ParticipantIds.FirstOrDefault(id => id != currentUserId)
            ?? throw new InvalidOperationException("Cette conversation ne contient aucun autre participant.");
        return GetMember(participantId);
    }

    public ConnectionStatus GetConnectionStatus(string memberId)
    {
        EnsureAuthenticated();
        if (memberId == currentUserId)
            return ConnectionStatus.Connected;

        var relevantInvitations = data.Invitations
            .Where(invitation => (invitation.SenderId == currentUserId && invitation.RecipientId == memberId) ||
                                 (invitation.SenderId == memberId && invitation.RecipientId == currentUserId))
            .OrderByDescending(invitation => invitation.CreatedAt)
            .ToList();

        if (relevantInvitations.Any(invitation => invitation.State == InvitationState.Accepted))
            return ConnectionStatus.Connected;

        var latestPending = relevantInvitations.FirstOrDefault(invitation => invitation.State == InvitationState.Pending);
        if (latestPending is null)
            return ConnectionStatus.None;
        return latestPending.SenderId == currentUserId ? ConnectionStatus.Pending : ConnectionStatus.Received;
    }

    public async Task SendInvitationAsync(string memberId)
    {
        EnsureAuthenticated();
        if (!data.Members.Any(member => member.Id == memberId) || GetConnectionStatus(memberId) != ConnectionStatus.None)
            return;

        var invitation = new ConnectionInvitation
        {
            Id = Guid.NewGuid().ToString("N"),
            SenderId = currentUserId!,
            RecipientId = memberId
        };
        data.Invitations.Add(invitation);
        AddNotification(memberId, currentUserId!, "vous a envoyé une invitation à rejoindre son réseau.", "connexion", "/network?tab=received", invitation.Id);
        await SaveDataAsync();
        NotifyStateChanged();
    }

    public async Task AcceptInvitationAsync(string memberId)
    {
        EnsureAuthenticated();
        var invitation = data.Invitations.LastOrDefault(item =>
            item.SenderId == memberId && item.RecipientId == currentUserId && item.State == InvitationState.Pending);
        if (invitation is null)
            return;

        invitation.State = InvitationState.Accepted;
        MarkRelatedNotificationsRead(invitation.Id);
        AddNotification(memberId, currentUserId!, "a accepté votre invitation à rejoindre son réseau.", "connexion", "/network?tab=connected", invitation.Id + ":accepted");
        await SaveDataAsync();
        NotifyStateChanged();
    }

    public async Task DeclineInvitationAsync(string memberId)
    {
        EnsureAuthenticated();
        var invitation = data.Invitations.LastOrDefault(item =>
            item.SenderId == memberId && item.RecipientId == currentUserId && item.State == InvitationState.Pending);
        if (invitation is null)
            return;

        invitation.State = InvitationState.Declined;
        MarkRelatedNotificationsRead(invitation.Id);
        AddNotification(memberId, currentUserId!, "a refusé votre invitation à rejoindre son réseau.", "connexion", "/network?tab=sent", invitation.Id + ":declined");
        await SaveDataAsync();
        NotifyStateChanged();
    }

    public async Task ToggleLikeAsync(FeedPost post)
    {
        EnsureAuthenticated();
        var relatedId = $"like:{post.Id}:{currentUserId}";
        if (!post.LikedBy.Add(currentUserId!))
        {
            post.LikedBy.Remove(currentUserId!);
            data.Notifications.RemoveAll(notification => notification.RecipientId == post.AuthorId && notification.RelatedId == relatedId);
        }
        else if (post.AuthorId != currentUserId)
        {
            AddNotification(post.AuthorId, currentUserId!, "a aimé votre publication.", "reaction", $"/feed#{post.Id}", relatedId);
        }

        await SaveDataAsync();
        NotifyStateChanged();
    }

    public async Task AddPostAsync(string text, string? imageUrl = null)
    {
        EnsureAuthenticated();
        if (string.IsNullOrWhiteSpace(text))
            return;

        data.Posts.Insert(0, new FeedPost
        {
            Id = Guid.NewGuid().ToString("N"),
            AuthorId = currentUserId!,
            Text = text.Trim(),
            ImageUrl = imageUrl
        });
        await SaveDataAsync();
        NotifyStateChanged();
    }

    public async Task AddCommentAsync(FeedPost post, string text)
    {
        EnsureAuthenticated();
        if (string.IsNullOrWhiteSpace(text))
            return;

        var commentId = Guid.NewGuid().ToString("N");
        post.Comments.Add(new PostComment(commentId, currentUserId!, text.Trim(), DateTime.Now));
        if (post.AuthorId != currentUserId)
            AddNotification(post.AuthorId, currentUserId!, "a commenté votre publication.", "commentaire", $"/feed#{post.Id}", commentId);

        await SaveDataAsync();
        NotifyStateChanged();
    }

    public async Task<LocalConversation> GetOrCreateConversationAsync(string memberId)
    {
        EnsureAuthenticated();
        if (memberId == currentUserId)
            throw new ArgumentException("Vous ne pouvez pas démarrer une conversation avec vous-même.", nameof(memberId));

        _ = GetMember(memberId);
        var participantIds = new[] { currentUserId!, memberId }.OrderBy(id => id, StringComparer.Ordinal).ToList();
        var conversationId = string.Join("--", participantIds);
        var conversation = data.Conversations.FirstOrDefault(item => item.Id == conversationId);
        if (conversation is null)
        {
            conversation = new LocalConversation { Id = conversationId, ParticipantIds = participantIds };
            data.Conversations.Add(conversation);
            await SaveDataAsync();
            NotifyStateChanged();
        }

        return conversation;
    }

    public async Task SendMessageAsync(LocalConversation conversation, string text)
    {
        EnsureAuthenticated();
        if (string.IsNullOrWhiteSpace(text))
            return;
        if (!conversation.ParticipantIds.Contains(currentUserId!))
            throw new InvalidOperationException("Vous ne pouvez pas envoyer de message dans cette conversation.");

        var recipientId = conversation.ParticipantIds.FirstOrDefault(id => id != currentUserId)
            ?? throw new InvalidOperationException("La conversation n’a pas de destinataire.");
        var messageId = Guid.NewGuid().ToString("N");
        conversation.Messages.Add(new LocalMessage
        {
            Id = messageId,
            ConversationId = conversation.Id,
            SenderId = currentUserId!,
            RecipientId = recipientId,
            Text = text.Trim(),
            CreatedAt = DateTime.Now
        });
        AddNotification(recipientId, currentUserId!, "vous a envoyé un message.", "message", $"/messaging?conversation={Uri.EscapeDataString(conversation.Id)}", messageId);
        await SaveDataAsync();
        NotifyStateChanged();
    }

    public async Task MarkNotificationReadAsync(DemoNotification notification)
    {
        EnsureAuthenticated();
        if (notification.RecipientId != currentUserId)
            throw new InvalidOperationException("Vous ne pouvez pas modifier la notification d’un autre compte.");
        notification.IsRead = true;
        await SaveDataAsync();
        NotifyStateChanged();
    }

    public async Task MarkAllNotificationsReadAsync()
    {
        EnsureAuthenticated();
        foreach (var notification in Notifications)
            notification.IsRead = true;
        await SaveDataAsync();
        NotifyStateChanged();
    }

    private void AddNotification(string recipientId, string actorId, string text, string type, string target, string relatedId)
    {
        if (data.Notifications.Any(notification => notification.RecipientId == recipientId && notification.RelatedId == relatedId))
            return;

        data.Notifications.Add(new DemoNotification
        {
            Id = Guid.NewGuid().ToString("N"),
            RecipientId = recipientId,
            ActorId = actorId,
            Text = text,
            Type = type,
            Target = target,
            RelatedId = relatedId
        });
    }

    private void MarkRelatedNotificationsRead(string relatedId)
    {
        foreach (var notification in data.Notifications.Where(item => item.RecipientId == currentUserId && item.RelatedId == relatedId))
            notification.IsRead = true;
    }

    private async Task SaveDataAsync() =>
        await jsRuntime.InvokeVoidAsync("prolinkStorage.set", DataStorageKey, JsonSerializer.Serialize(data, JsonOptions));

    private async Task SaveSessionAsync() =>
        await jsRuntime.InvokeVoidAsync("prolinkStorage.set", SessionStorageKey, currentUserId);

    private static string HashPassword(string password) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));

    private void EnsureInitialized()
    {
        if (!IsInitialized)
            throw new InvalidOperationException("Les données de démonstration ne sont pas encore initialisées.");
    }

    private void EnsureAuthenticated()
    {
        EnsureInitialized();
        if (!IsAuthenticated)
            throw new InvalidOperationException("Connectez-vous pour effectuer cette action.");
    }

    private void NotifyStateChanged() => StateChanged?.Invoke();

    private static string BuildDemoImageUrl(string imageId, int width, int height) =>
        $"https://images.unsplash.com/{imageId}?auto=format&fit=crop&w={width}&h={height}&q=85";

    private static DemoDataStore CreateSeedData()
    {
        var members = new List<ProfessionalMember>
        {
            new() { Id = "thomas-martin", Name = "Thomas Martin", Headline = "Candidat / Chercheur d'emploi · Étudiant en fin de cursus universitaire", Location = "Grenoble, France", Email = "thomas.martin@prolink.fr", AvatarUrl = DefaultAvatarUrl, CoverUrl = DefaultCoverUrl, About = "À 24 ans, je termine mon Master 2 MIASHS – Parcours DCISS à l’Université Grenoble Alpes. Je prépare mon entrée dans le monde professionnel et recherche un premier emploi dans mon domaine de formation.", Education = ["Master 2 MIASHS – Parcours DCISS · Université Grenoble Alpes · 2026–2027"] },
            new() { Id = "sophie-bernard", Name = "Sophie Bernard", Headline = "Chargée de recrutement · Entreprise de services numériques", Location = "France", Email = "sophie.bernard@prolink.fr", AvatarUrl = DefaultAvatarUrl, CoverUrl = DefaultCoverUrl, About = "À 35 ans, je travaille comme chargée de recrutement dans une entreprise de services numériques. J’identifie des profils correspondant aux besoins des équipes et échange avec les candidats et les professionnels.", Skills = ["Recrutement", "Sourcing", "Relations candidats"] },
            new() { Id = "thomas", Name = "Thomas Leroy", Headline = "Ingénieur logiciel · Cloud & plateformes", Location = "Lyon, France", Email = "thomas@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1500648767791-00dcc994a43e?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["C#", "Cloud", "Architecture"] },
            new() { Id = "amelie", Name = "Amélie Bernard", Headline = "Product designer chez Studio Miro", Location = "Bordeaux, France", Email = "amelie@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1534528741775-53994a69daeb?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["Design produit", "Figma", "Accessibilité"] },
            new() { Id = "sophie", Name = "Sophie Chen", Headline = "Consultante en stratégie · Indépendante", Location = "Paris, France", Email = "sophie@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1544005313-94ddf0286df2?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["Conseil", "Stratégie", "Transformation"] },
            new() { Id = "marc", Name = "Marc Richard", Headline = "Ingénieur logiciel chez Octave", Location = "Nantes, France", Email = "marc@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1506794778202-cad84cf45f1d?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["Développement", "C#", "DevOps"] },
            new() { Id = "laura", Name = "Laura Petit", Headline = "Designer produit · Éducation", Location = "Lille, France", Email = "laura@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1488426862026-3ee34a7d66df?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["UX", "Recherche", "Prototypage"] },
            new() { Id = "nicolas", Name = "Nicolas Dubois", Headline = "Responsable commercial chez Lumen", Location = "Toulouse, France", Email = "nicolas@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1519085360753-af0119f7cbe7?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["Vente", "Partenariats", "Négociation"] },
            new() { Id = "elodie", Name = "Élodie Martin", Headline = "Architecte logiciel · Solutions durables", Location = "Nantes, France", Email = "elodie@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1508214751196-bcfd4ca60f91?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["Architecture", "Cloud", "Sécurité"] },
            new() { Id = "fabien", Name = "Fabien Blanc", Headline = "Data analyst chez Horizon", Location = "Bordeaux, France", Email = "fabien@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1507003211169-0a1dd722f8d2?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["Données", "Python", "Visualisation"] },
            new() { Id = "rose", Name = "Rose Garnier", Headline = "Responsable RH · Culture & talents", Location = "Lille, France", Email = "rose@prolink.fr", AvatarUrl = "https://images.unsplash.com/photo-1524504388940-b1c1722653e1?auto=format&fit=crop&w=160&h=160&q=85", Skills = ["Ressources humaines", "Recrutement", "Culture"] }
        };

        foreach (var member in members)
        {
            if (DemoProfileImages.TryGetValue(member.Id, out var images))
            {
                member.AvatarUrl = BuildDemoImageUrl(images.Avatar, 320, 320);
                member.CoverUrl = BuildDemoImageUrl(images.Cover, 1400, 420);
            }
        }

        var store = new DemoDataStore
        {
            Members = members,
            Accounts =
            [
                new DemoAccount { UserId = "thomas-martin", Email = "thomas.martin@prolink.fr", PasswordHash = HashPassword("ProLink123!") },
                new DemoAccount { UserId = "sophie-bernard", Email = "sophie.bernard@prolink.fr", PasswordHash = HashPassword("ProLink123!") }
            ],
            Posts =
            [
                new() { Id = "p1", AuthorId = "sophie-bernard", Text = "Ce matin, notre équipe a réuni clients et partenaires autour d’une question essentielle : comment rendre le numérique plus humain ? Des échanges généreux, des idées concrètes et une belle énergie collective. Merci à toutes les personnes présentes !", ImageUrl = "https://images.unsplash.com/photo-1517245386807-bb43f82c33c4?auto=format&fit=crop&w=1200&h=720&q=85", CreatedAt = DateTime.Now.AddHours(-2), InitialLikeCount = 28 },
                new() { Id = "p2", AuthorId = "thomas", Text = "Après trois mois de collaboration, nous venons de mettre en ligne la nouvelle plateforme de notre client. Le meilleur rappel que les projets réussis sont avant tout des aventures d’équipe. Bravo à toutes et tous !", ImageUrl = "https://images.unsplash.com/photo-1521737711867-e3b97375f902?auto=format&fit=crop&w=1200&h=720&q=85", CreatedAt = DateTime.Now.AddHours(-8), InitialLikeCount = 16 },
                new() { Id = "p3", AuthorId = "amelie", Text = "Un petit rappel pour les équipes produit : prendre le temps d’observer les personnes qui utilisent notre produit reste le meilleur raccourci vers une expérience plus simple. Quelles sont vos méthodes préférées ?", CreatedAt = DateTime.Now.AddDays(-1), InitialLikeCount = 42 },
                new() { Id = "p4", AuthorId = "thomas-martin", Text = "Cette semaine, nous avons repensé notre parcours d’accueil à partir de retours utilisateurs. Trois enseignements à retenir : écouter avant de concevoir, tester tôt et partager les apprentissages avec toute l’équipe.", CreatedAt = DateTime.Now.AddDays(-2), InitialLikeCount = 11, LikedBy = ["thomas"], Comments = [new PostComment("seed-comment-p4-rose", "rose", "Merci pour ce partage, l’écoute change vraiment la donne.", DateTime.Now.AddDays(-2))] }
            ],
            Conversations =
            [
                SeedConversation("thomas-martin", "sophie-bernard",
                    ("sophie-bernard", "Bonjour Thomas, avez-vous reçu mon dernier compte rendu ?", -3),
                    ("thomas-martin", "Oui, merci Sophie ! Je le lis cet après-midi.", -2),
                    ("sophie-bernard", "Parfait, on en reparle demain.", -1)),
                SeedConversation("thomas-martin", "thomas", ("thomas", "Merci pour votre retour sur la maquette !", -24)),
                SeedConversation("thomas-martin", "amelie", ("amelie", "Très intéressant. Pouvons-nous en reparler cette semaine ?", -48))
            ]
        };

        store.Invitations.AddRange(
            SeedInvitation("sophie", "thomas-martin", InvitationState.Accepted, -200),
            SeedInvitation("marc", "thomas-martin", InvitationState.Pending, -8),
            SeedInvitation("thomas-martin", "elodie", InvitationState.Pending, -30),
            SeedInvitation("thomas-martin", "rose", InvitationState.Accepted, -300),
            SeedInvitation("thomas-martin", "amelie", InvitationState.Accepted, -400),
            SeedInvitation("thomas-martin", "thomas", InvitationState.Accepted, -500));

        store.Notifications.AddRange(
            SeedNotification("n1", "thomas-martin", "sophie", "a accepté votre invitation à rejoindre son réseau.", "connexion", "/network?tab=connected", "seed-invitation-sophie-thomas-martin:accepted", -20),
            SeedNotification("n2", "thomas-martin", "thomas", "a aimé votre publication.", "reaction", "/feed#p4", "like:p4:thomas", -120),
            SeedNotification("n3", "thomas-martin", "amelie", "vous a envoyé un message.", "message", "/messaging?conversation=amelie--thomas-martin", "seed-message-amelie--thomas-martin-0", -300),
            SeedNotification("n4", "thomas-martin", "rose", "a commenté votre publication.", "commentaire", "/feed#p4", "seed-comment-p4-rose", -1440, true),
            SeedNotification("n5", "thomas-martin", "marc", "vous a envoyé une invitation à rejoindre son réseau.", "connexion", "/network?tab=received", "seed-invitation-marc-thomas-martin", -8));

        return store;
    }

    private static ConnectionInvitation SeedInvitation(string senderId, string recipientId, InvitationState state, int minutesAgo) =>
        new() { Id = $"seed-invitation-{senderId}-{recipientId}", SenderId = senderId, RecipientId = recipientId, State = state, CreatedAt = DateTime.Now.AddMinutes(minutesAgo) };

    private static DemoNotification SeedNotification(string id, string recipientId, string actorId, string text, string type, string target, string relatedId, int minutesAgo, bool isRead = false) =>
        new() { Id = id, RecipientId = recipientId, ActorId = actorId, Text = text, Type = type, Target = target, RelatedId = relatedId, CreatedAt = DateTime.Now.AddMinutes(minutesAgo), IsRead = isRead };

    private static LocalConversation SeedConversation(string firstId, string secondId, params (string SenderId, string Text, int HoursAgo)[] messages)
    {
        var participants = new[] { firstId, secondId }.OrderBy(id => id, StringComparer.Ordinal).ToList();
        var id = string.Join("--", participants);
        return new LocalConversation
        {
            Id = id,
            ParticipantIds = participants,
            Messages = messages.Select((message, index) => new LocalMessage
            {
                Id = $"seed-message-{id}-{index}",
                ConversationId = id,
                SenderId = message.SenderId,
                RecipientId = message.SenderId == firstId ? secondId : firstId,
                Text = message.Text,
                CreatedAt = DateTime.Now.AddHours(message.HoursAgo)
            }).ToList()
        };
    }
}
