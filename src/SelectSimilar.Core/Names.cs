// MD Select Similar - shared names and sanitizers
// Author: MD (Mayank Dholariya)
using System;
using System.Globalization;
using System.Text;

namespace SelectSimilar.Core
{
    public static class Names
    {
        public const string Product = "MD Select Similar";
        public const string Author = "MD (Mayank Dholariya)";
        public const string Version = "1.0.3";
        public const string LogFolder = "MDSelectSimilar";
        public const string LogFile = "mdselectsimilar.log";
        public const string MdCategory = "MD";
        public const string SelectionSetFolder = "MD Select Similar";
        public const string PropSupportType = "SupportType";
        public const string PropSupportFamily = "SupportFamily";
        public const string PropSupportMark = "SupportMark";
        public const string TypePrimary = "Primary";
        public const string TypeSecondary = "Secondary";
        public const string ScheduleSheet = "Support Schedule";
        public const string InstancesSheet = "Instances";

        public static string SanitizeSetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "(blank)";
            var sb = new StringBuilder(name.Length);
            foreach (char c in name.Trim())
            {
                if (c < 32) continue;
                if (c == '/' || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
                    sb.Append('-');
                else
                    sb.Append(c);
            }
            string s = sb.ToString().Trim();
            if (s.Length == 0) s = "(blank)";
            if (s.Length > 64) s = s.Substring(0, 64).Trim();
            return s;
        }

        public static string SanitizePropertyDisplay(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Field";
            var sb = new StringBuilder(name.Length);
            foreach (char c in name.Trim())
            {
                if (c < 32) continue;
                sb.Append(c);
            }
            string s = sb.ToString().Trim();
            if (s.Length == 0) return "Field";
            if (s.Length > 128) s = s.Substring(0, 128);
            return s;
        }

        public static string ToInternalPropertyName(string display)
        {
            string d = SanitizePropertyDisplay(display);
            var sb = new StringBuilder(d.Length + 4);
            sb.Append("md_");
            foreach (char c in d)
            {
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                    sb.Append(c);
                else if (c == '_' || c == '-' || c == ' ')
                    sb.Append('_');
            }
            string s = sb.ToString();
            if (s == "md_") s = "md_field";
            if (s.Length > 64) s = s.Substring(0, 64);
            return s.ToLowerInvariant();
        }

        public static string FormatGuid(Guid g)
        {
            return g.ToString("D", CultureInfo.InvariantCulture);
        }

        public static string DefaultSetName(DateTime when)
        {
            return "Similar_" + when.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture);
        }

        public static string DefaultScheduleFileName(DateTime when)
        {
            return "Support_Schedule_" + when.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".xlsx";
        }
    }
}
