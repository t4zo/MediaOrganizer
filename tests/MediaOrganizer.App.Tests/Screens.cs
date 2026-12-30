using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

/// <summary>Fotografa as telas em <c>artifacts/telas/</c>, para conferir a olho. Só roda a pedido (<c>--explicit only</c>).</summary>
public sealed class Screens
{
    [Theory(Explicit = true)]
    [InlineData("claro")]
    [InlineData("escuro")]
    public Task Pages(string theme) => Ui.Run(async () =>
    {
        using var app = new AppHarness(SampleLibrary.Arrange, theme: theme == "escuro" ? ThemeVariant.Dark : ThemeVariant.Light);
        await app.Get<OrganizeViewModel>().AnalyzeCommand.ExecuteAsync(null);
        app.Shot($"organizar-{theme}");
        app.Go(Page.Collection);
        await app.Get<CollectionViewModel>().AnalyzeCommand.ExecuteAsync(null);
        app.Shot($"colecao-{theme}");
        app.Go(Page.Subtitles);
        app.Shot($"legendas-{theme}");
        app.Go(Page.History);
        app.Shot($"historico-{theme}");
        app.Go(Page.Settings);
        app.Shot($"configuracoes-{theme}");
    });

    /// <summary>Todos os controles e estados numa folha só.</summary>
    [Theory(Explicit = true)]
    [InlineData("claro")]
    [InlineData("escuro")]
    public Task Controls(string theme) => Ui.Run(() =>
    {
        var focused = new Button { Content = "Com foco" };
        var combo = new ComboBox { ItemsSource = (string[])["Todas as pastas", "Com alterações"], SelectedIndex = 0 };
        var window = new Window
        {
            Width = 900,
            Height = 620,
            Content = Styled(new Border
            {
                Margin = new Thickness(20),
                Child = new StackPanel
                {
                    Spacing = 14,
                    Children =
                    {
                        Text("Título de página", "h1"), Text("Título de seção", "h2"), Text("Título de linha", "h3"),
                        Row(Button("Comum"), Button("Principal", "accent"), Button("Apagar", "danger"), Button("Discreto", "subtle"), Button("x", "icon"),
                            new Button { Content = "Desligado", IsEnabled = false }, focused),
                        Row(Styled(new TabStrip { ItemsSource = (string[])["Séries", "Filmes"] }, "segmented"), new ToggleSwitch { IsChecked = true }, new ToggleSwitch(),
                            new CheckBox { Content = "Marcado", IsChecked = true }, new CheckBox { Content = "Desmarcado" }),
                        Row(new TextBox { Width = 220, PlaceholderText = "Buscar" }, new TextBox { Width = 220, Text = "Preenchido" }, combo,
                            new NumericUpDown { Value = 5, Width = 150 }),
                        Styled(new TextBox { Text = "Dark S01E01 - Geheimnisse.mkv" }, "newname"),
                        new ProgressBar { Value = 40, Height = 6, MinHeight = 6 },
                        Row(Text("Neutro", "status"), Text("Alterações", "status", "changes"), Text("Revisar", "status", "review"),
                            Text("Pronto", "status", "done"), Text("Problema", "status", "problem")),
                    },
                },
            }, "card"),
        };
        Application.Current!.RequestedThemeVariant = theme == "escuro" ? ThemeVariant.Dark : ThemeVariant.Light;
        window.Show();
        focused.Focus(NavigationMethod.Tab);
        AppHarness.Shot(window, $"controles-{theme}");
        combo.IsDropDownOpen = true;
        AppHarness.Shot(window, $"controles-lista-{theme}");
        window.Close();
    });

    private static T Styled<T>(T control, params string[] classes) where T : Control
    {
        control.Classes.AddRange(classes);
        return control;
    }

    private static TextBlock Text(string text, params string[] classes) => Styled(new TextBlock { Text = text }, classes);

    private static Button Button(string text, params string[] classes) => Styled(new Button { Content = text }, classes);

    private static StackPanel Row(params Control[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.AddRange(controls);
        return row;
    }
}
