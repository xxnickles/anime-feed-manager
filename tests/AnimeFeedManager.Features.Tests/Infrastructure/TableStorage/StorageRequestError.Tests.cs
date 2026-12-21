namespace AnimeFeedManager.Features.Tests.Infrastructure.TableStorage;

public class StorageRequestErrorTests
{
    [Fact]
    public void Should_Hold_The_Leaf_When_A_Storage_Failure_Is_Widened()
    {
        var notFound = new StorageError.NotFound(typeof(string));

        var result = Result<int, StorageError.NotFound>.Failure(notFound)
            .MapError(StorageRequestError.Widen);

        result.AssertOnError(error => Assert.Equal(notFound, error.Value));
    }

    [Fact]
    public void Should_Hold_The_Leaf_When_A_Validation_Failure_Is_Widened()
    {
        var fields = new ValidationError.Fields([new FieldError("Email", ["required"])]);

        var result = Result<int, ValidationError.Fields>.Failure(fields)
            .MapError(StorageRequestError.Widen);

        result.AssertOnError(error => Assert.Equal(fields, error.Value));
    }

    [Fact]
    public void Should_Resolve_The_Leaf_When_Asked_For_Its_DomainError()
    {
        var notFound = new StorageError.NotFound(typeof(string));
        IDomainErrorSource error = StorageRequestError.Widen(notFound);

        Assert.Equal(notFound, error.AsDomainError());
    }

    [Fact]
    public void Should_Throw_InvalidOperationException_When_A_Default_Union_Is_Asked_For_Its_DomainError()
    {
        IDomainErrorSource error = default(StorageRequestError);

        Assert.Throws<InvalidOperationException>(error.AsDomainError);
    }
}
