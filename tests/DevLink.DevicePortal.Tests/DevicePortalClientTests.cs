using System.Net;
using System.Text;
using DevLink.DevicePortal;

namespace DevLink.DevicePortal.Tests;

public class DevicePortalClientTests
{
    sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Requests.Add(r);
            return Task.FromResult(respond(r));
        }
    }

    static (DevicePortalClient, FakeHandler) Make(string json = "{}", HttpStatusCode code = HttpStatusCode.OK)
    {
        var h = new FakeHandler(_ => new HttpResponseMessage(code) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        return (new DevicePortalClient(new Uri("https://console.test:11443/"), "user", "pass", null, h), h);
    }

    static readonly InstalledPackage Pkg = new("Demo", "Demo_8wekyb3d8bbwe", "Demo_1.0.0.0_x64__8wekyb3d8bbwe", "Demo_8wekyb3d8bbwe!App", "CN=Test");

    [Fact]
    public async Task SendsBasicAuth()
    {
        var (c, h) = Make("""{"ComputerName":"XBOX"}""");
        Assert.Equal("XBOX", await c.GetMachineNameAsync());
        Assert.Equal("Basic", h.Requests[0].Headers.Authorization!.Scheme);
        Assert.Equal("dXNlcjpwYXNz", h.Requests[0].Headers.Authorization!.Parameter);
    }

    [Fact]
    public async Task ParsesPackages()
    {
        var (c, _) = Make("""{"InstalledPackages":[{"Name":"Demo","PackageFamilyName":"f","PackageFullName":"full","PackageRelativeId":"f!App","Publisher":"p"}]}""");
        var list = await c.GetInstalledPackagesAsync();
        Assert.Equal("full", Assert.Single(list).PackageFullName);
    }

    [Fact]
    public async Task LaunchEncodesIdsAsBase64()
    {
        var (c, h) = Make();
        await c.LaunchAsync(Pkg);
        var r = h.Requests[0];
        Assert.Equal(HttpMethod.Post, r.Method);
        Assert.Contains("appid=" + DevicePortalClient.B64(Pkg.PackageRelativeId), r.RequestUri!.Query);
        Assert.Contains("package=" + DevicePortalClient.B64(Pkg.PackageFullName), r.RequestUri!.Query);
    }

    [Fact]
    public async Task TerminateAndUninstallUseDelete()
    {
        var (c, h) = Make();
        await c.TerminateAsync(Pkg);
        await c.UninstallAsync(Pkg);
        Assert.All(h.Requests, r => Assert.Equal(HttpMethod.Delete, r.Method));
        Assert.Equal("/api/app/packagemanager/package", h.Requests[1].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ErrorsBecomeDevicePortalException()
    {
        var (c, _) = Make("bad creds", HttpStatusCode.Unauthorized);
        var ex = await Assert.ThrowsAsync<DevicePortalException>(() => c.GetOsInfoAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
    }

    [Fact]
    public async Task InstallStateNullWhileRunning()
    {
        var (c, _) = Make("", HttpStatusCode.NoContent);
        Assert.Null(await c.GetInstallStateAsync());
    }
}
