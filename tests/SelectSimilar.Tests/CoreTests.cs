// MD Select Similar - unit tests (no Navisworks)
// Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using SelectSimilar.Core;
using Xunit;

namespace SelectSimilar.Tests
{
    public class CoreTests
    {
        [Fact]
        public void Fingerprint_Sorts_Extents_Descending()
        {
            var fp = new GeometryFingerprint(1, 5, 3);
            Assert.Equal(5, fp.L);
            Assert.Equal(3, fp.W);
            Assert.Equal(1, fp.H);
        }

        [Fact]
        public void Fingerprint_Matches_Rotated_Identical()
        {
            var a = new GeometryFingerprint(2, 0.5, 0.5);
            var b = new GeometryFingerprint(0.5, 2, 0.5); // rotated
            Assert.True(a.Matches(b, 0.02));
        }

        [Fact]
        public void Fingerprint_Rejects_Different_Size()
        {
            var a = new GeometryFingerprint(2, 0.5, 0.5);
            var b = new GeometryFingerprint(3, 0.5, 0.5); // 50% longer
            Assert.False(a.Matches(b, 0.02));
            Assert.True(a.Matches(b, 0.60)); // loose
        }

        [Fact]
        public void Fingerprint_Tolerance_Boundary()
        {
            var a = new GeometryFingerprint(100, 10, 10);
            var b = new GeometryFingerprint(102, 10, 10); // 2%
            Assert.True(a.Matches(b, 0.02));
            Assert.False(a.Matches(b, 0.01));
        }

        [Fact]
        public void FromMinMax_Works()
        {
            var fp = GeometryFingerprint.FromMinMax(0, 0, 0, 4, 2, 1);
            Assert.Equal(4, fp.L);
            Assert.Equal(2, fp.W);
            Assert.Equal(1, fp.H);
            Assert.Equal("4 x 2 x 1", fp.SizeText());
        }

        [Fact]
        public void ScheduleBuilder_Groups_And_AutoMarks()
        {
            var list = new List<SupportInstance>
            {
                new SupportInstance { SupportType = "Primary", SupportFamily = "Shoe", FingerprintKey = "1|2|3", SizeLxWxH = "1 x 0.5 x 0.5", ItemName = "A", Guid = "g1" },
                new SupportInstance { SupportType = "Primary", SupportFamily = "Shoe", FingerprintKey = "1|2|3", SizeLxWxH = "1 x 0.5 x 0.5", ItemName = "B", Guid = "g2" },
                new SupportInstance { SupportType = "Secondary", SupportFamily = "Guide", FingerprintKey = "9|9|9", SizeLxWxH = "2 x 2 x 2", ItemName = "C", Guid = "g3" },
            };
            DataTable schedule, detail;
            ScheduleBuilder.Build(list, out schedule, out detail);
            Assert.Equal(2, schedule.Rows.Count);
            Assert.Equal(3, detail.Rows.Count);
            Assert.Equal("2", schedule.Rows[0].Get("Count")); // Shoe group first by type Primary
            Assert.False(string.IsNullOrWhiteSpace(list[0].SupportMark));
            Assert.StartsWith("SHOE-", list[0].SupportMark);
        }

        [Fact]
        public void Xlsx_Writes_Two_Sheets()
        {
            var list = new List<SupportInstance>
            {
                new SupportInstance { SupportType = "Primary", SupportFamily = "Clamp", FingerprintKey = "a", SizeLxWxH = "1 x 1 x 1", ItemName = "X", Guid = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee" }
            };
            DataTable schedule, detail;
            ScheduleBuilder.Build(list, out schedule, out detail);
            string path = Path.Combine(Path.GetTempPath(), "md-ss-test-" + Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                XlsxWriter.Save(path, schedule, detail, Names.Author);
                Assert.True(File.Exists(path));
                using (var zip = ZipFile.OpenRead(path))
                {
                    Assert.NotNull(zip.GetEntry("xl/worksheets/sheet1.xml"));
                    Assert.NotNull(zip.GetEntry("xl/worksheets/sheet2.xml"));
                    Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
                }
            }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }

        [Fact]
        public void SanitizeSetName_Cleans()
        {
            Assert.Equal("P-100 - A", Names.SanitizeSetName("P-100 / A"));
            Assert.Equal("(blank)", Names.SanitizeSetName("  "));
        }

        [Fact]
        public void DefaultNames_Format()
        {
            var when = new DateTime(2026, 10, 29, 14, 5, 0);
            Assert.Equal("Similar_20261029_1405", Names.DefaultSetName(when));
            Assert.Equal("Support_Schedule_20261029.xlsx", Names.DefaultScheduleFileName(when));
        }

        [Fact]
        public void PropertyBagCache_walks_once_then_reuses_for_type_family_and_mark()
        {
            var cache = new PropertyBagCache();
            int loads = 0;
            Func<int, IReadOnlyList<PropEntry>> loader = _ =>
            {
                loads++;
                return new[]
                {
                    new PropEntry("MD", "SupportType", "Primary"),
                    new PropEntry("MD", "SupportFamily", "Shoe"),
                    new PropEntry("MD", "SupportMark", "SHOE-01"),
                    new PropEntry("Item", "Name", "Support 1")
                };
            };
            IReadOnlyList<PropEntry> bag = cache.GetOrAdd(1, loader);
            Assert.Equal("Primary", PropertyBagCache.Read(cache.GetOrAdd(1, loader), "MD", "SupportType"));
            Assert.Equal("Shoe", PropertyBagCache.Read(cache.GetOrAdd(1, loader), "MD", "SupportFamily"));
            Assert.Equal("SHOE-01", PropertyBagCache.Read(cache.GetOrAdd(1, loader), "MD", "SupportMark"));
            Assert.Equal(1, loads);
            Assert.Equal(1, cache.Misses);
            Assert.Equal(3, cache.Hits);
            Assert.Same(bag, cache.GetOrAdd(1, loader));
        }

        [Fact]
        public void SubtreeCache_walks_a_root_once()
        {
            var cache = new SubtreeCache<string>();
            int walks = 0;
            Func<string, IReadOnlyList<string>> walk = root =>
            {
                walks++;
                return new[] { root, root + "/a", root + "/b" };
            };
            IReadOnlyList<string> first = cache.GetOrAdd("model", walk);
            IReadOnlyList<string> second = cache.GetOrAdd("model", walk);
            Assert.Equal(1, walks);
            Assert.Equal(1, cache.Misses);
            Assert.Equal(1, cache.Hits);
            Assert.Same(first, second);
            Assert.Equal(3, first.Count);
            cache.GetOrAdd("other", walk);
            Assert.Equal(2, walks);
            Assert.Equal(2, cache.Misses);
        }
    }
}
