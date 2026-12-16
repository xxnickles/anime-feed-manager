namespace AnimeFeedManager.Web.BlazorComponents.Email.Templates;

/// <param name="Link">Absolute recovery page URL carrying the single-use token.</param>
public record RecoveryEmailModel(string Link, int ValidForMinutes);
