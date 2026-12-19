namespace AnimeFeedManager.Features.Images;

public static class StoredImagePath
{
    extension(Uri blobServiceUri)
    {
        /// <summary>Resolves a stored relative image path (<c>{container}/{blob}</c>) against the blob service root.</summary>
        public Uri ResolveImagePath(string imagePath)
        {
            // Without a trailing slash, relative resolution drops the root's last segment (the account on Azurite).
            var root = blobServiceUri.AbsoluteUri.EndsWith('/')
                ? blobServiceUri
                : new Uri(blobServiceUri.AbsoluteUri + "/");

            return new Uri(root, imagePath);
        }
    }
}
