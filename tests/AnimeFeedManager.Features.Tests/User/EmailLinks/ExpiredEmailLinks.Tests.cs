using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.SystemEvents;
using AnimeFeedManager.Features.User.EmailLinks;
using AnimeFeedManager.Features.User.EmailLinks.Events;
using AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;

namespace AnimeFeedManager.Features.Tests.User.EmailLinks;

public class ExpiredEmailLinksTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Should_Send_Completed_Admin_Event_With_Count_When_Links_Are_Removed()
    {
        var postman = new RecordingPostman();

        var result = await RemoveAndReport(Removing(3), postman);

        result.AssertOnSuccess(deleted => Assert.Equal(3, deleted));
        var sent = Assert.Single(postman.Events);
        Assert.Equal(EventType.Completed, sent.Type);
        Assert.Equal(EventTarget.Both, sent.Target);
        Assert.Equal(TargetConsumer.Admin(), sent.Consumer);
        Assert.Equal(nameof(EmailLinkCleanupCompleted), sent.Payload.PayloadTypeName);
    }

    [Fact]
    public async Task Should_Send_Error_Admin_Event_When_Links_Cannot_Be_Removed()
    {
        var postman = new RecordingPostman();
        ExpiredEmailLinksRemover failing = (_, _) => Task.FromResult<Result<int, StorageError>>(
            new StorageError.RequestFailed("table storage request", new InvalidOperationException("boom")));

        var result = await RemoveAndReport(failing, postman);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error.Value));
        var sent = Assert.Single(postman.Events);
        Assert.Equal(EventType.Error, sent.Type);
        Assert.Equal(EventTarget.Both, sent.Target);
        Assert.Equal(nameof(EmailLinkCleanupFailed), sent.Payload.PayloadTypeName);
    }

    [Fact]
    public async Task Should_Fail_When_Completed_Event_Cannot_Be_Sent()
    {
        var postman = new RecordingPostman { FailFirstSend = true };

        var result = await RemoveAndReport(Removing(3), postman);

        result.AssertOnError(error => Assert.IsType<DeliveryError.NotDelivered>(error.Value));
        var sent = Assert.Single(postman.Events);
        Assert.Equal(EventType.Error, sent.Type);
    }

    #region Test Helpers

    private static Task<Result<int, EmailLinkCleanupError>> RemoveAndReport(ExpiredEmailLinksRemover remover,
        RecordingPostman postman) =>
        ExpiredEmailLinks.RemoveAndReport(remover, postman, Now, TestContext.Current.CancellationToken);

    private static ExpiredEmailLinksRemover Removing(int count) =>
        (_, _) => Task.FromResult(Result<int, StorageError>.Success(count));

    private sealed class RecordingPostman
    {
        private readonly List<DomainMessage> _sent = [];
        private bool _failed;

        public bool FailFirstSend { get; init; }

        public IEnumerable<SystemEvent> Events => _sent.OfType<SystemEvent>();

        private DomainCollectionSender Delegate => (messages, _) =>
        {
            if (FailFirstSend && !_failed)
            {
                _failed = true;
                return Task.FromResult<Result<Unit, DeliveryError>>(
                    new DeliveryError.NotDelivered([..messages], new InvalidOperationException("forced failure")));
            }

            _sent.AddRange(messages);
            return Task.FromResult(Result<Unit, DeliveryError>.Success(new Unit()));
        };

        public static implicit operator DomainCollectionSender(RecordingPostman postman) => postman.Delegate;
    }

    #endregion
}
