using System.ComponentModel.DataAnnotations;
using AnimeFeedManager.Web.Common.Validation;

namespace AnimeFeedManager.Web.Features.Admin;

public class BySeasonViewModel
{
    [AsSeason] public string Season { get; set; } = string.Empty;

    [AsYear(ErrorMessage = "{1} is an invalid year")]
    public int Year { get; set; } = 0;

    public static BySeasonViewModel Current =>
        new() {Season = Shared.Types.Season.Current, Year = Shared.Types.Year.Current};
}

/// <summary>
/// Carries the picked season as a "season-year" key; the choices themselves are loaded by the card.
/// </summary>
public class FeaturedSeasonViewModel
{
    [Required(ErrorMessage = "A season must be selected")]
    public string Season { get; set; } = string.Empty;
}

public class AccountFinderViewModel
{
    [Required(ErrorMessage = "An email is required")]
    [EmailAddress(ErrorMessage = "Enter a valid email address")]
    public string Email { get; set; } = string.Empty;
}

/// <summary><see cref="Grant"/> true makes the account an admin; false makes it a regular user.</summary>
public class AccountRoleViewModel
{
    public string UserId { get; set; } = string.Empty;
    public bool Grant { get; set; }
}

public class AccountRemovalViewModel
{
    public string UserId { get; set; } = string.Empty;
}

public sealed record Crumb(string Label, string? Href = null);

/// <summary>
/// Marker class just for the sake of satisfy the compiler. Used for empty forms
/// </summary>
public class Noop
{
}