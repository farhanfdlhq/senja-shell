using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Senja
{
    /// Update dari rilis GitHub, hanya saat pengguna menekan tombol di Pengaturan (tidak ada pemeriksaan di latar belakang).
    /// File baru dipakai hanya bila SHA-256-nya sama dengan yang dicatat GitHub, versinya sesuai tag, dan self-test-nya lulus.
    static class Updater
    {
        const string Api = "https://api.github.com/repos/farhanfdlhq/senja-shell/releases/latest";
        const string ExeUrl = "https://github.com/farhanfdlhq/senja-shell/releases/download/{0}/SenjaShell.exe";
        public const string ReleasesUrl = "https://github.com/farhanfdlhq/senja-shell/releases/latest";
        const int MaxBytes = 10 * 1024 * 1024;

        public class Release { public string Tag; public Version Version; public string Sha256; }

        /// Rilis terbaru bila lebih baru dari versi ini, selain itu null.
        public static Release Check()
        {
            var r = Parse(System.Text.Encoding.UTF8.GetString(Get(Api, 1024 * 1024)));
            return r.Version > new Version(Shell.Version) ? r : null;
        }

        public static Release Parse(string json)
        {
            // tag dibatasi ke vX.Y.Z karena ikut membentuk URL unduhan
            var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"(v(\\d{1,4}\\.\\d{1,4}\\.\\d{1,4}))\"");
            var digest = Regex.Match(json, "\"name\"\\s*:\\s*\"SenjaShell\\.exe\"(?:(?!\"name\")[\\s\\S])*?\"digest\"\\s*:\\s*\"sha256:([0-9a-f]{64})\"");
            if (!tag.Success || !digest.Success) throw new Exception(L.S("data rilis di GitHub tidak lengkap", "the GitHub release data is incomplete"));
            return new Release { Tag = tag.Groups[1].Value, Version = new Version(tag.Groups[2].Value), Sha256 = digest.Groups[1].Value };
        }

        /// Unduh, periksa, lalu tukar SenjaShell.exe. Exe yang sedang berjalan boleh diganti nama, jadi yang lama disimpan sebagai .old.
        public static void Install(Release r, Action<string> status)
        {
            string exe = Shell.ExePath, old = exe + ".old";
            string fresh = Path.Combine(Path.GetDirectoryName(exe), Path.GetFileNameWithoutExtension(exe) + ".new.exe"); // berakhiran .exe agar self-test-nya lulus
            status(L.S("Mengunduh ", "Downloading ") + r.Tag + "...");
            byte[] data = Get(string.Format(ExeUrl, r.Tag), MaxBytes);
            status(L.S("Memeriksa file...", "Checking the file..."));
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
            if (hash != r.Sha256) throw new Exception(L.S("file unduhan tidak sama dengan file rilis (SHA-256 berbeda)", "the download does not match the release file (SHA-256 differs)"));
            File.WriteAllBytes(fresh, data);
            try
            {
                if (AssemblyName.GetAssemblyName(fresh).Version.ToString(3) != r.Version.ToString(3))
                    throw new Exception(L.S("nomor versi file tidak sesuai rilis", "the file version does not match the release"));
                var p = Process.Start(new ProcessStartInfo(fresh, "--self-test") { UseShellExecute = false });
                if (!p.WaitForExit(30000) || p.ExitCode != 0) throw new Exception(L.S("self-test versi baru gagal", "the new version failed its self-test"));
                if (File.Exists(old)) File.Delete(old);
                File.Move(exe, old);
                try { File.Move(fresh, exe); }
                catch { File.Move(old, exe); throw; }
            }
            finally { try { if (File.Exists(fresh)) File.Delete(fresh); } catch { } }
            Shell.Log("Update ke " + r.Tag);
        }

        /// Shell yang berjalan me-restart saat settings.txt berubah, lalu memulai exe baru dari path yang sama.
        public static void RestartShell()
        {
            int me = Process.GetCurrentProcess().Id;
            if (Process.GetProcessesByName("SenjaShell").Any(p => p.Id != me)) File.WriteAllText(Config.SettingsFile, Config.Serialize());
            else Process.Start(Shell.ExePath);
        }

        static byte[] Get(string url, int max)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "SenjaShell/" + Shell.Version; // GitHub API menolak permintaan tanpa User-Agent
            req.Timeout = req.ReadWriteTimeout = 30000;
            using (var res = (HttpWebResponse)req.GetResponse())
            using (var s = res.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                if (!res.ResponseUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)) throw new Exception("HTTPS");
                var buf = new byte[81920];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, n);
                    if (ms.Length > max) throw new Exception(L.S("file terlalu besar", "file too large"));
                }
                return ms.ToArray();
            }
        }
    }
}
