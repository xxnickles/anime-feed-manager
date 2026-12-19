namespace AnimeFeedManager.Web.BlazorComponents.Email.Templates;

/// <param name="Link">Absolute registration page URL carrying the single-use token.</param>
public record RegistrationEmailModel(string Link, int ValidForMinutes);
