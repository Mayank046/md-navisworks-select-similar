// Lists plugin DLLs Navisworks would load for a given year (MD plugin rules 2.6.1 step 1).
// Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace MDTabCount
{
    public static class PluginEnumerator
    {
        public static List<string> Enumerate(NavisworksInstall install, Options opt)
        {
            var files = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string path)
            {
                if (string.IsNullOrEmpty(path)) return;
                try { path = Path.GetFullPath(path); } catch { return; }
                if (!File.Exists(path)) return;
                if (!path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) return;
                if (AutodeskExclusions.IsRuntimeLibrary(path)) return;
                if (seen.Add(path)) files.Add(path);
            }

            string appData = FirstNonEmpty(opt != null ? opt.AppData : null,
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
            string programData = FirstNonEmpty(opt != null ? opt.ProgramData : null,
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));

            ScanApplicationPlugins(Path.Combine(appData ?? "", "Autodesk", "ApplicationPlugins"), install.Year, Add);
            ScanApplicationPlugins(Path.Combine(programData ?? "", "Autodesk", "ApplicationPlugins"), install.Year, Add);

            if (!string.IsNullOrEmpty(install.Path))
                ScanInstallPlugins(Path.Combine(install.Path, "Plugins"), Add);

            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }

        public static void ScanApplicationPlugins(string root, int year, Action<string> add)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
            string[] bundles;
            try { bundles = Directory.GetDirectories(root, "*.bundle"); }
            catch { return; }

            foreach (var bundle in bundles)
            {
                string xml = Path.Combine(bundle, "PackageContents.xml");
                if (File.Exists(xml))
                {
                    List<string> modules;
                    if (TryModulesForYear(xml, bundle, year, out modules))
                    {
                        foreach (var m in modules) add(m);
                        continue;
                    }
                    // PackageContents exists but this year is not targeted — skip the bundle.
                    if (modules != null) continue;
                }
                FallbackBundleDlls(bundle, year, add);
            }
        }

        /// <summary>
        /// Returns true if PackageContents.xml was parsed. modules is empty when the bundle does not target this year.
        /// Returns false if the XML could not be read (caller should fall back).
        /// </summary>
        public static bool TryModulesForYear(string xmlPath, string bundleRoot, int year, out List<string> modules)
        {
            modules = new List<string>();
            try
            {
                var doc = new XmlDocument();
                doc.Load(xmlPath);
                var components = doc.SelectNodes("//*[local-name()='Components']");
                if (components == null) return true;
                bool anyMatch = false;
                foreach (XmlNode comp in components)
                {
                    if (!ComponentTargetsYear(comp, year)) continue;
                    anyMatch = true;
                    var entries = comp.SelectNodes(".//*[local-name()='ComponentEntry']");
                    if (entries == null) continue;
                    foreach (XmlNode entry in entries)
                    {
                        var attr = entry.Attributes != null ? entry.Attributes["ModuleName"] : null;
                        if (attr == null || string.IsNullOrWhiteSpace(attr.Value)) continue;
                        string rel = attr.Value.Replace('/', Path.DirectorySeparatorChar).Trim();
                        if (rel.StartsWith(".\\") || rel.StartsWith("./")) rel = rel.Substring(2);
                        modules.Add(Path.GetFullPath(Path.Combine(bundleRoot, rel)));
                    }
                }
                if (!anyMatch) return true; // parsed, not for this year
                return true;
            }
            catch
            {
                modules = null;
                return false;
            }
        }

        public static bool ComponentTargetsYear(XmlNode component, int year)
        {
            if (component == null) return false;
            var reqs = component.SelectNodes(".//*[local-name()='RuntimeRequirements']");
            if (reqs == null || reqs.Count == 0) return true;
            int want = NavisworksLocator.SeriesNumber(year);
            foreach (XmlNode req in reqs)
            {
                int min = ParseSeries(GetAttr(req, "SeriesMin"), year, 0);
                int max = ParseSeries(GetAttr(req, "SeriesMax"), year, 9999);
                if (want >= min && want <= max) return true;
            }
            return false;
        }

        public static int ParseSeries(string raw, int fallbackYear, int defaultValue)
        {
            if (string.IsNullOrWhiteSpace(raw)) return defaultValue;
            raw = raw.Trim();
            int n;
            if (raw.StartsWith("Nw", StringComparison.OrdinalIgnoreCase) && int.TryParse(raw.Substring(2), out n))
                return n;
            if (int.TryParse(raw, out n))
            {
                if (n >= 2014 && n <= 2040) return NavisworksLocator.SeriesNumber(n);
                return n;
            }
            return defaultValue;
        }

        static void FallbackBundleDlls(string bundle, int year, Action<string> add)
        {
            string contents = Path.Combine(bundle, "Contents");
            if (!Directory.Exists(contents)) return;
            string yearDir = Path.Combine(contents, year.ToString());
            if (Directory.Exists(yearDir))
            {
                AddDlls(yearDir, add, recursive: false);
                return;
            }
            // Only pick DLLs sitting directly under Contents, not other year folders.
            AddDlls(contents, add, recursive: false);
        }

        static void ScanInstallPlugins(string plugins, Action<string> add)
        {
            if (!Directory.Exists(plugins)) return;
            AddDlls(plugins, add, recursive: true);
        }

        static void AddDlls(string dir, Action<string> add, bool recursive)
        {
            SearchOption opt = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            string[] files;
            try { files = Directory.GetFiles(dir, "*.dll", opt); }
            catch { return; }
            foreach (var f in files) add(f);
        }

        static string GetAttr(XmlNode node, string name)
        {
            if (node == null || node.Attributes == null) return null;
            var a = node.Attributes[name];
            return a != null ? a.Value : null;
        }

        static string FirstNonEmpty(string a, string b)
        {
            return !string.IsNullOrEmpty(a) ? a : b;
        }
    }
}
