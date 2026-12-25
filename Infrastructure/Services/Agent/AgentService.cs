using Application.DTOs.Agent;
using Application.Interfaces;
using Application.Interfaces.Agent;
using Domain.Entities.Agent;
using Domain.Exceptions;
using Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Services.Agent;

public class AgentService
{
    private readonly IAgentResponder _responder;
    public bool IsAvailable => _responder.IsAvailable;
    private readonly IAgentConversationRepository _conversationRepository;
    private readonly IAgentMessageRepository _messageRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly AgentOptions _options;
    private readonly ILogger<AgentService> _logger;

    // Семафоры на sessionId для защиты от параллельных запросов к одной сессии.
    // Запись удаляется, когда с ней больше никто не работает, чтобы словарь
    // не рос бесконечно. Работает в пределах одного процесса; между
    // инстансами дополнительно защищает xmin.
    private static readonly Dictionary<string, SessionLockEntry> _sessionLocks = new();
    private static readonly object _locker = new();

    private sealed class SessionLockEntry
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public int References;
    }

    private static SessionLockEntry AcquireEntry(string sessionId)
    {
        lock (_locker)
        {
            if (!_sessionLocks.TryGetValue(sessionId, out var entry))
            {
                entry = new SessionLockEntry();
                _sessionLocks.Add(sessionId, entry);
            }

            entry.References++;
            return entry;
        }
    }

    private static void ReleaseEntry(string sessionId, SessionLockEntry entry)
    {
        entry.Semaphore.Release();
        DropReference(sessionId, entry);
    }

    private static void DropReference(string sessionId, SessionLockEntry entry)
    {
        lock (_locker)
        {
            entry.References--;
            if (entry.References == 0)
                _sessionLocks.Remove(sessionId);
        }
    }

    public AgentService(
        IAgentResponder responder,
        IAgentConversationRepository conversationRepository,
        IAgentMessageRepository messageRepository,
        IUnitOfWork unitOfWork,
        IOptions<AgentOptions> options,
        ILogger<AgentService> logger)
    {
        _responder = responder;
        _conversationRepository = conversationRepository;
        _messageRepository = messageRepository;
        _unitOfWork = unitOfWork;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ChatResponse> ChatAsync(
        ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            throw new DomainException("Message is required");

        // ✅ Проверка: user или guest
        if (request.UserId == null && string.IsNullOrWhiteSpace(request.GuestId))
            throw new DomainException("Either UserId or GuestId is required");

        // Определяем sessionId (генерируем для новых диалогов)
        if (!IsAvailable)
            throw AgentResponder.Unavailable();

        string sessionId = string.IsNullOrWhiteSpace(request.SessionId)
            ? Guid.NewGuid().ToString()
            : request.SessionId;

        using var lease = await LockSessionAsync(sessionId, ct);
        return await ChatWithLockAsync(request, sessionId, ct);
    }

    private sealed class SessionLease(string id, SessionLockEntry entry) : IDisposable
    {
        public void Dispose() => ReleaseEntry(id, entry);
    }

    private static async Task<SessionLease> LockSessionAsync(string sessionId, CancellationToken ct)
    {
        var lockEntry = AcquireEntry(sessionId);
        try
        {
            await lockEntry.Semaphore.WaitAsync(ct);
        }
        catch
        {
            // Waiting was cancelled before the semaphore was acquired: drop the
            // reference without releasing someone else's lock.
            DropReference(sessionId, lockEntry);
            throw;
        }

        return new SessionLease(sessionId, lockEntry);
    }

    private async Task<ChatResponse> ChatWithLockAsync(
        ChatRequest request, string sessionId, CancellationToken ct)
    {
        AgentConversationEntity conversation;

        if (string.IsNullOrWhiteSpace(request.SessionId))
        {
            // Новый диалог
            conversation = request.UserId.HasValue
                ? new AgentConversationEntity(request.UserId.Value, sessionId)
                : new AgentConversationEntity(request.GuestId!, sessionId);

            conversation.SetTitle(request.Message);
            // Добавляем в контекст, сохранение произойдёт одним SaveChanges ниже.
            await _conversationRepository.AddAsync(conversation, ct);
        }
        else
        {
            conversation = await _conversationRepository
                .GetByConversationIdAsync(sessionId, ct)
                ?? throw new NotFoundException($"Session {sessionId} not found");

            // Проверка владельца
            var isOwner = request.UserId.HasValue
                ? conversation.IsOwnedBy(request.UserId.Value)
                : conversation.IsOwnedByGuest(request.GuestId!);

            if (!isOwner)
                throw new ForbiddenException("You don't own this conversation");

            // ✅ Проверка "неактивности" вместо ExpiresAt
            if (conversation.IsExpired(_options.GuestConversationRetentionDays))
            {
                throw new DomainException(
                    $"This conversation has expired " +
                    $"(no activity for {_options.GuestConversationRetentionDays} days). " +
                    "Please start a new one.");
            }
        }

        // 2. Сохраняем сообщение пользователя
        var userMessage = AgentMessage.User(conversation, request.Message);
        await _messageRepository.AddAsync(userMessage, ct);

        // No database transaction is held during the external call.
        var (responseText, state) = await _responder.ReplyAsync(request.Message, conversation.JsonState, ct);
        await _messageRepository.AddAsync(AgentMessage.Assistant(conversation, responseText), ct);
        conversation.UpdateState(state);
        conversation.IncrementMessageCount(2);

        // A single SaveChanges is atomic. Let the middleware translate xmin conflicts to 409.
        await _unitOfWork.SaveChangesAsync(ct);

        return new ChatResponse
        {
            Reply = responseText,
            SessionId = conversation.AgentConversationId,
            MessageCount = conversation.MessageCount,
            IsGuest = conversation.IsGuest,
            ExpiresAt = conversation.GetExpiresAt(_options.GuestConversationRetentionDays),
            DaysUntilExpiry = conversation.IsGuest
                ? (int?)Math.Max(0,
                    (_options.GuestConversationRetentionDays
                     - (DateTime.UtcNow - (conversation.LastMessageAt ?? conversation.CreatedAt)).TotalDays))
                : null
        };
    }

    public async Task<List<ConversationDto>> GetConversationsAsync(
        int userId, CancellationToken ct)
    {
        var desc = true;
        var conversations = await _conversationRepository
            .GetUserConversationsAsync(userId, desc, ct);

        return conversations.Select(c => new ConversationDto
        {
            SessionId = c.AgentConversationId,
            Title = c.Title,
            MessageCount = c.MessageCount,
            CreatedAt = c.CreatedAt,
            UpdatedAt = c.UpdatedAt,
            LastMessageAt = c.LastMessageAt
        }).ToList();
    }

    public async Task<List<ConversationDto>> GetGuestConversationsAsync(
        string guestId, CancellationToken ct)
    {
        var desc = true;
        var conversations = await _conversationRepository
            .GetGuestConversationsByGuestIdAsync(guestId, desc, ct);

        return conversations.Select(c => new ConversationDto
        {
            SessionId = c.AgentConversationId,
            Title = c.Title,
            MessageCount = c.MessageCount,
            CreatedAt = c.CreatedAt,
            UpdatedAt = c.UpdatedAt,
            LastMessageAt = c.LastMessageAt
        }).ToList();
    }

    public async Task<ConversationDetailDto> GetConversationAsync(
        int? userId, string? guestId, string sessionId,
        CancellationToken ct = default)
    {
        var conversation = await _conversationRepository
            .GetByConversationIdAsync(sessionId, ct)
            ?? throw new NotFoundException($"Session {sessionId} not found");

        // ✅ Проверка владельца
        var isOwner = userId.HasValue
            ? conversation.IsOwnedBy(userId.Value)
            : guestId != null && conversation.IsOwnedByGuest(guestId);

        if (!isOwner)
            throw new ForbiddenException(
                "You don't own this conversation");

        var messages = await _messageRepository
            .GetByConversationIdAsync(conversation.Id, ct);

        return new ConversationDetailDto
        {
            SessionId = conversation.AgentConversationId,
            Title = conversation.Title,
            MessageCount = conversation.MessageCount,
            CreatedAt = conversation.CreatedAt,
            UpdatedAt = conversation.UpdatedAt,
            LastMessageAt = conversation.LastMessageAt,
            Messages = messages.Select(m => new ChatMessageDto
            {
                Role = m.Role,
                Text = m.Text,
                CreatedAt = m.CreatedAt
            }).ToList()
        };
    }

    public async Task ChangeTitleOfConversationByIdAsync(
        int? userId,
        string? guestId,
        string conversationId,
        string newTitle,
        CancellationToken ct = default)
    {
        // ✅ 1. Валидация входных данных
        if (string.IsNullOrWhiteSpace(conversationId))
            throw new DomainException("SessionId is required");

        if (string.IsNullOrWhiteSpace(newTitle))
            throw new DomainException("NewTitle can't be empty or null");

        if (newTitle.Length > 200)
            throw new DomainException("NewTitle is too long (max 200)");

        using var lease = await LockSessionAsync(conversationId, ct);
        var conversation = await _conversationRepository
            .GetByConversationIdAsync(conversationId, ct)
            ?? throw new NotFoundException($"Session {conversationId} not found");

        // ✅ 3. Проверка владельца
        var isOwner = userId.HasValue
            ? conversation.IsOwnedBy(userId.Value)
            : !string.IsNullOrWhiteSpace(guestId)
              && conversation.IsOwnedByGuest(guestId);

        if (!isOwner)
        {
            _logger.LogWarning(
                "Unauthorized title change attempt for session {SessionId} by {Owner}",
                conversationId,
                userId.HasValue ? $"user {userId}" : $"guest {guestId}");

            throw new ForbiddenException(
                "You don't own this conversation");
        }

        // ✅ 4. Проверка истечения (для гостей)
        if (conversation.IsExpired(_options.GuestConversationRetentionDays))
            throw new DomainException(
                "This conversation has expired");

        // ✅ 5. Меняем заголовок
        conversation.SetTitle(newTitle);

        // ✅ 6. Сохраняем
        await _unitOfWork.SaveChangesAsync(ct);

        // ✅ 7. Логируем
        _logger.LogInformation(
            "Conversation {SessionId} title changed to '{Title}' by {Owner}",
            conversationId,
            newTitle,
            userId.HasValue ? $"user {userId}" : $"guest {guestId}");
    }

    // ═══════════════════════════════════════════
    // User
    // ═══════════════════════════════════════════

    public async Task<bool> DeleteUserConversationAsync(
        int userId,
        string conversationId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(conversationId))
            throw new DomainException("ConversationId is required");

        using var lease = await LockSessionAsync(conversationId, ct);
        var deleted = await _conversationRepository
            .DeleteByUserAndConversationIdAsync(
                userId, conversationId, ct);

        if (!deleted)
        {
            _logger.LogWarning(
                "Conversation {ConversationId} not found or not owned by user {UserId}",
                conversationId, userId);
            return false;
        }

        _logger.LogInformation(
            "Conversation {ConversationId} deleted by user {UserId}",
            conversationId, userId);

        return true;
    }

    // ═══════════════════════════════════════════
    // Guest
    // ═══════════════════════════════════════════

    public async Task<bool> DeleteGuestConversationAsync(
        string guestId,
        string conversationId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(conversationId))
            throw new DomainException("ConversationId is required");

        if (string.IsNullOrWhiteSpace(guestId))
            throw new DomainException("GuestId is required");

        using var lease = await LockSessionAsync(conversationId, ct);
        var deleted = await _conversationRepository
            .DeleteByGuestAndConversationIdAsync(
                guestId, conversationId, ct);

        if (!deleted)
        {
            _logger.LogWarning(
                "Conversation {ConversationId} not found or not owned by guest {GuestId}",
                conversationId, guestId);
            return false;
        }

        _logger.LogInformation(
            "Conversation {ConversationId} deleted by guest {GuestId}",
            conversationId, guestId);

        return true;
    }
}