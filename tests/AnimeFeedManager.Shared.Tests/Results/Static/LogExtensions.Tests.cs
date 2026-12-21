namespace AnimeFeedManager.Shared.Tests.Results.Static;

public class LogExtensionsTests
{
    #region FlushLogs Tests

    [Fact]
    public void Should_Write_Properties_As_Scope_When_Flushing_Staged_Logs()
    {
        var logger = new RecordingLogger();

        Result<int, DomainError>.Success(42)
            .WithLogProperties([new("First", 1), new("Second", "two")])
            .AddLog(log => log.LogInformation("staged"))
            .FlushLogs(logger);

        Assert.Equal(["staged"], logger.Entries);
        Assert.Contains(new KeyValuePair<string, object>("First", 1), logger.ScopeProperties);
        Assert.Contains(new KeyValuePair<string, object>("Second", "two"), logger.ScopeProperties);
    }

    [Fact]
    public void Should_Write_Nothing_When_Flushing_A_Success_With_Only_Properties()
    {
        var logger = new RecordingLogger();

        Result<int, DomainError>.Success(42)
            .WithLogProperty("Key", "value")
            .FlushLogs(logger);

        Assert.Empty(logger.Entries);
        Assert.Empty(logger.ScopeProperties);
    }

    [Fact]
    public void Should_Write_Nothing_When_Flushing_Twice()
    {
        var logger = new RecordingLogger();
        var flushed = Result<int, DomainError>.Success(42)
            .AddLog(log => log.LogInformation("staged"))
            .FlushLogs(new RecordingLogger());

        flushed.FlushLogs(logger);

        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void Should_Keep_The_Steps_Property_When_Both_Steps_Stage_The_Same_Key()
    {
        var logger = new RecordingLogger();

        Result<int, DomainError>.Success(42)
            .WithLogProperty("Key", "chain")
            .Bind(value => Result<int, DomainError>.Success(value)
                .WithLogProperty("Key", "step")
                .AddLog(log => log.LogInformation("staged")))
            .FlushLogs(logger);

        Assert.Contains(new KeyValuePair<string, object>("Key", "step"), logger.ScopeProperties);
        Assert.DoesNotContain(new KeyValuePair<string, object>("Key", "chain"), logger.ScopeProperties);
    }

    [Fact]
    public void Should_Keep_The_Chains_Logs_When_The_Bound_Step_Stages_Nothing()
    {
        var logger = new RecordingLogger();

        Result<int, DomainError>.Success(42)
            .WithLogProperty("Key", "chain")
            .AddLog(log => log.LogInformation("chain"))
            .Bind(value => Result<int, DomainError>.Success(value))
            .FlushLogs(logger);

        Assert.Equal(["chain"], logger.Entries);
        Assert.Contains(new KeyValuePair<string, object>("Key", "chain"), logger.ScopeProperties);
    }

    [Fact]
    public void Should_Keep_The_Steps_Logs_When_The_Chain_Staged_Nothing()
    {
        var logger = new RecordingLogger();

        Result<int, DomainError>.Success(42)
            .Bind(value => Result<int, DomainError>.Success(value)
                .WithLogProperty("Key", "step")
                .AddLog(log => log.LogInformation("step")))
            .FlushLogs(logger);

        Assert.Equal(["step"], logger.Entries);
        Assert.Contains(new KeyValuePair<string, object>("Key", "step"), logger.ScopeProperties);
    }

    #endregion

    #region Complete Tests

    [Fact]
    public void Should_Write_Staged_Logs_When_Completing()
    {
        var logger = new RecordingLogger();

        Result<int, DomainError>.Success(42)
            .AddLog(log => log.LogInformation("staged"))
            .Complete(logger);

        Assert.Equal(["staged"], logger.Entries);
    }

    [Fact]
    public void Should_Write_The_Error_When_Completing_A_Failure()
    {
        var logger = new RecordingLogger();

        Result<int, DomainError>.Failure(new TestError("gone")).Complete(logger);

        Assert.Equal(["gone"], logger.Entries);
    }

    [Fact]
    public async Task Should_Write_Staged_Logs_When_Completing_A_Task_Result()
    {
        var logger = new RecordingLogger();

        await Task.FromResult(Result<int, DomainError>.Success(42))
            .AddLogOnSuccess(value => log => log.LogInformation("value {Value}", value))
            .Complete(logger);

        Assert.Equal(["value 42"], logger.Entries);
    }

    #endregion
}
