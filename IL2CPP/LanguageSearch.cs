using System;
using System.Collections.Generic;
using System.Text;

namespace SearchBarExtended.Patch
{
	// Each output character points back to a span in the unformatted TMP label.
	// A reading can represent multiple characters and a syllable can expand.
	internal sealed class SearchForm
	{
		internal readonly string Value;
		internal readonly (int Start, int End)[] Spans;

		internal SearchForm(string text)
		{
			Value = text;
			Spans = new (int, int)[text.Length];
			for (int i = 0; i < text.Length; i++) Spans[i] = (i, i + 1);
		}

		private SearchForm(Builder builder)
		{
			Value = builder.Text.ToString();
			Spans = builder.Map.ToArray();
		}

		internal sealed class Builder(SearchForm source)
		{
			internal readonly StringBuilder Text = new();
			internal readonly List<(int, int)> Map = new();
			internal void Add(char c, int i, int count = 1)
			{
				Text.Append(c);
				Map.Add((source.Spans[i].Start, source.Spans[i + count - 1].End));
			}
			internal void Add(string s, int i, int count = 1)
			{
				foreach (char c in s) Add(c, i, count);
			}
			internal SearchForm Build() => new(this);
		}

		internal bool Find(string query, out int start, out int length)
		{
			start = -1;
			length = 0;
			if (string.IsNullOrEmpty(query)) return false;
			int index = Value.IndexOf(query, StringComparison.Ordinal);
			if (index < 0) return false;
			start = Spans[index].Start;
			length = Spans[index + query.Length - 1].End - start;
			return true;
		}
	}

	[Flags]
	internal enum SearchRules
	{
		None = 0, Separators = 1, Yo = 2, Transliteration = 4, Kana = 8, Romaji = 16,
		Readings = 32, Initials = 64, Jamo = 128, Spaces = 256, EnglishNames = 512
	}

	internal static class LanguageSearch
	{
		private const string Leading = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
		private const string Trailing = " ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";
		private static readonly string[] Russian =
			"a b v g d e zh z i y k l m n o p r s t u f kh ts ch sh shch _ y _ e yu ya".Split();
		private static readonly Dictionary<string, Index> Cache = new(StringComparer.Ordinal);
		private static string _query;
		private static string _normalized;
		private static string _jamo;
		private static bool _initials;
		internal static SearchRules Rules { get; private set; }
		internal static bool Has(SearchRules flag) => (Rules & flag) != 0;

		internal static void Configure(SearchRules rules)
		{
			Rules = rules;
			Cache.Clear();
			_query = null;
		}

		internal static bool IsEastAsian(char c) => c is >= '\u3040' and <= '\u30ff'
			or >= '\uff65' and <= '\uff9f' or >= '가' and <= '힣'
			or >= '\u1100' and <= '\u11ff' or >= 'ㄱ' and <= 'ㅣ';

		private static SearchForm Normalize(string text)
		{
			var result = new SearchForm.Builder(new SearchForm(text));
			for (int i = 0; i < text.Length; i++)
			{
				char c = char.ToLowerInvariant(text[i]);
				if ((Has(SearchRules.Separators | SearchRules.Spaces) && char.IsWhiteSpace(c)) ||
					(Has(SearchRules.Separators) && c is '-' or '_' or '.' or '/' or '‐' or '‑' or '–' or '—')) continue;
				if (Has(SearchRules.Yo) && c == 'ё') c = 'е';
				if (Has(SearchRules.Kana))
				{
					if (c is >= '！' and <= '～') c = (char)(c - 0xfee0);
					if (c is >= '｡' and <= 'ﾟ' || (c is >= 'ぁ' and <= 'ヺ' && i + 1 < text.Length && text[i+1] is '\u3099' or '\u309a'))
					{
						int count = i + 1 < text.Length && text[i+1] is 'ﾞ' or 'ﾟ' or '\u3099' or '\u309a' ? 2 : 1;
						string kana = text.Substring(i, count).Normalize(NormalizationForm.FormKC);
						foreach (char k in kana) result.Add(Japanese.Katakana(k), i, count);
						i += count - 1;
						continue;
					}
					c = Japanese.Katakana(c);
				}
				if (Has(SearchRules.Initials | SearchRules.Jamo))
				{
					if (c is >= 'ᄀ' and <= 'ᄒ') c = Leading[c - 'ᄀ'];
					else if (c is >= 'ᅡ' and <= 'ᅵ') c = (char)('ㅏ' + c - 'ᅡ');
					else if (c is >= 'ᆨ' and <= 'ᇂ') c = Trailing[c - 'ᆧ'];
				}
				result.Add(c, i);
			}
			return result.Build();
		}

		private static SearchForm Korean(SearchForm source, bool initials)
		{
			var result = new SearchForm.Builder(source);
			for (int i = 0; i < source.Value.Length; i++)
			{
				char c = source.Value[i];
				if (c < '가' || c > '힣') { result.Add(c, i); continue; }
				int offset = c - '가';
				result.Add(Leading[offset / 588], i);
				if (initials) continue;
				result.Add((char)('ㅏ' + offset / 28 % 21), i);
				if (offset % 28 != 0) result.Add(Trailing[offset % 28], i);
			}
			return result.Build();
		}

		private static SearchForm Transliterate(SearchForm source)
		{
			var result = new SearchForm.Builder(source);
			for (int i = 0; i < source.Value.Length; i++)
			{
				char c = source.Value[i];
				if (c == 'ё') result.Add("yo", i);
				else if (c is >= 'а' and <= 'я')
				{
					string s = Russian[c - 'а'];
					if (s != "_") result.Add(s, i);
				}
				else result.Add(c, i);
			}
			return result.Build();
		}

		private sealed class Index
		{
			internal readonly SearchForm Plain, Reading, Roman, Alternate, Initial, Decomposed;
			internal Index(string text)
			{
				Plain = Normalize(text);
				if (Has(SearchRules.Transliteration) && Plain.Value.AsSpan().ContainsAnyInRange('а', 'ё'))
				{
					Roman = Transliterate(Plain);
					if (Has(SearchRules.Yo) && text.Contains("ё", StringComparison.OrdinalIgnoreCase))
						Alternate = Transliterate(new SearchForm(text.ToLowerInvariant()));
				}
				if (Has(SearchRules.Readings)) Reading = Japanese.Read(Plain);
				if (Has(SearchRules.Romaji) && (Reading ?? Plain).Value.AsSpan().ContainsAnyInRange('ぁ', 'ヶ'))
				{
					Roman = Japanese.Romanize(Reading ?? Plain);
					var ime = Japanese.Romanize(Reading ?? Plain, ime: true);
					if (ime.Value != Roman.Value) Alternate = ime;
				}
				if (Has(SearchRules.Initials | SearchRules.Jamo) && Plain.Value.AsSpan().ContainsAnyInRange('가', '힣'))
				{
					if (Has(SearchRules.Initials)) Initial = Korean(Plain, true);
					if (Has(SearchRules.Jamo)) Decomposed = Korean(Plain, false);
				}
			}
		}

		private static Index Get(string text)
		{
			if (Cache.TryGetValue(text, out var index)) return index;
			if (Cache.Count >= 24000) Cache.Clear();
			return Cache[text] = new Index(text);
		}

		internal static void Warm(string text)
		{
			if ((Rules & ~SearchRules.EnglishNames) != 0 && !string.IsNullOrEmpty(text)) Get(text);
		}

		internal static bool Match(string text, string query, out int start, out int length)
		{
			start = -1;
			length = 0;
			if ((Rules & ~SearchRules.EnglishNames) == 0) return false;
			if (_query != query)
			{
				var form = Normalize(query);
				_normalized = form.Value;
				_initials = _normalized.Length > 0 && Array.TrueForAll(_normalized.ToCharArray(), Leading.Contains);
				_jamo = Has(SearchRules.Jamo) && !_initials ? Korean(form, false).Value : null;
				_query = query;
			}
			if (_normalized.Length == 0) return false;
			var index = Get(text);
			return index.Plain.Find(_normalized, out start, out length) ||
				index.Reading?.Find(_normalized, out start, out length) == true ||
				(_normalized.Length >= 2 && (index.Roman?.Find(_normalized, out start, out length) == true ||
					index.Alternate?.Find(_normalized, out start, out length) == true)) ||
				(_initials && index.Initial?.Find(_normalized, out start, out length) == true) ||
				index.Decomposed?.Find(_jamo, out start, out length) == true;
		}
	}
}
