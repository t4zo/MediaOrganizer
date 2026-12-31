using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Tests;

public sealed class HarnessTests
{
    [Fact]
    public Task AnalyzesThroughTheRealServices() => Ui.Run(async () =>
    {
        using var app = new AppHarness(a =>
        {
            a.Library.File("Dark/Dark S01E01.mkv");
            a.Tmdb.Search("Dark", "en-US", (70523, "Dark", "Dark", "de")).Show(70523, "Dark", "Dark", "de")
                .Season(70523, 1, "de", (1, "Geheimnisse"));
        });
        var organize = app.Get<OrganizeViewModel>();

        await organize.AnalyzeCommand.ExecuteAsync(null);
        AppHarness.Pump();

        Assert.Equal("1 de 1 para renomear", Assert.Single(organize.Folders).StatusText);
        Assert.Contains(organize.AnalyzeCommand, ViewChecks.Commands(app.Window));
    });

    /// <summary>As conferências precisam acusar o problema quando ele existe.</summary>
    [Fact]
    public Task ChecksFindTheirProblems() => Ui.Run(() =>
    {
        var nameless = new Button { Content = new Border { Width = 10, Height = 10 } };
        var tipOnly = new Button { Content = new Border { Width = 10, Height = 10 } };
        ToolTip.SetTip(tipOnly, "Voltar");
        var named = new Button { Content = new Border { Width = 10, Height = 10 } };
        ToolTip.SetTip(named, "Voltar");
        AutomationProperties.SetName(named, "Voltar");
        var under = new TextBlock { Text = "embaixo", Margin = new Thickness(50, 0, 0, 0) };
        var clipped = new TextBlock { Text = "recortado", Margin = new Thickness(-200, 0, 0, 0) };
        var clip = new Border { Margin = new Thickness(240, 0, 0, 0), ClipToBounds = true, Child = clipped };
        var window = new Window
        {
            Width = 600,
            Height = 300,
            Content = new StackPanel { Children = { under, clip, new StackPanel { Margin = new Thickness(240, 0, 0, 0), Children = { nameless, tipOnly, named } } } },
        };
        window.Show();
        AppHarness.Pump();

        Assert.Equal([nameless, tipOnly], ViewChecks.IconButtonsWithoutName(window));
        Assert.Equal([under], ViewChecks.Inside(new Rect(0, 0, 232, 300), window));
        window.Close();
    });
}
