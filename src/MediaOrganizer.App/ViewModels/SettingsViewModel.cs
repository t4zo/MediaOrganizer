using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.App.Services;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Subtitles;
using MediaOrganizer.Core.Subtitles.Providers;

namespace MediaOrganizer.App.ViewModels;

public sealed partial class SettingsViewModel(
    ShellServices shell, SettingsStore settings, ProcessedStore processed, MetadataCache cache, DataPaths paths, TmdbClient tmdb,
    SubtitleProviderSet subtitleProviders, IHttpClientFactory httpFactory)
    : ObservableObject
{
    public const string OpenSubtitlesKeyUrl = "https://www.opensubtitles.com/consumers";

    // ---- Aparência ----

    public static IReadOnlyList<string> ThemeOptions { get; } = ["Sistema", "Claro", "Escuro"];

    /// <summary>Na ordem de <see cref="AppTheme"/>; a escolha vale e é gravada na hora.</summary>
    [ObservableProperty]
    public partial int ThemeIndex { get; set; } = -1;

    partial void OnThemeIndexChanged(int value)
    {
        var theme = (AppTheme)value;
        if (!Enum.IsDefined(theme) || theme == settings.Current.Theme) return;
        AppThemes.Apply(theme);
        settings.Update(s => s.Theme = theme);
    }

    // ---- Legendas ----

    /// <summary>Idiomas em ordem de prioridade, separados por vírgula ("pt-BR, en").</summary>
    [ObservableProperty]
    public partial string SubtitleLanguages { get; set; } = "";

    /// <summary>0 = todos os idiomas da lista; 1 = só o primeiro disponível.</summary>
    [ObservableProperty]
    public partial int LanguageModeIndex { get; set; }

    /// <summary>0 = evitar SDH; 1 = preferir SDH; 2 = tanto faz.</summary>
    [ObservableProperty]
    public partial int HearingImpairedIndex { get; set; }

    [ObservableProperty]
    public partial bool DownloadForcedSubtitles { get; set; }

    [ObservableProperty]
    public partial bool CheckEmbeddedSubtitles { get; set; }

    [ObservableProperty]
    public partial bool IncludeMachineTranslated { get; set; }

    [ObservableProperty]
    public partial bool HideSubtitleFiles { get; set; }

    public bool CanHideFiles => HiddenFile.IsSupported;

    public IReadOnlyList<string> LanguageModeOptions { get; } = ["Baixar todos os idiomas da lista", "Só o primeiro disponível (os seguintes são alternativa)"];

    public IReadOnlyList<string> HearingImpairedOptions { get; } = ["Evitar legendas para surdos (SDH)", "Preferir legendas SDH", "Tanto faz"];

    [ObservableProperty]
    public partial bool OpenSubtitlesEnabled { get; set; }

    [ObservableProperty]
    public partial string OpenSubtitlesApiKey { get; set; } = "";

    [ObservableProperty]
    public partial string OpenSubtitlesUsername { get; set; } = "";

    [ObservableProperty]
    public partial string OpenSubtitlesPassword { get; set; } = "";

    [ObservableProperty]
    public partial string? OpenSubtitlesStatus { get; private set; }

    /// <summary>Opções do OpenSubtitles baixadas por clique em "Verificar sincronia" (NumericUpDown usa decimal).</summary>
    [ObservableProperty]
    public partial decimal? OpenSubtitlesSyncLimit { get; set; } = SubtitleSyncChecker.DefaultOpenSubtitlesLimit;

    public int MaxSyncLimit => SubtitleSyncChecker.MaxOpenSubtitlesLimit;

    [RelayCommand]
    private async Task TestOpenSubtitlesAsync()
    {
        var draft = new OpenSubtitlesSettings
        {
            Enabled = true,
            ApiKey = OpenSubtitlesApiKey.Trim(),
            Username = OpenSubtitlesUsername.Trim(),
            Password = OpenSubtitlesPassword,
        };
        if (string.IsNullOrEmpty(draft.ApiKey))
        {
            OpenSubtitlesStatus = "Informe a chave da API.";
            return;
        }

        OpenSubtitlesStatus = "Testando...";
        using var provider = new OpenSubtitlesProvider(httpFactory.CreateClient(OpenSubtitlesProvider.ProviderName), () => draft, () => false);
        OpenSubtitlesStatus = await TestProviderAsync(provider.TestAsync);
    }

    [RelayCommand]
    private Task OpenOpenSubtitlesAsync() => shell.OpenUrlAsync(OpenSubtitlesKeyUrl);

    public const string SubDlKeyUrl = "https://subdl.com/panel/api";

    [ObservableProperty]
    public partial bool SubDlEnabled { get; set; }

    [ObservableProperty]
    public partial string SubDlApiKey { get; set; } = "";

    [ObservableProperty]
    public partial string? SubDlStatus { get; private set; }

    [RelayCommand]
    private async Task TestSubDlAsync()
    {
        var draft = new SubDlSettings { Enabled = true, ApiKey = SubDlApiKey.Trim() };
        if (string.IsNullOrEmpty(draft.ApiKey))
        {
            SubDlStatus = "Informe a chave da API.";
            return;
        }

        SubDlStatus = "Testando...";
        var provider = new SubDlProvider(httpFactory.CreateClient(SubDlProvider.ProviderName), () => draft);
        SubDlStatus = await TestProviderAsync(provider.TestAsync);
    }

    [RelayCommand]
    private Task OpenSubDlAsync() => shell.OpenUrlAsync(SubDlKeyUrl);

    public const string MkvToolNixUrl = "https://mkvtoolnix.download/downloads.html";

    public IReadOnlyList<string> SubtitleOutputOptions { get; } = ["Arquivo ao lado do vídeo", "Embutir no vídeo (só MKV; requer o MKVToolNix)"];

    /// <summary>0 = arquivo; 1 = embutir no MKV.</summary>
    [ObservableProperty]
    public partial int SubtitleOutputIndex { get; set; }

    [ObservableProperty]
    public partial string MkvMergePath { get; set; } = "";

    [ObservableProperty]
    public partial bool KeepOriginalAfterEmbed { get; set; }

    [ObservableProperty]
    public partial string? MkvMergeStatus { get; private set; }

    [RelayCommand]
    private async Task TestMkvMergeAsync()
    {
        var draft = MkvMergePath;
        var embedder = new SubtitleEmbedder(new MkvMergeRunner(), () => draft);
        MkvMergeStatus = "Testando...";
        var version = await embedder.GetVersionAsync(CancellationToken.None);
        MkvMergeStatus = embedder.ToolPath is { } path && version.StartsWith("mkvmerge", StringComparison.OrdinalIgnoreCase)
            ? $"{version} — {path}"
            : version;
    }

    [RelayCommand]
    private Task OpenMkvToolNixAsync() => shell.OpenUrlAsync(MkvToolNixUrl);

    public const string FfmpegUrl = "https://ffmpeg.org/download.html";

    /// <summary>Caminho do ffmpeg (verificar a sincronia pelo áudio, quando o vídeo não tem legenda).</summary>
    [ObservableProperty]
    public partial string FfmpegPath { get; set; } = "";

    [ObservableProperty]
    public partial string? FfmpegStatus { get; private set; }

    [RelayCommand]
    private async Task TestFfmpegAsync()
    {
        if (FfmpegLocator.Find(FfmpegPath) is not { } path)
        {
            FfmpegStatus = string.IsNullOrWhiteSpace(FfmpegPath) ? "ffmpeg não encontrado no PATH." : "ffmpeg não encontrado nesse caminho.";
            return;
        }

        FfmpegStatus = "Testando...";
        var version = "";
        try
        {
            var result = await new FfmpegRunner().RunAsync(path, ["-hide_banner", "-version"],
                async (output, ct) =>
                {
                    using var reader = new StreamReader(output);
                    version = (await reader.ReadToEndAsync(ct)).Split('\n')[0].Trim();
                }, null, CancellationToken.None);
            FfmpegStatus = result.Succeeded && version.StartsWith("ffmpeg", StringComparison.OrdinalIgnoreCase) ? $"{version} — {path}" : $"O ffmpeg falhou: {result.ErrorText}";
        }
        catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            FfmpegStatus = $"Não foi possível executar o ffmpeg: {e.Message}";
        }
    }

    [RelayCommand]
    private Task OpenFfmpegAsync() => shell.OpenUrlAsync(FfmpegUrl);

    public const string SubSourceUrl = "https://subsource.net";

    [ObservableProperty]
    public partial bool SubSourceEnabled { get; set; }

    [ObservableProperty]
    public partial string SubSourceApiKey { get; set; } = "";

    [ObservableProperty]
    public partial string? SubSourceStatus { get; private set; }

    [RelayCommand]
    private async Task TestSubSourceAsync()
    {
        var draft = new SubSourceSettings { Enabled = true, ApiKey = SubSourceApiKey.Trim() };
        if (string.IsNullOrEmpty(draft.ApiKey))
        {
            SubSourceStatus = "Informe a chave da API.";
            return;
        }

        SubSourceStatus = "Testando...";
        var provider = new SubSourceProvider(httpFactory.CreateClient(SubSourceProvider.ProviderName), () => draft);
        SubSourceStatus = await TestProviderAsync(provider.TestAsync);
    }

    [RelayCommand]
    private Task OpenSubSourceAsync() => shell.OpenUrlAsync(SubSourceUrl);

    private static async Task<string> TestProviderAsync(Func<CancellationToken, Task<string>> test)
    {
        try
        {
            return await test(CancellationToken.None);
        }
        catch (SubtitleProviderException e)
        {
            return e.Message;
        }
        catch (Exception e) when (e is HttpRequestException or System.Text.Json.JsonException)
        {
            return $"Sem conexão: {e.Message}";
        }
    }

    [ObservableProperty]
    public partial string ApiKey { get; set; } = "";

    [ObservableProperty]
    public partial bool RenameSubtitles { get; set; }

    [ObservableProperty]
    public partial bool IncludeSpecials { get; set; }

    [ObservableProperty]
    public partial string IgnoredFolders { get; set; } = "";

    [ObservableProperty]
    public partial string JunkPatterns { get; set; } = "";

    [ObservableProperty]
    public partial string? KeyStatus { get; private set; }

    [ObservableProperty]
    public partial bool? KeyValid { get; private set; }

    [ObservableProperty]
    public partial int ProcessedCount { get; private set; }

    public string DataFolder => paths.Root;

    public SettingsViewModel Reloaded()
    {
        var s = settings.Current;
        ThemeIndex = (int)s.Theme;
        ApiKey = s.TmdbApiKey ?? "";
        RenameSubtitles = s.RenameSubtitles;
        IncludeSpecials = s.IncludeSpecials;
        IgnoredFolders = string.Join(Environment.NewLine, s.IgnoredFolders);
        JunkPatterns = string.Join(Environment.NewLine, s.JunkPatterns);
        ProcessedCount = processed.Count;
        SubtitleLanguages = string.Join(", ", s.SubtitleLanguages);
        LanguageModeIndex = (int)s.SubtitleLanguageMode;
        HearingImpairedIndex = (int)s.SubtitleHearingImpaired;
        DownloadForcedSubtitles = s.DownloadForcedSubtitles;
        CheckEmbeddedSubtitles = s.CheckEmbeddedSubtitles;
        IncludeMachineTranslated = s.IncludeMachineTranslated;
        HideSubtitleFiles = s.HideSubtitleFiles;
        OpenSubtitlesEnabled = s.OpenSubtitles.Enabled;
        OpenSubtitlesApiKey = s.OpenSubtitles.ApiKey ?? "";
        OpenSubtitlesUsername = s.OpenSubtitles.Username ?? "";
        OpenSubtitlesPassword = s.OpenSubtitles.Password ?? "";
        OpenSubtitlesSyncLimit = s.OpenSubtitles.SyncCheckLimit;
        OpenSubtitlesStatus = null;
        SubDlEnabled = s.SubDl.Enabled;
        SubDlApiKey = s.SubDl.ApiKey ?? "";
        SubDlStatus = null;
        SubSourceEnabled = s.SubSource.Enabled;
        SubSourceApiKey = s.SubSource.ApiKey ?? "";
        SubSourceStatus = null;
        SubtitleOutputIndex = (int)s.SubtitleOutput;
        MkvMergePath = s.MkvMergePath ?? "";
        KeepOriginalAfterEmbed = s.KeepOriginalAfterEmbed;
        MkvMergeStatus = null;
        FfmpegPath = s.FfmpegPath ?? "";
        FfmpegStatus = null;
        KeyStatus = null;
        KeyValid = null;
        return this;
    }

    [RelayCommand]
    private async Task TestKeyAsync()
    {
        try
        {
            KeyValid = await tmdb.ValidateKeyAsync(ApiKey);
            KeyStatus = KeyValid == true ? "Chave válida." : "Chave recusada pelo TMDb.";
        }
        catch (HttpRequestException e)
        {
            KeyValid = false;
            KeyStatus = $"Sem conexão com o TMDb: {e.Message}";
        }
    }

    [RelayCommand]
    private void Save()
    {
        settings.Update(s =>
        {
            s.TmdbApiKey = ApiKey.Trim();
            s.RenameSubtitles = RenameSubtitles;
            s.IncludeSpecials = IncludeSpecials;
            s.IgnoredFolders = SplitLines(IgnoredFolders);
            s.JunkPatterns = SplitLines(JunkPatterns);
            s.SubtitleLanguages = [.. Core.Subtitles.SubtitleLanguages.NormalizeList(SplitLines(SubtitleLanguages))];
            s.SubtitleLanguageMode = (SubtitleLanguageMode)Math.Clamp(LanguageModeIndex, 0, 1);
            s.SubtitleHearingImpaired = (HearingImpairedPreference)Math.Clamp(HearingImpairedIndex, 0, 2);
            s.DownloadForcedSubtitles = DownloadForcedSubtitles;
            s.CheckEmbeddedSubtitles = CheckEmbeddedSubtitles;
            s.IncludeMachineTranslated = IncludeMachineTranslated;
            s.HideSubtitleFiles = HideSubtitleFiles;
            s.OpenSubtitles = new OpenSubtitlesSettings
            {
                Enabled = OpenSubtitlesEnabled,
                ApiKey = Blank(OpenSubtitlesApiKey),
                Username = Blank(OpenSubtitlesUsername),
                Password = string.IsNullOrEmpty(OpenSubtitlesPassword) ? null : OpenSubtitlesPassword,
                SyncCheckLimit = (int)Math.Clamp(OpenSubtitlesSyncLimit ?? SubtitleSyncChecker.DefaultOpenSubtitlesLimit, 1, SubtitleSyncChecker.MaxOpenSubtitlesLimit),
            };
            s.SubDl = new SubDlSettings { Enabled = SubDlEnabled, ApiKey = Blank(SubDlApiKey) };
            s.SubSource = new SubSourceSettings { Enabled = SubSourceEnabled, ApiKey = Blank(SubSourceApiKey) };
            s.SubtitleOutput = (SubtitleOutput)Math.Clamp(SubtitleOutputIndex, 0, 1);
            s.MkvMergePath = Blank(MkvMergePath);
            s.FfmpegPath = Blank(FfmpegPath);
            s.KeepOriginalAfterEmbed = KeepOriginalAfterEmbed;
        });
        subtitleProviders.ResetDisabled();
        SubtitleLanguages = string.Join(", ", settings.Current.SubtitleLanguages);
        shell.ShowToast("Configurações salvas.");
    }

    [RelayCommand]
    private Task OpenDataFolderAsync() => shell.RevealFolderAsync(paths.Root);

    [RelayCommand]
    private Task OpenTmdbAsync() => shell.OpenUrlAsync(OnboardingViewModel.TmdbApiUrl);

    [RelayCommand]
    private void ClearCache()
    {
        try
        {
            cache.Clear();
            shell.ShowToast("Cache do TMDb limpo.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            shell.ShowToast("Parte do cache está em uso. Tente de novo.", isError: true);
        }
    }

    [RelayCommand]
    private async Task ClearProcessedAsync()
    {
        if (!await shell.ConfirmAsync("Esquecer pastas processadas?",
                "Na próxima análise todas as pastas serão verificadas novamente, mesmo sem alterações. Nenhum arquivo é modificado.",
                "Esquecer"))
            return;

        processed.Clear();
        ProcessedCount = 0;
        shell.ShowToast("Registro de pastas processadas apagado.");
    }

    private static string? Blank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static List<string> SplitLines(string text) =>
        [.. text.Split(['\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase)];
}
