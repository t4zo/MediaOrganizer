using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using MediaOrganizer.Core.Updates;

namespace MediaOrganizer.Core.Tests;

public sealed class UpdateDownloaderTests : IDisposable
{
    private const string Url = "https://github.com/t4zo/MediaOrganizer/releases/download/v1.6.0/";
    private static readonly byte[] Program = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("programa novo ", 20_000)));

    private readonly TempLibrary _library = new();
    private readonly FakeHttp _http = new();
    private readonly UpdateDownloader _downloader;

    public UpdateDownloaderTests() => _downloader = new UpdateDownloader(new HttpClient(_http, disposeHandler: false), _library.Data.UpdateDirectory);

    public void Dispose()
    {
        _http.Dispose();
        _library.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static InstalledApp App(PackageKind kind = PackageKind.WindowsExe) => new("nao-importa", kind, "pacote.bin");

    private static Release Publish(byte[] content, string url = Url + "pacote.bin", string? sha256 = null, string name = "pacote.bin") =>
        new(new Version(1, 6, 0), [new ReleaseAsset(name, new Uri(url), content.Length, sha256 ?? Convert.ToHexStringLower(SHA256.HashData(content)))]);

    private void AssertNothingLeft() =>
        Assert.True(!Directory.Exists(_library.Data.UpdateDirectory) || !Directory.EnumerateFileSystemEntries(_library.Data.UpdateDirectory).Any());

    private async Task<UpdateFailure> FailureAsync(Release release, CancellationToken ct = default) =>
        (await Assert.ThrowsAsync<UpdateException>(() => _downloader.DownloadAsync(release, App(), null, ct))).Failure;

    [Theory]
    [InlineData(PackageKind.WindowsExe)]
    [InlineData(PackageKind.LinuxTarGz)]
    [InlineData(PackageKind.MacZip)]
    public async Task DownloadsChecksAndUnpacks(PackageKind kind)
    {
        Assert.SkipUnless(kind != PackageKind.MacZip || OperatingSystem.IsMacOS(), "Usa o ditto, que só existe no macOS.");
        var package = Package(kind);
        _http.Bytes(Url, package);
        var progress = new Steps();

        var program = await _downloader.DownloadAsync(Publish(package), App(kind), progress, Ct);

        Assert.StartsWith(_library.Data.UpdateDirectory, program, StringComparison.Ordinal);
        var executable = kind == PackageKind.MacZip ? Path.Combine(program, "Contents", "MacOS", "MediaOrganizer") : program;
        Assert.Equal(Program, await File.ReadAllBytesAsync(executable, Ct));
        if (!OperatingSystem.IsWindows() && kind != PackageKind.WindowsExe) Assert.True(File.GetUnixFileMode(executable).HasFlag(UnixFileMode.UserExecute));
        Assert.Equal(1, progress.Values[^1]);
        Assert.Equal(progress.Values.Order(), progress.Values);
        Assert.Empty(Directory.GetFiles(_library.Data.UpdateDirectory, "*.part"));
    }

    [Theory]
    [InlineData("trocado")]
    [InlineData("a mais")]
    [InlineData("a menos")]
    public async Task RefusesWhatDoesNotMatch(string difference)
    {
        byte[] received = difference switch
        {
            "trocado" => [.. Program[..^1], 0],
            "a mais" => [.. Program, 0],
            _ => Program[..^1],
        };
        _http.Bytes(Url, received);

        Assert.Equal(UpdateFailure.Mismatch, await FailureAsync(Publish(Program), Ct));
        AssertNothingLeft();
    }

    [Theory]
    [InlineData("http://github.com/t4zo/MediaOrganizer/releases/download/v1/pacote.bin")]
    [InlineData("https://github.com/outro/repo/releases/download/v1/pacote.bin")]
    [InlineData("https://github.com/t4zo/MediaOrganizer/releases/download/../../../../outro/repo/pacote.bin")]
    [InlineData("https://exemplo.com/t4zo/MediaOrganizer/releases/download/v1/pacote.bin")]
    [InlineData("https://github.com:444/t4zo/MediaOrganizer/releases/download/v1/pacote.bin")]
    public async Task RefusesOtherAddresses(string url)
    {
        Assert.Equal(UpdateFailure.Unavailable, await FailureAsync(Publish(Program, url), Ct));
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task WithoutTheHashItDoesNotDownload()
    {
        var release = Publish(Program);
        Assert.Equal(UpdateFailure.Unavailable, await FailureAsync(release with { Assets = [release.Assets[0] with { Sha256 = null }] }, Ct));
        Assert.Equal(UpdateFailure.Unavailable, await FailureAsync(Publish(Program, name: "outro.bin"), Ct));
        Assert.Empty(_http.Requests);
    }

    [Theory]
    [InlineData("sem internet")]
    [InlineData("caiu no meio")]
    [InlineData("parou no meio")]
    [InlineData("500")]
    public async Task ABrokenConnectionIsInterrupted(string how)
    {
        _downloader.StallTimeout = TimeSpan.FromMilliseconds(how == "parou no meio" ? 50 : 30_000);
        _http.On(HttpMethod.Get, Url, () => how switch
        {
            "sem internet" => throw new HttpRequestException("No such host is known."),
            "500" => new HttpResponseMessage(HttpStatusCode.InternalServerError),
            _ => Body(stalls: how == "parou no meio"),
        });

        Assert.Equal(UpdateFailure.Interrupted, await FailureAsync(Publish(Program), Ct));
        AssertNothingLeft();
    }

    [Fact]
    public async Task CancelLeavesNothingBehind()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        _http.On(HttpMethod.Get, Url, () => Body(stalls: true));
        var progress = new Steps { OnReport = cancel.Cancel };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _downloader.DownloadAsync(Publish(Program), App(), progress, cancel.Token));

        AssertNothingLeft();
    }

    /// <summary>No Windows o antivírus pode não deixar renomear o programa logo depois de ele ser gravado.</summary>
    [Fact]
    public async Task AFileHeldForAMomentDoesNotWasteTheDownload()
    {
        _http.Bytes(Url, Program);
        var blocked = Path.Combine(_library.Data.UpdateDirectory, "MediaOrganizer.exe");
        Task? release = null;
        var progress = new Steps
        {
            OnReport = () =>
            {
                if (release is not null) return;
                Directory.CreateDirectory(blocked); // no lugar do arquivo: renomear falha
                release = Task.Run(async () =>
                {
                    await Task.Delay(500, Ct);
                    Directory.Delete(blocked);
                }, Ct);
            },
        };

        var program = await _downloader.DownloadAsync(Publish(Program), App(), progress, Ct);

        await release!;
        Assert.Equal(Program, await File.ReadAllBytesAsync(program, Ct));
    }

    [Fact]
    public async Task LeftoversFromBeforeAreRemoved()
    {
        Directory.CreateDirectory(_library.Data.UpdateDirectory);
        await File.WriteAllTextAsync(Path.Combine(_library.Data.UpdateDirectory, "antigo"), "", Ct);
        _http.Bytes(Url, Program);

        var program = await _downloader.DownloadAsync(Publish(Program), App(), null, Ct);

        Assert.Equal([program], Directory.GetFileSystemEntries(_library.Data.UpdateDirectory));
    }

    private byte[] Package(PackageKind kind)
    {
        if (kind == PackageKind.WindowsExe) return Program;
        if (kind == PackageKind.LinuxTarGz)
        {
            using var buffer = new MemoryStream();
            using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest))
            using (var tar = new TarWriter(gzip))
                tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "MediaOrganizer")
                {
                    DataStream = new MemoryStream(Program),
                    Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                });
            return buffer.ToArray();
        }

        var executable = _library.File("MediaOrganizer-arm64.app/Contents/MacOS/MediaOrganizer");
        File.WriteAllBytes(executable, Program);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var zip = Path.Combine(_library.Base, "pacote.zip");
        using (var ditto = Process.Start("/usr/bin/ditto", ["-c", "-k", "--keepParent", Path.Combine(_library.Root, "MediaOrganizer-arm64.app"), zip])) ditto.WaitForExit();
        return File.ReadAllBytes(zip);
    }

    private static HttpResponseMessage Body(bool stalls) => new(HttpStatusCode.OK) { Content = new StreamContent(new HalfStream(stalls)) };

    private sealed class Steps : IProgress<double>
    {
        public List<double> Values { get; } = [];
        public Action? OnReport { get; init; }

        public void Report(double value)
        {
            Values.Add(value);
            OnReport?.Invoke();
        }
    }

    /// <summary>Entrega o começo do programa e depois cai ou para de mandar.</summary>
    private sealed class HalfStream(bool stalls) : Stream
    {
        private bool _started;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_started)
            {
                if (stalls) await Task.Delay(Timeout.Infinite, cancellationToken);
                throw new IOException("A conexão caiu.");
            }
            _started = true;
            Program.AsMemory(0, 1000).CopyTo(buffer);
            return 1000;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
