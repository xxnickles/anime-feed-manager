using System.Collections.Immutable;
using AnimeFeedManager.Shared.Types;

namespace AnimeFeedManager.Web.Features.Seasons;

/// <param name="Wall">Poster slots for the card; empty keeps the season's default art.</param>
internal record SeasonGroup(Season Season, Year[] Years, ImmutableArray<Uri> Wall);
