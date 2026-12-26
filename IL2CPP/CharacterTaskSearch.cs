using System;
using EFT;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using UI.Tabs;
using UnityEngine;

namespace SearchBarExtended.Patch
{
	// Validate calls these six methods with the same source mask. Most of them
	// inline their text comparison, so a patch on Match alone misses the title.
	internal static class CharacterTaskSearch
	{
		private static bool _reportedError;

		internal static void Supplement(Quest quest, string query, ref EFilterSource source, EFilterSource field)
		{
			if (Settings.CharacterPinyin?.Value != true || (source & field) != 0 ||
				!Settings.IsModEnabled || string.IsNullOrWhiteSpace(query) || quest == null) return;

			try
			{
				var template = quest.Template;
				if (template == null) return;
				bool Match(string value) => PinyinSearch.TryGetExtendedRange(
					SearchHighlight.StripTags(value), query, out _, out _);

				bool found = field switch
				{
					EFilterSource.Name => Settings.CharacterTitle.Value && Match(template.Name),
					EFilterSource.Description => Settings.CharacterDescription.Value && Match(template.Description),
					EFilterSource.Trader => Settings.CharacterTrader.Value && !string.IsNullOrEmpty(template.TraderId) &&
						(Match((template.TraderId + " Nickname").Localized(null)) ||
						 Match((template.TraderId + " FullName").Localized(null))),
					EFilterSource.Location => Settings.CharacterLocation.Value && !string.IsNullOrEmpty(template.LocationId) &&
						Match((template.LocationId + " Name").Localized(null)),
					EFilterSource.Target => Settings.CharacterTargets.Value &&
						Match(QuestSearchFilterManager.ExtractObjectivesText(quest, characterPage: true)),
					EFilterSource.Items => Settings.CharacterRewards.Value && MatchesReward(template, Match, query),
					_ => false
				};
				if (found) source |= field;
			}
			catch (Exception ex)
			{
				if (_reportedError) return;
				_reportedError = true;
				SearchBarExtendedPlugin.LogError("Character task search skipped a field (" + field + "): " + ex);
			}
		}

		private static bool MatchesReward(QuestTemplate template, Func<string, bool> match, string query)
		{
			if (MatchesItems(template.RewardsInfo, match, query)) return true;
			// Most regular quests only provide the per-status reward lists.
			var rewards = template.Rewards;
			return rewards != null &&
				((rewards.TryGetValue(EQuestStatus.Started, out var start) && MatchesItems(start, match, query)) ||
				 (rewards.TryGetValue(EQuestStatus.Success, out var success) && MatchesItems(success, match, query)));
		}

		private static bool MatchesItems(Il2CppSystem.Collections.Generic.IReadOnlyList<QuestReward> rewards, Func<string, bool> match, string query)
		{
			if (rewards == null) return false;
			foreach (var reward in rewards)
			{
				if (reward == null || reward.unknown || reward.type != ERewardType.Item) continue;
				var items = reward.items;
				if (items == null) continue;
				foreach (var item in items)
				{
					if (item == null) continue;
					string id = item._tpl.ToString();
					if (EnglishNames.Matches(id + " Name", query) || match((id + " Name").Localized(null)) || match((id + " ShortName").Localized(null))) return true;
				}
			}
			return false;
		}

		internal static void Refresh()
		{
			foreach (var panel in Resources.FindObjectsOfTypeAll<TasksPanel>())
			{
				if (panel == null || !panel.isActiveAndEnabled || panel._questFilterInput == null) continue;
				string query = panel._questFilterInput.CurrentValue;
				if (!string.IsNullOrEmpty(query)) panel._filterManager?.SetFilterString(query, true);
			}
		}
	}

	[HarmonyPatch(typeof(TasksFilterManager), nameof(TasksFilterManager.ManageName))]
	internal static class CharacterTaskTitlePatch
	{
		private static void Postfix(Quest quest, string filter, ref EFilterSource source) =>
			CharacterTaskSearch.Supplement(quest, filter, ref source, EFilterSource.Name);
	}

	[HarmonyPatch(typeof(TasksFilterManager), nameof(TasksFilterManager.ManageDescription))]
	internal static class CharacterTaskDescriptionPatch
	{
		private static void Postfix(Quest quest, string filter, ref EFilterSource source) =>
			CharacterTaskSearch.Supplement(quest, filter, ref source, EFilterSource.Description);
	}

	[HarmonyPatch(typeof(TasksFilterManager), nameof(TasksFilterManager.ManageTrader))]
	internal static class CharacterTaskTraderPatch
	{
		private static void Postfix(Quest quest, string filter, ref EFilterSource source) =>
			CharacterTaskSearch.Supplement(quest, filter, ref source, EFilterSource.Trader);
	}

	[HarmonyPatch(typeof(TasksFilterManager), nameof(TasksFilterManager.ManageLocation))]
	internal static class CharacterTaskLocationPatch
	{
		private static void Postfix(Quest quest, string filter, ref EFilterSource source) =>
			CharacterTaskSearch.Supplement(quest, filter, ref source, EFilterSource.Location);
	}

	[HarmonyPatch(typeof(TasksFilterManager), nameof(TasksFilterManager.ManageTargets))]
	internal static class CharacterTaskTargetsPatch
	{
		private static void Postfix(Quest quest, string filter, ref EFilterSource source) =>
			CharacterTaskSearch.Supplement(quest, filter, ref source, EFilterSource.Target);
	}

	[HarmonyPatch(typeof(TasksFilterManager), nameof(TasksFilterManager.ManageItems))]
	internal static class CharacterTaskItemsPatch
	{
		private static void Postfix(Quest quest, string filter, ref EFilterSource source) =>
			CharacterTaskSearch.Supplement(quest, filter, ref source, EFilterSource.Items);
	}
}
