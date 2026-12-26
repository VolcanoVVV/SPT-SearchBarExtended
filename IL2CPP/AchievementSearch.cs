using System;
using System.Collections;
using Diz.Binding;
using EFT;
using EFT.Achievements;
using EFT.UI;
using EFT.Quests;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Row = EFT.UI.AchievementsScreen.AchievementListItem;

namespace SearchBarExtended.Patch
{
	[HarmonyPatch(typeof(AchievementsScreen), nameof(AchievementsScreen.ShowAchievements))]
	internal static class AchievementShowPatch
	{
		private static void Prefix(AchievementsScreen __instance, EAchievementsSortType sortType, bool sortAscend)
		{
			AchievementSearch.Begin(__instance, sortType, sortAscend);
		}

		private static Exception Finalizer(Exception __exception)
		{
			AchievementSearch.Building = false;
			return __exception;
		}
	}

	[HarmonyPatch(typeof(AchievementsScreen), nameof(AchievementsScreen.BuildAchievementListItems))]
	internal static class AchievementListPatch
	{
		private static void Postfix(BindableList<Row> __result) => AchievementSearch.Filter(__result);
	}

	[HarmonyPatch(typeof(AchievementsScreen), nameof(AchievementsScreen.Close))]
	internal static class AchievementClosePatch
	{
		private static void Prefix(AchievementsScreen __instance) => AchievementSearch.Close(__instance);
	}

	[HarmonyPatch(typeof(AchievementView), nameof(AchievementView.SetupText))]
	internal static class AchievementHighlightPatch
	{
		private static void Postfix(AchievementView __instance) => AchievementSearch.Highlight(__instance);
	}

	[HarmonyPatch(typeof(TaskConditionsTooltip), nameof(TaskConditionsTooltip.Show))]
	internal static class AchievementTooltipPatch
	{
		private static void Postfix(TaskConditionsTooltip __instance, ConditionCollection conditionsList) =>
			AchievementSearch.TooltipShown(__instance, conditionsList);
	}

	internal static class AchievementSearch
	{
		[ThreadStatic] internal static bool Building;
		private static AchievementsScreen _screen;
		private static EAchievementsSortType _sort;
		private static bool _ascending;
		private static TMP_InputField _input;
		private static LayoutElement _panel;
		private static float _originalHeight;
		private static readonly SearchMarks Marks = new();
		private static readonly SearchMarks TooltipMarks = new();
		// Hideout customization also uses TaskConditionsTooltip. Only accept the exact
		// collections that produced a match in the current achievement list.
		private static readonly System.Collections.Generic.HashSet<IntPtr> ObjectiveMatches = new();
		private static TaskConditionsTooltip _tooltip;
		private static ConditionCollection _tooltipConditions;
		private static TMP_Text _count;
		private static UnityAction<string> _listener;
		private static string _query = string.Empty;
		private static string _history = string.Empty;
		private static int _revision;
		private static bool _reportedError;

		internal static void Begin(AchievementsScreen screen, EAchievementsSortType sort, bool ascending)
		{
			Building = false;
			try
			{
				if (!RuntimeCompat.SameObject(screen, _screen))
				{
					ReleaseInput();
					_screen = screen;
					_query = Settings.AchievementHistory?.Value == true ? _history.Trim() : string.Empty;
				}
				Marks.Clear();
				ResetObjectives();
				_sort = sort;
				_ascending = ascending;
				if (!Settings.ShowAchievementBar || screen == null || screen._progressBar == null) return;
				if (_input == null) CreateInput(screen);
				Building = true;
			}
			catch (Exception ex)
			{
				ReleaseInput();
				Report(ex);
			}
		}

		private static void CreateInput(AchievementsScreen screen)
		{
			// Fill Image -> Bar -> ProgressBar. Insert a real layout row before ProgressBar.
			var progress = screen._progressBar.transform.parent.parent;
			var group = progress.parent.GetComponent<VerticalLayoutGroup>();
			_panel = group.transform.parent.GetComponent<LayoutElement>();
			_originalHeight = _panel.preferredHeight;
			_input = CharacterSearchBox.Create("AchievementSearchBar", group.GetComponent<RectTransform>(),
				screen._currentProgressValueText, LanguageText.Get("搜索成就"), Clear, out _count);
			var layout = _input.GetComponent<LayoutElement>();
			layout.layoutPriority = 2;
			layout.minHeight = layout.preferredHeight = 30f;
			layout.flexibleHeight = 0f;
			_input.transform.SetSiblingIndex(progress.GetSiblingIndex());
			_panel.preferredHeight = _originalHeight + layout.preferredHeight + group.spacing;
			_input.SetTextWithoutNotify(_query);
			_listener = RuntimeCompat.CreateUnityAction<string>(Changed);
			_input.onValueChanged.AddListener(_listener);
			_input.gameObject.SetActive(true);
		}

		private static void Clear()
		{
			if (_input == null) return;
			_input.SetTextWithoutNotify(string.Empty);
			_history = string.Empty;
			_revision++;
			if (_query.Length == 0) return;
			_query = string.Empty;
			Refresh();
		}

		private static void Changed(string text)
		{
			_history = Settings.AchievementHistory.Value ? text ?? string.Empty : string.Empty;
			int revision = ++_revision;
			SearchBarExtendedPlugin.Instance?.RunCoroutine(RefreshAfterDelay(revision));
		}

		private static IEnumerator RefreshAfterDelay(int revision)
		{
			yield return new WaitForSecondsRealtime(0.15f);
			if (revision != _revision || _input == null || _screen == null || !_screen.isActiveAndEnabled) yield break;
			string next = _input.text?.Trim() ?? string.Empty;
			if (next == _query) yield break;
			_query = next;
			Refresh();
		}

		private static void Refresh()
		{
			if (_screen == null || !_screen.isActiveAndEnabled) return;
			try { _screen.ShowAchievements(_sort, _ascending); }
			catch (Exception ex) { Report(ex); }
		}

		// The game builds these rows after combining hidden achievements into one summary.
		// Only filter the scroller's projection. SetupOverallPanel still receives the full list.
		internal static void Filter(BindableList<Row> rows)
		{
			if (!Building || rows == null || _input == null) return;
			try
			{
				if (_query.Length == 0)
				{
					_count.text = string.Empty;
					return;
				}
				var remove = new System.Collections.Generic.List<int>();
				for (int i = 0; i < rows.Count; i++)
				{
					var entry = rows[i]?.TryCast<AchievementsScreen.AchievementEntryListItem>();
					if (entry == null || !Matches(entry.Achievement)) remove.Add(i);
				}
				for (int i = remove.Count - 1; i >= 0; i--) rows.RemoveAt(remove[i]);
				_count.text = LanguageText.Count(rows.Count);
			}
			catch (Exception ex) { Report(ex); }
		}

		private static bool Matches(Achievement achievement)
		{
			var template = achievement?.Template;
			if (template == null) return false;
			bool Match(string value) => PinyinSearch.Matches(SearchHighlight.StripTags(value), _query);
			if (Settings.AchievementObjectives.Value && template.ShowConditions && MatchesObjective(achievement))
				return true;
			if (Settings.AchievementTitle.Value && Match(template.Title)) return true;
			if (Settings.AchievementDescription.Value && Match(template.Description)) return true;
			return MatchesMetadata(achievement, Match);
		}

		private static bool MatchesObjective(Achievement achievement)
		{
			try
			{
				var conditions = achievement.Conditions;
				if (conditions == null || !conditions.TryGetValue(EQuestStatus.AvailableForFinish, out var goals) ||
					goals == null) return false;
				foreach (var goal in goals)
				{
					if (goal == null) continue;
					string text = SearchHighlight.StripTags(goal.FormattedDescription);
					if (string.IsNullOrWhiteSpace(text) || text == goal.id.ToString() ||
						!PinyinSearch.Matches(text, _query)) continue;
					ObjectiveMatches.Add(goals.Pointer);
					return true;
				}
			}
			catch (Exception ex) { Report(ex); }
			return false;
		}

		internal static void TooltipShown(TaskConditionsTooltip tooltip, ConditionCollection conditions)
		{
			try
			{
				TooltipMarks.Clear();
				_tooltip = null;
				_tooltipConditions = null;
				if (_input == null || _screen == null || !_screen.isActiveAndEnabled || conditions == null ||
					!ObjectiveMatches.Contains(conditions.Pointer)) return;
				_tooltip = tooltip;
				_tooltipConditions = conditions;
				HighlightTooltip();
			}
			catch (Exception ex) { Report(ex); }
		}

		private static void HighlightTooltip()
		{
			if (_tooltip == null || _tooltipConditions == null || !Settings.AchievementHighlight.Value ||
				!Settings.AchievementObjectives.Value || _query.Length == 0) return;
			var rows = _tooltip._labelsPool;
			if (rows == null) return;
			// The game reuses labels. Ignore surplus rows left over from a longer tooltip.
			int count = Math.Min(rows.Count, _tooltipConditions.Count);
			for (int i = 0; i < count; i++)
			{
				var row = rows[i];
				if (row == null) continue;
				TooltipMarks.Apply(row._mainText, _query);
				TooltipMarks.Apply(row._titleText, _query);
			}
		}

		private static void ResetObjectives()
		{
			TooltipMarks.Clear();
			_tooltip = null;
			_tooltipConditions = null;
			ObjectiveMatches.Clear();
		}

		private static string StatusText(Achievement achievement) =>
			LanguageText.Get(achievement.IsComplete ? "已达成 已完成" : "尚未达成 未完成");

		private static bool MatchesMetadata(Achievement achievement, Func<string, bool> Match)
		{
			var template = achievement.Template;
			if (Settings.AchievementRarity.Value)
			{
				string rarity = template.Rarity.ToString();
				if (Match(rarity) || Match(("Achievements/Tab/" + rarity + "Rarity").Localized(null))) return true;
			}
			if (Settings.AchievementSide.Value && Match(template.PlayerSide switch
			{
				ETaskPlayerSide.All => LanguageText.Get("全部阵营"),
				ETaskPlayerSide.Savage => LanguageText.Get("Scav 拾荒者"),
				ETaskPlayerSide.Pmc => "PMC",
				_ => "PMC " + template.PlayerSide
			})) return true;
			return Settings.AchievementStatus.Value && LanguageText.AllowsStatus(achievement.IsComplete, _query) && Match(StatusText(achievement));
		}

		// SetupText runs for every recycled row, including rows scrolled in after filtering.
		internal static void Highlight(AchievementView view)
		{
			if (_input == null || _query.Length == 0 || !Settings.AchievementHighlight.Value) return;
			try
			{
				if (_screen == null || (!Building && !view.transform.IsChildOf(_screen.transform))) return;
				bool title = Marks.Apply(view._titleText, _query, Settings.AchievementTitle.Value);
				bool description = Marks.Apply(view._descriptionText, _query, Settings.AchievementDescription.Value);
				var achievement = view.Achievement;
				bool searchStatus = Settings.AchievementStatus.Value && achievement != null &&
					LanguageText.AllowsStatus(achievement.IsComplete, _query);
				bool status = Marks.Apply(view._unlockDateText, _query, searchStatus);
				if (title || description || status) return;

				// Rarity, side and completion aliases may have no literal label on the card.
				if (achievement?.Template == null) return;
				bool Metadata(string value) => SearchMarks.CanHighlight(value, _query);
				if (searchStatus && Metadata(StatusText(achievement)))
					Marks.Entire(view._unlockDateText);
				else if (MatchesMetadata(achievement, Metadata))
					Marks.Entire(view._titleText);
			}
			catch (Exception ex) { Report(ex); }
		}

		internal static void OnSettingsChanged(bool highlightOnly)
		{
			if (_input != null && RuntimeCompat.As<TMP_Text>(_input.placeholder) is TMP_Text hint)
				hint.text = LanguageText.Get("搜索成就");
			if (highlightOnly)
			{
				Marks.Clear();
				TooltipMarks.Clear();
				HighlightTooltip();
				if (_screen != null && _screen.isActiveAndEnabled && _query.Length > 0)
				{
					foreach (var view in _screen.GetComponentsInChildren<AchievementView>(false)) Highlight(view);
				}
				return;
			}
			if (!Settings.ShowAchievementBar || Settings.AchievementHistory?.Value != true) _history = string.Empty;
			if (!Settings.ShowAchievementBar)
			{
				ReleaseInput();
				_query = string.Empty;
			}
			else if (_input != null)
			{
				_query = _input.text?.Trim() ?? string.Empty;
			}
			Refresh();
		}

		internal static void Close(AchievementsScreen screen)
		{
			if (!RuntimeCompat.SameObject(screen, _screen)) return;
			ReleaseInput();
			_screen = null;
			_query = string.Empty;
		}

		internal static void Shutdown()
		{
			ReleaseInput();
			_screen = null;
			_history = _query = string.Empty;
			Building = false;
		}

		private static void ReleaseInput()
		{
			_revision++;
			Marks.Clear();
			ResetObjectives();
			if (_panel != null) _panel.preferredHeight = _originalHeight;
			_panel = null;
			if (_input != null)
			{
				if (_listener != null) _input.onValueChanged.RemoveListener(_listener);
				_input.gameObject.SetActive(false);
				Object.Destroy(_input.gameObject);
			}
			_listener = null;
			_input = null;
			_count = null;
		}

		private static void Report(Exception error)
		{
			if (_reportedError) return;
			_reportedError = true;
			SearchBarExtendedPlugin.LogError("Achievement search failed: " + error);
		}
	}
}
