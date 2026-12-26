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
#if SPT_5_0_IL2CPP
using TemplateIdList = Il2CppSystem.Collections.Generic.List<EFT.MongoID>;
#else
using TemplateIdList = System.Collections.Generic.List<EFT.MongoID>;
#endif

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
#if SPT_5_0_IL2CPP
		private static readonly GameMember _matchingTemplatesField = GameMember.Find(typeof(StashSearchWindow), "_textSearchTemplates");
		private static readonly GameMember _searchTextField = GameMember.Find(typeof(StashSearchWindow), "_textSearch");
		private static readonly GameMember _searchInputField = GameMember.Find(typeof(StashSearchWindow), "_searchField");
		private static readonly MethodInfo _originalSearchMethod = AccessTools.Method(typeof(StashSearchWindow), "SearchTextChangeHandler", new[] { typeof(string) });
#else
		private static readonly FieldInfo _matchingTemplatesField = FindInstanceField(typeof(TemplateIdList), "list_2", "_textSearchTemplates");
		private static readonly FieldInfo _searchTextField = FindInstanceField(typeof(string), "string_3", "_textSearch");
		private static readonly FieldInfo _searchInputField = AccessTools.Field(typeof(StashSearchWindow), "_searchField");
		private static readonly MethodInfo _originalSearchMethod =
			AccessTools.Method(typeof(StashSearchWindow), "method_25", new[] { typeof(string) }) ??
			AccessTools.Method(typeof(StashSearchWindow), "SearchTextChangeHandler", new[] { typeof(string) });
#endif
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
			if (_allowOriginal || !Settings.IsStashSearchFixEnabled || __instance == null || SearchBarExtendedPlugin.Instance == null)
			{
				return true;
			}

			Schedule(__instance, text ?? string.Empty);
			return false;
		}

		private static void ClearCache()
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
			if (input == null) return;

			string currentText = input.text ?? string.Empty;
			if (!string.IsNullOrEmpty(currentText))
			{
				// UIFixes and similar mods can intentionally prefill the field from their own
				// StashSearchWindow.Show postfix. Preserve that value regardless of Harmony
				// postfix order instead of overwriting it with our previous search history.
				_searchHistory = currentText;
				return;
			}

			if (!string.IsNullOrEmpty(_searchHistory))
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
			if (!Settings.IsKeepStashSearchHistoryEnabled) _searchHistory = string.Empty;

			// Invalidate work using the previous index, without clearing a live input.
			var windows = new List<StashSearchWindow>(_versions.Keys);
			_versions.Clear();
			ClearCache();
			foreach (StashSearchWindow window in windows)
			{
				if (window == null || !window.gameObject.activeInHierarchy) continue;
				TMP_InputField input = _searchInputField?.GetValue(window) as TMP_InputField;
				if (input == null || string.IsNullOrEmpty(input.text)) continue;
				if (Settings.IsStashSearchFixEnabled) Schedule(window, input.text);
				else InvokeOriginal(window, input.text);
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
				Commit(window, text, null);
				return;
			}
			SearchBarExtendedPlugin.Instance.RunCoroutine(ApplySearchDelayed(window, text, version));
		}

		private static bool IsCurrent(StashSearchWindow window, int version)
		{
			int current;
			return window != null && _versions.TryGetValue(window, out current) && current == version;
		}

		private static IEnumerator ApplySearchDelayed(StashSearchWindow window, string text, int version)
		{
			yield return new WaitForSecondsRealtime(Settings.StashSearchDebounceSecondsValue);
			if (!IsCurrent(window, version)) yield break;
			try
			{
				EnsureIndex();
			}
			catch (Exception ex)
			{
				FallbackToOriginal(window, text, ex);
				yield break;
			}

			// Never expose a partially scanned result to the game or a newer query.
			string query = text.ToLowerInvariant();
			var pending = new List<MongoID>();
			for (int i = 0; i < _entries.Count; i++)
			{
				TemplateSearchEntry entry = _entries[i];
				if (entry.IdText == query ||
#if SPT_5_0_IL2CPP
					EnglishNames.Matches(entry.IdText + " Name", query) ||
#endif
					PinyinSearch.Matches(entry.Name, query) ||
					PinyinSearch.Matches(entry.ShortName, query))
				{
					pending.Add(entry.TemplateId);
				}
				if ((i & 127) == 127)
				{
					yield return null;
					if (!IsCurrent(window, version)) yield break;
				}
			}
			Commit(window, text, pending);
		}

		private static void Commit(StashSearchWindow window, string text, List<MongoID> pending)
		{
			try
			{
				TemplateIdList matches = _matchingTemplatesField.GetValue(window) as TemplateIdList;
				if (matches == null)
				{
					throw new InvalidOperationException("The stash matching-template list is unavailable.");
				}

				matches.Clear();
				if (pending != null)
				{
					foreach (MongoID id in pending) matches.Add(id);
				}
				_searchTextField.SetValue(window, text.ToLowerInvariant());
				window.ItemsUpdateRequired = true;
			}
			catch (Exception ex)
			{
				FallbackToOriginal(window, text, ex);
			}
		}

		private static void EnsureIndex()
		{
#if SPT_4_1 || SPT_5_0_IL2CPP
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
			foreach (var pair in factory.ItemTemplates)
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
			InvokeOriginal(window, text);
		}

		private static void InvokeOriginal(StashSearchWindow window, string text)
		{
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
