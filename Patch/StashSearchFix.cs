using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace SearchBarExtended.Patch
{
#if !SPT_3_11
	[HarmonyPatch]
	internal static class StashSearchWindowHistoryShowPatch
	{
		private static MethodBase TargetMethod()
		{
			MethodInfo[] methods = typeof(StashSearchWindow).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
			for (int i = 0; i < methods.Length; i++)
			{
				if (methods[i].Name == "Show") return methods[i];
			}
			return null;
		}

		private static void Prefix()
		{
			StashSearchWindowSearchPatch.BeginOpen();
		}

		private static void Postfix(StashSearchWindow __instance)
		{
			StashSearchWindowSearchPatch.CompleteOpen(__instance);
		}

		private static Exception Finalizer(Exception __exception)
		{
			if (__exception != null) StashSearchWindowSearchPatch.AbortOpen();
			return __exception;
		}
	}

	[HarmonyPatch]
	internal static class StashSearchWindowSearchPatch
	{
		private static readonly FieldInfo _matchingTemplatesField = FindInstanceField(typeof(List<MongoID>), "list_2", "_textSearchTemplates");
		private static readonly FieldInfo _searchTextField = FindInstanceField(typeof(string), "string_3", "_textSearch");
		private static readonly FieldInfo _searchInputField = AccessTools.Field(typeof(StashSearchWindow), "_searchField");
		private static readonly MethodInfo _originalSearchMethod =
			AccessTools.Method(typeof(StashSearchWindow), "method_25", new[] { typeof(string) }) ??
			AccessTools.Method(typeof(StashSearchWindow), "SearchTextChangeHandler", new[] { typeof(string) });
		private static readonly Dictionary<StashSearchWindow, int> _versions = new Dictionary<StashSearchWindow, int>();
		private static readonly List<TemplateSearchEntry> _entries = new List<TemplateSearchEntry>();
		private static int _nextVersion;
		private static int _indexedTemplateCount = -1;
		private static bool _indexErrorLogged;
		private static bool _runtimeErrorLogged;
		private static string _searchHistory = string.Empty;
		[ThreadStatic]
		private static bool _allowOriginal;
		[ThreadStatic]
		private static int _openingDepth;

		private static bool Prepare()
		{
			bool available = _matchingTemplatesField != null && _searchTextField != null && _originalSearchMethod != null;
			if (!available)
			{
				SearchBarExtendedPlugin.LogError("Stash search fields were not found; the game's original stash search will be used.");
			}
			return available;
		}

		private static MethodBase TargetMethod()
		{
			return _originalSearchMethod;
		}

		private static bool Prefix(StashSearchWindow __instance, string text)
		{
			if (_openingDepth == 0)
			{
				_searchHistory = Settings.IsKeepStashSearchHistoryEnabled ? text ?? string.Empty : string.Empty;
			}
			if (_allowOriginal || !Settings.IsStashSearchFixEnabled || __instance == null)
			{
				return true;
			}

			Schedule(__instance, text ?? string.Empty);
			return false;
		}

		internal static void ClearCache()
		{
			_entries.Clear();
			_indexedTemplateCount = -1;
			_indexErrorLogged = false;
			_runtimeErrorLogged = false;
		}

		internal static void BeginOpen()
		{
			_openingDepth++;
		}

		internal static void CompleteOpen(StashSearchWindow window)
		{
			if (_openingDepth > 0) _openingDepth--;
			if (_openingDepth != 0 || window == null || !Settings.IsKeepStashSearchHistoryEnabled) return;
			TMP_InputField input = _searchInputField != null ? _searchInputField.GetValue(window) as TMP_InputField : null;
			if (input != null && !string.Equals(input.text, _searchHistory, StringComparison.Ordinal))
			{
				input.text = _searchHistory;
			}
		}

		internal static void AbortOpen()
		{
			_openingDepth = 0;
		}

		internal static void OnSettingsChanged()
		{
			if (Settings.IsKeepStashSearchHistoryEnabled) return;
			_searchHistory = string.Empty;
			StashSearchWindow[] windows = Resources.FindObjectsOfTypeAll<StashSearchWindow>();
			for (int i = 0; i < windows.Length; i++)
			{
				StashSearchWindow window = windows[i];
				if (window == null || !window.gameObject.activeInHierarchy) continue;
				TMP_InputField input = _searchInputField != null ? _searchInputField.GetValue(window) as TMP_InputField : null;
				if (input != null && !string.IsNullOrEmpty(input.text)) input.text = string.Empty;
			}
		}

		internal static void Shutdown()
		{
			_versions.Clear();
			_searchHistory = string.Empty;
			_openingDepth = 0;
			ClearCache();
		}

		private static void Schedule(StashSearchWindow window, string text)
		{
			PruneDestroyedWindows();
			int version = ++_nextVersion;
			_versions[window] = version;
			if (string.IsNullOrEmpty(text))
			{
				ApplySearch(window, text, version);
				return;
			}

			SearchBarExtendedPlugin plugin = SearchBarExtendedPlugin.Instance;
			if (plugin == null)
			{
				ApplySearch(window, text, version);
				return;
			}
			plugin.StartCoroutine(ApplySearchDelayed(window, text, version));
		}

		private static IEnumerator ApplySearchDelayed(StashSearchWindow window, string text, int version)
		{
			yield return new WaitForSecondsRealtime(Settings.StashSearchDebounceSecondsValue);
			int currentVersion;
			if (window == null || !_versions.TryGetValue(window, out currentVersion) || currentVersion != version)
			{
				yield break;
			}

			string query = (text ?? string.Empty).ToLowerInvariant();
			List<MongoID> matches;
			try
			{
				matches = _matchingTemplatesField.GetValue(window) as List<MongoID>;
				if (matches == null)
				{
					throw new InvalidOperationException("The stash matching-template list is unavailable.");
				}
				EnsureIndex();
				matches.Clear();
				_searchTextField.SetValue(window, query);
			}
			catch (Exception ex)
			{
				FallbackToOriginal(window, text, ex);
				yield break;
			}

			for (int i = 0; i < _entries.Count; i++)
			{
				if (!_versions.TryGetValue(window, out currentVersion) || currentVersion != version)
				{
					yield break;
				}
				TemplateSearchEntry entry = _entries[i];
				if (entry.IdText == query ||
					PinyinSearch.Matches(entry.Name, query) ||
					PinyinSearch.Matches(entry.ShortName, query))
				{
					matches.Add(entry.TemplateId);
				}
				if ((i & 127) == 127)
				{
					yield return null;
				}
			}
			if (window != null && _versions.TryGetValue(window, out currentVersion) && currentVersion == version)
			{
				window.ItemsUpdateRequired = true;
			}
		}

		private static void ApplySearch(StashSearchWindow window, string text, int version)
		{
			int currentVersion;
			if (window == null || !_versions.TryGetValue(window, out currentVersion) || currentVersion != version)
			{
				return;
			}

			try
			{
				string query = (text ?? string.Empty).ToLowerInvariant();
				List<MongoID> matches = _matchingTemplatesField.GetValue(window) as List<MongoID>;
				if (matches == null)
				{
					throw new InvalidOperationException("The stash matching-template list is unavailable.");
				}

				matches.Clear();
				_searchTextField.SetValue(window, query);
				if (!string.IsNullOrEmpty(query))
				{
					EnsureIndex();
					for (int i = 0; i < _entries.Count; i++)
					{
						TemplateSearchEntry entry = _entries[i];
						if (entry.IdText == query ||
							PinyinSearch.Matches(entry.Name, query) ||
							PinyinSearch.Matches(entry.ShortName, query))
						{
							matches.Add(entry.TemplateId);
						}
					}
				}
				window.ItemsUpdateRequired = true;
			}
			catch (Exception ex)
			{
				FallbackToOriginal(window, text, ex);
			}
		}

		private static void EnsureIndex()
		{
#if SPT_4_1
			ItemFactory factory = Singleton<ItemFactory>.Instance;
#else
			ItemFactoryClass factory = Singleton<ItemFactoryClass>.Instance;
#endif
			if (factory == null || factory.ItemTemplates == null)
			{
				throw new InvalidOperationException("The item-template database is not initialized.");
			}
			if (_indexedTemplateCount == factory.ItemTemplates.Count)
			{
				return;
			}

			_entries.Clear();
			foreach (KeyValuePair<MongoID, ItemTemplate> pair in factory.ItemTemplates)
			{
				try
				{
					ItemTemplate template = pair.Value;
					if (template == null)
					{
						continue;
					}
					_entries.Add(new TemplateSearchEntry(
						template._id,
						pair.Key.ToString().ToLowerInvariant(),
						template.NameLocalizationKey.Localized(EStringCase.Lower) ?? string.Empty,
						template.ShortNameLocalizationKey.Localized(EStringCase.Lower) ?? string.Empty));
				}
				catch (Exception ex)
				{
					if (!_indexErrorLogged)
					{
						_indexErrorLogged = true;
						SearchBarExtendedPlugin.LogError("One stash template could not be indexed; later template errors will be suppressed. " + ex);
					}
				}
			}
			_indexedTemplateCount = factory.ItemTemplates.Count;
		}

		private static FieldInfo FindInstanceField(Type fieldType, params string[] preferredNames)
		{
			for (int i = 0; i < preferredNames.Length; i++)
			{
				FieldInfo preferred = AccessTools.Field(typeof(StashSearchWindow), preferredNames[i]);
				if (preferred != null && fieldType.IsAssignableFrom(preferred.FieldType)) return preferred;
			}
			FieldInfo[] fields = typeof(StashSearchWindow).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			for (int i = 0; i < fields.Length; i++)
			{
				if (fieldType.IsAssignableFrom(fields[i].FieldType)) return fields[i];
			}
			return null;
		}

		private static void FallbackToOriginal(StashSearchWindow window, string text, Exception exception)
		{
			if (!_runtimeErrorLogged)
			{
				_runtimeErrorLogged = true;
				SearchBarExtendedPlugin.LogError("Optimized stash search failed; falling back to the game's original search. " + exception);
			}
			if (window == null || _originalSearchMethod == null)
			{
				return;
			}
			_allowOriginal = true;
			try
			{
				_originalSearchMethod.Invoke(window, new object[] { text ?? string.Empty });
			}
			catch (Exception fallbackException)
			{
				SearchBarExtendedPlugin.LogError("The original stash search fallback also failed. " + fallbackException);
			}
			finally
			{
				_allowOriginal = false;
			}
		}

		private static void PruneDestroyedWindows()
		{
			if (_versions.Count == 0)
			{
				return;
			}
			List<StashSearchWindow> destroyed = null;
			foreach (StashSearchWindow window in _versions.Keys)
			{
				if (window != null)
				{
					continue;
				}
				if (destroyed == null) destroyed = new List<StashSearchWindow>();
				destroyed.Add(window);
			}
			if (destroyed == null) return;
			for (int i = 0; i < destroyed.Count; i++) _versions.Remove(destroyed[i]);
		}

		private struct TemplateSearchEntry
		{
			internal readonly MongoID TemplateId;
			internal readonly string IdText;
			internal readonly string Name;
			internal readonly string ShortName;

			internal TemplateSearchEntry(MongoID templateId, string idText, string name, string shortName)
			{
				TemplateId = templateId;
				IdText = idText ?? string.Empty;
				Name = name ?? string.Empty;
				ShortName = shortName ?? string.Empty;
			}
		}
	}
#endif
}
