using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Execution;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Subtitles;
using MediaOrganizer.Core.Updates;
using Microsoft.Extensions.DependencyInjection;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

/// <summary>O aviso de versão nova, o grupo "Sobre" e a atualização.</summary>
public sealed class UpdateTests
{
    private const string Offer = "A versão 99.0.0 está disponível. Ao atualizar, o app fecha e abre de novo.";
    private const string Ready = "A versão 99.0.0 está pronta. Reiniciar agora descarta o que você ainda não aplicou.";

    // ---- O aviso ----

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task ANewerVersionShowsUpInTheMenu(int width, int height) => Ui.Run(async () =>
    {
        using var app = await OpenWithNoticeAsync(width: width, height: height);

        var notice = Notice(app)!;
        Assert.Equal(["Versão 99.0.0", "Já disponível"], notice.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
        var place = ViewChecks.VisibleBounds(notice);
        var lastItem = app.Window.GetVisualDescendants().OfType<ListBoxItem>().Where(i => i.IsEffectivelyVisible).Max(i => ViewChecks.VisibleBounds(i).Bottom);
        var credit = app.Window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text?.StartsWith("Dados de séries", StringComparison.Ordinal) == true);
        Assert.True(place.Top >= lastItem, $"{place} sobre o menu, que termina em {lastItem}");
        Assert.True(place.Bottom <= ViewChecks.VisibleBounds(credit).Top, $"{place} sobre o crédito");
        Assert.Equal(notice.Bounds.Size, place.Size);
    });

    [Theory]
    [InlineData(Page.Collection)]
    [InlineData(Page.Settings)]
    public Task TheNoticeLeadsToTheUpdateButton(Page from) => Ui.Run(async () =>
    {
        using var app = await OpenWithNoticeAsync(height: 620);
        app.Go(from);

        Click(app, Notice(app)!);

        Assert.Equal(Page.Settings, app.Shell.SelectedNav?.Page);
        await AppHarness.WaitAsync(() => Buttons(app, "Atualizar").Any(b => ViewChecks.VisibleBounds(b).Size == b.Bounds.Size));
        Assert.False(app.Shell.Updates.AboutRequested);
    });

    [Fact]
    public Task NoConnectionSaysNothing() => Ui.Run(async () =>
    {
        using var app = new AppHarness();

        await AppHarness.WaitAsync(() => app.Net.ReleaseChecks == 1);

        Assert.Null(Notice(app));
        Assert.Null(app.Shell.Shell.Toast);
        Assert.Null(app.Shell.Updates.Status);
    });

    [Fact]
    public Task TurnedOffItNeitherAsksNorWarns() => Ui.Run(async () =>
    {
        using var app = new AppHarness(a =>
        {
            a.Net.LatestRelease = "v99.0.0";
            File.WriteAllText(a.Library.Data.UpdateFile, """{"latest":"99.0.0"}""");
        }, settings: s => s.CheckForUpdates = false);

        await Task.Delay(100, TestContext.Current.CancellationToken);
        AppHarness.Pump();

        Assert.Equal(0, app.Net.ReleaseChecks);
        Assert.Null(Notice(app));
    });

    [Fact]
    public Task TheSwitchIsSavedAndHidesTheNoticeAtOnce() => Ui.Run(async () =>
    {
        using var app = await OpenWithNoticeAsync();

        app.Shell.Updates.IsAutomatic = false;
        AppHarness.Pump();
        Assert.Null(Notice(app));
        Assert.False(new SettingsStore(app.Library.Data).Current.CheckForUpdates);

        app.Shell.Updates.IsAutomatic = true;
        AppHarness.Pump();
        Assert.NotNull(Notice(app));
        Assert.Equal(1, app.Net.ReleaseChecks);
    });

    [Fact]
    public Task WelcomeHasNoNotice() => Ui.Run(async () =>
    {
        using var app = new AppHarness(a => a.Net.LatestRelease = "v99.0.0", settings: s => s.TmdbApiKey = null);

        await Task.Delay(100, TestContext.Current.CancellationToken);
        AppHarness.Pump();

        Assert.True(app.Shell.IsOnboarding);
        Assert.Null(Notice(app));
    });

    [Theory]
    [InlineData("v99.0.0", true, Offer)]
    [InlineData("v99.0.0", false, "A versão 99.0.0 está disponível. Atualizar abre a página para baixar.")]
    [InlineData("v0.0.1", true, "Você já tem a versão mais nova.")]
    [InlineData(null, true, "Não foi possível consultar o GitHub. Tente de novo mais tarde.")]
    public Task SearchingByHandSaysTheResult(string? release, bool installable, string status) => Ui.Run(async () =>
    {
        using var app = Open(new FakeInstaller { IsAvailable = installable }, a => a.Net.LatestRelease = release, s => s.CheckForUpdates = false);
        ShowAbout(app);
        Assert.Contains($"MediaOrganizer {AppVersion.Text}", Texts(app));
        Assert.DoesNotContain(status, Texts(app));

        Click(app, Assert.Single(Buttons(app, "Buscar atualização")));
        await AppHarness.WaitAsync(() => Texts(app).Contains(status), () => string.Join(" | ", Texts(app).TakeLast(8)));

        var offered = release == "v99.0.0" ? 1 : 0;
        Assert.Equal((offered, offered), (Buttons(app, "Atualizar").Count, Buttons(app, "Ver o que mudou").Count));
    });

    [Theory]
    [InlineData("#000000", false)]
    [InlineData("#FFFFFF", false)]
    [InlineData("#0000FF", false)]
    [InlineData("#000000", true)]
    [InlineData("#FFFFFF", true)]
    [InlineData("#0000FF", true)]
    public Task NoticeIsReadableOverAnyCover(string cover, bool dark) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(6, 6, theme: dark ? AppTheme.Dark : AppTheme.Light, arrange: a =>
        {
            a.Net.LatestRelease = "v99.0.0";
            foreach (var key in a.Net.Images.Keys.ToList()) a.Net.Images[key] = AppHarness.SolidImage(100, 150, Color.Parse(cover));
        });
        await AppHarness.WaitAsync(() => Notice(app) is not null && app.Net.ImageRequests.Count >= 6);
        await Task.Delay(350, TestContext.Current.CancellationToken);

        Assert.Empty(ViewChecks.Unreadable(app.Window, Notice(app)!.GetVisualDescendants().OfType<TextBlock>()));
    });

    // ---- A atualização ----

    [Fact]
    public Task UpdatingDownloadsAndReopens() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller { Hold = new TaskCompletionSource() };
        using var app = await OpenSettingsAsync(installer);
        var closed = WatchClosing(app);

        Click(app, Assert.Single(Buttons(app, "Atualizar")));
        await AppHarness.WaitAsync(() => installer.Progress is not null);
        installer.Progress!.Report(0.4);
        await AppHarness.WaitAsync(() => Texts(app).Contains("Baixando a versão 99.0.0: 40%"));
        Assert.Equal((0, 0, 1), (Buttons(app, "Atualizar").Count, Buttons(app, "Buscar atualização").Count, Buttons(app, "Cancelar").Count));
        Assert.Equal(new Version(99, 0, 0), installer.Downloaded);
        Assert.False(closed());

        installer.Hold.SetResult();
        await AppHarness.WaitAsync(closed);
        Assert.True(installer.Started);
    });

    [Fact]
    public Task SettingsAreSavedBeforeReopening() => Ui.Run(async () =>
    {
        using var app = await OpenSettingsAsync(new FakeInstaller());
        var closed = WatchClosing(app);
        app.Get<SettingsViewModel>().SubDlApiKey = "nova";

        app.Shell.Updates.UpdateCommand.Execute(null);
        await AppHarness.WaitAsync(closed);

        Assert.Equal("nova", new SettingsStore(app.Library.Data).Current.SubDl.ApiKey);
    });

    [Fact]
    public Task ItWaitsForWorkInProgress() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller();
        using var app = await OpenSettingsAsync(installer);
        var closed = WatchClosing(app);

        using (app.Get<ShellServices>().BeginWork())
        {
            app.Shell.Updates.UpdateCommand.Execute(null);
            await AppHarness.WaitAsync(() => Texts(app).Contains("A versão 99.0.0 está pronta. O app reinicia quando terminar o que está fazendo."));
            Assert.False(installer.Starting);
            Assert.False(closed());
        }

        await AppHarness.WaitAsync(closed);
        Assert.True(installer.Started);
    });

    [Fact]
    public Task WorkStartedWhileTheNewOneOpensIsNotCut() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller { HoldStart = new TaskCompletionSource() };
        using var app = await OpenSettingsAsync(installer);
        var closed = WatchClosing(app);
        app.Shell.Updates.UpdateCommand.Execute(null);
        await AppHarness.WaitAsync(() => installer.Starting);
        Assert.Equal("Abrindo a versão 99.0.0…", app.Shell.Updates.Status);

        using (app.Get<ShellServices>().BeginWork())
        {
            installer.HoldStart.SetResult();
            await AppHarness.WaitAsync(() => installer.Started);
            await Task.Delay(50, TestContext.Current.CancellationToken);
            AppHarness.Pump();
            Assert.False(closed());
            Assert.Empty(Buttons(app, "Cancelar")); // a versão nova já está esperando esta fechar
        }

        await AppHarness.WaitAsync(closed);
    });

    /// <summary>A pessoa pode ter ido para outra tela durante o download: fechar sozinho jogaria fora o que ela fez lá.</summary>
    [Theory]
    [InlineData("nome corrigido")]
    [InlineData("nome repetido")]
    [InlineData("lixo desmarcado")]
    [InlineData("legenda escolhida")]
    [InlineData("diálogo")]
    public Task ItAsksBeforeLosingWhatWasNotApplied(string what) => Ui.Run(async () =>
    {
        var installer = new FakeInstaller();
        using var app = what == "legenda escolhida"
            ? await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"), services: s => s.AddSingleton<IUpdateInstaller>(installer))
            : await OpenOrganizedAsync(installer);
        app.Net.LatestRelease = "v99.0.0";
        var closed = WatchClosing(app);
        Arrange();

        app.Shell.Updates.UpdateCommand.Execute(null);
        await AppHarness.WaitAsync(() => app.Shell.Updates.CanRestart, () => $"{app.Shell.Updates.Status} (fechou: {closed()})");
        Assert.False(installer.Starting);
        Assert.False(closed());
        var toast = app.Shell.Shell.Toast;
        Assert.Equal((Ready, "Reiniciar agora"), (toast?.Message, toast?.ActionText));

        toast!.RunActionCommand.Execute(null);
        await AppHarness.WaitAsync(closed);
        Assert.True(installer.Started);

        void Arrange()
        {
            var folder = app.Get<OrganizeViewModel>().Folders.SingleOrDefault(f => f.Name == "Chernobyl");
            switch (what)
            {
                case "nome corrigido":
                    folder!.Items[0].NewName = "Chernobyl S01E01 - Outro nome.mkv";
                    break;
                case "nome repetido":
                    folder!.Items[0].NewName = folder.Items[1].NewName;
                    folder.Items[1].NewName = folder.Items[0].NewName;
                    Assert.DoesNotContain(folder.Items, i => i.IsChange);
                    break;
                case "lixo desmarcado":
                    folder!.Junk[0].IsSelected = false;
                    break;
                case "diálogo":
                    _ = app.Get<ShellServices>().ConfirmAsync("Aplicar?", "", "Aplicar");
                    break;
            }
        }
    });

    [Fact]
    public Task WithNothingToApplyItReopensByItself() => Ui.Run(async () =>
    {
        using var app = await OpenOrganizedAsync(new FakeInstaller());
        var closed = WatchClosing(app);

        app.Shell.Updates.UpdateCommand.Execute(null);

        await AppHarness.WaitAsync(closed);
    });

    /// <summary>A notificação some em alguns segundos: o aviso do menu continua levando ao botão.</summary>
    [Fact]
    public Task WhileItWaitsTheMenuLeadsToTheRestartButton() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller();
        using var app = await OpenWithUnappliedAsync(installer);
        var closed = WatchClosing(app);
        app.Shell.Updates.IsAutomatic = false;
        AppHarness.Pump();
        Assert.Null(Notice(app));

        app.Shell.Updates.UpdateCommand.Execute(null);
        await AppHarness.WaitAsync(() => app.Shell.Updates.CanRestart);
        app.Shell.Shell.Toast!.DismissCommand.Execute(null);
        AppHarness.Pump();
        var notice = Notice(app)!;
        Assert.Equal(["Versão 99.0.0", "Reinicie para usar"], notice.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));

        Click(app, notice);
        await AppHarness.WaitAsync(() => app.Shell.SelectedNav?.Page == Page.Settings && Buttons(app, "Reiniciar agora").Any(b => ViewChecks.VisibleBounds(b).Size == b.Bounds.Size));
        Assert.Contains(Ready, Texts(app));
        Assert.Equal((0, 0, 1), (Buttons(app, "Atualizar").Count, Buttons(app, "Buscar atualização").Count, Buttons(app, "Cancelar").Count));

        Click(app, Assert.Single(Buttons(app, "Reiniciar agora")));
        await AppHarness.WaitAsync(closed);
        Assert.True(installer.Started);
    });

    [Fact]
    public Task CancelingTheRestartGoesBackToTheOffer() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller();
        using var app = await OpenWithUnappliedAsync(installer);
        var closed = WatchClosing(app);
        app.Shell.Updates.UpdateCommand.Execute(null);
        await AppHarness.WaitAsync(() => app.Shell.Updates.CanRestart);
        var toast = app.Shell.Shell.Toast!;

        app.Shell.Updates.UpdateCancelCommand.Execute(null);
        await AppHarness.WaitAsync(() => app.Shell.Updates.Status == Offer);
        toast.RunActionCommand.Execute(null); // a notificação ainda estava na tela
        await Task.Delay(50, TestContext.Current.CancellationToken);
        AppHarness.Pump();

        Assert.False(app.Shell.Updates.CanRestart);
        Assert.True(installer.CleanedUp);
        Assert.False(installer.Starting);
        Assert.False(closed());
    });

    /// <summary>Mandar reiniciar vale até o fim: um trabalho que começou depois termina, e ninguém pergunta de novo.</summary>
    [Fact]
    public Task AfterTheAnswerItOnlyWaitsForWork() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller();
        using var app = await OpenWithUnappliedAsync(installer);
        var closed = WatchClosing(app);
        app.Shell.Updates.UpdateCommand.Execute(null);
        await AppHarness.WaitAsync(() => app.Shell.Updates.CanRestart);

        using (app.Get<ShellServices>().BeginWork())
        {
            app.Shell.Updates.RestartCommand.Execute(null);
            await AppHarness.WaitAsync(() => !app.Shell.Updates.CanRestart);
            await Task.Delay(50, TestContext.Current.CancellationToken);
            AppHarness.Pump();
            Assert.False(installer.Starting);
            Assert.False(closed());
        }

        await AppHarness.WaitAsync(closed);
    });

    [Fact]
    public Task WhatStartedWhileTheNewOneOpensIsNotLost() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller { HoldStart = new TaskCompletionSource() };
        using var app = await OpenSettingsAsync(installer);
        var closed = WatchClosing(app);
        app.Shell.Updates.UpdateCommand.Execute(null);
        await AppHarness.WaitAsync(() => installer.Starting);

        _ = app.Get<ShellServices>().ConfirmAsync("Aplicar?", "", "Aplicar");
        installer.HoldStart.SetResult();
        await AppHarness.WaitAsync(() => app.Shell.Updates.CanRestart, () => $"fechou: {closed()}");
        Assert.False(app.Shell.Updates.CanCancel); // a versão nova já está esperando esta fechar

        app.Shell.Updates.RestartCommand.Execute(null);
        await AppHarness.WaitAsync(closed);
    });

    [Theory]
    [InlineData("renomear")]
    [InlineData("desfazer")]
    [InlineData("lixo")]
    [InlineData("baixar legendas")]
    [InlineData("embutir")]
    [InlineData("apagar originais")]
    public Task EveryFileOperationCountsAsWork(string operation) => Ui.Run(async () =>
    {
        var tool = operation == "embutir" ? Path.GetTempFileName() : null;
        using var app = operation is "baixar legendas" or "embutir"
            ? await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"), settings: s => s.MkvMergePath = tool,
                services: s => s.AddSingleton<IMkvMergeRunner>(new FailingMerge()))
            : await SampleLibrary.OpenAsync();
        var shell = app.Get<ShellServices>();
        var changes = new List<bool>();
        shell.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ShellServices.IsWorking)) changes.Add(shell.IsWorking); };

        var task = Start();
        for (var i = 0; i < 3 && shell.Dialog is null; i++) AppHarness.Pump();
        Assert.Empty(operation == "baixar legendas" ? [] : changes); // perguntar ainda não é trabalhar
        (shell.Dialog as ConfirmDialogViewModel)?.ConfirmCommand.Execute(null);
        await task;
        if (tool is not null) File.Delete(tool);

        Assert.Equal([true, false], changes);

        Task Start()
        {
            switch (operation)
            {
                case "renomear":
                    return app.Get<OrganizeViewModel>().ApplyCommand.ExecuteAsync(null);
                case "desfazer":
                    return app.Get<UndoService>().UndoAsync(new RenameJournal
                    {
                        Id = "lote", CreatedAt = DateTimeOffset.UnixEpoch, Kind = MediaKind.Series, Description = "Dark", LibraryPath = app.Library.Root,
                        Operations = [new JournalOperation { From = Path.Combine(app.Library.Root, "a.mkv"), To = Path.Combine(app.Library.Root, "b.mkv"), State = OperationState.Done }], // não existem: falha
                    });
                case "lixo":
                    var dark = app.Get<OrganizeViewModel>().Folders.Single(f => f.Name == "Dark");
                    foreach (var junk in dark.Junk)
                    {
                        junk.IsSelected = true;
                        File.Delete(junk.Path); // para o teste não encher a Lixeira da máquina
                    }
                    return dark.TrashJunkCommand.ExecuteAsync(null);
                case "baixar legendas":
                    return app.Get<SubtitlesViewModel>().DownloadSelectedCommand.ExecuteAsync(null);
                case "embutir":
                    return app.Get<SubtitlesViewModel>().Folders.Single(f => f.FolderName == "Dark").EmbedExistingCommand.ExecuteAsync(null);
                default:
                    SampleLibrary.SaveHistory(app);
                    var batch = app.Get<HistoryViewModel>().Refreshed().Batches[0];
                    File.Delete(batch.Journal.Operations[0].From);
                    return batch.RemoveBackupsCommand.ExecuteAsync(null);
            }
        }
    });

    [Fact]
    public Task CancelGoesBackToTheOffer() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller { Hold = new TaskCompletionSource() };
        using var app = await OpenSettingsAsync(installer);
        var closed = WatchClosing(app);
        Click(app, Assert.Single(Buttons(app, "Atualizar")));
        await AppHarness.WaitAsync(() => installer.Progress is not null);

        Click(app, Assert.Single(Buttons(app, "Cancelar")));
        await AppHarness.WaitAsync(() => Texts(app).Contains(Offer));
        installer.Progress!.Report(0.9); // um aviso atrasado não muda mais nada
        AppHarness.Pump();

        Assert.Contains(Offer, Texts(app));
        Assert.Single(Buttons(app, "Atualizar"));
        Assert.False(installer.Starting);
        Assert.False(closed());
        Assert.Empty(app.OpenedUrls);
    });

    [Theory]
    [InlineData(UpdateFailure.Interrupted, false, "O download foi interrompido. Tente de novo.", false)]
    [InlineData(UpdateFailure.Mismatch, false, "O arquivo baixado não confere com o publicado. Baixe pela página.", true)]
    [InlineData(UpdateFailure.Unavailable, false, Offer, true)]
    [InlineData(UpdateFailure.DidNotOpen, true, "O sistema não deixou abrir a versão nova. Baixe pela página.", true)]
    [InlineData(UpdateFailure.AnotherWindow, true, "Feche a outra janela do MediaOrganizer e tente de novo.", false)]
    public Task FailuresSayWhatToDo(UpdateFailure failure, bool opening, string status, bool opensPage) => Ui.Run(async () =>
    {
        var installer = opening ? new FakeInstaller { StartFailure = failure } : new FakeInstaller { DownloadFailure = failure };
        using var app = await OpenSettingsAsync(installer);
        var closed = WatchClosing(app);

        await app.Shell.Updates.UpdateCommand.ExecuteAsync(null);
        AppHarness.Pump();

        Assert.Contains(status, Texts(app));
        Assert.Equal(opensPage ? [GitHubReleases.Page] : [], app.OpenedUrls);
        Assert.Single(Buttons(app, "Atualizar"));
        Assert.False(closed());
        Assert.Equal(opening, installer.CleanedUp); // o programa baixado não fica ocupando espaço
    });

    /// <summary>Entre o aviso e o clique a conexão pode cair, ou a versão pode ter sido retirada.</summary>
    [Theory]
    [InlineData(null, "O download foi interrompido. Tente de novo.")]
    [InlineData("v0.0.1", "Você já tem a versão mais nova.")]
    public Task WhatWasPublishedIsCheckedAgain(string? release, string status) => Ui.Run(async () =>
    {
        var installer = new FakeInstaller();
        using var app = await OpenSettingsAsync(installer);
        app.Net.LatestRelease = release;

        await app.Shell.Updates.UpdateCommand.ExecuteAsync(null);

        Assert.Equal(status, app.Shell.Updates.Status);
        Assert.Null(installer.Downloaded);
        Assert.False(app.Shell.Updates.IsUpdating);
    });

    [Fact]
    public Task WhenItCannotReplaceItselfItOpensThePage() => Ui.Run(async () =>
    {
        var installer = new FakeInstaller { IsAvailable = false };
        using var app = await OpenSettingsAsync(installer);

        Click(app, Assert.Single(Buttons(app, "Atualizar")));
        await AppHarness.WaitAsync(() => app.OpenedUrls.Count > 0);

        Assert.Equal([GitHubReleases.Page], app.OpenedUrls);
        Assert.Null(installer.Downloaded);
    });

    [Theory]
    [InlineData(UpdateHandover.DoneArgument)]
    [InlineData(UpdateHandover.FailedArgument)]
    [InlineData(null)]
    public Task AfterReopeningItSaysHowItWent(string? argument) => Ui.Run(async () =>
    {
        var installer = new FakeInstaller();
        using var app = Open(installer, args: argument is null ? [] : [argument]);
        await AppHarness.WaitAsync(() => app.Net.ReleaseChecks == 1);

        var toast = app.Shell.Shell.Toast;
        Assert.Equal(argument switch
        {
            UpdateHandover.DoneArgument => $"MediaOrganizer atualizado para a versão {AppVersion.Text}.",
            UpdateHandover.FailedArgument => "Não foi possível trocar o programa. Baixe a versão nova pela página.",
            _ => null,
        }, toast?.Message);
        Assert.Equal(argument == UpdateHandover.FailedArgument, toast?.IsError ?? false);
        Assert.Equal(argument == UpdateHandover.FailedArgument ? [GitHubReleases.Page] : [], app.OpenedUrls);
        Assert.Equal(argument is not null, installer.CleanedUp); // sem aviso, outra janela pode estar baixando
    });

    // ---- Apoio ----

    private static AppHarness Open(FakeInstaller installer, Action<AppHarness>? arrange = null, Action<AppSettings>? settings = null,
        int width = 1280, int height = 820, IReadOnlyList<string>? args = null) =>
        new(arrange, width, height, settings: settings, services: s => s.AddSingleton<IUpdateInstaller>(installer), args: args);

    private static async Task<AppHarness> OpenWithNoticeAsync(FakeInstaller? installer = null, int width = 1280, int height = 820)
    {
        var app = Open(installer ?? new FakeInstaller(), a => a.Net.LatestRelease = "v99.0.0", width: width, height: height);
        await AppHarness.WaitAsync(() => Notice(app) is not null, () => "O aviso não apareceu.");
        return app;
    }

    /// <summary>Organizar já analisado, com uma pasta toda no padrão e um arquivo de lixo.</summary>
    private static async Task<AppHarness> OpenOrganizedAsync(FakeInstaller installer)
    {
        var app = Open(installer, a =>
        {
            SampleLibrary.Arrange(a);
            foreach (var other in new[] { "Dark", "Severance", "Pasta desconhecida" }) Directory.Delete(Path.Combine(a.Library.Root, other), recursive: true);
            File.Move(Path.Combine(a.Library.Root, "Chernobyl", "Chernobyl S01E01 - 1 23 45.mkv"), Path.Combine(a.Library.Root, "Chernobyl", "Chernobyl S01E01 - 1.23.45.mkv"));
            a.Library.File("Chernobyl/RARBG.txt");
            a.Net.LatestRelease = "v99.0.0";
        });
        await app.Get<OrganizeViewModel>().AnalyzeCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => app.Shell.Updates.HasNewVersion);
        var folder = Assert.Single(app.Get<OrganizeViewModel>().Folders);
        Assert.Empty(folder.Items.Where(i => i.IsChange).Select(i => $"{i.CurrentName} → {i.NewName}"));
        Assert.Single(folder.Junk);
        return app;
    }

    private static async Task<AppHarness> OpenWithUnappliedAsync(FakeInstaller installer)
    {
        var app = await OpenOrganizedAsync(installer);
        app.Get<OrganizeViewModel>().Folders[0].Items[0].NewName = "Chernobyl S01E01 - Outro nome.mkv";
        return app;
    }

    private static async Task<AppHarness> OpenSettingsAsync(FakeInstaller installer)
    {
        var app = await OpenWithNoticeAsync(installer);
        ShowAbout(app);
        return app;
    }

    private static void ShowAbout(AppHarness app)
    {
        app.Go(Page.Settings);
        View(app).GetVisualDescendants().OfType<ScrollViewer>().First().ScrollToEnd();
        AppHarness.Pump();
    }

    private static Func<bool> WatchClosing(AppHarness app)
    {
        var closed = false;
        app.Window.Closed += (_, _) => closed = true;
        return () => closed;
    }

    private static SettingsView View(AppHarness app) => app.Window.GetVisualDescendants().OfType<SettingsView>().Single();

    private static Button? Notice(AppHarness app) =>
        app.Window.GetVisualDescendants().OfType<Button>().SingleOrDefault(b => b.IsEffectivelyVisible && b.Command == app.Shell.Updates.ShowCommand);

    private static List<Button> Buttons(AppHarness app, string text) =>
        [.. View(app).GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && Equals(b.Content, text))];

    private static List<string?> Texts(AppHarness app) =>
        [.. View(app).GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text)];

    private static void Click(AppHarness app, Control control)
    {
        var center = ViewChecks.VisibleBounds(control).Center;
        app.Window.MouseDown(center, MouseButton.Left);
        app.Window.MouseUp(center, MouseButton.Left);
        AppHarness.Pump();
    }

    private sealed class FailingMerge : IMkvMergeRunner
    {
        public Task<MkvMergeResult> RunAsync(string executable, IReadOnlyList<string> arguments, IProgress<double>? progress, CancellationToken ct) =>
            Task.FromResult(new MkvMergeResult(2, ["#GUI#error Algo deu errado."]));
    }
}
