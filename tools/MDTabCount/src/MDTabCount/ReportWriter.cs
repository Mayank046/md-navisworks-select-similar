// Human, JSON and install-log formatting, plus the R20 warning sentence.
// Author: MD (Mayank Dholariya)
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace MDTabCount
{
    public static class ReportWriter
    {
        public static void WriteHuman(ScanReport report, TextWriter w)
        {
            if (report == null || w == null) return;
            if (report.Years.Count == 0)
            {
                w.WriteLine("No Navisworks Manage or Simulate 2017-2022 was found.");
                return;
            }
            foreach (var y in report.Years)
            {
                w.WriteLine("Navisworks {0} {1} ({2})", y.Install.Product, y.Install.Year, y.Install.Path);
                w.WriteLine("  Tool add-ins: {0}", y.Tabs.ToolAddIns);
                w.WriteLine("  Import: {0}", y.Tabs.Import);
                w.WriteLine("  Export: {0}", y.Tabs.Export);
                if (y.Excluded.Count > 0)
                    w.WriteLine("  Excluded Autodesk: {0}", string.Join(", ", y.Excluded.ToArray()));
                if (y.Unreadable > 0)
                    w.WriteLine("  Unreadable DLLs counted as Tool add-ins: {0}", y.Unreadable);
                foreach (var tab in y.Tabs.WarningTabs())
                    w.WriteLine("  WARNING: {0}", WarningLine(y.Install, tab, y.Tabs.CountOf(tab), report.PluginName));
            }
        }

        public static string WarningLine(NavisworksInstall inst, string tab, int n, string pluginName)
        {
            string plugin = string.IsNullOrWhiteSpace(pluginName) ? "This plugin" : pluginName;
            return string.Format(CultureInfo.InvariantCulture,
                "Navisworks {0}: the {1} tab already has {2} add-ins. Navisworks {0} crashes when a tab has exactly 10. {3} installs on its own ribbon tab, so it will not add to this. Remove unused add-ins from that tab if you can.",
                inst.Year, tab, n, plugin);
        }

        public static string AllWarnings(ScanReport report)
        {
            if (report == null) return "";
            var sb = new StringBuilder();
            foreach (var y in report.Years)
                foreach (var tab in y.Tabs.WarningTabs())
                    sb.AppendLine(WarningLine(y.Install, tab, y.Tabs.CountOf(tab), report.PluginName));
            return sb.ToString().TrimEnd();
        }

        public static string ToLog(ScanReport report)
        {
            var sb = new StringBuilder();
            sb.AppendLine("MDTabCount 1.0.0  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Plugin: " + (report != null ? report.PluginName : ""));
            if (report == null || report.Years.Count == 0)
            {
                sb.AppendLine("No Navisworks 2017-2022 installs found.");
                return sb.ToString();
            }
            foreach (var y in report.Years)
            {
                sb.AppendLine();
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "Navisworks {0} {1}", y.Install.Product, y.Install.Year));
                sb.AppendLine("  Path: " + y.Install.Path);
                sb.AppendLine("  Tool add-ins: " + y.Tabs.ToolAddIns);
                sb.AppendLine("  Import: " + y.Tabs.Import);
                sb.AppendLine("  Export: " + y.Tabs.Export);
                sb.AppendLine("  Excluded Autodesk: " + (y.Excluded.Count == 0 ? "(none)" : string.Join(", ", y.Excluded.ToArray())));
                sb.AppendLine("  Unreadable: " + y.Unreadable);
                foreach (var line in y.Details) sb.AppendLine("  " + line);
                foreach (var tab in y.Tabs.WarningTabs())
                    sb.AppendLine("  WARNING: " + WarningLine(y.Install, tab, y.Tabs.CountOf(tab), report.PluginName));
            }
            sb.AppendLine();
            sb.AppendLine("JSON " + ToJson(report));
            return sb.ToString();
        }

        public static string ToJson(ScanReport report)
        {
            var sb = new StringBuilder();
            sb.Append('{');
            sb.Append("\"plugin\":").Append(J(report != null ? report.PluginName : ""));
            sb.Append(",\"warn\":").Append(report != null && report.HasWarning ? "true" : "false");
            sb.Append(",\"years\":[");
            if (report != null)
            {
                for (int i = 0; i < report.Years.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    var y = report.Years[i];
                    sb.Append('{');
                    sb.Append("\"product\":").Append(J(y.Install.Product));
                    sb.Append(",\"year\":").Append(y.Install.Year.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"path\":").Append(J(y.Install.Path));
                    sb.Append(",\"tabs\":{");
                    sb.Append("\"Tool add-ins\":").Append(y.Tabs.ToolAddIns.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"Import\":").Append(y.Tabs.Import.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"Export\":").Append(y.Tabs.Export.ToString(CultureInfo.InvariantCulture));
                    sb.Append('}');
                    sb.Append(",\"excluded\":[");
                    for (int e = 0; e < y.Excluded.Count; e++)
                    {
                        if (e > 0) sb.Append(',');
                        sb.Append(J(y.Excluded[e]));
                    }
                    sb.Append(']');
                    sb.Append(",\"unreadable\":").Append(y.Unreadable.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"warn\":").Append(y.Tabs.Warns ? "true" : "false");
                    sb.Append(",\"warnTabs\":[");
                    bool first = true;
                    foreach (var tab in y.Tabs.WarningTabs())
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        sb.Append(J(tab));
                    }
                    sb.Append("]}");
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        static string J(string s)
        {
            if (s == null) s = "";
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
