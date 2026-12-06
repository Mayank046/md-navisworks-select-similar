// MD Select Similar - group tagged supports into schedule + instance tables
// Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SelectSimilar.Core
{
    public static class ScheduleBuilder
    {
        public static readonly string[] ScheduleColumns = new[]
        {
            "SupportMark", "SupportType", "SupportFamily", "Count", "Size LxWxH",
            "Item Name", "Class", "Sample GUID", "Model Path"
        };

        public static readonly string[] InstanceColumns = new[]
        {
            "SupportMark", "SupportType", "SupportFamily", "Size LxWxH",
            "GUID", "Item Name", "Class", "Model Path"
        };

        /// <summary>
        /// Build schedule (grouped) + instances tables from a list of tagged items.
        /// Groups by fingerprint key + SupportType + SupportFamily.
        /// Assigns SupportMark serials per family when blank (F-001, F-002…).
        /// </summary>
        public static void Build(IList<SupportInstance> instances, out DataTable schedule, out DataTable detail)
        {
            schedule = new DataTable { SheetName = Names.ScheduleSheet };
            detail = new DataTable { SheetName = Names.InstancesSheet };
            foreach (string c in ScheduleColumns) schedule.EnsureColumn(c);
            foreach (string c in InstanceColumns) detail.EnsureColumn(c);
            if (instances == null || instances.Count == 0) return;

            // Auto-number blank marks per family
            var familyCounters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (SupportInstance inst in instances)
            {
                if (inst == null) continue;
                if (!string.IsNullOrWhiteSpace(inst.SupportMark)) continue;
                string fam = string.IsNullOrWhiteSpace(inst.SupportFamily) ? "SUP" : inst.SupportFamily.Trim();
                int n;
                if (!familyCounters.TryGetValue(fam, out n)) n = 0;
                n++;
                familyCounters[fam] = n;
                string prefix = SanitizeMarkPrefix(fam);
                inst.SupportMark = prefix + "-" + n.ToString("000", CultureInfo.InvariantCulture);
            }

            // Group
            var groups = new Dictionary<string, List<SupportInstance>>(StringComparer.Ordinal);
            foreach (SupportInstance inst in instances)
            {
                if (inst == null) continue;
                string key = (inst.FingerprintKey ?? "") + "||" +
                             (inst.SupportType ?? "") + "||" +
                             (inst.SupportFamily ?? "");
                List<SupportInstance> list;
                if (!groups.TryGetValue(key, out list))
                {
                    list = new List<SupportInstance>();
                    groups[key] = list;
                }
                list.Add(inst);
            }

            foreach (KeyValuePair<string, List<SupportInstance>> kv in groups.OrderBy(g => g.Value[0].SupportType, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(g => g.Value[0].SupportFamily, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(g => g.Value[0].SupportMark, StringComparer.OrdinalIgnoreCase))
            {
                SupportInstance sample = kv.Value[0];
                // Prefer first non-blank mark in group for schedule row
                string mark = sample.SupportMark;
                foreach (SupportInstance i in kv.Value)
                    if (!string.IsNullOrWhiteSpace(i.SupportMark)) { mark = i.SupportMark; break; }

                TableRow row = schedule.AddRow();
                row.Set("SupportMark", mark ?? "");
                row.Set("SupportType", sample.SupportType ?? "");
                row.Set("SupportFamily", sample.SupportFamily ?? "");
                row.Set("Count", kv.Value.Count.ToString(CultureInfo.InvariantCulture));
                row.Set("Size LxWxH", sample.SizeLxWxH ?? "");
                row.Set("Item Name", sample.ItemName ?? "");
                row.Set("Class", sample.ClassName ?? "");
                row.Set("Sample GUID", sample.Guid ?? "");
                row.Set("Model Path", sample.ModelPath ?? "");

                foreach (SupportInstance inst in kv.Value)
                {
                    TableRow d = detail.AddRow();
                    d.Set("SupportMark", string.IsNullOrWhiteSpace(inst.SupportMark) ? mark : inst.SupportMark);
                    d.Set("SupportType", inst.SupportType ?? "");
                    d.Set("SupportFamily", inst.SupportFamily ?? "");
                    d.Set("Size LxWxH", inst.SizeLxWxH ?? "");
                    d.Set("GUID", inst.Guid ?? "");
                    d.Set("Item Name", inst.ItemName ?? "");
                    d.Set("Class", inst.ClassName ?? "");
                    d.Set("Model Path", inst.ModelPath ?? "");
                }
            }
        }

        private static string SanitizeMarkPrefix(string fam)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in fam.ToUpperInvariant())
            {
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) sb.Append(c);
                if (sb.Length >= 8) break;
            }
            if (sb.Length == 0) sb.Append("SUP");
            return sb.ToString();
        }
    }
}
