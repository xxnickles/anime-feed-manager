using AnimeFeedManager.Shared.Results.Errors;

namespace AnimeFeedManager.Shared.Results;

/// <summary>A valid value or the accumulated field errors; <c>And</c> combines validations, collecting every failure.</summary>
// ReSharper disable NullableWarningSuppressionIsUsed
[Union]
public sealed record Validation<T> : Validation<T>.IUnionMembers
{
    internal T? ValidValue { get; }
    internal ValidationError.Fields? ErrorValue { get; }
    internal bool IsSuccess { get; }

    private Validation(T value) => (ValidValue, IsSuccess) = (value, true);
    private Validation(ValidationError.Fields error) => ErrorValue = error;

    // Union member provider: Create defines the cases and the implicit conversions from T and Fields.
    public interface IUnionMembers
    {
        static Validation<T> Create(T value) => new(value);
        static Validation<T> Create(ValidationError.Fields error) => new(error);
        object? Value { get; }
        bool HasValue { get; }
        bool TryGetValue(out T value);
        bool TryGetValue(out ValidationError.Fields error);
    }

    // Boxes a value-type T; pattern matching uses TryGetValue instead.
    object? IUnionMembers.Value => IsSuccess ? ValidValue : ErrorValue;

    public bool HasValue => IsSuccess ? ValidValue is not null : ErrorValue is not null;

    public bool TryGetValue(out T value)
    {
        value = ValidValue!;
        return IsSuccess;
    }

    public bool TryGetValue(out ValidationError.Fields error)
    {
        error = ErrorValue!;
        return !IsSuccess;
    }

    public static Validation<T> Valid(T value) => new(value);
    public static Validation<T> Invalid(ValidationError.Fields error) => new(error);
    public static Validation<T> Invalid(FieldError error) => Invalid(new ValidationError.Fields([error]));

    /// <summary>Invalid, keyed by <c>typeof(T).Name</c> as the field name.</summary>
    public static Validation<T> Invalid(string message) => Invalid(new FieldError(typeof(T).Name, [message]));

    public Validation<TTarget> Map<TTarget>(Func<T, TTarget> mapper) =>
        IsSuccess
            ? Validation<TTarget>.Valid(mapper(ValidValue!))
            : Validation<TTarget>.Invalid(ErrorValue!);

    public Result<T, ValidationError.Fields> AsResult() =>
        IsSuccess
            ? Result<T, ValidationError.Fields>.Success(ValidValue!)
            : Result<T, ValidationError.Fields>.Failure(ErrorValue!);

    public static implicit operator Result<T, ValidationError.Fields>(Validation<T> validation) => validation.AsResult();
}
