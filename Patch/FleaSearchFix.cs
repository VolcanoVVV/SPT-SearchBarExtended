using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.HandBook;
using EFT.UI;
using HarmonyLib;
#if SPT_5_0_IL2CPP
using CategoryNode = EFT.HandBook.HandbookNode;
using CategoryNodes = EFT.HandBook.HandbookNodes;
using GameTask = Il2CppSystem.Threading.Tasks.Task;
#elif SPT_3_11
using CategoryNode = EntityNodeClass;
using CategoryNodes = GClass3865;
using GameTask = System.Threading.Tasks.Task;
#elif SPT_4_1
using CategoryNode = EFT.HandBook.HandbookNode;
using CategoryNodes = EFT.HandBook.HandbookNodes;
using GameTask = System.Threading.Tasks.Task;
#else
using CategoryNode = EntityNodeClass;
using CategoryNodes = GClass1625;
using GameTask = System.Threading.Tasks.Task;
#endif

namespace SearchBarExtended.Patch
{
	[HarmonyPatch(typeof(BrowseCategoriesPanel), nameof(BrowseCategoriesPanel.Show))]
	internal static class BrowseCategoriesPanelPinyinWarmupPatch
	{
		private static void Postfix(BrowseCategoriesPanel __instance, CategoryNodes nodes)
		{
			if (!CategorySearchScope.IsEnabled(__instance) ||
#if SPT_5_0_IL2CPP
				(!Settings.IsPinyinSearchEnabled && LanguageSearch.Rules == SearchRules.None) ||
#else
				!Settings.IsPinyinSearchEnabled ||
#endif
				nodes == null ||
				SearchBarExtendedPlugin.Instance == null)
			{
				return;
			}
			SearchBarExtendedPlugin.Instance.RunCoroutine(WarmIndex(nodes));
		}

		private static IEnumerator WarmIndex(CategoryNodes nodes)
		{
			List<CategoryNode> pending = new List<CategoryNode>();
			HashSet<CategoryNode> visited = new HashSet<CategoryNode>();
			foreach (CategoryNode node in nodes.Values)
			{
				if (node != null) pending.Add(node);
			}

			int processed = 0;
			while (pending.Count > 0)
			{
				int lastIndex = pending.Count - 1;
				CategoryNode node = pending[lastIndex];
				pending.RemoveAt(lastIndex);
				if (node == null || !visited.Add(node)) continue;
				if (node.Data != null && node.Data.Name != null)
				{
					PinyinSearch.WarmText(node.Data.Name.Localized(null));
				}
				if (node.Children != null)
				{
					foreach (CategoryNode child in node.Children)
					{
						if (child != null) pending.Add(child);
					}
				}
				processed++;
				if ((processed & 63) == 0) yield return null;
			}
		}
	}

	/// <summary>
	/// The game hard-codes a three-character threshold inside an async state machine.
	/// Patching that MoveNext method is unsafe with the HarmonyX version shipped by this
	/// client, so eligible short queries are padded only for the game-internal call and
	/// trimmed again by the search predicate.
	/// </summary>
	[HarmonyPatch(typeof(BrowseCategoriesPanel), nameof(BrowseCategoriesPanel.Filter), new[] { typeof(string) })]
	internal static class BrowseCategoriesPanelFilterPatch
	{
		private static void Prefix(BrowseCategoriesPanel __instance, ref string value, out bool __state)
		{
			CategorySearchHighlightManager.SetQuery(__instance, value);
			__state = CategorySearchScope.IsEnabled(__instance);
			CategorySearchScope.Active = __state;
			CategorySearchScope.DebounceSeconds = CategorySearchScope.GetDebounceSeconds(__instance);
			if (!__state || string.IsNullOrEmpty(value) || value.StartsWith("#", StringComparison.Ordinal))
			{
				return;
			}

			int configuredMinimum = CategorySearchScope.GetMinimumLength(__instance, value);
			if (value.Length >= configuredMinimum && value.Length < 3)
			{
				value = value.PadRight(3, ' ');
			}
		}

		private static void Postfix(BrowseCategoriesPanel __instance, GameTask __result, bool __state)
		{
			if (__state)
			{
				CategorySearchScope.Clear();
				if (__result != null && SearchBarExtendedPlugin.Instance != null)
				{
					SearchBarExtendedPlugin.Instance.RunCoroutine(RefreshHighlightAfterFilter(__instance, __result));
				}
			}
		}

		private static IEnumerator RefreshHighlightAfterFilter(BrowseCategoriesPanel panel, GameTask task)
		{
			while (!task.IsCompleted) yield return null;
			if (!task.IsCanceled && !task.IsFaulted)
			{
				CategorySearchHighlightManager.RefreshPanel(panel);
			}
		}

		private static Exception Finalizer(Exception __exception)
		{
			CategorySearchScope.Clear();
			return __exception;
		}

	}

	[HarmonyPatch]
	internal static class BrowseCategoriesPanelSearchPredicatePatch
	{
#if SPT_5_0_IL2CPP
		private static readonly Type _predicateType = FindPredicateType();
		private static readonly GameMember _panelMember = GameMember.Find(_predicateType, "__4__this");
		private static readonly GameMember _queryMember = GameMember.Find(_predicateType, "query");

		private static bool Prepare()
		{
			bool available = _predicateType != null && _panelMember != null && _queryMember != null && TargetMethod() != null;
			if (!available)
			{
				SearchBarExtendedPlugin.LogError("The category-search predicate could not be resolved; extended category matching will be disabled.");
			}
			return available;
		}

		private static MethodBase TargetMethod()
		{
			return _predicateType != null ? AccessTools.Method(_predicateType, "_Filter_b__1", new[] { typeof(CategoryNode) }) : null;
		}

		private static void Postfix(object __instance, CategoryNode x, ref bool __result)
		{
			// Keep native SearchQuery token matches and only supplement missed names.
			if (__result || x == null || __instance == null) return;
			SearchQuery searchQuery = _queryMember.GetValue(__instance) as SearchQuery;
			string query = searchQuery?._text?.Trim();
			if (string.IsNullOrEmpty(query) || query[0] == '#' ||
				(query.Length >= 3 && !Settings.IsPinyinSearchEnabled && LanguageSearch.Rules == SearchRules.None)) return;

			BrowseCategoriesPanel panel = _panelMember.GetValue(__instance) as BrowseCategoriesPanel;
			if (panel == null || !CategorySearchScope.IsEnabled(panel) ||
				query.Length < CategorySearchScope.GetMinimumLength(panel, query) || !panel.Allowed(x)) return;
			string name = x.Data?.Name;
			if (name != null) __result = PinyinSearch.Matches(name.Localized(null), query) || EnglishNames.Matches(name, query);
		}

		private static Type FindPredicateType()
		{
			Type[] nestedTypes = typeof(BrowseCategoriesPanel).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
			for (int i = 0; i < nestedTypes.Length; i++)
			{
				Type nested = nestedTypes[i];
				if (GameMember.Find(nested, "__4__this") != null &&
					GameMember.Find(nested, "query") != null &&
					AccessTools.Method(nested, "_Filter_b__1", new[] { typeof(CategoryNode) }) != null)
				{
					return nested;
				}
			}
			return null;
		}
#else
		private static readonly Type _predicateType = FindPredicateType();
		private static readonly FieldInfo _panelField = FindField(_predicateType, typeof(BrowseCategoriesPanel), "browseCategoriesPanel_0");
		private static readonly FieldInfo _valueField = FindField(_predicateType, typeof(string), "value");

		private static bool Prepare()
		{
			bool available = _predicateType != null && _panelField != null && _valueField != null && TargetMethod() != null;
			if (!available)
			{
				SearchBarExtendedPlugin.LogError("The category-search predicate could not be resolved; extended category matching will be disabled.");
			}
			return available;
		}

		private static MethodBase TargetMethod()
		{
			return _predicateType != null ? AccessTools.Method(_predicateType, "method_1", new[] { typeof(CategoryNode) }) : null;
		}

		private static bool Prefix(object __instance, CategoryNode x, ref bool __result)
		{
			BrowseCategoriesPanel panel = __instance != null && _panelField != null
				? _panelField.GetValue(__instance) as BrowseCategoriesPanel
				: null;
			if (!CategorySearchScope.IsEnabled(panel))
			{
				return true;
			}

			string paddedValue = _valueField != null ? _valueField.GetValue(__instance) as string : null;
			string query = string.IsNullOrEmpty(paddedValue) ? string.Empty : paddedValue.TrimEnd();
			string localizedName = x != null && x.Data != null && x.Data.Name != null
				? x.Data.Name.Localized(null)
				: null;
			__result = x != null && panel.Allowed(x) && !string.IsNullOrEmpty(query) &&
				PinyinSearch.Matches(localizedName, query);
			return false;
		}

		private static Type FindPredicateType()
		{
			Type[] nestedTypes = typeof(BrowseCategoriesPanel).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
			for (int i = 0; i < nestedTypes.Length; i++)
			{
				Type nested = nestedTypes[i];
				if (FindField(nested, typeof(BrowseCategoriesPanel), "browseCategoriesPanel_0") != null &&
					FindField(nested, typeof(string), "value") != null &&
					AccessTools.Method(nested, "method_1", new[] { typeof(CategoryNode) }) != null)
				{
					return nested;
				}
			}
			return null;
		}

		private static FieldInfo FindField(Type type, Type fieldType, string preferredName)
		{
			if (type == null) return null;
			FieldInfo preferred = type.GetField(preferredName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (preferred != null && fieldType.IsAssignableFrom(preferred.FieldType)) return preferred;
			FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			for (int i = 0; i < fields.Length; i++)
			{
				if (fieldType.IsAssignableFrom(fields[i].FieldType)) return fields[i];
			}
			return null;
		}
#endif
	}

	/// <summary>
	/// Delay(float) lives in a utility assembly that is not a direct compile-time reference.
	/// Resolve it at runtime and alter it only while BrowseCategoriesPanel.Filter is initially
	/// entering the flea-market async state machine.
	/// </summary>
	[HarmonyPatch]
	internal static class FleaSearchDelayPatch
	{
		private static bool Prepare()
		{
			bool available = AccessTools.TypeByName("TasksExtensions") != null;
			if (!available)
			{
				SearchBarExtendedPlugin.LogError("Could not locate TasksExtensions; flea search will use the game's one-second delay.");
			}
			return available;
		}

		private static MethodBase TargetMethod()
		{
			Type type = AccessTools.TypeByName("TasksExtensions");
			MethodInfo method = type != null ? AccessTools.Method(type, "Delay", new[] { typeof(float) }) : null;
			return method;
		}

		private static void Prefix(ref float __0)
		{
			if (CategorySearchScope.Active)
			{
				__0 = CategorySearchScope.DebounceSeconds;
				CategorySearchScope.Clear();
			}
		}
	}

	internal static class CategorySearchScope
	{
		[ThreadStatic]
		internal static bool Active;

		[ThreadStatic]
		internal static float DebounceSeconds;

		internal static bool IsEnabled(BrowseCategoriesPanel panel)
		{
			if (RuntimeCompat.As<RagfairCategoriesPanel>(panel) != null)
			{
				return Settings.IsFleaSearchFixEnabled;
			}
			return (RuntimeCompat.As<HandbookCategoriesPanel>(panel) != null || RuntimeCompat.As<BuildsCategoriesPanel>(panel) != null) &&
				Settings.IsHandbookSearchFixEnabled;
		}

		internal static int GetMinimumLength(BrowseCategoriesPanel panel, string query)
		{
			return RuntimeCompat.As<RagfairCategoriesPanel>(panel) != null
				? Settings.GetFleaSearchMinLength(query)
				: Settings.GetHandbookSearchMinLength(query);
		}

		internal static float GetDebounceSeconds(BrowseCategoriesPanel panel)
		{
			return RuntimeCompat.As<RagfairCategoriesPanel>(panel) != null
				? Settings.FleaSearchDebounceSecondsValue
				: Settings.HandbookSearchDebounceSecondsValue;
		}

		internal static void Clear()
		{
			Active = false;
			DebounceSeconds = 0f;
		}
	}
}
