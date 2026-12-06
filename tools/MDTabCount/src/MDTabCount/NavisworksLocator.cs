// Finds installed Navisworks Manage / Simulate 2017-2022 (registry + Program Files).
// Freedom is skipped. Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
#if NETFRAMEWORK || NET6_0_OR_GREATER
using Microsoft.Win32;
#endif

namespace MDTabCount
{
    public sealed class NavisworksInstall
    {
        public int Year;
        public string Product; // Manage | Simulate
        public string Path;
    }

    public static class NavisworksLocator
    {
        static readonly Regex FolderName = new Regex(
            @"^Navisworks (Manage|Simulate) (\d{4})$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static List<NavisworksInstall> Find(Options opt)
        {
            var found = new List<NavisworksInstall>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(string dir, string hint)
            {
                if (string.IsNullOrWhiteSpace(dir)) return;
                dir = dir.Trim().Trim('"');
                try { dir = System.IO.Path.GetFullPath(dir); } catch { }
                if (string.IsNullOrEmpty(dir) || !seen.Add(dir)) return;
                if (ContainsFreedom(dir + " " + hint)) return;
                if (!File.Exists(System.IO.Path.Combine(dir, "Roamer.exe"))) return;

                string product;
                int year;
                if (!TryParseYear(dir, hint, out product, out year)) return;
                if (year < Options.MinYear || year > Options.MaxYear) return;
                found.Add(new NavisworksInstall { Year = year, Product = product, Path = dir });
            }

            if (opt != null)
            {
                foreach (var d in opt.InstallDirs) Add(d, d);
                IEnumerable<string> roots = opt.ProgramFiles.Count > 0
                    ? opt.ProgramFiles
                    : DefaultProgramFiles();
                foreach (var root in roots)
                {
                    string autodesk = System.IO.Path.Combine(root, "Autodesk");
                    if (!Directory.Exists(autodesk)) continue;
                    foreach (var dir in EnumerateDirs(autodesk))
                        Add(dir, System.IO.Path.GetFileName(dir));
                }
            }

            if (opt == null || !opt.NoRegistry)
                ScanRegistry(Add);

            found.Sort((a, b) =>
            {
                int c = a.Year.CompareTo(b.Year);
                if (c != 0) return c;
                c = string.Compare(a.Product, b.Product, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
                return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
            });
            return found;
        }

        static IEnumerable<string> DefaultProgramFiles()
        {
            var list = new List<string>();
            string pf = Environment.GetEnvironmentVariable("ProgramW6432");
            if (string.IsNullOrEmpty(pf)) pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrEmpty(pf)) list.Add(pf);
            string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            if (!string.IsNullOrEmpty(pf86) && !list.Contains(pf86)) list.Add(pf86);
            return list;
        }

        public static bool TryParseYear(string dir, string hint, out string product, out int year)
        {
            product = "Manage";
            year = 0;
            string text = (hint ?? "") + " " + (dir ?? "");
            var m = FolderName.Match(System.IO.Path.GetFileName(dir ?? "") ?? "");
            if (m.Success)
            {
                product = Capitalize(m.Groups[1].Value);
                return int.TryParse(m.Groups[2].Value, out year);
            }
            var any = Regex.Match(text, @"Navisworks\s+(Manage|Simulate)\s+(\d{4})", RegexOptions.IgnoreCase);
            if (any.Success)
            {
                product = Capitalize(any.Groups[1].Value);
                return int.TryParse(any.Groups[2].Value, out year);
            }
            if (Contains(text, "simulate")) product = "Simulate";
            var y = Regex.Match(text, @"(20[1-2][0-9])");
            return y.Success && int.TryParse(y.Groups[1].Value, out year);
        }

        public static int SeriesNumber(int year)
        {
            // 2017 = Nw14, 2018 = Nw15, ... 2027 = Nw24  (year - 2003)
            return year - 2003;
        }

        static void ScanRegistry(Action<string, string> add)
        {
            try
            {
#if NETFRAMEWORK || NET6_0_OR_GREATER
                ScanUninstall(RegistryHive.LocalMachine, RegistryView.Registry64, add);
                ScanUninstall(RegistryHive.LocalMachine, RegistryView.Registry32, add);
                ScanAutodeskKeys(RegistryHive.LocalMachine, RegistryView.Registry64, add);
                ScanAutodeskKeys(RegistryHive.LocalMachine, RegistryView.Registry32, add);
#endif
            }
            catch
            {
                // Linux tests, or a locked registry key — Program Files / --install-dir still apply.
            }
        }

#if NETFRAMEWORK || NET6_0_OR_GREATER
        static void ScanUninstall(RegistryHive hive, RegistryView view, Action<string, string> add)
        {
            const string uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
            using (var key = baseKey.OpenSubKey(uninstall))
            {
                if (key == null) return;
                foreach (var name in key.GetSubKeyNames())
                {
                    try
                    {
                        using (var sub = key.OpenSubKey(name))
                        {
                            if (sub == null) continue;
                            string display = sub.GetValue("DisplayName") as string ?? "";
                            if (!Contains(display, "navisworks manage") && !Contains(display, "navisworks simulate"))
                                continue;
                            string loc = sub.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(loc)) add(loc, display);
                        }
                    }
                    catch { }
                }
            }
        }

        static void ScanAutodeskKeys(RegistryHive hive, RegistryView view, Action<string, string> add)
        {
            using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
            using (var auto = baseKey.OpenSubKey(@"SOFTWARE\Autodesk"))
            {
                if (auto == null) return;
                foreach (var name in auto.GetSubKeyNames())
                {
                    if (!Contains(name, "navisworks")) continue;
                    if (!Contains(name, "manage") && !Contains(name, "simulate")) continue;
                    TryWalkInstall(auto, name, add);
                }
            }
        }

        static void TryWalkInstall(RegistryKey auto, string name, Action<string, string> add)
        {
            try
            {
                using (var product = auto.OpenSubKey(name))
                {
                    if (product == null) return;
                    AddLocation(product, name, add);
                    foreach (var subName in product.GetSubKeyNames())
                    {
                        try
                        {
                            using (var sub = product.OpenSubKey(subName))
                                if (sub != null) AddLocation(sub, name + " " + subName, add);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        static void AddLocation(RegistryKey key, string hint, Action<string, string> add)
        {
            foreach (var valueName in new[] { "InstallLocation", "Location", "INSTALLDIR", "Path" })
            {
                object v = null;
                try { v = key.GetValue(valueName); } catch { }
                string s = v as string;
                if (!string.IsNullOrEmpty(s)) add(s, hint);
            }
        }
#endif

        static IEnumerable<string> EnumerateDirs(string root)
        {
            string[] dirs;
            try { dirs = Directory.GetDirectories(root); }
            catch { yield break; }
            foreach (var d in dirs) yield return d;
        }

        static bool ContainsFreedom(string text) { return Contains(text, "freedom"); }
        static bool Contains(string text, string token)
        {
            return (text ?? "").IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string Capitalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
        }
    }
}
