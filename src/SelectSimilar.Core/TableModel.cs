// MD Select Similar - in-memory table for Excel schedule
// Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;

namespace SelectSimilar.Core
{
    public sealed class TableRow
    {
        public readonly Dictionary<string, string> Cells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string Get(string col)
        {
            if (col == null) return "";
            string v;
            return Cells.TryGetValue(col, out v) && v != null ? v : "";
        }
        public void Set(string col, string value)
        {
            if (string.IsNullOrEmpty(col)) return;
            Cells[col] = value ?? "";
        }
    }

    public sealed class DataTable
    {
        public string SheetName = "Sheet1";
        public readonly List<string> Columns = new List<string>();
        public readonly List<TableRow> Rows = new List<TableRow>();

        public void EnsureColumn(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            foreach (string c in Columns)
                if (string.Equals(c, name, StringComparison.OrdinalIgnoreCase)) return;
            Columns.Add(name);
        }

        public TableRow AddRow()
        {
            var r = new TableRow();
            Rows.Add(r);
            return r;
        }
    }

    /// <summary>One tagged support instance (in-session + schedule row source).</summary>
    public sealed class SupportInstance
    {
        public string SupportMark = "";
        public string SupportType = "";
        public string SupportFamily = "";
        public string SizeLxWxH = "";
        public string Guid = "";
        public string ItemName = "";
        public string ClassName = "";
        public string ModelPath = "";
        public string FingerprintKey = "";
        public GeometryFingerprint Fingerprint;
    }
}
