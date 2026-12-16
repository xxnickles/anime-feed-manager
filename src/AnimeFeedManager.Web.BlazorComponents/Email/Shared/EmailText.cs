namespace AnimeFeedManager.Web.BlazorComponents.Email.Shared;

/// <summary>Pieces shared by the plain-text alternatives.</summary>
public static class EmailText
{
    public const string Divider = "----------------------------------------";

    /// <summary>Closing lines of every plain-text email.</summary>
    public static string[] Footer(string reason) =>
    [
        Divider,
        reason,
        $"Anime Feed Manager (c) {DateTime.Today.Year}"
    ];
}
