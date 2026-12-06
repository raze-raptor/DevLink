using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace DevLink.DevicePortal;

/// <summary>Xbox gamepad buttons. Values are Windows VK_GAMEPAD_* virtual-key codes.</summary>
public enum GamepadButton : byte
{
    A = 0xC3, B = 0xC4, X = 0xC5, Y = 0xC6,
    RightShoulder = 0xC7, LeftShoulder = 0xC8, LeftTrigger = 0xC9, RightTrigger = 0xCA,
    DPadUp = 0xCB, DPadDown = 0xCC, DPadLeft = 0xCD, DPadRight = 0xCE,
    Menu = 0xCF, View = 0xD0,
    LeftThumbButton = 0xD1, RightThumbButton = 0xD2,
    // Nexus/Guide is not a VK_GAMEPAD code; experimental, see docs/PROTOCOL.md.
}

/// <summary>
/// Controller input over the Xbox Device Portal <c>/ext/remoteinput</c> WebSocket.
/// Frame format (reverse engineered, verified on Xbox Series S): 3 bytes
/// <c>[0x01, vk, 1=down|0=up]</c>.
/// </summary>
public sealed class RemoteInput : IAsyncDisposable
{
    readonly ClientWebSocket _ws = new();
    readonly SemaphoreSlim _sendLock = new(1, 1);
    readonly byte[] _frame = [1, 0, 0];

    public RemoteInput(string username, string password, string? trustedThumbprint)
    {
        _ws.Options.SetRequestHeader("Authorization",
            "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}")));
        _ws.Options.RemoteCertificateValidationCallback = (_, cert, _, errors) =>
            errors == System.Net.Security.SslPolicyErrors.None ||
            (trustedThumbprint != null && cert is X509Certificate c &&
             string.Equals(c.GetCertHashString(), trustedThumbprint, StringComparison.OrdinalIgnoreCase));
        _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    }

    public bool IsConnected => _ws.State == WebSocketState.Open;

    /// <param name="baseAddress">https://host:11443 — converted to wss automatically.</param>
    public Task ConnectAsync(Uri baseAddress, CancellationToken ct = default)
    {
        var b = new UriBuilder(baseAddress) { Scheme = "wss", Path = "ext/remoteinput" };
        return _ws.ConnectAsync(b.Uri, ct);
    }

    public async Task SendAsync(GamepadButton button, bool down, CancellationToken ct = default)
    {
        await _sendLock.WaitAsync(ct);
        try
        {
            _frame[1] = (byte)button;
            _frame[2] = down ? (byte)1 : (byte)0;
            await _ws.SendAsync(_frame, WebSocketMessageType.Binary, true, ct);
        }
        finally { _sendLock.Release(); }
    }

    /// <summary>Press and release. 100 ms hold is what the console reliably registers.</summary>
    public async Task TapAsync(GamepadButton button, CancellationToken ct = default)
    {
        await SendAsync(button, true, ct);
        await Task.Delay(100, ct);
        await SendAsync(button, false, ct);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_ws.State == WebSocketState.Open)
                await _ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        }
        catch (WebSocketException) { }
        _ws.Dispose();
    }

    /// <summary>Builds a frame without a socket (used by tests and for documentation).</summary>
    public static byte[] Frame(GamepadButton b, bool down) => [1, (byte)b, down ? (byte)1 : (byte)0];
}
