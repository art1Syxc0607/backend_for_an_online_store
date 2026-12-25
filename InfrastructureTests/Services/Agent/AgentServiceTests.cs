using Application.Interfaces;
using Application.Interfaces.Agent;
using Domain.Entities.Agent;
using Infrastructure.Options;
using Infrastructure.Services.Agent;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace InfrastructureTests.Services.Agent;

public class AgentServiceTests
{
    [Fact]
    public async Task BusySession_SerializesEdits_AndCancellationDoesNotUnlockIt()
    {
        var id = Guid.NewGuid().ToString();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reply = new TaskCompletionSource<(string, string)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var responder = new Mock<IAgentResponder>();
        responder.SetupGet(x => x.IsAvailable).Returns(true);
        responder.Setup(x => x.ReplyAsync("slow", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback(() => entered.TrySetResult()).Returns(reply.Task);
        responder.Setup(x => x.ReplyAsync("other", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(("ok", "{}"));

        var conversations = new Mock<IAgentConversationRepository>();
        conversations.Setup(x => x.GetByConversationIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AgentConversationEntity(1, id));
        conversations.Setup(x => x.DeleteByUserAndConversationIdAsync(1, id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        AgentService CreateService() => new(responder.Object, conversations.Object,
            Mock.Of<IAgentMessageRepository>(), Mock.Of<IUnitOfWork>(), Options.Create(new AgentOptions()),
            NullLogger<AgentService>.Instance);

        var request = new ChatRequest { Message = "slow", UserId = 1, SessionId = id };
        var first = CreateService().ChatAsync(request, default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        using var cts = new CancellationTokenSource();
        var waiting = CreateService().ChatAsync(request, cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);

        var rename = CreateService().ChangeTitleOfConversationByIdAsync(1, null, id, "new title");
        var delete = CreateService().DeleteUserConversationAsync(1, id);
        try
        {
            var other = await CreateService().ChatAsync(new ChatRequest { UserId = 1, Message = "other" }, default)
                .WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal("ok", other.Reply);
            Assert.False(rename.IsCompleted);
            Assert.False(delete.IsCompleted);
            responder.Verify(x => x.ReplyAsync("slow", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        }
        finally
        {
            reply.TrySetResult(("done", "{}"));
        }

        await Task.WhenAll(first, rename, delete).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.True(await delete);
    }

    [Fact]
    public async Task CancelledGeneration_DoesNotSaveEitherMessage()
    {
        var responder = new Mock<IAgentResponder>();
        responder.SetupGet(x => x.IsAvailable).Returns(true);
        responder.Setup(x => x.ReplyAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var unit = new Mock<IUnitOfWork>();
        var service = new AgentService(responder.Object, Mock.Of<IAgentConversationRepository>(),
            Mock.Of<IAgentMessageRepository>(), unit.Object, Options.Create(new AgentOptions()),
            NullLogger<AgentService>.Instance);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ChatAsync(new ChatRequest { GuestId = "guest", Message = "hello" }, default));
        unit.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
