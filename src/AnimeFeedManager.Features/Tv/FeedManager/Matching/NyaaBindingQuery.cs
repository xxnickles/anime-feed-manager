using AnimeFeedManager.Features.Scrapping.Nyaa;
using AnimeFeedManager.Features.Tv.FeedManager.Storage;

namespace AnimeFeedManager.Features.Tv.FeedManager.Matching;

public static class NyaaBindingQuery
{
    // Group and title are separate phrases: some groups write "[Group] - Title"; a trusted binding filters server-side to stretch the 75-item window.
    public static NyaaQuery For(NyaaBindingStorage binding) => For(binding.Group, binding.ReleaseTitle, binding.Trusted);

    public static NyaaQuery For(string group, string releaseTitle, bool trusted)
    {
        var query = NyaaQuery.Create().Search($"\"{group}\" \"{releaseTitle}\"");
        return trusted ? query.TrustedOnly() : query;
    }
}
