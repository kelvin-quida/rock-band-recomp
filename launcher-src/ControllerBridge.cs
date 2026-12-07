using System.Runtime.InteropServices;
using System.Text;

namespace RockBandLauncher;

internal sealed record ControllerDeviceInfo(
    string Id,
    string Name,
    int Buttons,
    int Axes,
    int Hats);

internal sealed class ControllerBridge : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct BR_Device
    {
        public fixed byte id[128];
        public fixed byte name[256];
        public int buttons;
        public int axes;
        public int hats;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct BR_State
    {
        public ulong buttons;
        public fixed int axes[16];
        public fixed byte hats[4];
        public int axis_count;
        public int hat_count;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private unsafe delegate int BrListDelegate(BR_Device* devices, int capacity);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private unsafe delegate int BrReadDelegate([MarshalAs(UnmanagedType.LPUTF8Str)] string id, BR_State* state);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private unsafe delegate int BrLabelDelegate(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string id,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string token,
        byte* outBuf,
        int capacity);

    private IntPtr _dllHandle;
    private BrListDelegate? _brList;
    private BrReadDelegate? _brRead;
    private BrLabelDelegate? _brLabel;

    public bool IsAvailable => _brList is not null && _brRead is not null;

    public ControllerBridge(string gameDir)
    {
        TryLoad(gameDir);
    }

    private void TryLoad(string gameDir)
    {
        string[] candidates =
        [
            Path.Combine(gameDir, "rb1-input.dll"),
            Path.Combine(AppContext.BaseDirectory, "rb1-input.dll"),
            Path.Combine(AppContext.BaseDirectory, "build-nxr", "rb1-input.dll"),
            Path.Combine(Directory.GetCurrentDirectory(), "build-nxr", "rb1-input.dll"),
            Path.Combine(Directory.GetCurrentDirectory(), "build", "rb1-input.dll"),
        ];

        foreach (var path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(path)) continue;
            if (!NativeLibrary.TryLoad(path, out var handle)) continue;

            if (NativeLibrary.TryGetExport(handle, "BR_List", out var listPtr) &&
                NativeLibrary.TryGetExport(handle, "BR_Read", out var readPtr))
            {
                _dllHandle = handle;
                _brList = Marshal.GetDelegateForFunctionPointer<BrListDelegate>(listPtr);
                _brRead = Marshal.GetDelegateForFunctionPointer<BrReadDelegate>(readPtr);
                if (NativeLibrary.TryGetExport(handle, "BR_Label", out var labelPtr))
                    _brLabel = Marshal.GetDelegateForFunctionPointer<BrLabelDelegate>(labelPtr);
                return;
            }

            NativeLibrary.Free(handle);
        }
    }

    public unsafe List<ControllerDeviceInfo> ListDevices()
    {
        var result = new List<ControllerDeviceInfo>();
        if (_brList is null) return result;

        const int capacity = 16;
        var buffer = stackalloc BR_Device[capacity];
        int count = _brList(buffer, capacity);
        if (count <= 0) return result;

        int n = Math.Min(count, capacity);
        for (int i = 0; i < n; i++)
        {
            string id = ReadUtf8Fixed(buffer[i].id, 128);
            string name = ReadUtf8Fixed(buffer[i].name, 256);
            if (!string.IsNullOrWhiteSpace(id))
            {
                result.Add(new ControllerDeviceInfo(
                    id,
                    string.IsNullOrWhiteSpace(name) ? "Controller" : name,
                    buffer[i].buttons,
                    buffer[i].axes,
                    buffer[i].hats));
            }
        }

        return result;
    }

    public unsafe bool TryReadState(string deviceId, out BR_State state)
    {
        state = default;
        if (_brRead is null || string.IsNullOrWhiteSpace(deviceId))
            return false;

        fixed (BR_State* ptr = &state)
        {
            return _brRead(deviceId, ptr) != 0;
        }
    }

    public static unsafe string? DetectChangedToken(
        in BR_State baseline,
        in BR_State current,
        bool allowAxis,
        bool bidirectionalStick = false)
    {
        // 1. Check buttons (highest priority)
        ulong newlyPressed = current.buttons & ~baseline.buttons;
        if (newlyPressed != 0)
        {
            for (int b = 0; b < 64; b++)
            {
                if (((newlyPressed >> b) & 1UL) != 0)
                    return $"button:{b}";
            }
        }

        // 2. Check hats (D-pad / strum)
        int hats = Math.Min(current.hat_count, 4);
        for (int h = 0; h < hats; h++)
        {
            byte prev = baseline.hats[h];
            byte curr = current.hats[h];
            byte diff = (byte)(curr & ~prev);
            if (diff != 0)
            {
                // Pick cardinal direction bit if present
                foreach (byte mask in new byte[] { 1, 2, 4, 8 })
                {
                    if ((diff & mask) != 0)
                        return $"hat:{h}:{mask}";
                }
            }
        }

        // 3. Check axes (triggers / whammy)
        if (allowAxis)
        {
            int axes = Math.Min(current.axis_count, 16);
            int bestAxis = -1;
            int bestDelta = 0;
            int bestRest = 0;
            int bestFull = 0;

            for (int a = 0; a < axes; a++)
            {
                int rest = baseline.axes[a];
                int curr = current.axes[a];
                int delta = Math.Abs(curr - rest);
                if (delta > 15000 && delta > bestDelta)
                {
                    bestDelta = delta;
                    bestAxis = a;
                    bestRest = rest;
                    bestFull = curr > rest ? 32767 : -32768;
                }
            }

            if (bestAxis >= 0)
            {
                if (bidirectionalStick && Math.Abs(bestRest) < 8000)
                    return $"axis:{bestAxis}:0:-32768|axis:{bestAxis}:0:32767";
                return $"axis:{bestAxis}:{bestRest}:{bestFull}";
            }
        }

        return null;
    }

    public unsafe string FormatTokenForDevice(string deviceId, string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return "Unassigned";

        if (_brLabel is not null && !string.IsNullOrWhiteSpace(deviceId))
        {
            byte* buf = stackalloc byte[64];
            if (_brLabel(deviceId, token, buf, 64) != 0)
            {
                string label = ReadUtf8Fixed(buf, 64);
                if (!string.IsNullOrWhiteSpace(label))
                    return label;
            }
        }

        return FormatTokenDisplay(token);
    }

    public static string FormatTokenDisplay(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return "Unassigned";

        var parts = token.Split(':');
        if (parts.Length == 2 && parts[0] == "button" && int.TryParse(parts[1], out int btn))
            return $"Button {btn + 1}";

        if (parts.Length == 3 && parts[0] == "hat" &&
            int.TryParse(parts[1], out int hat) &&
            int.TryParse(parts[2], out int mask))
        {
            string dir = mask switch
            {
                1 => "Up",
                2 => "Right",
                4 => "Down",
                8 => "Left",
                _ => $"Mask {mask}",
            };
            return $"D-Pad {dir}";
        }

        if (parts.Length == 4 && parts[0] == "axis" &&
            int.TryParse(parts[1], out int axis) &&
            int.TryParse(parts[2], out int rest) &&
            int.TryParse(parts[3], out int full))
        {
            string sign = full >= rest ? "+" : "-";
            return $"Axis {axis + 1} ({sign})";
        }

        return token;
    }

    private static unsafe string ReadUtf8Fixed(byte* ptr, int maxLen)
    {
        int len = 0;
        while (len < maxLen && ptr[len] != 0)
            len++;
        return len == 0 ? string.Empty : Encoding.UTF8.GetString(ptr, len);
    }

    public void Dispose()
    {
        if (_dllHandle != IntPtr.Zero)
        {
            NativeLibrary.Free(_dllHandle);
            _dllHandle = IntPtr.Zero;
        }
        _brList = null;
        _brRead = null;
        _brLabel = null;
    }
}
