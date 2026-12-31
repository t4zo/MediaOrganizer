using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MediaOrganizer.App.Services;
using MediaOrganizer.Core.Metadata;

namespace MediaOrganizer.App.Controls;

/// <summary>
/// Pôster do TMDb. Só carrega enquanto aparece na tela, e solta a imagem ao sair dela: numa coleção grande, quem limita
/// a memória é o <see cref="ImageLoader"/>. Sem imagem, mostra o ícone.
/// </summary>
public sealed class PosterImage : TemplatedControl
{
    public static readonly StyledProperty<string?> PathProperty = AvaloniaProperty.Register<PosterImage, string?>(nameof(Path));

    public static readonly StyledProperty<TmdbImageSize> SizeProperty = AvaloniaProperty.Register<PosterImage, TmdbImageSize>(nameof(Size));

    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<PosterImage, Geometry?>(nameof(Icon));

    public static readonly DirectProperty<PosterImage, Bitmap?> SourceProperty =
        AvaloniaProperty.RegisterDirect<PosterImage, Bitmap?>(nameof(Source), p => p.Source);

    /// <summary>De onde vêm as imagens; definido uma vez, na janela.</summary>
    public static readonly AttachedProperty<ImageLoader?> LoaderProperty =
        AvaloniaProperty.RegisterAttached<PosterImage, Control, ImageLoader?>("Loader", inherits: true);

    private bool _onScreen;

    public PosterImage() => EffectiveViewportChanged += OnEffectiveViewportChanged;

    /// <summary>Caminho no TMDb ("/abc.jpg").</summary>
    public string? Path
    {
        get => GetValue(PathProperty);
        set => SetValue(PathProperty, value);
    }

    public TmdbImageSize Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Bitmap? Source
    {
        get;
        private set => SetAndRaise(SourceProperty, ref field, value);
    }

    public static ImageLoader? GetLoader(Control control) => control.GetValue(LoaderProperty);

    public static void SetLoader(Control control, ImageLoader? value) => control.SetValue(LoaderProperty, value);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PathProperty || change.Property == SizeProperty || change.Property == LoaderProperty) Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        SetOnScreen(false);
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e) =>
        SetOnScreen(e.EffectiveViewport.Intersects(new Rect(Bounds.Size)));

    private void SetOnScreen(bool value)
    {
        if (_onScreen == value) return;
        _onScreen = value;
        Update();
    }

    private void Update()
    {
        var loader = _onScreen ? GetLoader(this) : null;
        Source = loader?.Peek(Path, Size);
        if (loader is not null && Path is not null && Source is null) _ = LoadAsync(loader, Path, Size);
    }

    private async Task LoadAsync(ImageLoader loader, string path, TmdbImageSize size)
    {
        var image = await loader.LoadAsync(path, size);
        if (_onScreen && path == Path && size == Size) Source = image;
    }
}
