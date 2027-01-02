using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Subtitles;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

public sealed class SettingsTests
{
    [Fact]
    public Task LoadingWritesNothing() => Ui.Run(() =>
    {
        // Escolhas diferentes das de fábrica: uma lista que se redefinisse sozinha apareceria aqui.
        using var app = Open(settings: s =>
        {
            s.SubtitleLanguageMode = SubtitleLanguageMode.FirstAvailable;
            s.SubtitleHearingImpaired = HearingImpairedPreference.Any;
            s.SubtitleOutput = SubtitleOutput.Embed;
        });
        File.Delete(app.Library.Data.SettingsFile);

        app.Get<SettingsViewModel>().Reloaded();
        AppHarness.Pump();
        Assert.False(File.Exists(app.Library.Data.SettingsFile));

        // Sair e voltar sem mexer em nada também não grava.
        app.Go(Page.History);
        Assert.False(File.Exists(app.Library.Data.SettingsFile));
        app.Go(Page.Settings);
        Assert.False(File.Exists(app.Library.Data.SettingsFile));
        Assert.Equal((1, 2, 1), Indexes(app.Get<SettingsViewModel>()));
    });

    [Fact]
    public Task ChoiceThatCouldNotBeSavedIsSavedWhenTheWindowCloses() => Ui.Run(() =>
    {
        using var app = Open();
        File.Delete(app.Library.Data.SettingsFile);
        Directory.CreateDirectory(app.Library.Data.SettingsFile);
        app.Get<SettingsViewModel>().IncludeSpecials = false;
        Directory.Delete(app.Library.Data.SettingsFile);

        app.Window.Close();

        Assert.False(Saved(app).IncludeSpecials);
    });

    public static TheoryData<string, object> Choices => new()
    {
        { nameof(SettingsViewModel.RenameSubtitles), false },
        { nameof(SettingsViewModel.IncludeSpecials), false },
        { nameof(SettingsViewModel.LanguageModeIndex), 1 },
        { nameof(SettingsViewModel.HearingImpairedIndex), 2 },
        { nameof(SettingsViewModel.DownloadForcedSubtitles), true },
        { nameof(SettingsViewModel.CheckEmbeddedSubtitles), false },
        { nameof(SettingsViewModel.IncludeMachineTranslated), true },
        { nameof(SettingsViewModel.HideSubtitleFiles), false },
        { nameof(SettingsViewModel.OpenSubtitlesEnabled), false },
        { nameof(SettingsViewModel.OpenSubtitlesSyncLimit), 7m },
        { nameof(SettingsViewModel.SubDlEnabled), false },
        { nameof(SettingsViewModel.SubSourceEnabled), false },
        { nameof(SettingsViewModel.SubtitleOutputIndex), 1 },
        { nameof(SettingsViewModel.KeepOriginalAfterEmbed), false },
    };

    [Theory]
    [MemberData(nameof(Choices))]
    public Task ChoicesAreSavedAtOnce(string property, object value) => Ui.Run(() =>
    {
        using var app = Open();
        var member = typeof(SettingsViewModel).GetProperty(property)!;
        Assert.NotEqual(value, member.GetValue(app.Get<SettingsViewModel>()));

        member.SetValue(app.Get<SettingsViewModel>(), value);

        Assert.Equal(value, Reopened(app, member));
        Assert.Null(app.Shell.Shell.Toast);
    });

    public static TheoryData<string, string> Texts => new()
    {
        { nameof(SettingsViewModel.ApiKey), "nova" },
        { nameof(SettingsViewModel.IgnoredFolders), "Extras" },
        { nameof(SettingsViewModel.JunkPatterns), "*.nfo" },
        { nameof(SettingsViewModel.SubtitleLanguages), "es, fr" },
        { nameof(SettingsViewModel.OpenSubtitlesApiKey), "chave" },
        { nameof(SettingsViewModel.OpenSubtitlesUsername), "pessoa" },
        { nameof(SettingsViewModel.OpenSubtitlesPassword), " senha " },
        { nameof(SettingsViewModel.SubDlApiKey), "chave" },
        { nameof(SettingsViewModel.SubSourceApiKey), "chave" },
        { nameof(SettingsViewModel.MkvMergePath), "/opt/mkvmerge" },
        { nameof(SettingsViewModel.FfmpegPath), "/opt/ffmpeg" },
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public Task TextsWaitForTheEndOfTheEdit(string property, string value) => Ui.Run(() =>
    {
        using var app = Open();
        var settings = app.Get<SettingsViewModel>();
        var member = typeof(SettingsViewModel).GetProperty(property)!;

        member.SetValue(settings, value);
        Assert.NotEqual(value, Reopened(app, member));

        settings.CommitEdits();
        Assert.Equal(value, Reopened(app, member));
        Assert.Null(app.Shell.Shell.Toast);

        // Sem outra mudança, não grava de novo.
        File.Delete(app.Library.Data.SettingsFile);
        settings.CommitEdits();
        Assert.False(File.Exists(app.Library.Data.SettingsFile));
    });

    [Fact]
    public Task TextIsSavedWhenTheFieldLosesFocus() => Ui.Run(() =>
    {
        using var app = Open();
        var (key, other) = (Field(app, "API key do TMDb"), Field(app, "pt-BR, en"));
        key.Focus();
        key.SelectAll();
        app.Window.KeyTextInput("nova");
        AppHarness.Pump();
        Assert.Equal("test-key", Saved(app).TmdbApiKey);

        other.Focus();
        AppHarness.Pump();
        Assert.Equal("nova", Saved(app).TmdbApiKey);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task LeavingWithTheCursorInTheFieldSaves(bool closeWindow) => Ui.Run(() =>
    {
        using var app = Open();
        var key = Field(app, "API key do TMDb");
        key.Focus();
        key.SelectAll();
        app.Window.KeyTextInput("nova");

        if (closeWindow) app.Window.Close();
        else app.Shell.SelectedNav = app.Shell.NavItems[0];

        Assert.Equal("nova", Saved(app).TmdbApiKey);
    });

    [Theory]
    [InlineData("PT-br;en")]
    [InlineData(" pt-br , EN, pt-BR")]
    public Task LanguagesAreNormalized(string typed) => Ui.Run(() =>
    {
        using var app = Open();
        var settings = app.Get<SettingsViewModel>();

        settings.SubtitleLanguages = typed;
        settings.CommitEdits();

        Assert.Equal("pt-BR, en", settings.SubtitleLanguages);
        Assert.Equal(["pt-BR", "en"], Saved(app).SubtitleLanguages);
        File.Delete(app.Library.Data.SettingsFile);
        settings.CommitEdits(); // a forma normalizada não conta como edição
        Assert.False(File.Exists(app.Library.Data.SettingsFile));
    });

    [Fact]
    public Task SubtitleSiteComesBackOnlyWhenItsSettingsChange() => Ui.Run(() =>
    {
        using var app = Open(settings: s => s.SubDl.ApiKey = "velha");
        var (settings, sites) = (app.Get<SettingsViewModel>(), app.Get<SubtitleProviderSet>());
        var site = sites.Find("SubDL")!;
        sites.Report(new SubtitleProviderException(site.Name, SubtitleProviderError.AuthenticationFailed, "Chave recusada."));
        Assert.NotNull(sites.DisabledReason(site));

        settings.IncludeSpecials = false;
        Assert.NotNull(sites.DisabledReason(site));

        settings.SubDlApiKey = "nova";
        settings.CommitEdits();
        Assert.Null(sites.DisabledReason(site));
    });

    [Fact]
    public Task SubtitleSiteComesBackEvenIfItsNewKeyWasNotSavedAtFirst() => Ui.Run(() =>
    {
        using var app = Open(settings: s => s.SubDl.ApiKey = "velha");
        var (settings, sites) = (app.Get<SettingsViewModel>(), app.Get<SubtitleProviderSet>());
        var site = sites.Find("SubDL")!;
        sites.Report(new SubtitleProviderException(site.Name, SubtitleProviderError.AuthenticationFailed, "Chave recusada."));
        MakeReadOnly(app);
        settings.SubDlApiKey = "nova";
        settings.CommitEdits();
        AssertFailureShown(app);

        Directory.Delete(app.Library.Data.SettingsFile);
        settings.CommitEdits();

        Assert.Equal("nova", Saved(app).SubDl.ApiKey);
        Assert.Null(sites.DisabledReason(site));
    });

    [Fact]
    public Task TestingUsesTheTextNotSavedYet() => Ui.Run(async () =>
    {
        using var app = Open();
        app.Tmdb.Route("configuration?api_key=0123456789abcdef0123456789abcdef", "{}");
        var settings = app.Get<SettingsViewModel>();
        settings.ApiKey = "0123456789abcdef0123456789abcdef";

        await settings.TestKeyCommand.ExecuteAsync(null);
        AppHarness.Pump();

        Assert.True(settings.KeyValid);
        Assert.Equal("test-key", Saved(app).TmdbApiKey);
        Assert.Contains(Visible<TextBlock>(app), t => t.Text == "Chave válida." && t.Classes.Contains("done"));
    });

    [Fact]
    public Task RenameSubtitlesIsTheSameSettingInOrganize() => Ui.Run(() =>
    {
        using var app = Open();

        app.Get<SettingsViewModel>().RenameSubtitles = false;
        app.Go(Page.Organize);
        Assert.False(app.Get<OrganizeViewModel>().RenameSubtitles);

        app.Get<OrganizeViewModel>().RenameSubtitles = true;
        app.Go(Page.Settings);
        Assert.True(app.Get<SettingsViewModel>().RenameSubtitles);
    });

    [Fact]
    public Task FailureToSaveIsShown() => Ui.Run(() =>
    {
        using var app = Open();
        MakeReadOnly(app);

        app.Get<SettingsViewModel>().IncludeSpecials = false;

        AssertFailureShown(app);
    });

    [Fact]
    public Task ThemeThatCannotBeSavedStillChanges() => Ui.Run(() =>
    {
        using var app = Open();
        MakeReadOnly(app);

        app.Get<SettingsViewModel>().ThemeIndex = (int)AppTheme.Dark;

        AssertFailureShown(app);
        Assert.Equal(ThemeVariant.Dark, app.Window.ActualThemeVariant);
    });

    [Fact]
    public Task OrganizeWorksWhenSettingsCannotBeSaved() => Ui.Run(async () =>
    {
        using var app = Open();
        app.Library.File("Dark/Dark.S01E01.mkv");
        MakeReadOnly(app);
        var organize = app.Get<OrganizeViewModel>();

        organize.RenameSubtitles = !organize.RenameSubtitles;
        AssertFailureShown(app);
        app.Shell.Shell.Toast!.DismissCommand.Execute(null);

        await organize.AnalyzeCommand.ExecuteAsync(null);
        AssertFailureShown(app);
        Assert.Single(organize.Folders);
    });

    [Fact]
    public Task OnboardingWorksWhenSettingsCannotBeSaved() => Ui.Run(() =>
    {
        using var app = new AppHarness(settings: s => s.TmdbApiKey = null);
        MakeReadOnly(app);
        var onboarding = app.Get<OnboardingViewModel>();
        onboarding.LibraryPath = app.Library.Root;

        onboarding.ContinueWithoutKeyCommand.Execute(null);

        AssertFailureShown(app);
        Assert.False(app.Shell.IsOnboarding);
    });

    private static void MakeReadOnly(AppHarness app)
    {
        File.Delete(app.Library.Data.SettingsFile);
        Directory.CreateDirectory(app.Library.Data.SettingsFile); // no lugar do arquivo: gravar falha
    }

    private static void AssertFailureShown(AppHarness app)
    {
        Assert.True(app.Shell.Shell.Toast?.IsError);
        Assert.Contains("gravar as configurações", app.Shell.Shell.Toast!.Message);
    }

    [Fact]
    public Task LongListsOpenInPlace() => Ui.Run(() =>
    {
        using var app = Open(settings: s => (s.IgnoredFolders, s.JunkPatterns) = (["Extras", "Bonus"], ["*.nfo"]));
        Assert.Contains(Visible<TextBlock>(app), t => t.Text == "2 pastas");
        Assert.Contains(Visible<TextBlock>(app), t => t.Text == "1 padrão");
        Assert.DoesNotContain(Visible<TextBox>(app), t => t.AcceptsReturn);

        var row = Visible<ToggleButton>(app).Single(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text!.StartsWith("Pastas ignoradas", StringComparison.Ordinal)));
        row.BringIntoView();
        AppHarness.Pump();
        Click(app, row);

        var list = Assert.Single(Visible<TextBox>(app), t => t.AcceptsReturn);
        list.Text = "Extras";
        AppHarness.Pump();
        Assert.Contains(Visible<TextBlock>(app), t => t.Text == "1 pasta");
    });

    [Fact]
    public Task ThemeIsChosenByItsPreview() => Ui.Run(() =>
    {
        using var app = Open();
        var options = Visible<TabStripItem>(app).ToList();
        Assert.Equal(["Sistema", "Claro", "Escuro"], options.Select(Avalonia.Automation.AutomationProperties.GetName));
        Assert.True(options[1].IsSelected);

        Click(app, options[2]);

        Assert.Equal(AppTheme.Dark, Saved(app).Theme);
        // Cada miniatura mostra o próprio tema, não o que está em uso.
        var pixels = Pixels.Of(app.Window);
        double Brightness(TabStripItem option, double x) => Luma(pixels[Place(option, app).Left + Place(option, app).Width * x, Place(option, app).Top + 5]);
        Assert.True(Brightness(options[1], 0.5) > 200);
        Assert.True(Brightness(options[2], 0.5) < 60);
        Assert.True(Brightness(options[0], 0.25) > 200 && Brightness(options[0], 0.75) < 60);
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task RowsStayInACentralColumn(int width, int height) => Ui.Run(() =>
    {
        using var app = new AppHarness(width: width, height: height);
        app.Go(Page.Settings);
        foreach (var row in Visible<ToggleButton>(app).Where(b => b is not ToggleSwitch && b.Classes.Contains("line"))) row.IsChecked = true;
        AppHarness.Pump();

        var center = 232 + (width - 232) / 2.0;
        var cards = Visible<Border>(app).Where(b => b.Classes.Contains("card")).Select(b => Place(b, app)).ToList();
        Assert.True(cards.Count >= 5);
        Assert.All(cards, c => Assert.Equal((640, center), (c.Width, c.Center.X)));
        // As chaves ficam alinhadas à direita, e a linha toda aciona.
        Assert.All(Visible<ToggleSwitch>(app), t => Assert.True(t.Bounds.Width > 590, $"{t.Content}: {t.Bounds}"));
        Assert.All(Visible<Control>(app).Where(c => c is TextBlock or TextBox or ComboBox or Button && c.FindAncestorOfType<ScrollBar>() is null),
            c => Assert.InRange(Place(c, app).Right, 232, center + 320.5));
        Assert.All(Visible<TextBlock>(app).Where(t => t.TextTrimming != TextTrimming.None), t => Assert.DoesNotContain(t.TextLayout.TextLines, l => l.HasCollapsed));
    });

    [Fact]
    public Task AllCommandsAreReachable() => Ui.Run(async () =>
    {
        using var app = Open(arrange: a => a.Net.LatestRelease = "v99.0.0");
        var s = app.Get<SettingsViewModel>();
        await AppHarness.WaitAsync(() => s.Updates.HasNewVersion);

        var seen = ViewChecks.Commands(View(app));

        Assert.Empty(ViewChecks.IconButtonsWithoutName(View(app)));
        Assert.Empty(new (string Name, ICommand Command)[]
        {
            ("TestKey", s.TestKeyCommand), ("TestOpenSubtitles", s.TestOpenSubtitlesCommand), ("TestSubDl", s.TestSubDlCommand),
            ("TestSubSource", s.TestSubSourceCommand), ("TestMkvMerge", s.TestMkvMergeCommand), ("TestFfmpeg", s.TestFfmpegCommand),
            ("OpenTmdb", s.OpenTmdbCommand), ("OpenOpenSubtitles", s.OpenOpenSubtitlesCommand), ("OpenSubDl", s.OpenSubDlCommand),
            ("OpenSubSource", s.OpenSubSourceCommand), ("OpenMkvToolNix", s.OpenMkvToolNixCommand), ("OpenFfmpeg", s.OpenFfmpegCommand),
            ("OpenDataFolder", s.OpenDataFolderCommand), ("ClearCache", s.ClearCacheCommand), ("ClearProcessed", s.ClearProcessedCommand),
            ("CheckForUpdate", s.Updates.CheckCommand), ("Update", s.Updates.UpdateCommand), ("OpenNotes", s.Updates.OpenNotesCommand),
        }.Where(c => !seen.Contains(c.Command)).Select(c => c.Name));
        Assert.Contains(Visible<TextBlock>(app), t => t.Text == "As alterações valem a partir da próxima análise.");
    });

    private static AppHarness Open(Action<AppSettings>? settings = null, Action<AppHarness>? arrange = null)
    {
        var app = new AppHarness(arrange, settings: settings);
        app.Go(Page.Settings);
        return app;
    }

    private static AppSettings Saved(AppHarness app) => new SettingsStore(app.Library.Data).Current;

    /// <summary>O valor que a tela mostraria se o app fosse aberto agora.</summary>
    private static object? Reopened(AppHarness app, System.Reflection.PropertyInfo member)
    {
        using var services = Services.ServiceRegistration.Build(app.Library.Data);
        return member.GetValue(((SettingsViewModel)services.GetService(typeof(SettingsViewModel))!).Reloaded());
    }

    private static (int, int, int) Indexes(SettingsViewModel s) => (s.LanguageModeIndex, s.HearingImpairedIndex, s.SubtitleOutputIndex);

    private static SettingsView View(AppHarness app) => app.Window.GetVisualDescendants().OfType<SettingsView>().Single();

    private static IEnumerable<T> Visible<T>(AppHarness app) where T : Visual => View(app).GetVisualDescendants().OfType<T>().Where(v => v.IsEffectivelyVisible);

    private static TextBox Field(AppHarness app, string placeholder) => Visible<TextBox>(app).Single(t => t.PlaceholderText == placeholder);

    private static Rect Place(Visual visual, AppHarness app) => new(visual.TranslatePoint(default, app.Window)!.Value, visual.Bounds.Size);

    private static double Luma(Color c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;

    private static void Click(AppHarness app, Control control)
    {
        var point = Place(control, app).Center;
        app.Window.MouseMove(point);
        app.Window.MouseDown(point, MouseButton.Left);
        app.Window.MouseUp(point, MouseButton.Left);
        AppHarness.Pump();
    }
}
