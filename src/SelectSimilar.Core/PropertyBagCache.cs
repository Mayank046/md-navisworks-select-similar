// MD Select Similar - per-run property bag and subtree caches (v1.0.3). Author: MD (Mayank Dholariya)
// One walk of an item's PropertyCategories fills the bag; later reads reuse it.
// SubtreeCache stores one DescendantsAndSelf (or equivalent) walk per root.
using System;
using System.Collections.Generic;

namespace SelectSimilar.Core
{
    public sealed class PropEntry
    {
        public PropEntry(string category, string name, string value)
        {
            Category = category ?? "";
            Name = name ?? "";
            Value = value ?? "";
            Key = FormatKey(Category, Name);
        }

        public string Category { get; }
        public string Name { get; }
        public string Key { get; }
        public string Value { get; }

        public static string FormatKey(string category, string name)
        {
            return (category ?? "") + " > " + (name ?? "");
        }
    }

    /// <summary>Per-run cache of property bags, keyed by a stable item index.</summary>
    public sealed class PropertyBagCache
    {
        private readonly Dictionary<int, IReadOnlyList<PropEntry>> _bags = new Dictionary<int, IReadOnlyList<PropEntry>>();

        public int Hits { get; private set; }
        public int Misses { get; private set; }
        public int Count { get { return _bags.Count; } }

        public IReadOnlyList<PropEntry> GetOrAdd(int itemIndex, Func<int, IReadOnlyList<PropEntry>> loader)
        {
            IReadOnlyList<PropEntry> bag;
            if (_bags.TryGetValue(itemIndex, out bag))
            {
                Hits++;
                return bag;
            }
            Misses++;
            bag = loader != null ? loader(itemIndex) : null;
            if (bag == null) bag = new PropEntry[0];
            _bags[itemIndex] = bag;
            return bag;
        }

        public static string Read(IReadOnlyList<PropEntry> bag, string category, string name)
        {
            if (bag == null) return "";
            string key = PropEntry.FormatKey(category, name);
            for (int i = 0; i < bag.Count; i++)
            {
                PropEntry e = bag[i];
                if (e == null) continue;
                if (string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase)
                    || (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)
                        && (string.IsNullOrEmpty(category) || string.Equals(e.Category, category, StringComparison.OrdinalIgnoreCase))))
                {
                    return e.Value ?? "";
                }
            }
            return "";
        }
    }

    /// <summary>Per-run cache of a subtree enumeration so the same root is not walked twice.</summary>
    public sealed class SubtreeCache<T>
    {
        private readonly Dictionary<T, IReadOnlyList<T>> _lists;

        public SubtreeCache() : this(null) { }
        public SubtreeCache(IEqualityComparer<T> cmp)
        {
            _lists = new Dictionary<T, IReadOnlyList<T>>(cmp ?? EqualityComparer<T>.Default);
        }

        public int Hits { get; private set; }
        public int Misses { get; private set; }
        public int Count { get { return _lists.Count; } }

        public IReadOnlyList<T> GetOrAdd(T root, Func<T, IReadOnlyList<T>> loader)
        {
            IReadOnlyList<T> list;
            if (root != null && _lists.TryGetValue(root, out list))
            {
                Hits++;
                return list;
            }
            Misses++;
            list = loader != null ? loader(root) : null;
            if (list == null) list = new T[0];
            if (root != null) _lists[root] = list;
            return list;
        }
    }
}
