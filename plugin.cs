using System;
using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using SearchBarExtended.Patch;
#if SPT_5_0_IL2CPP
using BaseUnityPlugin = BepInEx.Unity.IL2CPP.BasePlugin;
#endif

namespace SearchBarExtended
{
	[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
	public sealed partial class SearchBarExtendedPlugin : BaseUnityPlugin
	{
		internal const string PluginGuid = "com.Volcano.searchbarextended";
		internal const string PluginName = "火山家的搜索栏修复&拓展";
		internal const string PluginVersion = "1.6.0";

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

#if !SPT_5_0_IL2CPP
		private void Awake()
		{
			Initialize();
		}
#endif

		private void Initialize()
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
#if SPT_5_0_IL2CPP
				RunCoroutine(WatchLanguage());
#endif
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

		internal void RunCoroutine(IEnumerator routine)
		{
#if SPT_5_0_IL2CPP
			StartIl2CppCoroutine(routine);
#else
			StartCoroutine(routine);
#endif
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
#if SPT_5_0_IL2CPP
				typeof(TieredQuestSearchFilterPatch),
				typeof(CharacterTaskTitlePatch),
				typeof(CharacterTaskDescriptionPatch),
				typeof(CharacterTaskTraderPatch),
				typeof(CharacterTaskLocationPatch),
				typeof(CharacterTaskTargetsPatch),
				typeof(CharacterTaskItemsPatch),
				typeof(StoryChaptersPatch),
				typeof(StorySelectionPatch),
				typeof(StoryHistoryPatch),
				typeof(AchievementHighlightPatch),
				typeof(AchievementTooltipPatch),
				typeof(AchievementShowPatch),
				typeof(AchievementListPatch),
				typeof(AchievementClosePatch),
#endif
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
					var methods = _harmony.CreateClassProcessor(patchType).Patch();
					if (methods == null || methods.Count == 0)
					{
						Logger.LogWarning("Skipped patch: " + patchType.Name);
						continue;
					}
					Logger.LogInfo("Applied patch: " + patchType.Name);
				}
				catch (Exception ex)
				{
					Logger.LogError("Failed to apply patch " + patchType.Name + ": " + ex);
				}
			}
		}

#if SPT_5_0_IL2CPP
		// Culture is initialized after the plugin. Poll on the Unity thread so a
		// recreated LocalizationManager does not leave a stale IL2CPP subscription.
		private IEnumerator WatchLanguage()
		{
			string last = null;
			bool reportedError = false;
			while (Instance == this)
			{
				yield return new UnityEngine.WaitForSecondsRealtime(0.5f);
				try
				{
					string culture = EFT.LocalizationManager._instance?.Culture;
					if (string.IsNullOrEmpty(culture) || culture == last) continue;
					last = culture;
					LanguageText.Select(culture);
					Settings.Localized.Translate();
					if (Settings.IsPinyinSearchEnabled) PinyinSearch.Initialize();
					Logger.LogInfo("Search language " + LanguageText.Code + " (" + culture + ")");
					QuestSearchBarBuilder.TranslatePlaceholders();
					OnSettingChanged(this, null);
					LocalizedConfig.RefreshWindow();
				}
				catch (Exception ex)
				{
					if (!reportedError) Logger.LogError("Search language refresh failed. " + ex);
					reportedError = true;
				}
			}
		}
#endif

		private void OnSettingChanged(object sender, SettingChangedEventArgs args)
		{
			try
			{
				PinyinSearch.ClearCache();
#if SPT_5_0_IL2CPP
				var setting = args?.ChangedSetting;
				bool rules = setting == null || setting.Definition.Section == LocalizedConfig.LanguageSection ||
					setting == Settings.ModEnabled;
				if (rules)
				{
					Settings.Localized.ApplyRules();
					EnglishNames.Refresh();
				}
				bool shared = rules || setting == Settings.EnablePinyinSearch ||
					setting == Settings.EnablePinyinInitialSearch || setting == Settings.PinyinSearchMinimumLength;
				bool highlighting = setting != null && (setting == Settings.HighlightColor ||
					setting == Settings.EnablePinyinResultHighlight || setting == Settings.Localized.ExtendedHighlight);
				if (shared || highlighting || setting?.Definition.Section == Settings.StorySection)
					StorySearch.OnSettingsChanged(highlighting || setting == Settings.StoryHighlight);
				if (shared || highlighting || setting?.Definition.Section == Settings.AchievementsSection)
					AchievementSearch.OnSettingsChanged(highlighting || setting == Settings.AchievementHighlight);
				if (shared || setting?.Definition.Section == Settings.CharacterTasksSection)
					CharacterTaskSearch.Refresh();
#endif
#if !SPT_3_11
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

#if !SPT_5_0_IL2CPP
		private void OnDestroy()
		{
			Shutdown();
		}
#endif

		private void Shutdown()
		{
			try
			{
				Config.SettingChanged -= OnSettingChanged;
#if SPT_5_0_IL2CPP
				LanguageSearch.Configure(SearchRules.None);
				EnglishNames.Shutdown();
				StorySearch.Shutdown();
				AchievementSearch.Shutdown();
#endif
				QuestSearchFilterManager.Shutdown();
				QuestSearchBarBuilder.Shutdown();
				PinyinSearch.Shutdown();
#if !SPT_3_11
				StashSearchWindowSearchPatch.Shutdown();
#endif
				CategorySearchHistoryManager.Shutdown();
				CategorySearchHighlightManager.Shutdown();
				_harmony?.UnpatchSelf();
#if SPT_5_0_IL2CPP
				ShutdownIl2Cpp();
#endif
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
