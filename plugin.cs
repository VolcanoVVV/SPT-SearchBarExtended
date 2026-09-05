using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using SearchBarExtended.Patch;

namespace SearchBarExtended
{
	[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
	public sealed class SearchBarExtendedPlugin : BaseUnityPlugin
	{
		internal const string PluginGuid = "com.Volcano.searchbarextended";
		internal const string PluginName = "Volcano-SearchBarExtended 火山家的搜索栏修复&拓展";
		internal const string PluginVersion = "1.5.0";

		internal static SearchBarExtendedPlugin Instance { get; private set; }

		private Harmony _harmony;

		internal static void LogInfo(string message)
		{
			Instance?.Logger.LogInfo(message);
		}

		internal static void LogError(string message)
		{
			Instance?.Logger.LogError(message);
		}

		private void Awake()
		{
			Instance = this;
			try
			{
				Settings.Bind(Config);
				Config.SettingChanged += OnSettingChanged;
			}
			catch (Exception ex)
			{
				Logger.LogError("SearchBarExtended settings bind failed: " + ex);
			}

			try
			{
				if (Settings.IsPinyinSearchEnabled)
				{
					PinyinSearch.Initialize();
				}
				_harmony = new Harmony(PluginGuid);
				ApplyPatchesIndividually();
				Logger.LogInfo(string.Format(
					"SearchBarExtended {0} loaded. Flea min length: CJK={1}, Latin={2}, debounce={3:0.00}s.",
					PluginVersion,
					Settings.FleaSearchCjkMinLengthValue,
					Settings.FleaSearchLatinMinLengthValue,
					Settings.FleaSearchDebounceSecondsValue));
			}
			catch (Exception ex)
			{
				Logger.LogError("SearchBarExtended patch initialization failed: " + ex);
			}
		}

		private void ApplyPatchesIndividually()
		{
			Type[] patchTypes =
			{
				typeof(CategoryNodeHighlightPatch),
				 typeof(CategorySearchHighlightClosePatch),
				typeof(RagfairCategorySearchHistoryClosePatch),
				typeof(RagfairCategorySearchHistoryShowPatch),
				typeof(HandbookCategorySearchHistoryShowPatch),
				typeof(BuildsCategorySearchHistoryShowPatch),
				typeof(BrowseCategoriesPanelPinyinWarmupPatch),
				typeof(BrowseCategoriesPanelFilterPatch),
				typeof(BrowseCategoriesPanelSearchPredicatePatch),
				typeof(FleaSearchDelayPatch),
#if !SPT_3_11
				typeof(StashSearchWindowSearchPatch),
				typeof(StashSearchWindowHistoryShowPatch),
#endif
				typeof(QuestsListViewShowPatch),
				typeof(QuestSearchFilterClosePatch),
				typeof(QuestSearchFilterVisibilityPatch),
				typeof(QuestListItemHighlightPatch),
				typeof(QuestViewHighlightPatch),
				typeof(NotesTaskDescriptionHighlightPatch),
				typeof(QuestObjectiveViewHighlightPatch)
			};

			for (int i = 0; i < patchTypes.Length; i++)
			{
				Type patchType = patchTypes[i];
				try
				{
					_harmony.CreateClassProcessor(patchType).Patch();
					Logger.LogInfo("Applied patch: " + patchType.Name);
				}
				catch (Exception ex)
				{
					Logger.LogError("Failed to apply patch " + patchType.Name + ": " + ex);
				}
			}
		}

		private void OnSettingChanged(object sender, SettingChangedEventArgs args)
		{
			try
			{
				PinyinSearch.ClearCache();
#if !SPT_3_11
				StashSearchWindowSearchPatch.ClearCache();
				StashSearchWindowSearchPatch.OnSettingsChanged();
#endif
				CategorySearchHistoryManager.OnSettingsChanged();
				CategorySearchHighlightManager.OnSettingsChanged();
				QuestSearchFilterManager.OnSettingsChanged();
			}
			catch (Exception ex)
			{
				Logger.LogError("SearchBarExtended setting refresh failed: " + ex);
			}
		}

		private void OnDestroy()
		{
			try
			{
				Config.SettingChanged -= OnSettingChanged;
				QuestSearchFilterManager.Shutdown();
				QuestSearchBarBuilder.Shutdown();
				PinyinSearch.Shutdown();
#if !SPT_3_11
				StashSearchWindowSearchPatch.Shutdown();
#endif
				CategorySearchHistoryManager.Shutdown();
				CategorySearchHighlightManager.Shutdown();
				_harmony?.UnpatchSelf();
			}
			catch (Exception ex)
			{
				Logger.LogError("SearchBarExtended shutdown failed: " + ex);
			}
			finally
			{
				Instance = null;
			}
		}
	}
}
