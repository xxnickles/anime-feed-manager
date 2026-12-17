namespace AnimeFeedManager.Features.User.Authentication.RegistrationProcess;

[Widens]
public partial union RegistrationError(ValidationError, StorageError, AuthError, DeliveryError);
