using System;
using System.Collections.Generic;
using System.IO;

namespace SearchBarExtended
{
	internal static class LanguageText
	{
		internal static string Code { get; private set; } = "en";
		private static readonly Dictionary<string, string[]> Rows = Load();

		private static Dictionary<string, string[]> Load()
		{
			using var reader = new StreamReader(typeof(LanguageText).Assembly
				.GetManifestResourceStream("SearchBarExtended.translations"));
			var rows = new Dictionary<string, string[]>();
			while (reader.ReadLine() is string line)
			{
				if (line.Length == 0) continue;
				var row = line.Split('|');
				if (row.Length != 5) throw new InvalidDataException(row[0]);
				rows.Add(row[0], row);
			}
			return rows;
		}

		internal static string Resolve(string culture)
		{
			string name = culture?.Trim().ToLowerInvariant();
			return (name?.Split('-', '_')[0]) switch
			{
				"zh" or "ch" or "cn" or "tw" => "ch",
				"ja" or "jp" => "jp",
				"ko" or "kr" => "kr",
				"ru" => "ru",
				_ => "en"
			};
		}

		internal static void Select(string culture) => Code = Resolve(culture);

		internal static string Get(string key)
		{
			if (!Rows.TryGetValue(key, out var row)) return key;
			return row[Code switch { "ch" => 0, "ru" => 2, "jp" => 3, "kr" => 4, _ => 1 }];
		}

		internal static bool AllowsStatus(bool complete, string query)
		{
			// "locked" is a substring of "unlocked", as is 달성 in 미달성.
			if (ExactAlias(Get("已达成 已完成"), query)) return complete;
			return !ExactAlias(Get("尚未达成 未完成"), query) || !complete;
		}

		private static bool ExactAlias(string aliases, string query)
		{
			foreach (var range in aliases.AsSpan().Split(' '))
				if (aliases.AsSpan(range).Equals(query.AsSpan(), StringComparison.OrdinalIgnoreCase)) return true;
			return false;
		}

		internal static string Count(int count) => string.Format(Get("{0} 项"), count);
	}
}
