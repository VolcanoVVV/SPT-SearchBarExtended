using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using EFT;

namespace SearchBarExtended.Patch
{
	// Use localization keys rather than a reverse translation of the displayed string.
	internal static class EnglishNames
	{
		private static Task<Dictionary<string, string>> _local;
		private static readonly Dictionary<string, string> Live = new(StringComparer.Ordinal);
		private static bool _warned;
		private static string _lastQuery;
		private static bool _canMatch;

		internal static void Refresh()
		{
			Live.Clear();
			if (_local != null || !LanguageSearch.Has(SearchRules.EnglishNames)) return;
			string path = Path.Combine(BepInEx.Paths.GameRootPath, "SPT_Runtime", "SPT_Data", "database", "locales", "global", "en.json");
			if (!File.Exists(path)) return;
			_local = Task.Run(() =>
			{
				var names = new Dictionary<string, string>(StringComparer.Ordinal);
				try
				{
					using var stream = File.OpenRead(path);
					using var data = JsonDocument.Parse(stream);
					foreach (var property in data.RootElement.EnumerateObject())
					{
						if (property.Value.ValueKind != JsonValueKind.String) continue;
						string key = property.Name;
						if (key.EndsWith(" Name", StringComparison.Ordinal) || key.EndsWith(" ShortName", StringComparison.Ordinal))
							names[key] = property.Value.GetString();
					}
				}
				catch (Exception ex) { SearchBarExtendedPlugin.LogInfo("English names fallback unavailable. " + ex.Message); }
				return names;
			});
		}

		internal static void Shutdown()
		{
			_local = null;
			Live.Clear();
			_warned = false;
			_lastQuery = null;
		}

		private static string Lookup(string key)
		{
			if (Live.TryGetValue(key, out string name)) return name;
			try
			{
				var locales = LocalizationManager.Instance?._locales;
				if (locales != null && locales.TryGetValue("en", out var english) && english != null &&
					english.TryGetValue(key, out name) && !string.IsNullOrWhiteSpace(name)) return Live[key] = name;
			}
			catch (Exception ex)
			{
				if (!_warned) SearchBarExtendedPlugin.LogInfo("English locale unavailable. " + ex.Message);
				_warned = true;
			}
			if (_local?.IsCompletedSuccessfully == true)
			{
				_local.Result.TryGetValue(key, out name);
				return Live[key] = name;
			}
			return null;
		}

		internal static bool Matches(string key, string query)
		{
			if (!Settings.IsModEnabled || !LanguageSearch.Has(SearchRules.EnglishNames) ||
				string.IsNullOrEmpty(key) || string.IsNullOrWhiteSpace(query)) return false;
			// Avoid crossing the IL2CPP boundary for every item on non-Latin input.
			if (_lastQuery != query)
			{
				_lastQuery = query;
				_canMatch = true;
				foreach (char c in query)
					if (LanguageSearch.IsEastAsian(c) || c is >= '一' and <= '龯' or >= 'Ѐ' and <= 'ӿ')
					{
						_canMatch = false;
						break;
					}
			}
			if (!_canMatch) return false;
			if (Lookup(key)?.Contains(query, StringComparison.OrdinalIgnoreCase) == true) return true;
			return key.EndsWith(" Name", StringComparison.Ordinal) &&
				Lookup(key[..^5] + " ShortName")?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
		}
	}
}
