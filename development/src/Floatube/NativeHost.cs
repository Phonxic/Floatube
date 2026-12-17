using System.Buffers.Binary;
using System.Diagnostics;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Text;

namespace Floatube;

internal static class NativeHost
{
    // Replaced by the build preparation script using the extension's public key.
    internal const string ExtensionId = "dklehebgcmjkpfckijndndmoahdokddc";

    internal static int Run(string origin)
    {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        object response;
        try
        {
            if (origin != $"chrome-extension://{ExtensionId}/")
                throw new InvalidDataException("不允許的擴充功能來源。");
            Span<byte> header = stackalloc byte[4];
            input.ReadExactly(header);
            int size = BinaryPrimitives.ReadInt32LittleEndian(header);
            if (size is < 2 or > 65536) throw new InvalidDataException("訊息長度無效。");
            byte[] body = new byte[size];
            input.ReadExactly(body);
            using var document = JsonDocument.Parse(body);
            var message = document.RootElement;
            string? action = message.GetProperty("action").GetString();
            if (action == "ping")
                response = new { ok = true, version = Application.ProductVersion, name = "Floatube" };
            else if (action == "open")
            {
                string url = message.GetProperty("url").GetString() ?? "";
                if (url.Length > 4096 || !Uri.TryCreate(url, UriKind.Absolute, out _) ||
                    !VideoLink.TryParse(url, out var video))
                    throw new InvalidDataException("只接受有效的 YouTube 影片網址。");
                bool play = message.TryGetProperty("play", out var playValue) && playValue.ValueKind == JsonValueKind.True;
                string canonical = $"https://www.youtube.com/watch?v={video!.Id}&t={video.Start}";
                bool reused = PlayerInstance.TryForward(video, play, out int pid);
                if (!reused) pid = StartDetached(canonical, play);
                response = new { ok = true, id = video.Id, start = video.Start, pid, reused };
            }
            else throw new InvalidDataException("不支援的操作。");
        }
        catch (Exception e) when (e is InvalidDataException or IOException or JsonException or InvalidOperationException or
                                  KeyNotFoundException or System.ComponentModel.Win32Exception or ArgumentException)
        {
            response = new { ok = false, error = e.Message };
        }
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(response);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
        output.Write(length);
        output.Write(bytes);
        output.Flush();
        return 0;
    }

    static int StartDetached(string url, bool play)
    {
        var startup = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>() };
        var command = new StringBuilder($"\"{Environment.ProcessPath}\" --url \"{url}\"" + (play ? " --play" : ""));
        // The player must survive Chrome closing this one-message host's job.
        if (!CreateProcess(Environment.ProcessPath!, command, 0, 0, false, 0x01000000,
                0, AppContext.BaseDirectory, ref startup, out var process))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        CloseHandle(process.thread);
        CloseHandle(process.process);
        return process.pid;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo
    {
        public int cb;
        public string? reserved, desktop, title;
        public int x, y, width, height, xCount, yCount, fill, flags;
        public short show, reservedSize;
        public nint reservedPointer, input, output, error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public nint process, thread; public int pid, tid; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateProcessW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool CreateProcess(string application, StringBuilder command, nint processAttributes,
        nint threadAttributes, bool inheritHandles, uint flags, nint environment, string directory,
        ref StartupInfo startup, out ProcessInfo process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
}
