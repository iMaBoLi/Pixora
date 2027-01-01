using System;
using System.Collections.Generic;

namespace Pixora.Core
{
    public sealed class HistoryItem
    {
        public string Time { get; set; }
        public string Text { get; set; }
    }

    public sealed class HistoryData
    {
        public List<HistoryItem> Items { get; set; } = new List<HistoryItem>();
    }

    /// <summary>Copied texts, newest first, kept only on this computer.</summary>
    internal static class History
    {
        private const int Limit = 200;
        private static HistoryData data;

        private static HistoryData Data => data ?? (data = JsonStore.Load<HistoryData>(AppPaths.HistoryFile));

        public static IReadOnlyList<HistoryItem> Items => Data.Items;

        public static event Action Changed;

        public static void Add(string text)
        {
            if (!Settings.Current.KeepHistory || string.IsNullOrWhiteSpace(text)) return;
            Data.Items.RemoveAll(i => i.Text == text);
            Data.Items.Insert(0, new HistoryItem { Time = DateTime.Now.ToString("o"), Text = text });
            if (Data.Items.Count > Limit) Data.Items.RemoveRange(Limit, Data.Items.Count - Limit);
            Commit();
        }

        public static void Remove(HistoryItem item)
        {
            Data.Items.Remove(item);
            Commit();
        }

        public static void Clear()
        {
            Data.Items.Clear();
            Commit();
        }

        private static void Commit()
        {
            JsonStore.Save(AppPaths.HistoryFile, Data);
            Changed?.Invoke();
        }
    }
}
