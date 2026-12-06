using System.Runtime.InteropServices;
using System.Windows.Input;
using DevLink.DevicePortal;

namespace DevLink.App.Input;

/// <summary>
/// Sends keyboard and local XInput gamepad state to the console as press/release events.
/// Only changes are sent; everything held is released on focus loss so no button gets stuck.
/// </summary>
public sealed class InputRouter : IAsyncDisposable
{
    readonly RemoteInput _input;
    readonly HashSet<GamepadButton> _held = [];
    readonly object _lock = new();
    CancellationTokenSource? _padCts;

    public Func<bool> GamepadAllowed { get; set; } = () => true;
    public double LastSendMs { get; private set; }

    public InputRouter(RemoteInput input) => _input = input;

    public static readonly IReadOnlyDictionary<Key, GamepadButton> KeyMap = new Dictionary<Key, GamepadButton>
    {
        [Key.Enter] = GamepadButton.A, [Key.Space] = GamepadButton.A,
        [Key.Escape] = GamepadButton.B, [Key.Back] = GamepadButton.B,
        [Key.X] = GamepadButton.X, [Key.Y] = GamepadButton.Y,
        [Key.Up] = GamepadButton.DPadUp, [Key.Down] = GamepadButton.DPadDown,
        [Key.Left] = GamepadButton.DPadLeft, [Key.Right] = GamepadButton.DPadRight,
        [Key.W] = GamepadButton.DPadUp, [Key.S] = GamepadButton.DPadDown,
        [Key.A] = GamepadButton.DPadLeft, [Key.D] = GamepadButton.DPadRight,
        [Key.M] = GamepadButton.Menu, [Key.V] = GamepadButton.View,
        [Key.Q] = GamepadButton.LeftShoulder, [Key.E] = GamepadButton.RightShoulder,
        [Key.PageUp] = GamepadButton.LeftShoulder, [Key.PageDown] = GamepadButton.RightShoulder,
        [Key.D1] = GamepadButton.LeftTrigger, [Key.D3] = GamepadButton.RightTrigger,
    };

    /// <returns>true if the key was mapped (caller marks event handled).</returns>
    public bool OnKey(Key key, bool down)
    {
        if (!KeyMap.TryGetValue(key, out var b)) return false;
        Set(b, down);
        return true;
    }

    public void Tap(GamepadButton b) => _ = TapAsync(b);

    async Task TapAsync(GamepadButton b)
    {
        Set(b, true);
        await Task.Delay(100);
        Set(b, false);
    }

    void Set(GamepadButton b, bool down)
    {
        lock (_lock)
        {
            if (down ? !_held.Add(b) : !_held.Remove(b)) return; // no change (key repeat etc.)
        }
        _ = SendAsync(b, down);
    }

    async Task SendAsync(GamepadButton b, bool down)
    {
        if (!_input.IsConnected) return;
        var t = System.Diagnostics.Stopwatch.GetTimestamp();
        try { await _input.SendAsync(b, down); }
        catch (Exception ex) { Log.Write($"input send failed: {ex.Message}"); return; }
        LastSendMs = System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds;
    }

    public void ReleaseAll()
    {
        GamepadButton[] held;
        lock (_lock) { held = [.. _held]; }
        foreach (var b in held) Set(b, false);
    }

    // ---- XInput gamepad ----------------------------------------------------

    public void StartGamepad()
    {
        if (_padCts != null) return;
        _padCts = new CancellationTokenSource();
        var ct = _padCts.Token;
        var thread = new Thread(() => PollLoop(ct)) { IsBackground = true, Name = "DevLink gamepad", Priority = ThreadPriority.AboveNormal };
        thread.Start();
    }

    public void StopGamepad() { _padCts?.Cancel(); _padCts = null; }

    static readonly (ushort mask, GamepadButton b)[] PadMap =
    [
        (0x0001, GamepadButton.DPadUp), (0x0002, GamepadButton.DPadDown), (0x0004, GamepadButton.DPadLeft), (0x0008, GamepadButton.DPadRight),
        (0x0010, GamepadButton.Menu), (0x0020, GamepadButton.View), (0x0040, GamepadButton.LeftThumbButton), (0x0080, GamepadButton.RightThumbButton),
        (0x0100, GamepadButton.LeftShoulder), (0x0200, GamepadButton.RightShoulder),
        (0x1000, GamepadButton.A), (0x2000, GamepadButton.B), (0x4000, GamepadButton.X), (0x8000, GamepadButton.Y),
    ];

    void PollLoop(CancellationToken ct)
    {
        var last = new HashSet<GamepadButton>();
        uint lastPacket = uint.MaxValue;
        while (!ct.IsCancellationRequested)
        {
            // ~250 Hz polling. XInput is cheap and packet numbers skip unchanged states.
            Thread.Sleep(4);
            if (!GamepadAllowed()) { if (last.Count > 0) { foreach (var b in last) Set(b, false); last.Clear(); } continue; }
            int pad = -1; XInputState st = default;
            for (int i = 0; i < 4; i++) if (XInputGetState(i, out st) == 0) { pad = i; break; }
            if (pad < 0) { Thread.Sleep(500); continue; } // nothing plugged in; check rarely
            if (st.dwPacketNumber == lastPacket) continue;
            lastPacket = st.dwPacketNumber;

            var now = new HashSet<GamepadButton>();
            foreach (var (mask, b) in PadMap) if ((st.Gamepad.wButtons & mask) != 0) now.Add(b);
            if (st.Gamepad.bLeftTrigger > 64) now.Add(GamepadButton.LeftTrigger);
            if (st.Gamepad.bRightTrigger > 64) now.Add(GamepadButton.RightTrigger);
            // Protocol has no analog axes; left stick drives the D-pad for menu navigation.
            const short dz = 16000;
            if (st.Gamepad.sThumbLY > dz) now.Add(GamepadButton.DPadUp);
            if (st.Gamepad.sThumbLY < -dz) now.Add(GamepadButton.DPadDown);
            if (st.Gamepad.sThumbLX < -dz) now.Add(GamepadButton.DPadLeft);
            if (st.Gamepad.sThumbLX > dz) now.Add(GamepadButton.DPadRight);

            foreach (var b in now) if (!last.Contains(b)) Set(b, true);
            foreach (var b in last) if (!now.Contains(b)) Set(b, false);
            last = now;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XInputGamepad { public ushort wButtons; public byte bLeftTrigger, bRightTrigger; public short sThumbLX, sThumbLY, sThumbRX, sThumbRY; }
    [StructLayout(LayoutKind.Sequential)]
    struct XInputState { public uint dwPacketNumber; public XInputGamepad Gamepad; }
    [DllImport("xinput1_4.dll")] static extern int XInputGetState(int index, out XInputState state);

    public async ValueTask DisposeAsync()
    {
        StopGamepad();
        ReleaseAll();
        await Task.Delay(50);
        await _input.DisposeAsync();
    }
}
