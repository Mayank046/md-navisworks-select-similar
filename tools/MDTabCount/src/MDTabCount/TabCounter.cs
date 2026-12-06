// Counts add-ins per tab for each installed year (MD plugin rules 2.6.1).
// Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;
using System.IO;

namespace MDTabCount
{
    public sealed class TabCount
    {
        public int ToolAddIns;
        public int Import;
        public int Export;
        public int this[AddInLocationKind kind]
        {
            get
            {
                switch (kind)
                {
                    case AddInLocationKind.AddIn: return ToolAddIns;
                    case AddInLocationKind.Import: return Import;
                    case AddInLocationKind.Export: return Export;
                    default: return 0;
                }
            }
        }
        public void Add(AddInLocationKind kind)
        {
            switch (kind)
            {
                case AddInLocationKind.AddIn: ToolAddIns++; break;
                case AddInLocationKind.Import: Import++; break;
                case AddInLocationKind.Export: Export++; break;
            }
        }
        public bool Warns
        {
            get { return ToolAddIns >= Options.WarnAt || Import >= Options.WarnAt || Export >= Options.WarnAt; }
        }
        public IEnumerable<string> WarningTabs()
        {
            if (ToolAddIns >= Options.WarnAt) yield return TabNames.ToolAddIns;
            if (Import >= Options.WarnAt) yield return TabNames.Import;
            if (Export >= Options.WarnAt) yield return TabNames.Export;
        }
        public int CountOf(string tab)
        {
            if (tab == TabNames.ToolAddIns) return ToolAddIns;
            if (tab == TabNames.Import) return Import;
            if (tab == TabNames.Export) return Export;
            return 0;
        }
    }

    public sealed class YearReport
    {
        public NavisworksInstall Install;
        public TabCount Tabs = new TabCount();
        public readonly List<string> Excluded = new List<string>();
        public int Unreadable;
        public readonly List<string> Details = new List<string>();
    }

    public sealed class ScanReport
    {
        public string PluginName;
        public readonly List<YearReport> Years = new List<YearReport>();
        public bool HasWarning
        {
            get
            {
                foreach (var y in Years) if (y.Tabs.Warns) return true;
                return false;
            }
        }
    }

    public static class TabCounter
    {
        public static ScanReport Run(IList<NavisworksInstall> installs, Options opt)
        {
            var report = new ScanReport { PluginName = opt != null ? opt.PluginName : "This plugin" };
            if (installs == null) return report;
            foreach (var inst in installs)
            {
                var year = CountYear(inst, opt);
                report.Years.Add(year);
            }
            return report;
        }

        public static YearReport CountYear(NavisworksInstall inst, Options opt)
        {
            var year = new YearReport { Install = inst };
            var dlls = PluginEnumerator.Enumerate(inst, opt);
            // De-dupe add-ins that appear in both APPDATA and ProgramData (same assembly + type).
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var dll in dlls)
            {
                if (AutodeskExclusions.IsExcludedAutodeskAddIn(dll))
                {
                    string label = AutodeskExclusions.ExclusionLabel(dll);
                    if (!year.Excluded.Contains(label)) year.Excluded.Add(label);
                    year.Details.Add("excluded\t" + dll);
                    continue;
                }

                var scan = AddInAttributeReader.Read(dll);
                if (scan.ReadFailed)
                {
                    // If reading fails, count the plugin as 1 on Tool add-ins (safe side).
                    string key = "fail:" + Path.GetFileName(dll);
                    if (!seen.Add(key)) continue;
                    year.Unreadable++;
                    year.Tabs.Add(AddInLocationKind.AddIn);
                    year.Details.Add("unreadable\t" + dll + "\t" + scan.Error);
                    continue;
                }

                foreach (var rec in scan.AddIns)
                {
                    if (rec.Location == AddInLocationKind.Other) continue;
                    string key = Path.GetFileName(dll) + "|" + rec.TypeName + "|" + rec.Location;
                    if (!seen.Add(key)) continue;
                    year.Tabs.Add(rec.Location);
                    year.Details.Add(TabNames.Of(rec.Location) + "\t" + rec.TypeName + "\t" + dll);
                }
            }

            year.Excluded.Sort(StringComparer.OrdinalIgnoreCase);
            return year;
        }
    }
}
