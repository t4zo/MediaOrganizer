using MediaOrganizer.Core.Collection;
using static MediaOrganizer.Core.Collection.EpisodeState;

namespace MediaOrganizer.Core.Tests;

public sealed class NextReleaseTests
{
    private static readonly DateOnly Today = new(2026, 1, 2);

    [Theory]
    [InlineData(0, Missing, true)]          // sai hoje: já conta como exibido
    [InlineData(1, Upcoming, true)]
    [InlineData(30, Upcoming, true)]
    [InlineData(31, Upcoming, false)]
    [InlineData(-1, Missing, false)]        // já saiu: é de "Para completar"
    [InlineData(0, Present, false)]
    [InlineData(5, PresentNotAired, false)]
    [InlineData(null, Upcoming, false)]     // sem data
    public void OnlyWhatComesOutWithinThirtyDaysAndIsNotInTheFolder(int? days, EpisodeState state, bool found) =>
        Assert.Equal(found, NextRelease.Of(Report(E(1, 2, days, state)), Today) is not null);

    [Fact]
    public void TakesEveryEpisodeOfTheFirstDay()
    {
        var next = NextRelease.Of(Report(E(2, 3, 9, Upcoming), E(2, 1, 2, Upcoming), E(2, 2, 2, Upcoming)), Today);

        Assert.NotNull(next);
        Assert.Equal(Today.AddDays(2), next.Date);
        Assert.Equal(["S02E01", "S02E02"], next.Episodes.Select(e => e.Code));
    }

    [Fact]
    public void SpecialsDoNotCount() => Assert.Null(NextRelease.Of(Report(E(0, 1, 3, Upcoming)), Today));

    private static EpisodeStatus E(int season, int episode, int? days, EpisodeState state) =>
        new(new EpisodeRef(season, episode, null, days is { } d ? Today.AddDays(d) : null), state);

    /// <summary>A regra não olha a pasta.</summary>
    private static SeriesReport Report(params EpisodeStatus[] episodes) => new(Folder: null!, Show: null,
        [.. episodes.GroupBy(e => e.Episode.Season).Select(g => new SeasonReport(g.Key, [.. g]))], CollectionStatus.Complete);
}
