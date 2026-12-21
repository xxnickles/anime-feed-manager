namespace AnimeFeedManager.Shared.Tests.Results.Static;

public class BindOnErrorExtensionsTests
{
    [Fact]
    public void Should_Recover_When_Binder_Runs_On_Failure()
    {
        var result = Result<int, DomainError>.Failure(new TestError("gone"))
            .BindOnError(_ => Result<int, DomainError>.Success(0));

        result.AssertOnSuccess(value => Assert.Equal(0, value));
    }

    [Fact]
    public void Should_Not_Run_Binder_When_Result_Is_Success()
    {
        var binderCalled = false;

        var result = Result<int, DomainError>.Success(42)
            .BindOnError(_ =>
            {
                binderCalled = true;
                return Result<int, DomainError>.Success(0);
            });

        Assert.False(binderCalled);
        result.AssertOnSuccess(value => Assert.Equal(42, value));
    }

    [Fact]
    public void Should_Keep_The_Binders_Failure_When_Recovery_Fails()
    {
        var result = Result<int, DomainError>.Failure(new TestError("gone"))
            .BindOnError(_ => Result<int, DomainError>.Failure(new OtherTestError("still gone")));

        result.AssertOnError(error => Assert.Equal(new OtherTestError("still gone"), error));
    }

    [Fact]
    public void Should_Flush_Logs_Of_Both_Results_When_Recovering()
    {
        var logger = new RecordingLogger();

        Result<int, DomainError>.Failure(new TestError("gone"))
            .AddLog(log => log.LogInformation("before"))
            .BindOnError(_ => Result<int, DomainError>.Success(0).AddLog(log => log.LogInformation("recovered")))
            .FlushLogs(logger);

        Assert.Equal(["before", "recovered"], logger.Entries);
    }

    [Fact]
    public async Task Should_Recover_When_Async_Binder_Runs_On_A_Task_Result()
    {
        var result = await Task.FromResult(Result<int, DomainError>.Failure(new TestError("gone")))
            .BindOnError(_ => Task.FromResult(Result<int, DomainError>.Success(0)));

        result.AssertOnSuccess(value => Assert.Equal(0, value));
    }
}
