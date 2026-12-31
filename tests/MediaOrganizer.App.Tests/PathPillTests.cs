using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Tests.Support;

namespace MediaOrganizer.App.Tests;

public sealed class PathPillTests
{
    private const string Library = "/midia/Series";

    [Fact]
    public Task ClickingThePathOpensTheFieldWithTheTextSelected() => Ui.Run(() =>
    {
        var (window, pill) = Show(Library);
        Assert.False(pill.IsEditing);
        Assert.False(Field(pill).IsEffectivelyVisible);

        Click(window, PathButton(pill));

        Assert.True(pill.IsEditing);
        Assert.True(Field(pill).IsFocused);
        Assert.Equal(Library, Field(pill).SelectedText);
        window.Close();
    });

    [Fact]
    public Task TypingUpdatesTheTextRightAway() => Ui.Run(() =>
    {
        var (window, pill) = Show(Library);

        pill.BeginEdit();
        window.KeyTextInput("/outra");

        Assert.Equal("/outra", pill.Text);
        Assert.True(pill.IsEditing);
        window.Close();
    });

    [Fact]
    public Task EnterClosesTheField() => Ui.Run(() =>
    {
        var (window, pill) = Show(Library);
        pill.BeginEdit();
        window.KeyTextInput("/outra");

        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        AppHarness.Pump();

        Assert.False(pill.IsEditing);
        Assert.Equal("/outra", pill.Text);
        Assert.True(PathButton(pill).IsFocused); // o foco do teclado não se perde
        window.Close();
    });

    [Fact]
    public Task LeavingTheFieldClosesIt() => Ui.Run(() =>
    {
        var (window, pill) = Show(Library);
        pill.BeginEdit();
        window.KeyTextInput("/outra");

        window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "Outro").Focus();
        AppHarness.Pump();

        Assert.False(pill.IsEditing);
        Assert.Equal("/outra", pill.Text);
        window.Close();
    });

    [Fact]
    public Task EscapeRestoresTheTextAndStopsThere() => Ui.Run(() =>
    {
        var (window, pill) = Show(Library);
        var reached = 0;
        window.AddHandler(InputElement.KeyDownEvent, (_, e) => reached += e.Key == Key.Escape ? 1 : 0);
        pill.BeginEdit();
        window.KeyTextInput("/outra");

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        AppHarness.Pump();

        Assert.False(pill.IsEditing);
        Assert.Equal(Library, pill.Text);
        Assert.Equal(0, reached);
        window.Close();
    });

    [Fact]
    public Task WithoutPathTheFieldStartsOpen() => Ui.Run(() =>
    {
        var (window, pill) = Show("");
        Assert.True(pill.IsEditing);
        Assert.True(Field(pill).IsEffectivelyVisible);
        Assert.False(Field(pill).IsFocused); // abrir a tela não rouba o foco

        Field(pill).Focus();
        window.KeyTextInput("/m");
        Assert.True(pill.IsEditing);
        Assert.Equal("/m", pill.Text);
        window.Close();
    });

    [Fact]
    public Task ChoosingAFolderClosesTheEmptyField() => Ui.Run(() =>
    {
        var (window, pill) = Show("");

        pill.Text = Library; // escolhida na janela do sistema
        AppHarness.Pump();

        Assert.False(pill.IsEditing);
        window.Close();
    });

    [Fact]
    public Task TheContextMenuDoesNotCloseTheField() => Ui.Run(() =>
    {
        var (window, pill) = Show(Library);
        pill.BeginEdit();

        var menu = Field(pill).ContextFlyout!;
        menu.ShowAt(Field(pill)); // clique direito, para colar
        AppHarness.Pump();
        window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "Outro").Focus();
        AppHarness.Pump();
        Assert.True(pill.IsEditing);

        menu.Hide();
        AppHarness.Pump();
        Assert.False(pill.IsEditing); // o foco já estava fora
        window.Close();
    });

    [Fact]
    public Task LongPathEndsInAnEllipsisWithTheWholePathInTheTip() => Ui.Run(() =>
    {
        var path = "/midia/" + string.Join('/', Enumerable.Repeat("pasta comprida", 20));
        var (window, pill) = Show(path);

        var text = PathButton(pill).GetVisualDescendants().OfType<TextBlock>().Single();
        Assert.True(text.TextLayout.TextLines[0].HasCollapsed);
        Assert.Equal(path, ToolTip.GetTip(PathButton(pill)));
        Assert.True(pill.Bounds.Width <= 500);
        var choose = pill.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Escolher...");
        Assert.True(choose.TranslatePoint(new Point(choose.Bounds.Width, 0), pill)!.Value.X <= pill.Bounds.Width);
        Assert.Equal(40, pill.Bounds.Height);
        window.Close();
    });

    private static (Window Window, PathPill Pill) Show(string text)
    {
        var pill = new PathPill { Text = text, PlaceholderText = "Pasta da biblioteca", HorizontalAlignment = HorizontalAlignment.Left };
        var window = new Window
        {
            Width = 500,
            Height = 200,
            Content = new StackPanel { Children = { pill, new Button { Name = "Outro", Content = "Outro" } } },
        };
        window.Show();
        AppHarness.Pump();
        return (window, pill);
    }

    private static TextBox Field(PathPill pill) => pill.GetVisualDescendants().OfType<TextBox>().Single();

    private static Button PathButton(PathPill pill) => pill.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_Path");

    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(20, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        AppHarness.Pump();
    }
}
