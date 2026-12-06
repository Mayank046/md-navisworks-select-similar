// Autodesk's own add-ins that already have a ribbon item and do not count toward the 10-limit
// (MD plugin rules 2.6.1 / 3.1.1): Clash, TimeLiner, Quantification/Takeoff, App Manager, BIM 360.
// Author: MD (Mayank Dholariya)
using System;
using System.IO;
using System.Text.RegularExpressions;

namespace MDTabCount
{
    public static class AutodeskExclusions
    {
        // Filenames of Autodesk runtime / API DLLs that are not add-ins.
        static readonly Regex RuntimeDll = new Regex(
            @"^(Autodesk\.Navisworks\.(Api|Automation|ComApi|Controls|Interop(\.|$)|Resolver)|AdWindows|navisworks\.gui\.|navisworks\.roamer)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Regex OwnAddIn = new Regex(
            @"(^|\.)(Clash|TimeLiner|Timeliner|Takeoff|Quantification|AppManager|AppMgr|Bim360|BIM360|BIM360Glue)(\.|$)|" +
            @"^lcclash|" +
            @"App\s*Manager|" +
            @"BIM\s*360|" +
            @"Clash\s*Detective|" +
            @"Time\s*Liner",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsRuntimeLibrary(string pathOrName)
        {
            string name = SafeName(pathOrName);
            return !string.IsNullOrEmpty(name) && RuntimeDll.IsMatch(name);
        }

        /// <summary>True if this DLL is one of the Autodesk add-ins that do not take part in the 10-limit.</summary>
        public static bool IsExcludedAutodeskAddIn(string pathOrName)
        {
            string name = SafeName(pathOrName);
            if (string.IsNullOrEmpty(name)) return false;
            if (IsRuntimeLibrary(name)) return true;
            // Only treat well-known Autodesk product add-ins as excluded, not every DLL with "Autodesk" in the name.
            if (!LooksAutodesk(name) && !OwnAddIn.IsMatch(name)) return false;
            return OwnAddIn.IsMatch(name);
        }

        public static string ExclusionLabel(string pathOrName)
        {
            string name = SafeName(pathOrName);
            if (string.IsNullOrEmpty(name)) return "Autodesk";
            string n = name.ToLowerInvariant();
            if (n.Contains("clash")) return "Clash";
            if (n.Contains("timeline") || n.Contains("time liner")) return "TimeLiner";
            if (n.Contains("takeoff") || n.Contains("quantification")) return "Takeoff";
            if (n.Contains("appmanager") || n.Contains("appmgr") || n.Contains("app manager")) return "App Manager";
            if (n.Contains("bim360") || n.Contains("bim 360") || n.Contains("glue")) return "BIM 360";
            return name;
        }

        static bool LooksAutodesk(string name)
        {
            return name.StartsWith("Autodesk", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("AdApp", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("lcclash", StringComparison.OrdinalIgnoreCase);
        }

        static string SafeName(string pathOrName)
        {
            if (string.IsNullOrEmpty(pathOrName)) return "";
            try { return Path.GetFileNameWithoutExtension(pathOrName); }
            catch { return pathOrName; }
        }
    }
}
