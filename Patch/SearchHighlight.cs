using System;
using System.Text;
using UnityEngine;

namespace SearchBarExtended.Patch
{
	internal static class SearchHighlight
	{
		internal static string MarkMatchPreservingTags(string text, string query)
		{
			if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return text;
			string plain = StripTags(text);
			int start = plain.IndexOf(query, StringComparison.OrdinalIgnoreCase);
			int length = query.Length;
			bool literal = start >= 0;
			if (!literal && (!Settings.IsPinyinResultHighlightEnabled ||
				!PinyinSearch.TryGetPinyinMatchRange(plain, query, out start, out length))) return text;

			Color32 color = Settings.HighlightColorValue;
			string mark = string.Format("<mark=#{0:X2}{1:X2}{2:X2}{3:X2}>", color.r, color.g, color.b, color.a);
			StringBuilder result = new StringBuilder(text.Length + 32);
			int visible = 0;
			int cursor = 0;
			// Each mark stays inside a single text run, even for matches spanning TMP tags.
			while (cursor < text.Length && start >= 0)
			{
				int tag = text.IndexOf('<', cursor);
				int end = tag < 0 ? -1 : text.IndexOf('>', tag + 1);
				int runEnd = end < 0 ? text.Length : tag;
				int visibleEnd = visible + runEnd - cursor;
				while (start >= 0 && start < visibleEnd)
				{
					int skip = Math.Max(0, start - visible);
					result.Append(text, cursor, skip);
					cursor += skip;
					visible += skip;
					int count = Math.Min(start + length, visibleEnd) - visible;
					if (count > 0) result.Append(mark).Append(text, cursor, count).Append("</mark>");
					cursor += count;
					visible += count;
					if (visible < start + length) break;
					start = literal ? plain.IndexOf(query, visible, StringComparison.OrdinalIgnoreCase) : -1;
				}
				int next = end < 0 ? text.Length : end + 1;
				result.Append(text, cursor, next - cursor);
				visible = visibleEnd;
				cursor = next;
			}
			return result.Append(text, cursor, text.Length - cursor).ToString();
		}

		internal static bool ContainsMarkTag(string text)
		{
			return !string.IsNullOrEmpty(text) && text.IndexOf("<mark=", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		internal static string StripTags(string text)
		{
			if (string.IsNullOrEmpty(text)) return string.Empty;
			int tag = text.IndexOf('<');
			if (tag < 0) return text;
			StringBuilder result = new StringBuilder(text.Length);
			int cursor = 0;
			while (tag >= 0)
			{
				int end = text.IndexOf('>', tag + 1);
				if (end < 0) break;
				result.Append(text, cursor, tag - cursor);
				cursor = end + 1;
				tag = text.IndexOf('<', cursor);
			}
			return result.Append(text, cursor, text.Length - cursor).ToString();
		}
	}
}
