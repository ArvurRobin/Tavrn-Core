using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Tavrn.Hosting.Updates;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Updates;

public sealed class ReleaseSourceTests : IAsyncLifetime
{
    private readonly TestReleases _releases = new();
    private readonly TemporaryFolder _folder = new();
    private readonly List<IHeaderDictionary> _requests = [];
    private WebApplication _web = null!;
    private ReleaseSource _source = null!;

    public async ValueTask InitializeAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));
        _web = builder.Build();
        _web.Use((context, next) =>
        {
            _requests.Add(context.Request.Headers);
            return next(context);
        });
        _web.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(_releases.Folder),
            ServeUnknownFileTypes = true,
        });
        await _web.StartAsync();
        _source = new ReleaseSource(new Uri(_web.Urls.Single() + "/"), _releases.Trust);
    }

    [Fact]
    public async Task FindNewest_ThenDownload_ReturnsThePackage()
    {
        _releases.Publish("1.2.3");

        (Release? release, ReleaseProblem problem) = await _source.FindNewestAsync(CancellationToken.None);
        Assert.Equal(ReleaseProblem.None, problem);

        Assert.Equal(ReleaseProblem.None, await DownloadAsync(release!.Package));
        Assert.Equal(File.ReadAllBytes(_releases.PackageFile("1.2.3")), File.ReadAllBytes(DownloadPath));
    }

    [Fact]
    public async Task FindNewest_TellsNothingAboutTheProgram()
    {
        await _source.FindNewestAsync(CancellationToken.None);

        Assert.DoesNotContain(_requests, headers => headers.ContainsKey("User-Agent"));
    }

    [Fact]
    public async Task FindNewest_WithoutARelease_SaysSo()
    {
        Assert.Equal((null, ReleaseProblem.Unreachable), await _source.FindNewestAsync(CancellationToken.None));
    }

    [Fact]
    public async Task FindNewest_WithoutAnAnswer_SaysSo()
    {
        await _web.StopAsync(CancellationToken.None);

        Assert.Equal((null, ReleaseProblem.Unreachable), await _source.FindNewestAsync(CancellationToken.None));
    }

    [Fact]
    public async Task FindNewest_WithTheWrongSignature_IsRefused()
    {
        _releases.Publish("1.2.3");
        File.WriteAllText(Path.Combine(_releases.Folder, ReleaseSource.SignatureName), "wrong");

        (Release? release, ReleaseProblem problem) = await _source.FindNewestAsync(CancellationToken.None);

        Assert.Null(release);
        Assert.Equal(ReleaseProblem.WrongSignature, problem);
    }

    [Fact]
    public async Task Download_OfAChangedOrLongerFile_IsRefused()
    {
        ReleasePackage package = _releases.Publish("1.2.3").Package;
        byte[] content = File.ReadAllBytes(_releases.PackageFile("1.2.3"));

        content[^1] ^= 1;
        File.WriteAllBytes(_releases.PackageFile("1.2.3"), content);
        Assert.Equal(ReleaseProblem.DamagedDownload, await DownloadAsync(package));

        content[^1] ^= 1;
        File.WriteAllBytes(_releases.PackageFile("1.2.3"), [.. content, 0]);
        Assert.Equal(ReleaseProblem.DamagedDownload, await DownloadAsync(package));
    }

    [Fact]
    public async Task Download_OfAMissingFile_SaysSo()
    {
        ReleasePackage package = _releases.Publish("1.2.3").Package;
        File.Delete(_releases.PackageFile("1.2.3"));

        Assert.Equal(ReleaseProblem.Unreachable, await DownloadAsync(package));
    }

    public async ValueTask DisposeAsync()
    {
        _source.Dispose();
        await _web.DisposeAsync();
        _releases.Dispose();
        _folder.Dispose();
    }

    private string DownloadPath => _folder.File("download");

    private Task<ReleaseProblem> DownloadAsync(ReleasePackage package)
    {
        return _source.DownloadAsync(package, DownloadPath, CancellationToken.None);
    }
}
