namespace AnimeFeedManager.Features.User.Authentication.RegistrationProcess;

/// <summary>A proven email with the user id its account and passkey are created for.</summary>
public sealed record NewRegistration(Email Email, NoEmptyString UserId);
