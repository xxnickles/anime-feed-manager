namespace AnimeFeedManager.Features.User.EmailLinks;

public static class EmailLinkRace
{
    /// <summary>Another request consumed the link between its read and the delete.</summary>
    public static bool IsLostRace(this StorageError error) => error is StorageError.Conflict or StorageError.NotFound;
}
