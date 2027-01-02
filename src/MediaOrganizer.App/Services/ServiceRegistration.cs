using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Collection;
using MediaOrganizer.Core.Execution;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Subtitles;
using MediaOrganizer.Core.Subtitles.Providers;
using MediaOrganizer.Core.Updates;
using Microsoft.Extensions.DependencyInjection;

namespace MediaOrganizer.App.Services;

internal static class ServiceRegistration
{
    /// <param name="configure">Últimos ajustes no registro (os testes trocam a rede por aqui).</param>
    public static ServiceProvider Build(DataPaths paths, Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();

        services.AddSingleton(paths);
        services.AddSingleton<SettingsStore>();
        services.AddSingleton<ProcessedStore>();
        services.AddSingleton<HistoryStore>();
        services.AddSingleton(new MetadataCache(paths.CacheDirectory, MetadataCache.DefaultTimeToLive));

        // Retentativas com backoff (inclui HTTP 429 do TMDb) via Microsoft.Extensions.Http.Resilience.
        services.AddHttpClient(nameof(TmdbClient), http =>
            {
                http.BaseAddress = TmdbClient.BaseAddress;
                http.DefaultRequestHeaders.UserAgent.ParseAdd($"MediaOrganizer/{AppVersion.Text}");
            })
            .AddStandardResilienceHandler();
        services.AddHttpClient(nameof(ImageLoader)).AddStandardResilienceHandler();

        services.AddSingleton(sp => new TmdbClient(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(TmdbClient)),
            () => sp.GetRequiredService<SettingsStore>().Current.TmdbApiKey,
            sp.GetRequiredService<MetadataCache>()));
        services.AddSingleton(sp => new ImageLoader(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ImageLoader)),
            new ImageCache(Path.Combine(paths.CacheDirectory, "images"), ImageCache.DefaultMaxBytes)));

        // Sites de legenda: sem o handler de resiliência padrão, porque nesses sites um 429/406 pode ser cota esgotada
        // (ProviderHttp repete só falhas de rede/5xx e 429 com Retry-After curto).
        var subtitleCache = new MetadataCache(Path.Combine(paths.CacheDirectory, "subtitles"), TimeSpan.FromDays(1));
        services.AddHttpClient(OpenSubtitlesProvider.ProviderName);
        services.AddSingleton(sp =>
        {
            var settings = sp.GetRequiredService<SettingsStore>();
            return new OpenSubtitlesProvider(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient(OpenSubtitlesProvider.ProviderName),
                () => settings.Current.OpenSubtitles, () => settings.Current.IncludeMachineTranslated, subtitleCache);
        });
        services.AddHttpClient(SubDlProvider.ProviderName);
        services.AddSingleton(sp => new SubDlProvider(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(SubDlProvider.ProviderName),
            () => sp.GetRequiredService<SettingsStore>().Current.SubDl, subtitleCache));
        services.AddHttpClient(SubSourceProvider.ProviderName);
        services.AddSingleton(sp => new SubSourceProvider(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(SubSourceProvider.ProviderName),
            () => sp.GetRequiredService<SettingsStore>().Current.SubSource, subtitleCache));
        services.AddSingleton(sp => new SubtitleProviderSet(
            [sp.GetRequiredService<OpenSubtitlesProvider>(), sp.GetRequiredService<SubDlProvider>(), sp.GetRequiredService<SubSourceProvider>()],
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IMkvMergeRunner, MkvMergeRunner>();
        services.AddSingleton(sp => new SubtitleEmbedder(
            sp.GetRequiredService<IMkvMergeRunner>(), () => sp.GetRequiredService<SettingsStore>().Current.MkvMergePath));
        services.AddSingleton<SubtitleAnalyzer>();
        // Verificação de sincronia: legendas baixadas e tempos das referências ficam em cache para não gastar cota de novo.
        services.AddSingleton(new SubtitleContentCache(Path.Combine(paths.CacheDirectory, "subtitle-files"), SubtitleContentCache.DefaultTimeToLive));
        services.AddSingleton<IFfmpegRunner, FfmpegRunner>();
        services.AddSingleton(sp => new SubtitleReferenceProvider(
            sp.GetRequiredService<IMkvMergeRunner>(), () => sp.GetRequiredService<SettingsStore>().Current.MkvMergePath,
            Path.Combine(paths.CacheDirectory, "sync-ref"),
            sp.GetRequiredService<IFfmpegRunner>(), () => sp.GetRequiredService<SettingsStore>().Current.FfmpegPath));
        services.AddSingleton(sp => new SubtitleSyncChecker(
            sp.GetRequiredService<SubtitleProviderSet>(), sp.GetRequiredService<SubtitleReferenceProvider>(), sp.GetRequiredService<SubtitleContentCache>(),
            () => sp.GetRequiredService<SettingsStore>().Current.OpenSubtitles.SyncCheckLimit));
        services.AddSingleton<SubtitleDownloader>();

        services.AddSingleton<MediaMatcher>();
        services.AddSingleton<RenamePlanner>();
        services.AddSingleton<LibraryAnalyzer>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<CollectionAnalyzer>();
        services.AddSingleton(sp => new RenameExecutor(sp.GetRequiredService<HistoryStore>(), embedUndo: sp.GetRequiredService<SubtitleEmbedder>()));

        // Sem novas tentativas: a consulta é um favor, não pode atrasar nem incomodar.
        services.AddHttpClient(nameof(GitHubReleases), http => http.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton(sp => new GitHubReleases(sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(GitHubReleases))));
        services.AddSingleton(sp => new UpdateChecker(
            sp.GetRequiredService<GitHubReleases>(), paths.UpdateFile, sp.GetRequiredService<TimeProvider>(), AppVersion.Current, AppVersion.IsPreRelease));

        // Quem limita é a falta de dados (StallTimeout), não a duração: a conexão pode ser lenta.
        services.AddHttpClient(nameof(UpdateDownloader), http => http.Timeout = Timeout.InfiniteTimeSpan);
        services.AddSingleton(sp => new UpdateDownloader(sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(UpdateDownloader)), paths.UpdateDirectory));
        services.AddSingleton<IUpdateInstaller>(sp => new UpdateInstaller(sp.GetRequiredService<UpdateDownloader>(), InstalledApp.Current(), paths.UpdateDirectory));

        services.AddSingleton<ShellServices>();
        services.AddSingleton<UndoService>();
        services.AddSingleton<UpdateViewModel>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<OrganizeViewModel>();
        services.AddSingleton<CollectionViewModel>();
        services.AddSingleton<SubtitlesViewModel>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddTransient<OnboardingViewModel>();

        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }
}
