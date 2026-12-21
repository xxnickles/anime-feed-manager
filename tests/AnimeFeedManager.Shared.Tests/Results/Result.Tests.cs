namespace AnimeFeedManager.Shared.Tests.Results;

public union LookupError(TestError, OtherTestError)
    : IDomainErrorSource, IWidensFrom<LookupError, TestError>, IWidensFrom<LookupError, OtherTestError>
{
    public static LookupError Widen(TestError error) => error;
    public static LookupError Widen(OtherTestError error) => error;

    DomainError IDomainErrorSource.AsDomainError() =>
        Value is IDomainErrorSource source ? source.AsDomainError() : throw new InvalidOperationException();
}

public union CatalogLookupError(LookupError, Static.MissingEntry) : IDomainErrorSource
{
    DomainError IDomainErrorSource.AsDomainError() =>
        Value is IDomainErrorSource source ? source.AsDomainError() : throw new InvalidOperationException();
}

public class ResultTests
{
    #region Union Conversions

    [Fact]
    public void Should_Hold_Value_When_Value_Is_Assigned_To_Result()
    {
        Result<int, DomainError> result = 42;

        result.AssertOnSuccess(value => Assert.Equal(42, value));
    }

    [Fact]
    public void Should_Hold_Error_When_Leaf_Error_Is_Assigned_To_Result()
    {
        Result<int, DomainError> result = new TestError("gone");

        result.AssertOnError(error => Assert.IsType<TestError>(error));
    }

    #endregion

    #region Pattern Matching

    [Fact]
    public void Should_Match_Value_Case_When_Result_Is_Success()
    {
        var result = Result<int, DomainError>.Success(42);

        var description = Describe(result);

        Assert.Equal("value 42", description);
    }

    [Fact]
    public void Should_Match_Error_Case_When_Result_Is_Failure()
    {
        var result = Result<int, DomainError>.Failure(new TestError("gone"));

        var description = Describe(result);

        Assert.Equal("error gone", description);
    }

    [Fact]
    public void Should_Match_Leaf_Case_When_Error_Is_Widened_Into_A_Path_Union()
    {
        var result = Result<int, TestError>.Failure(new TestError("gone"))
            .MapError(LookupError.Widen);

        var description = result switch
        {
            int value => $"value {value}",
            LookupError error => error switch
            {
                TestError => "not found",
                OtherTestError => "error"
            },
            _ => throw new ArgumentOutOfRangeException()
        };

        Assert.Equal("not found", description);
    }

    [Fact]
    public void Should_Return_False_From_TryGetValue_When_Asking_For_The_Other_Case()
    {
        var result = Result<int, DomainError>.Success(42);

        var hasError = result.TryGetValue(out DomainError _);

        Assert.False(hasError);
    }

    [Fact]
    public void Should_Report_No_Value_When_Success_Value_Is_Null()
    {
        var result = Result<string?, DomainError>.Success(null);

        Assert.False(result.HasValue);
    }

    #endregion

    #region Recovery On A Path Union

    [Fact]
    public void Should_Recover_When_Path_Error_Matches_The_Predicate()
    {
        var result = LookupFailure(new TestError("gone"))
            .BindOnErrorWhen(_ => 0, error => error is TestError);

        result.AssertOnSuccess(value => Assert.Equal(0, value));
    }

    [Fact]
    public void Should_Keep_Failure_When_Path_Error_Does_Not_Match_The_Predicate()
    {
        var result = LookupFailure(new OtherTestError("broken"))
            .BindOnErrorWhen(_ => 0, error => error is TestError);

        result.AssertOnError(error => Assert.True(error is OtherTestError));
    }

    #endregion

    #region Logging

    [Fact]
    public void Should_Log_The_Case_Error_When_A_Path_Union_Failure_Is_Flushed()
    {
        var logger = new RecordingLogger();

        LookupFailure(new TestError("gone")).FlushLogs(logger);

        Assert.Equal(["gone"], logger.Entries);
    }

    [Fact]
    public void Should_Log_The_Leaf_Error_When_A_Nested_Path_Union_Failure_Is_Flushed()
    {
        var logger = new RecordingLogger();

        Result<int, CatalogLookupError>.Failure((LookupError)new TestError("gone")).FlushLogs(logger);

        Assert.Equal(["gone"], logger.Entries);
    }

    #endregion

    #region Test Helpers

    private static string Describe(Result<int, DomainError> result) => result switch
    {
        int value => $"value {value}",
        DomainError error => $"error {error.Message}",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, null)
    };

    private static Result<int, LookupError> LookupFailure(LookupError error) =>
        Result<int, LookupError>.Failure(error);

    #endregion
}
