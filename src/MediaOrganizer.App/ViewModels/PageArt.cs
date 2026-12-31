using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaOrganizer.App.Services;
using MediaOrganizer.Core.Metadata;

namespace MediaOrganizer.App.ViewModels;

/// <summary>Quanto do topo da janela a arte ocupa.</summary>
public enum ArtLayout { None, Header, Series }

/// <summary>Página que pede arte à janela: a imagem fica por trás do menu, fora da área da página.</summary>
public interface IHasPageArt
{
    PageArt Art { get; }
}

/// <summary>A arte que a página atual mostra no fundo da janela e atrás do menu.</summary>
public sealed partial class PageArt(ImageLoader images) : ObservableObject
{
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(150);

    private string? _backdropPath;
    private IReadOnlyList<string> _posterPaths = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsReflection))]
    public partial ArtLayout Layout { get; set; }

    /// <summary>O reflexo das capas só vale sem arte: ele a cobriria atrás do menu.</summary>
    public bool ShowsReflection => Layout == ArtLayout.None;

    /// <summary>Até onde vai o texto sobre a arte, em pixels da janela: o véu o acompanha.</summary>
    [ObservableProperty]
    public partial double TextRight { get; set; }

    [ObservableProperty]
    public partial Bitmap? Backdrop { get; private set; }

    /// <summary>Capas refletidas atrás do menu, de cima para baixo (no máximo duas).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Bitmap> MenuPosters { get; private set; } = [];

    /// <summary>Troca a imagem de fundo; vale a última pedida. Sem imagem (ou se ela falhar), fica o degradê neutro.</summary>
    public async Task ShowAsync(string? backdropPath)
    {
        _backdropPath = backdropPath;
        var loading = images.LoadAsync(backdropPath, TmdbImageSize.W1280);
        // A arte anterior só espera um instante, para não piscar: ela é de outro título.
        if (await Task.WhenAny(loading, Task.Delay(Patience)) != loading && _backdropPath == backdropPath) Backdrop = null;
        var image = await loading;
        if (_backdropPath == backdropPath) Backdrop = image;
    }

    public async Task ReflectAsync(IReadOnlyList<string?> posterPaths)
    {
        IReadOnlyList<string> wanted = [.. posterPaths.OfType<string>().Take(2)];
        if (wanted.SequenceEqual(_posterPaths) && MenuPosters.Count == wanted.Count) return;
        _posterPaths = wanted;
        var loaded = await Task.WhenAll(wanted.Select(p => images.LoadAsync(p, TmdbImageSize.W154)));
        if (ReferenceEquals(_posterPaths, wanted)) MenuPosters = [.. loaded.OfType<Bitmap>()];
    }
}
