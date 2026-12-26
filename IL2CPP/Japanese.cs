using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace SearchBarExtended.Patch
{
	internal static class Japanese
	{
		private static readonly Lazy<Dictionary<string, string>> Words = new(Load);
		private static int _longest;

		internal static void WarmDictionary()
		{
			if (!Words.IsValueCreated) _ = System.Threading.Tasks.Task.Run(() => Words.Value);
		}

		internal static char Katakana(char c) => c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 96) : c;

		private static Dictionary<string, string> Load()
		{
			var words = new Dictionary<string, string>(134000, StringComparer.Ordinal);
			try
			{
				using var stream = typeof(Japanese).Assembly.GetManifestResourceStream("SearchBarExtended.readings.gz");
				using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
				while (reader.ReadLine() is string line)
				{
					int tab = line.IndexOf('\t');
					words.Add(line[..tab], line[(tab + 1)..]);
					_longest = Math.Max(_longest, tab);
				}
			}
			catch (Exception ex)
			{
				SearchBarExtendedPlugin.LogError("Cannot load Japanese readings. " + ex.Message);
			}
			// Domain-specific compounds and ambiguous single kanji.
			words["税関"] = "ゼイカン";
			words["海岸線"] = "カイガンセン";
			words["医療品"] = "イリョウヒン";
			words["弾"] = "ダン";
			words["銃"] = "ジュウ";
			words["薬"] = "クスリ";
			words["箱"] = "ハコ";
			return words;
		}

		internal static SearchForm Read(SearchForm source)
		{
			string text = source.Value;
			if (!text.AsSpan().ContainsAnyInRange('一', '龯')) return null;
			var words = Words.Value.GetAlternateLookup<ReadOnlySpan<char>>();
			var result = new SearchForm.Builder(source);
			for (int i = 0; i < text.Length;)
			{
				int size = Math.Min(_longest, text.Length - i);
				string reading = null;
				if (text[i] is >= '一' and <= '龯' or >= 'ァ' and <= 'ヺ')
				{
					while (size > 0 && !words.TryGetValue(text.AsSpan(i, size), out reading)) size--;
				}
				if (reading == null) { result.Add(text[i], i++); continue; }
				result.Add(reading, i, size);
				i += size;
			}
			return result.Build();
		}

		private static readonly string[] Syllables = (
			"a a i i u u e e o o ka ga ki gi ku gu ke ge ko go " +
			"sa za shi ji su zu se ze so zo ta da chi ji tsu tsu zu te de to do na ni nu ne no " +
			"ha ba pa hi bi pi fu bu pu he be pe ho bo po ma mi mu me mo ya ya yu yu yo yo " +
			"ra ri ru re ro wa wa wi we wo n vu ka ke").Split();

		private static string Syllable(char c) =>
			c >= 'ァ' && c <= 'ヶ' ? Syllables[c - 'ァ'] : null;

		private static string Ime(string s) => s switch
		{
			"shi" => "si", "chi" => "ti", "tsu" => "tu", "fu" => "hu", "ji" => "zi",
			"sha" => "sya", "shu" => "syu", "sho" => "syo", "cha" => "tya", "chu" => "tyu",
			"cho" => "tyo", "ja" => "zya", "ju" => "zyu", "jo" => "zyo", _ => s
		};

		private static string Combine(string s, char next)
		{
			if (next is 'ャ' or 'ュ' or 'ョ' && s.EndsWith('i'))
				return s[..^1] + (s is "shi" or "chi" or "ji" ? "" : "y") + Syllable(next)[1];
			if (next is 'ァ' or 'ィ' or 'ゥ' or 'ェ' or 'ォ')
			{
				string prefix = s switch
				{
					"fu" => "f", "vu" => "v", "te" or "to" => "t", "de" or "do" => "d",
					"u" => "w", "shi" => "sh", "ji" => "j", "chi" => "ch", "tsu" => "ts",
					_ => null
				};
				if (prefix != null) return prefix + Syllable(next);
			}
			return null;
		}

		internal static SearchForm Romanize(SearchForm source, bool ime = false)
		{
			var result = new SearchForm.Builder(source);
			string text = source.Value;
			for (int i = 0; i < text.Length; i++)
			{
				char c = Katakana(text[i]);
				char next = i + 1 < text.Length ? Katakana(text[i + 1]) : '\0';
				if (c == 'ー')
				{
					if (ime) result.Add('-', i);
					else if (result.Text.Length > 0 && "aeiou".Contains(result.Text[^1])) result.Add(result.Text[^1], i);
					continue;
				}
				if (c == 'ッ' && Syllable(next) is string following)
				{
					result.Add(ime ? Ime(following)[0] : following.StartsWith("ch", StringComparison.Ordinal) ? 't' : following[0], i);
					continue;
				}
				string syllable = Syllable(c);
				if (syllable == null) result.Add(c, i);
				else if (Combine(syllable, next) is string combined)
				{
					result.Add(ime ? Ime(combined) : combined, i, 2);
					i++;
				}
				else result.Add(ime ? Ime(syllable) : syllable, i);
			}
			return result.Build();
		}
	}
}
