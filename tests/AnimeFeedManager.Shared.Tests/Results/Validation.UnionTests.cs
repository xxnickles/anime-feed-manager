namespace AnimeFeedManager.Shared.Tests.Results;

public class ValidationUnionTests
{
    #region Union Conversions

    [Fact]
    public void Should_Be_Valid_When_Value_Is_Assigned_To_Validation()
    {
        Validation<int> validation = 42;

        validation.AsResult().AssertOnSuccess(value => Assert.Equal(42, value));
    }

    [Fact]
    public void Should_Be_Invalid_When_Fields_Are_Assigned_To_Validation()
    {
        var fields = new ValidationError.Fields([new FieldError("Email", ["required"])]);

        Validation<int> validation = fields;

        validation.AsResult().AssertOnError(error => Assert.Equal(fields, error));
    }

    #endregion

    #region Pattern Matching

    [Fact]
    public void Should_Match_Value_Case_When_Validation_Is_Valid()
    {
        var description = Describe(Validation<int>.Valid(42));

        Assert.Equal("value 42", description);
    }

    [Fact]
    public void Should_Match_Fields_Case_When_Validation_Is_Invalid()
    {
        var description = Describe(Validation<int>.Invalid("must be positive"));

        Assert.Equal("Int32: must be positive", description);
    }

    [Fact]
    public void Should_Return_False_From_TryGetValue_When_Asking_For_The_Other_Case()
    {
        var validation = Validation<int>.Valid(42);

        var hasErrors = validation.TryGetValue(out ValidationError.Fields _);

        Assert.False(hasErrors);
    }

    [Fact]
    public void Should_Report_No_Value_When_Valid_Value_Is_Null()
    {
        var validation = Validation<string?>.Valid(null);

        Assert.False(validation.HasValue);
    }

    #endregion

    #region Test Helpers

    private static string Describe(Validation<int> validation) => validation switch
    {
        int value => $"value {value}",
        ValidationError.Fields fields => string.Join("; ", fields.Errors.Select(e => $"{e.Field}: {string.Join(", ", e.Errors)}")),
        _ => throw new ArgumentOutOfRangeException(nameof(validation), validation, null)
    };

    #endregion
}
