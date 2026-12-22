using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
#if SPT_5_0_IL2CPP
using GameTask = Il2CppSystem.Threading.Tasks.Task;
#else
using GameTask = System.Threading.Tasks.Task;
#endif
using EFT.HandBook;
using EFT.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace SearchBarExtended.Patch
{
	[HarmonyPatch(typeof(RagfairCategoriesPanel), nameof(RagfairCategoriesPanel.Close))]
	internal static class RagfairCategorySearchHistoryClosePatch
	{
		private static void Prefix(RagfairCategoriesPanel __instance)
		{
			CategorySearchHistoryManager.BeforeDerivedClose(__instance);
		}

		private static Exception Finalizer(RagfairCategoriesPanel __instance, Exception __exception)
		{
			CategorySearchHistoryManager.AfterDerivedClose(__instance);
			return __exception;
		}
	}

	[HarmonyPatch]
	internal static class RagfairCategorySearchHistoryShowPatch
	{
		private static MethodBase TargetMethod()
		{
			return CategorySearchHistoryManager.FindTaskShow(typeof(RagfairCategoriesPanel));
		}

		private static void Postfix(RagfairCategoriesPanel __instance, GameTask __result)
		{
			CategorySearchHistoryManager.RestoreWhenReady(__instance, __result);
		}
	}

	[HarmonyPatch]
	internal static class HandbookCategorySearchHistoryShowPatch
	{
		private static MethodBase TargetMethod()
		{
			return CategorySearchHistoryManager.FindTaskShow(typeof(HandbookCategoriesPanel));
		}

		private static void Postfix(HandbookCategoriesPanel __instance, GameTask __result)
		{
			CategorySearchHistoryManager.RestoreWhenReady(__instance, __result);
		}
	}

	[HarmonyPatch]
	internal static class BuildsCategorySearchHistoryShowPatch
	{
		private static MethodBase TargetMethod()
		{
			return CategorySearchHistoryManager.FindTaskShow(typeof(BuildsCategoriesPanel));
		}

		private static void Postfix(BuildsCategoriesPanel __instance, GameTask __result)
		{
			CategorySearchHistoryManager.RestoreWhenReady(__instance, __result);
		}
	}

	internal static class CategorySearchHistoryManager
	{
		private static readonly GameMember _searchInputField = GameMember.Find(typeof(BrowseCategoriesPanel), "SearchInputField");
		private static readonly HashSet<BrowseCategoriesPanel> _derivedCloseInProgress = new HashSet<BrowseCategoriesPanel>();
		private static string _fleaHistory = string.Empty;
		private static string _handbookHistory = string.Empty;
		private static string _buildsHistory = string.Empty;

		internal static MethodBase FindTaskShow(Type panelType)
		{
			MethodInfo[] methods = panelType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
			for (int i = 0; i < methods.Length; i++)
			{
				MethodInfo method = methods[i];
				if (method.Name == "Show" && typeof(GameTask).IsAssignableFrom(method.ReturnType))
				{
					return method;
				}
			}
			return null;
		}

		internal static void BeforeDerivedClose(BrowseCategoriesPanel panel)
		{
			if (panel == null) return;
			Store(panel, GetInputText(panel));
			_derivedCloseInProgress.Add(panel);
		}

		internal static void BeforeBaseClose(BrowseCategoriesPanel panel)
		{
			if (panel == null) return;
			if (_derivedCloseInProgress.Remove(panel)) return;
			Store(panel, GetInputText(panel));
		}

		internal static void AfterDerivedClose(BrowseCategoriesPanel panel)
		{
			if (panel != null) _derivedCloseInProgress.Remove(panel);
		}

		internal static void RestoreWhenReady(BrowseCategoriesPanel panel, GameTask task)
		{
			SearchBarExtendedPlugin plugin = SearchBarExtendedPlugin.Instance;
			if (panel == null || plugin == null) return;
			plugin.RunCoroutine(RestoreAfterShow(panel, task));
		}

		internal static void OnSettingsChanged()
		{
			if (!Settings.IsKeepFleaSearchHistoryEnabled) _fleaHistory = string.Empty;
			if (!Settings.IsKeepHandbookSearchHistoryEnabled) _handbookHistory = string.Empty;
			if (!Settings.IsKeepBuildsSearchHistoryEnabled) _buildsHistory = string.Empty;
		}

		internal static void Shutdown()
		{
			_fleaHistory = string.Empty;
			_handbookHistory = string.Empty;
			_buildsHistory = string.Empty;
			_derivedCloseInProgress.Clear();
		}

		private static IEnumerator RestoreAfterShow(BrowseCategoriesPanel panel, GameTask task)
		{
			while (task != null && !task.IsCompleted) yield return null;
			if (task != null && (task.IsCanceled || task.IsFaulted)) yield break;
			if (panel == null || !panel.gameObject.activeInHierarchy || !Settings.IsModEnabled) yield break;
			TMP_InputField input = GetInput(panel);
			if (input == null || input.isFocused) yield break;
			if (!ShouldKeep(panel)) SetInputText(panel, string.Empty);
			else if (string.IsNullOrEmpty(input.text)) SetInputText(panel, GetStored(panel));
		}

		private static void Store(BrowseCategoriesPanel panel, string value)
		{
			value = value ?? string.Empty;
			if (RuntimeCompat.As<RagfairCategoriesPanel>(panel) != null)
			{
				_fleaHistory = Settings.IsKeepFleaSearchHistoryEnabled ? value : string.Empty;
			}
			else if (RuntimeCompat.As<HandbookCategoriesPanel>(panel) != null)
			{
				_handbookHistory = Settings.IsKeepHandbookSearchHistoryEnabled ? value : string.Empty;
			}
			else if (RuntimeCompat.As<BuildsCategoriesPanel>(panel) != null)
			{
				_buildsHistory = Settings.IsKeepBuildsSearchHistoryEnabled ? value : string.Empty;
			}
		}

		private static bool ShouldKeep(BrowseCategoriesPanel panel)
		{
			if (RuntimeCompat.As<RagfairCategoriesPanel>(panel) != null) return Settings.IsKeepFleaSearchHistoryEnabled;
			if (RuntimeCompat.As<HandbookCategoriesPanel>(panel) != null) return Settings.IsKeepHandbookSearchHistoryEnabled;
			if (RuntimeCompat.As<BuildsCategoriesPanel>(panel) != null) return Settings.IsKeepBuildsSearchHistoryEnabled;
			return false;
		}

		private static string GetStored(BrowseCategoriesPanel panel)
		{
			if (RuntimeCompat.As<RagfairCategoriesPanel>(panel) != null) return _fleaHistory;
			if (RuntimeCompat.As<HandbookCategoriesPanel>(panel) != null) return _handbookHistory;
			if (RuntimeCompat.As<BuildsCategoriesPanel>(panel) != null) return _buildsHistory;
			return string.Empty;
		}

		private static string GetInputText(BrowseCategoriesPanel panel)
		{
			TMP_InputField input = GetInput(panel);
			return input != null ? input.text ?? string.Empty : string.Empty;
		}

		private static void SetInputText(BrowseCategoriesPanel panel, string value)
		{
			TMP_InputField input = GetInput(panel);
			value = value ?? string.Empty;
			if (input != null && !string.Equals(input.text, value, StringComparison.Ordinal))
			{
				input.text = value;
			}
		}

		private static TMP_InputField GetInput(BrowseCategoriesPanel panel)
		{
			return panel != null && _searchInputField != null ? _searchInputField.GetValue(panel) as TMP_InputField : null;
		}
	}
}
