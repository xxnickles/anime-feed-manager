using System.ComponentModel.DataAnnotations;

namespace AnimeFeedManager.Web.Features.Security;

public sealed class LoginViewModel
{
    /// <summary>The browser's passkey response as JSON; empty until the ceremony ran.</summary>
    public string Credential { get; set; } = string.Empty;

    public string ReturnUrl { get; set; } = string.Empty;
}

public sealed class RegisterViewModel
{
    [Required(ErrorMessage = "Please provide an Email", AllowEmptyStrings = false)]
    [EmailAddress(ErrorMessage = "Please provide a valid Email")]
    public string Email { get; set; } = string.Empty;
}

public sealed class RegisterConfirmViewModel
{
    [Required(AllowEmptyStrings = false)]
    public string Token { get; set; } = string.Empty;

    /// <summary>The browser's passkey response as JSON; empty until the ceremony ran.</summary>
    public string Credential { get; set; } = string.Empty;
}

public sealed class PasskeyCredentialViewModel
{
    /// <summary>The browser's passkey response as JSON.</summary>
    public string Credential { get; set; } = string.Empty;
}

public sealed class RecoverRequestViewModel
{
    [Required(ErrorMessage = "Please provide an Email", AllowEmptyStrings = false)]
    public string Email { get; set; } = string.Empty;
}

public sealed class RecoverConfirmViewModel
{
    [Required(AllowEmptyStrings = false)]
    public string Token { get; set; } = string.Empty;

    /// <summary>The browser's passkey response as JSON; empty until the ceremony ran.</summary>
    public string Credential { get; set; } = string.Empty;
}

public sealed class RemovePasskeysViewModel
{
    public string[] CredentialIds { get; set; } = [];
}

public sealed class RenamePasskeyViewModel
{
    public string CredentialId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
