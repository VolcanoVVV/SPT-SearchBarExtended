using System;
using System.Collections.Generic;
using TMPro;

namespace SearchBarExtended.Patch
{
	internal sealed class SearchMarks
	{
		private readonly Dictionary<int, (TMP_Text Label, string Source, string Marked, bool Rich)> _marks = new();

		internal static bool CanHighlight(string value, string query) =>
			!string.IsNullOrEmpty(value) && (value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
				(Settings.IsPinyinResultHighlightEnabled && PinyinSearch.Matches(value, query)));

		internal bool Apply(TMP_Text label, string query, bool enabled = true)
		{
			if (label == null) return false;
			int key = label.GetInstanceID();
			if (_marks.Remove(key, out var previous)) Restore(previous);
			if (!enabled || string.IsNullOrEmpty(query)) return false;
			string source = label.text;
			string marked = SearchHighlight.MarkMatchPreservingTags(source, query);
			if (marked == source) return false;
			_marks[key] = (label, source, marked, label.richText);
			label.richText = true;
			label.text = marked;
			return true;
		}

		internal void Entire(TMP_Text label)
		{
			if (label != null) Apply(label, SearchHighlight.StripTags(label.text));
		}

		internal void Clear()
		{
			foreach (var entry in _marks.Values) Restore(entry);
			_marks.Clear();
		}

		private static void Restore((TMP_Text Label, string Source, string Marked, bool Rich) entry)
		{
			// A pooled view may already have been rebound to another row by the game.
			if (entry.Label == null) return;
			if (entry.Label.text == entry.Marked) entry.Label.text = entry.Source;
			if (!entry.Rich) entry.Label.richText = false;
		}
	}
}
