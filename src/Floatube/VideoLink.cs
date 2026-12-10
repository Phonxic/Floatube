using System.Text.RegularExpressions;
namespace Floatube;

internal record VideoLink(string Id, int Start)
{
    public static bool TryParse(string input, out VideoLink? video)
    {
        video = null;
        input = input.Trim();
        if (Regex.IsMatch(input, @"^[A-Za-z0-9_-]{11}$"))
        {
            video = new(input, 0);
            return true;
        }
        if (!Uri.TryCreate(input, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("https" or "http") || !uri.IsDefaultPort) return false;
        string host = uri.IdnHost.ToLowerInvariant();
        if (host is not ("youtube.com" or "www.youtube.com" or "m.youtube.com" or
            "music.youtube.com" or "youtu.be" or "www.youtu.be" or "www.youtube-nocookie.com")) return false;
        var query = new Dictionary<string, string>();
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            query[Uri.UnescapeDataString(parts[0])] = parts.Length == 2 ? Uri.UnescapeDataString(parts[1]) : "";
        }
        var path = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? id = host.EndsWith("youtu.be") ? path.FirstOrDefault() :
            path.Length == 1 && path[0] == "watch" ? query.GetValueOrDefault("v") :
            path.Length == 2 && path[0] is "embed" or "shorts" or "live" ? path[1] : null;
        if (id is null || !Regex.IsMatch(id, @"^[A-Za-z0-9_-]{11}$")) return false;
        string time = query.GetValueOrDefault("t") ?? query.GetValueOrDefault("start") ??
            (uri.Fragment.StartsWith("#t=") ? uri.Fragment[3..] : "0");
        int start = 0;
        if (int.TryParse(time, out int seconds)) start = Math.Clamp(seconds, 0, 86400 * 7);
        else if (Regex.IsMatch(time, @"^(?=\d)(?:\d+h)?(?:\d+m)?(?:\d+s)?$"))
        {
            long total = 0;
            foreach (Match match in Regex.Matches(time, @"(\d+)([hms])"))
                if (long.TryParse(match.Groups[1].Value, out long n))
                    total += Math.Min(n, 86400 * 7) * (match.Groups[2].Value == "h" ? 3600 : match.Groups[2].Value == "m" ? 60 : 1);
            start = (int)Math.Clamp(total, 0, 86400 * 7);
        }
        video = new(id, start);
        return true;
    }
}
