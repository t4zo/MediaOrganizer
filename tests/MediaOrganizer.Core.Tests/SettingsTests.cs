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

    [Fact]
    public void ChangeThatCouldNotBeSavedIsTriedAgain()
    {
        var settings = new SettingsStore(_library.Data);
        Directory.CreateDirectory(_library.Data.SettingsFile); // no lugar do arquivo: gravar falha
        Assert.False(settings.Update(s => s.Theme = AppTheme.Dark));
        Directory.Delete(_library.Data.SettingsFile);

        settings.SavePending();

        Assert.Equal(AppTheme.Dark, new SettingsStore(_library.Data).Current.Theme);
    }

    [Fact]
    public void NothingPendingWritesNothing()
    {
        var settings = new SettingsStore(_library.Data);
        settings.Update(s => s.Theme = AppTheme.Dark);
        File.Delete(_library.Data.SettingsFile);

        settings.SavePending();

        Assert.False(File.Exists(_library.Data.SettingsFile));
    }

    [Fact]
    public void ChangeThatCouldNotBeSavedGoesWithTheNextOne()
    {
        var settings = new SettingsStore(_library.Data);
        var failures = 0;
        settings.SaveFailed += _ => failures++;
        Directory.CreateDirectory(_library.Data.SettingsFile); // no lugar do arquivo: gravar falha

        Assert.False(settings.Update(s => s.Theme = AppTheme.Dark));
        Assert.Equal(1, failures);

        Directory.Delete(_library.Data.SettingsFile);
        Assert.True(settings.Update(s => s.IncludeSpecials = false));
        Assert.Equal(AppTheme.Dark, new SettingsStore(_library.Data).Current.Theme);
        Assert.Equal(1, failures);
    }
}
