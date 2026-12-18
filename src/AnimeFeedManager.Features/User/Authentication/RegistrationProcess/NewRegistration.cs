using IdHelpers = AnimeFeedManager.Features.Common.IdHelpers;

namespace AnimeFeedManager.Features.User.Authentication.RegistrationProcess;

/// <summary>A validated email with the user id its passkey is created for.</summary>
public sealed record NewRegistration(Email Email, NoEmptyString UserId);

public static class UserRegistrationExtensions
{
    public static Result<NewRegistration, ValidationError.Fields> AsUserRegistration(this string email) =>
        email.ParseAsEmail()
            .Map(validEmail => new NewRegistration(validEmail, NoEmptyString.FromString(IdHelpers.GetUniqueId())))
            .AsResult();
}
