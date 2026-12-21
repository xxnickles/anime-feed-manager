using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace AnimeFeedManager.Web.Common.Validation;

internal static class ValidationHelpers
{
    internal static Result<T, ValidationError.Form> Validate<T>([NotNull] T value) where T : notnull
    {
        var validationIssues = new List<ValidationResult>();
        var context = new ValidationContext(value, serviceProvider: null, items: null);

        return Validator.TryValidateObject(value, context, validationIssues, validateAllProperties: true)
            ? value
            : new ValidationError.Form(typeof(T).Name, validationIssues);
    }  

}