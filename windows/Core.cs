using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VpsControlWidget;

internal static class Policy
{
    public const int BodyLimit = 131072;
    internal static bool Code(string s) => Regex.IsMatch(s, @"\Amp1_[A-Za-z0-9_-]{32}\z", RegexOptions.CultureInvariant);
    internal static bool Token(string s) => Regex.IsMatch(s, @"\Amv1_[A-Za-z0-9_-]{43}\z", RegexOptions.CultureInvariant);
    internal static bool Id(string s) => Regex.IsMatch(s, @"\A[A-Za-z0-9_-]{1,128}\z", RegexOptions.CultureInvariant);
    internal static string Origin(string text)
    {
        // Inspect raw authority/path BEFORE Uri can normalize dot segments or backslashes.
        if (text.Length > 256 || text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) || text.Contains('\\') ||
            !Regex.IsMatch(text, @"\Ahttps://(?:\[[0-9a-f:.]+\]|[^:/?#@%\[\]]+)(?::[0-9]{1,5})?/?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
            !Uri.TryCreate(text, UriKind.Absolute, out var u) || u.Scheme != "https" || u.UserInfo != "" ||
            u.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6) ||
            u.Port is < 1 or > 65535 || u.AbsolutePath != "/" || u.Query != "" || u.Fragment != "")
            throw new FormatException("origin");
        string host;
        if (u.HostNameType == UriHostNameType.IPv6) host = "[" + IPAddress.Parse(u.Host.Trim('[', ']')).ToString() + "]";
        else host = new IdnMapping().GetAscii(u.DnsSafeHost).ToLowerInvariant();
        return "https://" + host + (u.IsDefaultPort ? "" : ":" + u.Port.ToString(CultureInfo.InvariantCulture));
    }
    internal static long StaleAfter(int interval) => Math.Max(180000L, (interval + 125L) * 1000);
    internal static string State(string raw, long? observed, long generated, int interval, bool worker, long now)
    {
        if (raw == "disabled") return "disabled";
        if (observed is null || observed <= 0 || observed > generated) return "unknown";
        if (!worker || now < generated - 60000 || now - observed > StaleAfter(interval)) return "stale";
        return raw;
    }
    internal static string StateLabel(string state) => state switch
    {
        "online" => "Online", "offline" => "Offline", "stale" => "Dữ liệu cũ",
        "disabled" => "Đã tắt giám sát", _ => "Chưa rõ"
    };
    internal static string Metric(double? value) => value is null ? "— (chưa rõ)" : value.Value.ToString("0.#", CultureInfo.CurrentCulture) + "%";
    internal static Rectangle Bounds(Rectangle requested, Rectangle work)
    {
        int width = Math.Min(Math.Max(360, requested.Width), work.Width);
        int height = Math.Min(Math.Max(280, requested.Height), work.Height);
        return new Rectangle(Math.Clamp(requested.X, work.Left, work.Right - width),
            Math.Clamp(requested.Y, work.Top, work.Bottom - height), width, height);
    }
}

internal sealed record Credential(string Origin, string Token, long Expires);
internal sealed record Server(string Id, string Name, string State, long? ObservedAt, double? Cpu, double? Memory, double? Disk);
internal sealed record Snapshot(long GeneratedAt, int Interval, bool Worker, List<Server> Servers)
{
    internal static Snapshot Parse(byte[] bytes, long now)
    {
        if (bytes.Length > Policy.BodyLimit) throw new FormatException("size");
        using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 16 });
        var root = doc.RootElement;
        if (root.GetProperty("version").GetInt32() != 1) throw new FormatException("version");
        long generated = root.GetProperty("generatedAt").GetInt64();
        if (generated <= 0 || generated > now + 60000 || generated > 9007199254740991) throw new FormatException("time");
        var w = root.GetProperty("worker");
        int interval = w.GetProperty("intervalSeconds").GetInt32();
        if (interval is < 30 or > 3600) throw new FormatException("interval");
        bool enabled = w.GetProperty("enabled").GetBoolean(), online = w.GetProperty("online").GetBoolean();
        var rows = root.GetProperty("servers");
        if (rows.GetArrayLength() > 100) throw new FormatException("fleet");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var servers = new List<Server>();
        foreach (var r in rows.EnumerateArray())
        {
            string id = r.GetProperty("id").GetString() ?? "", name = r.GetProperty("name").GetString() ?? throw new FormatException();
            string state = r.GetProperty("state").GetString() ?? "";
            if (!Policy.Id(id) || !ids.Add(id) || name.Length > 256 || name.Any(char.IsControl) ||
                state is not ("online" or "offline" or "unknown" or "disabled" or "stale")) throw new FormatException("server");
            var obs = r.GetProperty("observedAt");
            long? observed = obs.ValueKind == JsonValueKind.Null ? null : obs.GetInt64();
            if (observed is not null && (observed <= 0 || observed > generated)) throw new FormatException("observation");
            servers.Add(new Server(id, name, state, observed, Percent(r, "cpuPercent"), Percent(r, "memoryPercent"), Percent(r, "diskPercent")));
        }
        return new Snapshot(generated, interval, enabled && online, servers);
    }
    private static double? Percent(JsonElement r, string key)
    {
        var v = r.GetProperty(key);
        if (v.ValueKind == JsonValueKind.Null) return null;
        double n = v.GetDouble();
        if (!double.IsFinite(n) || n < 0 || n > 100) throw new FormatException("metric");
        return n;
    }
    internal string State(Server s, long now) => Policy.State(s.State, s.ObservedAt, GeneratedAt, Interval, Worker, now);
}

// All callers run on the WinForms UI thread. A generation owns every awaited operation.
internal sealed class SessionState
{
    internal long Generation { get; private set; }
    internal Credential? Credential { get; private set; }
    internal Snapshot? Snapshot { get; private set; }
    internal void Clear() { Generation++; Credential = null; Snapshot = null; }
    internal bool Pair(long expected, Credential credential)
    {
        if (expected != Generation) return false;
        Generation++; Credential = credential; Snapshot = null; return true;
    }
    internal bool Accept(long expected, Snapshot snapshot)
    {
        if (expected != Generation || Credential is null) return false;
        Snapshot = snapshot; return true;
    }
}

internal sealed class ApiFailure(string kind) : Exception(kind)
{
    internal string Kind { get; } = kind;
}
internal sealed class MobileApi : IDisposable
{
    // No cookies, automatic redirect, credential negotiation or custom certificate callback.
    private readonly HttpClient client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.None,
        UseDefaultCredentials = false
    }) { Timeout = Timeout.InfiniteTimeSpan };
    internal async Task<byte[]> Call(string origin, string? token, string? code, CancellationToken cancel)
    {
        origin = Policy.Origin(origin);
        if (code is not null && !Policy.Code(code)) throw new FormatException("code");
        if (token is not null && !Policy.Token(token)) throw new FormatException("token");
        if ((token is null) == (code is null)) throw new FormatException("request");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        using var request = new HttpRequestMessage(code is null ? HttpMethod.Get : HttpMethod.Post,
            origin + (code is null ? "/api/mobile/v1/snapshot" : "/api/mobile/v1/pair"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.CacheControl = new CacheControlHeaderValue { NoStore = true };
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (code is not null) request.Content = new StringContent(JsonSerializer.Serialize(new { code }), Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new ApiFailure("auth");
        if (response.StatusCode == HttpStatusCode.TooManyRequests) throw new ApiFailure("rate");
        if ((int)response.StatusCode is >= 300 and < 400) throw new ApiFailure("redirect");
        if (response.StatusCode != HttpStatusCode.OK) throw new ApiFailure("server");
        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase) ||
            response.Content.Headers.ContentLength > Policy.BodyLimit) throw new ApiFailure("format");
        await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
        return await ReadBounded(stream, deadline.Token);
    }
    internal static async Task<byte[]> ReadBounded(Stream stream, CancellationToken cancel)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[4096];
        int count;
        while ((count = await stream.ReadAsync(chunk.AsMemory(), cancel)) != 0)
        {
            if (buffer.Length + count > Policy.BodyLimit) throw new ApiFailure("format");
            buffer.Write(chunk, 0, count);
        }
        return buffer.ToArray();
    }
    internal static Credential ParsePair(string origin, byte[] bytes, long now)
    {
        if (bytes.Length > Policy.BodyLimit) throw new FormatException();
        using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 8 });
        var r = doc.RootElement;
        string token = r.GetProperty("token").GetString() ?? "";
        string id = r.GetProperty("deviceId").GetString() ?? "";
        if (!Policy.Token(token) || !Policy.Id(id) ||
            !DateTimeOffset.TryParse(r.GetProperty("expiresAt").GetString(), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var expiry) || expiry.ToUnixTimeMilliseconds() <= now) throw new FormatException("pair");
        return new Credential(Policy.Origin(origin), token, expiry.ToUnixTimeMilliseconds());
    }
    public void Dispose() => client.Dispose();
}

internal static class Dpapi
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public int Size; public IntPtr Data; }
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref Blob input, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
    internal static byte[] Transform(byte[] bytes, bool protect)
    {
        if (bytes.Length is < 1 or > 16384) throw new CryptographicException("credential size");
        var input = new Blob { Size = bytes.Length, Data = Marshal.AllocHGlobal(bytes.Length) };
        Blob output = default;
        try
        {
            Marshal.Copy(bytes, 0, input.Data, bytes.Length);
            // CRYPTPROTECT_UI_FORBIDDEN only; NOT LOCAL_MACHINE: binds to CurrentUser.
            bool ok = protect ? CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output)
                : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output);
            if (!ok) throw new CryptographicException("DPAPI failed");
            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, result.Length);
            return result;
        }
        finally
        {
            for (int i = 0; i < input.Size; i++) Marshal.WriteByte(input.Data, i, 0);
            Marshal.FreeHGlobal(input.Data);
            if (output.Data != IntPtr.Zero)
            {
                for (int i = 0; i < output.Size; i++) Marshal.WriteByte(output.Data, i, 0);
                LocalFree(output.Data);
            }
        }
    }
}

internal static class PrivateFiles
{
    internal static SecurityIdentifier User
    {
        get { using var identity = WindowsIdentity.GetCurrent(); return identity.User ?? throw new IOException("user"); }
    }
    internal static void NoLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("reparse point");
    }
    internal static void Directory(string path)
    {
        var info = new DirectoryInfo(path);
        var acl = new DirectorySecurity();
        acl.SetOwner(User);
        acl.SetAccessRuleProtection(true, false);
        acl.AddAccessRule(new FileSystemAccessRule(User, FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        if (info.Exists)
        {
            NoLink(path);
            if (!Equals(info.GetAccessControl().GetOwner(typeof(SecurityIdentifier)), User)) throw new IOException("owner");
            info.SetAccessControl(acl);
        }
        else info.Create(acl); // Native atomic directory creation with private DACL.
    }
    internal static FileStream CreateNew(string path)
    {
        var acl = new FileSecurity();
        acl.SetOwner(User); acl.SetAccessRuleProtection(true, false);
        acl.AddAccessRule(new FileSystemAccessRule(User, FileSystemRights.FullControl, AccessControlType.Allow));
        return new FileInfo(path).Create(FileMode.CreateNew, FileSystemRights.FullControl, FileShare.None, 4096, FileOptions.None, acl);
    }
    internal static byte[] Read(string path, int limit)
    {
        NoLink(path);
        var info = new FileInfo(path);
        if (!Equals(info.GetAccessControl().GetOwner(typeof(SecurityIdentifier)), User) || info.Length > limit) throw new IOException("file");
        return File.ReadAllBytes(path);
    }
    internal static void Write(string path, byte[] bytes)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var file = CreateNew(temp)) { file.Write(bytes); file.Flush(true); }
            if (File.Exists(path)) NoLink(path);
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
internal sealed class Store
{
    internal readonly string DirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VpsControlWidget");
    private string SecretPath => Path.Combine(DirectoryPath, "credential.dpapi");
    private string ConfigPath => Path.Combine(DirectoryPath, "settings.json");
    internal Store() { PrivateFiles.Directory(DirectoryPath); }
    internal Credential? LoadCredential()
    {
        if (!File.Exists(SecretPath)) return null;
        byte[]? plain = null;
        try
        {
            plain = Dpapi.Transform(PrivateFiles.Read(SecretPath, 16384), false);
            var c = JsonSerializer.Deserialize<Credential>(plain) ?? throw new FormatException();
            if (Policy.Origin(c.Origin) != c.Origin || !Policy.Token(c.Token) || c.Expires <= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) throw new FormatException();
            return c;
        }
        finally { if (plain is not null) CryptographicOperations.ZeroMemory(plain); }
    }
    internal void SaveCredential(Credential credential)
    {
        byte[] plain = JsonSerializer.SerializeToUtf8Bytes(credential);
        try { PrivateFiles.Write(SecretPath, Dpapi.Transform(plain, true)); }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }
    internal void ClearCredential() { if (File.Exists(SecretPath)) { PrivateFiles.NoLink(SecretPath); File.Delete(SecretPath); } }
    internal Settings LoadSettings()
    {
        try { return JsonSerializer.Deserialize<Settings>(PrivateFiles.Read(ConfigPath, 16384)) ?? new Settings(); }
        catch { return new Settings(); }
    }
    internal void SaveSettings(Settings settings) => PrivateFiles.Write(ConfigPath, JsonSerializer.SerializeToUtf8Bytes(settings));
}
internal sealed class Settings
{
    public Settings() { } // System.Text.Json uses a public constructor, even for an internal type.
    private bool? legacyDark;
    private string? themeMode;
    // An omitted mode migrates old Dark intent; a genuinely new config follows Windows.
    public bool Dark { get => legacyDark ?? true; set => legacyDark = value; }
    public string ThemeMode { get => themeMode ?? (legacyDark is bool dark ? dark ? "dark" : "light" : "system"); set => themeMode = value; }
    public int Palette { get; set; }
    public int Blend { get; set; } = 0;
    public int RefreshSeconds { get; set; } = 60;
    public bool Topmost { get; set; }
    public string[] Selected { get; set; } = [];
    public bool SelectAll { get; set; } = true;
    public int X { get; set; } = 80;
    public int Y { get; set; } = 80;
    public int Width { get; set; } = 440;
    public int Height { get; set; } = 480;
    internal void Normalize()
    {
        if (ThemeMode is not ("system" or "light" or "dark")) ThemeMode = "system";
        Palette = Math.Clamp(Palette, 0, 7); Blend = Math.Clamp(Blend, 0, 40);
        if (RefreshSeconds is not (15 or 30 or 60 or 180 or 300)) RefreshSeconds = 60;
        Selected = (Selected ?? []).Where(s => s is not null && Policy.Id(s)).Distinct().Take(100).ToArray();
        Width = Math.Clamp(Width, 360, 2000); Height = Math.Clamp(Height, 280, 2000);
    }
}
