// MD Select Similar - Navisworks bridge: fingerprint match, MD tags, selection sets, schedule
// Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SelectSimilar.Core;
using Nw = Autodesk.Navisworks.Api;
using ComApi = Autodesk.Navisworks.Api.Interop.ComApi;
using ComBridge = Autodesk.Navisworks.Api.ComApi.ComApiBridge;

namespace MDSelectSimilar
{
    internal static class SelectSimilarBridge
    {
        /// <summary>In-session tagged supports (survives GUID write failures).</summary>
        internal static readonly List<SupportInstance> SessionTags = new List<SupportInstance>();

        [ThreadStatic] private static PropertyBagCache _propCache;
        [ThreadStatic] private static Dictionary<Nw.ModelItem, int> _propIndex;
        [ThreadStatic] private static int _propNext;
        [ThreadStatic] private static SubtreeCache<Nw.ModelItem> _subtreeCache;
        [ThreadStatic] private static int _runDepth;

        private static void BeginRun()
        {
            if (_runDepth == 0)
            {
                _propCache = new PropertyBagCache();
                _propIndex = new Dictionary<Nw.ModelItem, int>(new ItemRefComparer());
                _propNext = 1;
                _subtreeCache = new SubtreeCache<Nw.ModelItem>(new ItemRefComparer());
            }
            _runDepth++;
        }

        private static void EndRun()
        {
            if (_runDepth > 0) _runDepth--;
            if (_runDepth == 0)
            {
                _propCache = null;
                _propIndex = null;
                _subtreeCache = null;
                _propNext = 0;
            }
        }

        private sealed class ItemRefComparer : IEqualityComparer<Nw.ModelItem>
        {
            public bool Equals(Nw.ModelItem a, Nw.ModelItem b)
            {
                return ReferenceEquals(a, b) || (a != null && a.Equals(b));
            }
            public int GetHashCode(Nw.ModelItem a) { return a == null ? 0 : a.GetHashCode(); }
        }

        public sealed class MatchResult
        {
            public int SeedOk;
            public int Walked;
            public int GeometryItems;
            public int Matched;
            public GeometryFingerprint SeedFp;
            public string SeedName = "";
            public string Note = "";
            public bool HugeWarned;
            public bool Capped;
        }

        public static MatchResult SelectSimilar(Nw.Document doc, MatchOptions options,
            bool withinSelection, bool addToSelection, Func<double, bool> progress)
        {
            BeginRun();
            try
            {
            var result = new MatchResult();
            if (doc == null) { result.Note = "No active document."; return result; }
            if (options == null) options = new MatchOptions();

            Nw.ModelItem seed = FindSeed(doc);
            if (seed == null)
            {
                result.Note = "Select one item with geometry first.";
                return result;
            }
            result.SeedOk = 1;
            result.SeedName = SafeDisplay(seed);

            GeometryFingerprint seedFp = FingerprintOf(seed);
            if (seedFp == null || (seedFp.L < 1e-12 && seedFp.W < 1e-12 && seedFp.H < 1e-12))
            {
                result.Note = "Seed item has an empty bounding box.";
                return result;
            }
            result.SeedFp = seedFp;
            string seedClass = SafeClass(seed);

            var matches = new Nw.ModelItemCollection();
            matches.Add(seed);

            int walked = 0;
            foreach (Nw.ModelItem item in EnumerateScope(doc, withinSelection))
            {
                walked++;
                result.Walked = walked;
                if (item == null) continue;
                if (ReferenceEquals(item, seed)) continue;
                if (!SafeHasGeometry(item)) continue;
                result.GeometryItems++;

                if (result.GeometryItems > options.ScanCap)
                {
                    result.Capped = true;
                    result.Note = string.Format(CultureInfo.InvariantCulture,
                        "Scan capped at {0} geometry items.", options.ScanCap);
                    break;
                }

                if (!result.HugeWarned && result.GeometryItems == options.HugeModelWarnThreshold)
                    result.HugeWarned = true;

                GeometryFingerprint fp = FingerprintOf(item);
                if (fp == null) continue;
                if (!seedFp.Matches(fp, options.ToleranceFraction, options.UseVolume, options.UseAspect))
                    continue;

                if (options.PreferSameClass)
                {
                    string cls = SafeClass(item);
                    if (!string.IsNullOrEmpty(seedClass) && !string.IsNullOrEmpty(cls) &&
                        !string.Equals(seedClass, cls, StringComparison.OrdinalIgnoreCase))
                        continue;
                }

                matches.Add(item);
                if ((walked & 0x3FF) == 0 && progress != null)
                {
                    if (!progress(Math.Min(0.95, walked / 200000.0)))
                    {
                        result.Note = "Cancelled.";
                        break;
                    }
                }
            }

            result.Matched = matches.Count;
            try
            {
                if (addToSelection)
                {
                    var combined = new Nw.ModelItemCollection();
                    foreach (Nw.ModelItem it in doc.CurrentSelection.SelectedItems)
                        if (it != null) combined.Add(it);
                    foreach (Nw.ModelItem it in matches)
                        if (it != null) combined.Add(it);
                    doc.CurrentSelection.CopyFrom(combined);
                }
                else
                {
                    doc.CurrentSelection.CopyFrom(matches);
                }
            }
            catch (Exception ex)
            {
                result.Note = "Could not set selection: " + ex.Message;
                Diagnostics.Log("SelectSimilar set selection: " + ex);
            }

            if (string.IsNullOrEmpty(result.Note))
            {
                result.Note = string.Format(CultureInfo.InvariantCulture,
                    "Matched {0} of {1} geometry items (tolerance {2:0.#}%). Seed: {3} [{4}]",
                    result.Matched, result.GeometryItems,
                    options.ToleranceFraction * 100.0,
                    result.SeedName, seedFp.SizeText());
            }
            Diagnostics.Log(result.Note);
            return result;
            }
            finally { EndRun(); }
        }

        public static string SaveSelectionSet(Nw.Document doc, string setName)
        {
            if (doc == null) return "No document.";
            if (doc.CurrentSelection.SelectedItems.Count == 0) return "Nothing selected.";
            string name = Names.SanitizeSetName(string.IsNullOrWhiteSpace(setName)
                ? Names.DefaultSetName(DateTime.Now) : setName);
            try
            {
                Nw.FolderItem folder = EnsureFolder(doc, Names.SelectionSetFolder);
                TryRemoveChildNamed(doc, folder, name);
                var coll = new Nw.ModelItemCollection();
                foreach (Nw.ModelItem it in doc.CurrentSelection.SelectedItems)
                    if (it != null) coll.Add(it);
                var set = new Nw.SelectionSet(coll);
                set.DisplayName = name;
                doc.SelectionSets.InsertCopy(folder, folder.Children.Count, set);
                return "Saved selection set '" + name + "' under '" + Names.SelectionSetFolder + "' (" + coll.Count + " items).";
            }
            catch (Exception ex)
            {
                Diagnostics.Log("SaveSelectionSet: " + ex);
                return "Save failed: " + ex.Message;
            }
        }

        public static string TagSelection(Nw.Document doc, string supportType, string family)
        {
            if (doc == null) return "No document.";
            int n = 0, wrote = 0, failed = 0;
            string fam = family == null ? "" : family.Trim();
            foreach (Nw.ModelItem item in doc.CurrentSelection.SelectedItems)
            {
                if (item == null || !SafeHasGeometry(item)) continue;
                n++;
                GeometryFingerprint fp = FingerprintOf(item);
                var inst = new SupportInstance
                {
                    SupportType = supportType ?? "",
                    SupportFamily = fam,
                    SupportMark = "",
                    SizeLxWxH = fp != null ? fp.SizeText() : "",
                    FingerprintKey = fp != null ? fp.GroupKey(0.02) : "",
                    Fingerprint = fp,
                    Guid = FormatGuid(SafeInstanceGuid(item)),
                    ItemName = SafeDisplay(item),
                    ClassName = SafeClass(item),
                    ModelPath = SafePath(item)
                };

                // Replace prior session tag for same GUID if present
                if (!string.IsNullOrEmpty(inst.Guid))
                    SessionTags.RemoveAll(t => t != null && string.Equals(t.Guid, inst.Guid, StringComparison.OrdinalIgnoreCase));
                SessionTags.Add(inst);

                if (string.IsNullOrEmpty(supportType))
                {
                    // Clear: try write empty props
                    try
                    {
                        WriteMdProperties(item, new Dictionary<string, string>
                        {
                            { Names.PropSupportType, "" },
                            { Names.PropSupportFamily, "" },
                            { Names.PropSupportMark, "" }
                        });
                        wrote++;
                    }
                    catch { failed++; }
                }
                else
                {
                    try
                    {
                        WriteMdProperties(item, new Dictionary<string, string>
                        {
                            { Names.PropSupportType, supportType },
                            { Names.PropSupportFamily, fam },
                            { Names.PropSupportMark, "" }
                        });
                        wrote++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Diagnostics.Log("Tag write: " + ex.Message);
                    }
                }
            }

            if (string.IsNullOrEmpty(supportType))
            {
                // Also drop cleared items from session by current selection GUIDs
                var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Nw.ModelItem item in doc.CurrentSelection.SelectedItems)
                {
                    string g = FormatGuid(SafeInstanceGuid(item));
                    if (!string.IsNullOrEmpty(g)) guids.Add(g);
                }
                SessionTags.RemoveAll(t => t != null && guids.Contains(t.Guid ?? ""));
                return string.Format(CultureInfo.InvariantCulture,
                    "Cleared tag on {0} items (COM wrote {1}, failed {2}). Session list updated.",
                    n, wrote, failed);
            }

            return string.Format(CultureInfo.InvariantCulture,
                "Marked {0} as {1}{2} (COM wrote {3}, failed {4}). Session tags: {5}.",
                n, supportType,
                string.IsNullOrEmpty(fam) ? "" : " / " + fam,
                wrote, failed, SessionTags.Count);
        }

        public static string ExportSchedule(Nw.Document doc, bool currentSelectionOnly, string path)
        {
            if (doc == null) return "No document.";
            if (string.IsNullOrWhiteSpace(path)) return "No output path.";
            BeginRun();
            try
            {

            var list = new List<SupportInstance>();
            if (currentSelectionOnly)
            {
                foreach (Nw.ModelItem item in doc.CurrentSelection.SelectedItems)
                {
                    SupportInstance inst = FromItem(item, readMd: true);
                    if (inst != null) list.Add(inst);
                }
            }
            else
            {
                // Prefer session tags; also scan model for MD SupportType
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (SupportInstance t in SessionTags)
                {
                    if (t == null) continue;
                    if (!string.IsNullOrEmpty(t.Guid)) seen.Add(t.Guid);
                    list.Add(Clone(t));
                }
                foreach (Nw.ModelItem item in EnumerateScope(doc, false))
                {
                    if (item == null || !SafeHasGeometry(item)) continue;
                    string type = ReadMdProperty(item, Names.PropSupportType);
                    if (string.IsNullOrWhiteSpace(type)) continue;
                    string g = FormatGuid(SafeInstanceGuid(item));
                    if (!string.IsNullOrEmpty(g) && seen.Contains(g)) continue;
                    SupportInstance inst = FromItem(item, readMd: true);
                    if (inst != null) list.Add(inst);
                }
            }

            if (list.Count == 0)
                return "No tagged supports to export. Mark Primary/Secondary first, or select items.";

            DataTable schedule, detail;
            ScheduleBuilder.Build(list, out schedule, out detail);
            try
            {
                XlsxWriter.Save(path, schedule, detail, Names.Author);
            }
            catch (Exception ex)
            {
                Diagnostics.Log("ExportSchedule: " + ex);
                return "Excel write failed: " + ex.Message;
            }
            return string.Format(CultureInfo.InvariantCulture,
                "Exported {0} schedule rows / {1} instances → {2}",
                schedule.Rows.Count, detail.Rows.Count, path);
            }
            finally { EndRun(); }
        }

        private static SupportInstance FromItem(Nw.ModelItem item, bool readMd)
        {
            if (item == null || !SafeHasGeometry(item)) return null;
            GeometryFingerprint fp = FingerprintOf(item);
            var inst = new SupportInstance
            {
                SizeLxWxH = fp != null ? fp.SizeText() : "",
                FingerprintKey = fp != null ? fp.GroupKey(0.02) : "",
                Fingerprint = fp,
                Guid = FormatGuid(SafeInstanceGuid(item)),
                ItemName = SafeDisplay(item),
                ClassName = SafeClass(item),
                ModelPath = SafePath(item)
            };
            if (readMd)
            {
                inst.SupportType = ReadMdProperty(item, Names.PropSupportType);
                inst.SupportFamily = ReadMdProperty(item, Names.PropSupportFamily);
                inst.SupportMark = ReadMdProperty(item, Names.PropSupportMark);
            }
            // Fallback to session
            if (string.IsNullOrWhiteSpace(inst.SupportType) && !string.IsNullOrEmpty(inst.Guid))
            {
                SupportInstance sess = SessionTags.FirstOrDefault(t =>
                    t != null && string.Equals(t.Guid, inst.Guid, StringComparison.OrdinalIgnoreCase));
                if (sess != null)
                {
                    inst.SupportType = sess.SupportType;
                    inst.SupportFamily = sess.SupportFamily;
                    if (string.IsNullOrWhiteSpace(inst.SupportMark))
                        inst.SupportMark = sess.SupportMark;
                }
            }
            return inst;
        }

        private static SupportInstance Clone(SupportInstance t)
        {
            return new SupportInstance
            {
                SupportMark = t.SupportMark,
                SupportType = t.SupportType,
                SupportFamily = t.SupportFamily,
                SizeLxWxH = t.SizeLxWxH,
                Guid = t.Guid,
                ItemName = t.ItemName,
                ClassName = t.ClassName,
                ModelPath = t.ModelPath,
                FingerprintKey = t.FingerprintKey,
                Fingerprint = t.Fingerprint
            };
        }

        private static Nw.ModelItem FindSeed(Nw.Document doc)
        {
            foreach (Nw.ModelItem it in doc.CurrentSelection.SelectedItems)
            {
                if (it != null && SafeHasGeometry(it))
                    return it;
            }
            return null;
        }

        public static GeometryFingerprint FingerprintOf(Nw.ModelItem item)
        {
            try
            {
                Nw.BoundingBox3D box = item.BoundingBox();
                if (box == null || box.IsEmpty) return null;
                return GeometryFingerprint.FromMinMax(
                    box.Min.X, box.Min.Y, box.Min.Z,
                    box.Max.X, box.Max.Y, box.Max.Z);
            }
            catch { return null; }
        }

        public static IEnumerable<Nw.ModelItem> EnumerateScope(Nw.Document doc, bool selectionOnly)
        {
            if (doc == null) yield break;
            if (selectionOnly)
            {
                foreach (Nw.ModelItem it in doc.CurrentSelection.SelectedItems)
                    if (it != null) yield return it;
                yield break;
            }
            foreach (Nw.Model model in doc.Models)
            {
                if (model == null) continue;
                Nw.ModelItem root = null;
                try { root = model.RootItem; } catch { }
                if (root == null) continue;
                IReadOnlyList<Nw.ModelItem> items;
                if (_subtreeCache != null)
                {
                    items = _subtreeCache.GetOrAdd(root, r =>
                    {
                        var list = new List<Nw.ModelItem>();
                        foreach (Nw.ModelItem it in r.DescendantsAndSelf)
                            if (it != null) list.Add(it);
                        return list;
                    });
                }
                else
                {
                    var list = new List<Nw.ModelItem>();
                    foreach (Nw.ModelItem it in root.DescendantsAndSelf)
                        if (it != null) list.Add(it);
                    items = list;
                }
                foreach (Nw.ModelItem it in items)
                    yield return it;
            }
        }

        public static void WriteMdProperties(Nw.ModelItem item, IDictionary<string, string> values)
        {
            if (item == null || values == null || values.Count == 0) return;
            ComApi.InwOpState10 state = ComBridge.State;
            ComApi.InwOaPath path = (ComApi.InwOaPath)ComBridge.ToInwOaPath(item);
            ComApi.InwGUIPropertyNode2 node = (ComApi.InwGUIPropertyNode2)state.GetGUIPropertyNode(path, true);
            ComApi.InwOaPropertyVec vec =
                (ComApi.InwOaPropertyVec)state.ObjectFactory(ComApi.nwEObjectType.eObjectType_nwOaPropertyVec, null, null);
            foreach (KeyValuePair<string, string> kv in values)
            {
                ComApi.InwOaProperty prop =
                    (ComApi.InwOaProperty)state.ObjectFactory(ComApi.nwEObjectType.eObjectType_nwOaProperty, null, null);
                prop.name = Names.ToInternalPropertyName(kv.Key);
                prop.UserName = Names.SanitizePropertyDisplay(kv.Key);
                prop.value = kv.Value ?? "";
                vec.Properties().Add(prop);
            }
            int index = FindUserDefinedIndex(node, Names.MdCategory);
            node.SetUserDefined(index, Names.MdCategory, Names.MdCategory, vec);
        }

        private static int FindUserDefinedIndex(ComApi.InwGUIPropertyNode2 node, string categoryUserName)
        {
            int count = 0;
            try
            {
                for (int i = 0; i < 128; i++)
                {
                    object ud = null;
                    try
                    {
                        ud = node.GetType().InvokeMember(
                            "UserDefined",
                            System.Reflection.BindingFlags.InvokeMethod
                                | System.Reflection.BindingFlags.GetProperty
                                | System.Reflection.BindingFlags.Public
                                | System.Reflection.BindingFlags.Instance,
                            null, node, new object[] { i });
                    }
                    catch { count = i; break; }
                    if (ud == null) { count = i; break; }
                    count = i + 1;
                    string un = TryComString(ud, "UserName")
                        ?? TryComString(ud, "name")
                        ?? TryComString(ud, "Name");
                    if (!string.IsNullOrEmpty(un) &&
                        string.Equals(un, categoryUserName, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }
            catch (Exception ex) { Diagnostics.Log("FindUserDefinedIndex: " + ex.Message); }
            return count;
        }

        private static string TryComString(object obj, string member)
        {
            if (obj == null) return null;
            try
            {
                object v = obj.GetType().InvokeMember(member,
                    System.Reflection.BindingFlags.GetProperty
                        | System.Reflection.BindingFlags.InvokeMethod
                        | System.Reflection.BindingFlags.Public
                        | System.Reflection.BindingFlags.Instance,
                    null, obj, null);
                return v == null ? null : Convert.ToString(v);
            }
            catch { return null; }
        }

        private static IReadOnlyList<PropEntry> LoadPropBag(Nw.ModelItem item)
        {
            var list = new List<PropEntry>();
            if (item == null) return list;
            try
            {
                foreach (Nw.PropertyCategory cat in item.PropertyCategories)
                {
                    if (cat == null) continue;
                    string cn = cat.DisplayName ?? cat.Name ?? "";
                    foreach (Nw.DataProperty p in cat.Properties)
                    {
                        if (p == null) continue;
                        string pn = p.DisplayName ?? p.Name ?? "";
                        if (pn.Length == 0) continue;
                        list.Add(new PropEntry(cn, pn, VariantToString(p.Value) ?? ""));
                    }
                }
            }
            catch (Exception ex) { Diagnostics.Log("LoadPropBag: " + ex.Message); }
            return list;
        }

        private static IReadOnlyList<PropEntry> BagOf(Nw.ModelItem item)
        {
            if (item == null) return new PropEntry[0];
            if (_propCache == null || _propIndex == null)
                return LoadPropBag(item);
            int idx;
            if (!_propIndex.TryGetValue(item, out idx))
            {
                idx = _propNext++;
                _propIndex[item] = idx;
            }
            return _propCache.GetOrAdd(idx, _ => LoadPropBag(item));
        }

        public static string ReadMdProperty(Nw.ModelItem item, string propertyDisplayName)
        {
            if (item == null) return "";
            return PropertyBagCache.Read(BagOf(item), Names.MdCategory, propertyDisplayName);
        }

        private static Nw.FolderItem EnsureFolder(Nw.Document doc, string folderName)
        {
            Nw.FolderItem existing = FindFolder(doc.SelectionSets.RootItem, folderName);
            if (existing != null) return existing;
            var folder = new Nw.FolderItem();
            folder.DisplayName = folderName;
            doc.SelectionSets.InsertCopy(doc.SelectionSets.RootItem, doc.SelectionSets.RootItem.Children.Count, folder);
            existing = FindFolder(doc.SelectionSets.RootItem, folderName);
            if (existing == null) throw new InvalidOperationException("Could not create selection-set folder '" + folderName + "'.");
            return existing;
        }

        private static Nw.FolderItem FindFolder(Nw.GroupItem parent, string name)
        {
            if (parent == null) return null;
            foreach (Nw.SavedItem child in parent.Children)
            {
                var f = child as Nw.FolderItem;
                if (f != null && string.Equals(f.DisplayName, name, StringComparison.OrdinalIgnoreCase))
                    return f;
            }
            return null;
        }

        private static void TryRemoveChildNamed(Nw.Document doc, Nw.FolderItem folder, string name)
        {
            try
            {
                Nw.SavedItem victim = null;
                foreach (Nw.SavedItem child in folder.Children)
                {
                    if (child != null && string.Equals(child.DisplayName, name, StringComparison.OrdinalIgnoreCase)
                        && !(child is Nw.FolderItem))
                    {
                        victim = child;
                        break;
                    }
                }
                if (victim == null) return;
                try { doc.SelectionSets.Remove(victim); }
                catch { }
            }
            catch (Exception ex) { Diagnostics.Log("TryRemoveChildNamed: " + ex.Message); }
        }

        public static Guid SafeInstanceGuid(Nw.ModelItem item)
        {
            try { return item == null ? Guid.Empty : item.InstanceGuid; }
            catch { return Guid.Empty; }
        }

        private static string FormatGuid(Guid g)
        {
            return g == Guid.Empty ? "" : Names.FormatGuid(g);
        }

        private static bool SafeHasGeometry(Nw.ModelItem item)
        {
            try { return item != null && item.HasGeometry; } catch { return false; }
        }

        private static string SafeDisplay(Nw.ModelItem item)
        {
            try { return item == null ? "" : (item.DisplayName ?? ""); } catch { return ""; }
        }

        private static string SafeClass(Nw.ModelItem item)
        {
            try
            {
                if (item == null) return "";
                if (item.ClassDisplayName != null) return item.ClassDisplayName;
                return item.ClassName ?? "";
            }
            catch { try { return item.ClassName ?? ""; } catch { return ""; } }
        }

        private static string SafePath(Nw.ModelItem item)
        {
            try
            {
                if (item == null) return "";
                var parts = new List<string>();
                Nw.ModelItem cur = item;
                int guard = 0;
                while (cur != null && guard++ < 64)
                {
                    string n = cur.DisplayName;
                    if (!string.IsNullOrEmpty(n)) parts.Add(n);
                    try { cur = cur.Parent; } catch { break; }
                }
                parts.Reverse();
                return string.Join(" / ", parts);
            }
            catch { return ""; }
        }

        private static string VariantToString(Nw.VariantData v)
        {
            if (v == null) return null;
            try
            {
                if (v.IsDisplayString) return v.ToDisplayString();
                if (v.IsIdentifierString) return v.ToIdentifierString();
                if (v.IsDouble) return v.ToDouble().ToString(CultureInfo.InvariantCulture);
                if (v.IsInt32) return v.ToInt32().ToString(CultureInfo.InvariantCulture);
                if (v.IsBoolean) return v.ToBoolean() ? "1" : "0";
                try { return v.ToDisplayString(); } catch { return v.ToString(); }
            }
            catch { try { return v.ToString(); } catch { return null; } }
        }
    }
}
