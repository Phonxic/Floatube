using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace Floatube;

internal static class PlayerInstance
{
    internal const int CopyDataMessage = 0x004A;
    internal const int MessageTag = 0x46544231;
    static readonly string User = WindowsIdentity.GetCurrent().User!.Value;
    internal static readonly string MutexName = @"Local\Floatube.Player." + User;
    static readonly string Property = "Floatube.Player.v1." + User;

    internal static void Publish(nint window) => SetProp(window, Property, 1);
    internal static void Unpublish(nint window) => RemoveProp(window, Property);

    internal static bool TryForward(VideoLink? video, bool play, out int pid)
    {
        nint target = 0;
        EnumWindows((window, _) =>
        {
            if (GetProp(window, Property) == 0) return true;
            target = window;
            return false;
        }, 0);
        pid = 0;
        if (target == 0) return false;
        GetWindowThreadProcessId(target, out uint owner);
        AllowSetForegroundWindow(owner);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            url = video is null ? null : $"https://www.youtube.com/watch?v={video.Id}&t={video.Start}",
            play
        });
        nint buffer = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, buffer, bytes.Length);
            var message = new CopyData { tag = MessageTag, size = bytes.Length, data = buffer };
            if (SendMessageTimeout(target, CopyDataMessage, 0, ref message, 0x0002, 3000, out var accepted) == 0 || accepted != 1)
                throw new IOException("執行中的 Floatube 沒有回應，請關閉後重新開啟再試一次。");
            pid = (int)owner;
            return true;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    internal static bool TryRead(nint pointer, out VideoLink? video, out bool play)
    {
        video = null; play = false;
        if (pointer == 0) return false;
        var message = Marshal.PtrToStructure<CopyData>(pointer);
        if (message.tag != MessageTag || message.size is < 2 or > 4096 || message.data == 0) return false;
        byte[] bytes = new byte[message.size];
        Marshal.Copy(message.data, bytes, 0, bytes.Length);
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            var url = root.GetProperty("url");
            play = root.TryGetProperty("play", out var value) && value.ValueKind == JsonValueKind.True;
            if (url.ValueKind == JsonValueKind.Null) return true;
            return url.ValueKind == JsonValueKind.String && VideoLink.TryParse(url.GetString()!, out video);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        { return false; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct CopyData { public nint tag; public int size; public nint data; }
    delegate bool EnumWindow(nint window, nint parameter);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindow callback, nint parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(nint window, string name, nint value);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint GetProp(nint window, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint RemoveProp(nint window, string name);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint SendMessageTimeout(nint window, int message, nint sender, ref CopyData data, uint flags, uint timeout, out nint result);
}
