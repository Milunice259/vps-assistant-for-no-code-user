using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VpsControlWidget;

internal static class SelfTest
{
    // No Store construction, network, registry writes or access to production credential/config paths.
    internal static int Run(string[] args)
    {
        string? resultPath = null;
        FileStream? resultFile = null;
        var passed = new List<string>();
        string? failed = null;
        try
        {
            if (args.Length != 3 || args[0] != "--self-test" || args[1] != "--result" || !Path.IsPathFullyQualified(args[2]))
                throw new InvalidOperationException("arguments");
            resultPath = Path.GetFullPath(args[2]);
            string production = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VpsControlWidget"));
            if (resultPath.StartsWith(production + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                resultPath.Equals(production, StringComparison.OrdinalIgnoreCase)) throw new IOException("result must be outside app data");
            var parent = new DirectoryInfo(Path.GetDirectoryName(resultPath)!);
            if (!parent.Exists) throw new IOException("result directory missing");
            for (DirectoryInfo? p = parent; p is not null; p = p.Parent) PrivateFiles.NoLink(p.FullName);
            if (!Equals(parent.GetAccessControl().GetOwner(typeof(System.Security.Principal.SecurityIdentifier)), PrivateFiles.User))
                throw new IOException("result directory must be owned by current user");
            // CreateNew and explicit current-user-only ACL: never overwrite anyone's result.
            resultFile = PrivateFiles.CreateNew(resultPath);
            void Check(string name, Action action)
            {
                failed = name;
                try { action(); } catch { failed = name; throw; }
                passed.Add(name); failed = null;
            }
            Check("origin-valid-IDN-IPv6", () =>
            {
                Assert(Policy.Origin("https://EXAMPLE.com/") == "https://example.com");
                Assert(Policy.Origin("https://täst.example") == "https://xn--tst-qla.example");
                Assert(Policy.Origin("https://[2001:db8::1]:8443/") == "https://[2001:db8::1]:8443");
                Assert(Policy.Origin("https://example.com:443") == "https://example.com");
            });
            Check("origin-reject-normalization-and-credentials", () =>
            {
                foreach (string invalid in new[] { "http://example.com", "https://a/b", "https://a/..", "https://a/%2e%2e/", "https://a//", "https://u@a", "https://u:p@a", "https://a?", "https://a#", "https://a?x=1", "https://a/#x", " https://a", "https://a ", "https://a\\b", "https://a:0", "https://a:65536", "https://a:", "https://[::1]:", "https://[fe80::1%25x]", "https://a\n", "https:///a", "https://" })
                    Reject(() => Policy.Origin(invalid));
            });
            Check("pair-code-token-exact", () =>
            {
                Assert(Policy.Code("mp1_" + new string('a', 32)));
                Assert(Policy.Token("mv1_" + new string('b', 43)));
                Assert(!Policy.Code("mp1_" + new string('a', 32) + "\n"));
                Assert(!Policy.Code("mp1_" + new string('a', 31)));
                Assert(!Policy.Token("mv1_" + new string('b', 43) + " "));
            });
            const long now = 1800000000000;
            byte[] Fixture(string state = "online", object? cpu = null, long? observed = now, int version = 1, int interval = 60, bool worker = true) =>
                JsonSerializer.SerializeToUtf8Bytes(new
                {
                    version, generatedAt = now, worker = new { enabled = worker, online = worker, intervalSeconds = interval },
                    servers = new[] { new { id = "local", name = "Máy thử", state, observedAt = observed, cpuPercent = cpu, memoryPercent = (double?)50, diskPercent = (double?)0,
                        stoppedContainers = (int?)null, failedServices = (int?)null, expiringCertificates = (int?)null, backupStale = (bool?)null } }
                });
            Snapshot snapshot = Snapshot.Parse(Fixture(cpu: 12.5), now);
            Check("snapshot-real-parser-null-zero-and-version", () =>
            {
                Assert(snapshot.Servers.Count == 1 && snapshot.Servers[0].Cpu == 12.5 && snapshot.Servers[0].Disk == 0);
                Assert(Snapshot.Parse(Fixture(), now).Servers[0].Cpu is null);
                Assert(Policy.Metric(null).Contains("chưa rõ"));
                Reject(() => Snapshot.Parse(Fixture(version: 2), now));
                Reject(() => Snapshot.Parse(Fixture(cpu: "12"), now));
                Reject(() => Snapshot.Parse(Fixture(cpu: -1), now));
                Reject(() => Snapshot.Parse(Fixture(cpu: 101), now));
                Reject(() => Snapshot.Parse(Fixture(interval: 29), now));
                Reject(() => Snapshot.Parse(Fixture(state: "cached"), now));
                Reject(() => Snapshot.Parse(Fixture(observed: now + 1), now));
                Reject(() => Snapshot.Parse(Encoding.UTF8.GetBytes("{}"), now));
                Reject(() => Snapshot.Parse(new byte[Policy.BodyLimit + 1], now));
                using var doc = JsonDocument.Parse(Fixture());
                var r = doc.RootElement;
                var duplicate = JsonSerializer.SerializeToUtf8Bytes(new { version = 1, generatedAt = now, worker = r.GetProperty("worker"), servers = new[] { r.GetProperty("servers")[0], r.GetProperty("servers")[0] } });
                Reject(() => Snapshot.Parse(duplicate, now));
                var tooMany = JsonSerializer.SerializeToUtf8Bytes(new { version = 1, generatedAt = now, worker = r.GetProperty("worker"), servers = Enumerable.Repeat(r.GetProperty("servers")[0], 101) });
                Reject(() => Snapshot.Parse(tooMany, now));
            });
            Check("freshness-exact-threshold-and-state", () =>
            {
                Assert(Policy.StaleAfter(60) == 185000 && Policy.StaleAfter(30) == 180000);
                Assert(snapshot.State(snapshot.Servers[0], now + 185000) == "online");
                Assert(snapshot.State(snapshot.Servers[0], now + 185001) == "stale");
                Assert(DisplayRow.Create(snapshot, snapshot.Servers[0], now).Cpu == 12.5);
                var staleRow = DisplayRow.Create(snapshot, snapshot.Servers[0], now + 185001);
                Assert(staleRow.Cpu is null && staleRow.Memory is null && staleRow.Disk is null);
                Assert(staleRow.ToString().Contains("Dữ liệu cũ") && staleRow.ToString().Contains("chưa rõ"));
                var offline = Snapshot.Parse(Fixture(state: "offline", cpu: 99), now);
                Assert(DisplayRow.Create(offline, offline.Servers[0], now).Cpu is null);
                Assert(Policy.State("offline", now, now, 60, true, now) == "offline");
                Assert(Policy.State("unknown", null, now, 60, true, now) == "unknown");
                Assert(Policy.State("disabled", null, now, 60, false, now) == "disabled");
                Assert(Policy.State("online", now, now, 60, false, now) == "stale");
                Assert(Policy.State("online", now, now, 60, true, now - 60001) == "stale");
                Assert(Policy.State("stale", now, now, 60, true, now) == "stale");
            });
            Check("pair-response-real-parser", () =>
            {
                var fixture = JsonSerializer.SerializeToUtf8Bytes(new { deviceId = "synthetic_device", token = "mv1_" + new string('q', 43), expiresAt = DateTimeOffset.FromUnixTimeMilliseconds(now + 60000).ToString("O") });
                var c = MobileApi.ParsePair("https://example.com/", fixture, now);
                Assert(c.Origin == "https://example.com" && c.Expires == now + 60000);
                Reject(() => MobileApi.ParsePair("https://example.com", fixture, now + 60001));
                Reject(() => MobileApi.ParsePair("https://example.com", Encoding.UTF8.GetBytes("{}"), now));
            });
            Check("disconnect-auth-clear-generation-fence", () =>
            {
                var state = new SessionState();
                long oldPair = state.Generation; state.Clear();
                var c = new Credential("https://example.com", "mv1_" + new string('s', 43), now + 60000);
                Assert(!state.Pair(oldPair, c));
                Assert(state.Pair(state.Generation, c));
                long oldRead = state.Generation;
                Assert(state.Accept(oldRead, snapshot));
                state.Clear(); // Same transition used by disconnect and 401/403.
                Assert(state.Credential is null && state.Snapshot is null);
                Assert(!state.Accept(oldRead, snapshot));
                Assert(state.Pair(state.Generation, c));
                Assert(!state.Accept(oldRead, snapshot));
                Assert(state.Snapshot is null);
            });
            Check("bounded-stream-without-content-length", () =>
            {
                using var atLimit = new MemoryStream(new byte[Policy.BodyLimit]);
                Assert(MobileApi.ReadBounded(atLimit, CancellationToken.None).GetAwaiter().GetResult().Length == Policy.BodyLimit);
                using var overLimit = new MemoryStream(new byte[Policy.BodyLimit + 1]);
                Reject(() => MobileApi.ReadBounded(overLimit, CancellationToken.None).GetAwaiter().GetResult());
                using var canceled = new CancellationTokenSource(); canceled.Cancel();
                using var stream = new MemoryStream(new byte[16]);
                Reject(() => MobileApi.ReadBounded(stream, canceled.Token).GetAwaiter().GetResult());
            });
            Check("geometry-and-settings-bounds", () =>
            {
                var work = new Rectangle(-1920, 0, 1920, 1080);
                var bounded = Policy.Bounds(new Rectangle(int.MaxValue, -5000, int.MaxValue, 10), work);
                Assert(work.Contains(bounded) && bounded.Height >= 280);
                var s = new Settings { Blend = 99, Palette = -1, Width = -1, Height = int.MaxValue, Selected = ["local", "local", "../bad"] };
                s.Normalize(); Assert(s.Blend == 40 && s.Palette == 0 && s.Width == 360 && s.Height == 2000 && s.Selected.SequenceEqual(new[] { "local" }));
            });
            Check("credential-settings-serialization-no-plaintext-token", () =>
            {
                var credential = new Credential("https://example.com", "mv1_" + new string('w', 43), now + 60000);
                byte[] plain = JsonSerializer.SerializeToUtf8Bytes(credential);
                try
                {
                    Assert(JsonSerializer.Deserialize<Credential>(plain) == credential);
                    var settings = JsonSerializer.Deserialize<Settings>(JsonSerializer.SerializeToUtf8Bytes(new Settings { Selected = ["local"] }));
                    Assert(settings is not null && settings.Selected.SequenceEqual(new[] { "local" }));
                    string config = JsonSerializer.Serialize(settings);
                    Assert(!config.Contains(credential.Token) && !config.Contains("Token", StringComparison.OrdinalIgnoreCase));
                }
                finally { CryptographicOperations.ZeroMemory(plain); }
            });
            Check("refresh-normalization-backward-compatible", () =>
            {
                Assert(new Settings().RefreshSeconds == 60);
                foreach (int interval in new[] { 15, 30, 60, 180, 300 })
                {
                    var settings = new Settings { RefreshSeconds = interval }; settings.Normalize();
                    Assert(settings.RefreshSeconds == interval);
                    Assert(JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!.RefreshSeconds == interval);
                }
                foreach (int invalid in new[] { 0, -1, 1, 10, 59, 301, int.MaxValue })
                { var settings = new Settings { RefreshSeconds = invalid }; settings.Normalize(); Assert(settings.RefreshSeconds == 60); }
                Assert(JsonSerializer.Deserialize<Settings>("{\"Dark\":false}")!.RefreshSeconds == 60);
            });
            Check("theme-migration-and-eight-palettes", () =>
            {
                Assert(new Settings().ThemeMode == "system");
                Assert(JsonSerializer.Deserialize<Settings>("{\"Dark\":true}")!.ThemeMode == "dark");
                Assert(JsonSerializer.Deserialize<Settings>("{\"Dark\":false}")!.ThemeMode == "light");
                var invalid = new Settings { ThemeMode = "invalid", Palette = 99 }; invalid.Normalize();
                Assert(invalid.ThemeMode == "system" && invalid.Palette == 7);
                foreach (string mode in new[] { "system", "light", "dark" })
                foreach (int palette in Enumerable.Range(0, 8))
                {
                    var saved = JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(new Settings { ThemeMode = mode, Palette = palette }))!;
                    Assert(saved.ThemeMode == mode && saved.Palette == palette);
                    var theme = Theme.Resolve(mode, palette); Assert(theme.Foreground != theme.Background);
                }
                Assert(Theme.PaletteNames.Length == 8);
            });
            Check("native-settings-dialog-cancel", () =>
            {
                using var dialog = new SettingsDialog(new Settings(), []);
                Assert(!dialog.ShowInTaskbar);
                dialog.Shown += (_, _) => dialog.BeginInvoke(() =>
                {
                    IEnumerable<Control> Descendants(Control c) => c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(Descendants(x)));
                    var cancel = Descendants(dialog).OfType<Button>().Single(b => b.Text == "Hủy");
                    cancel.PerformClick();
                });
                Assert(dialog.ShowDialog() == DialogResult.Cancel && !dialog.Visible);
            });
            Check("DPAPI-CurrentUser-native-roundtrip-and-failure", () =>
            {
                byte[] original = Encoding.UTF8.GetBytes("synthetic self-test only " + Guid.NewGuid().ToString("N"));
                byte[] encrypted = Dpapi.Transform(original, true);
                byte[] decrypted = Dpapi.Transform(encrypted, false);
                try
                {
                    Assert(original.SequenceEqual(decrypted) && !original.SequenceEqual(encrypted));
                    Reject(() => Dpapi.Transform([1, 2, 3, 4], false));
                    encrypted[encrypted.Length / 2] ^= 0x80;
                    Reject(() => Dpapi.Transform(encrypted, false));
                }
                finally { CryptographicOperations.ZeroMemory(original); CryptographicOperations.ZeroMemory(decrypted); }
            });
            Check("result-file-current-user-only-ACL", () =>
            {
                var security = resultFile.GetAccessControl();
                Assert(security.AreAccessRulesProtected);
                Assert(Equals(security.GetOwner(typeof(System.Security.Principal.SecurityIdentifier)), PrivateFiles.User));
                foreach (System.Security.AccessControl.FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)))
                    Assert(rule.IdentityReference.Equals(PrivateFiles.User));
            });
            WriteResult(resultFile, true, passed, null); return 0;
        }
        catch
        {
            // Only static check names leave the test; never serialize exceptions or fixture credentials.
            if (resultFile is not null) WriteResult(resultFile, false, passed, failed ?? "test-setup");
            return 1;
        }
        finally { resultFile?.Dispose(); }
    }
    private static void WriteResult(FileStream stream, bool success, List<string> passed, string? failed)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new { success, passed, failed });
        stream.SetLength(0); stream.Position = 0; stream.Write(bytes); stream.Flush(true);
    }
    private static void Assert(bool condition) { if (!condition) throw new InvalidOperationException("assert"); }
    private static void Reject(Action action)
    {
        bool rejected = false;
        try { action(); } catch { rejected = true; }
        Assert(rejected);
    }
}
