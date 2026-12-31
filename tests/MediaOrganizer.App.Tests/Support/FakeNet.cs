using System.Net;

namespace MediaOrganizer.App.Tests.Support;

/// <summary>A rede do app nos testes: imagens de <see cref="Images"/>, todo o resto do TMDb falso.</summary>
internal sealed class FakeNet(FakeTmdb tmdb) : HttpMessageHandler
{
    private const string ImagePrefix = "/t/p/";
    private readonly HttpMessageInvoker _tmdb = new(tmdb, disposeHandler: false);

    /// <summary>Conteúdo por tamanho e caminho, como em "w342/capa.jpg". O que não estiver aqui responde 404.</summary>
    public Dictionary<string, byte[]> Images { get; } = [];

    public List<string> ImageRequests { get; } = [];

    /// <summary>Segura as respostas de imagem até ser completado.</summary>
    public TaskCompletionSource? HoldImages { get; set; }

    /// <summary>Segura as respostas do TMDb até ser completado, para ver a tela no meio de uma análise.</summary>
    public TaskCompletionSource? HoldTmdb { get; set; }

    /// <summary>Quais pedidos <see cref="HoldTmdb"/> segura, por um trecho do endereço; vazio segura todos.</summary>
    public string HoldTmdbPath { get; set; } = "";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri!.Host != "image.tmdb.org")
        {
            if (HoldTmdb is { } wait && request.RequestUri.AbsolutePath.Contains(HoldTmdbPath, StringComparison.Ordinal)) await wait.Task.WaitAsync(cancellationToken);
            return await _tmdb.SendAsync(request, cancellationToken);
        }

        var key = request.RequestUri.AbsolutePath[ImagePrefix.Length..];
        lock (ImageRequests) ImageRequests.Add(key);
        if (HoldImages is { } hold) await hold.Task.WaitAsync(cancellationToken);
        return Images.TryGetValue(key, out var content)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tmdb.Dispose();
        base.Dispose(disposing);
    }
}
