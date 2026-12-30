using MediaOrganizer.Core.State;

namespace MediaOrganizer.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly TempLibrary _library = new();

    public void Dispose() => _library.Dispose();

    [Fact]
    public void ThemeFollowsTheSystemWhenTheFileDoesNotHaveIt()
    {
        File.WriteAllText(_library.Data.SettingsFile, """{"tmdbApiKey":"abc"}""");

        Assert.Equal(AppTheme.System, new SettingsStore(_library.Data).Current.Theme);
    }

    [Fact]
    public void ThemeIsSavedByName()
    {
        new SettingsStore(_library.Data).Update(s => s.Theme = AppTheme.Dark);

        Assert.Contains("\"theme\": \"Dark\"", File.ReadAllText(_library.Data.SettingsFile), StringComparison.Ordinal);
        Assert.Equal(AppTheme.Dark, new SettingsStore(_library.Data).Current.Theme);
    }
}
