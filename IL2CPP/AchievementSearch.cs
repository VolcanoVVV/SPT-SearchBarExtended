using System;
using System.Collections;
using Diz.Binding;
using EFT;
using EFT.Achievements;
using EFT.UI;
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

	internal static class AchievementSearch
	{
		[ThreadStatic] internal static bool Building;
		private static AchievementsScreen _screen;
		private static EAchievementsSortType _sort;
		private static bool _ascending;
		private static TMP_InputField _input;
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
				_sort = sort;
				_ascending = ascending;
				if (!Settings.ShowAchievementBar || screen == null || screen._achievementsSortPanel == null) return;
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
			var header = screen._achievementsSortPanel.GetComponent<RectTransform>();
			var root = RuntimeCompat.CreateGameObject("AchievementSearchBar", typeof(RectTransform), typeof(LayoutElement), typeof(Image));
			root.SetActive(false);
			_input = root.AddComponent<TMP_InputField>();
			root.GetComponent<LayoutElement>().ignoreLayout = true;
			var rect = root.GetComponent<RectTransform>();
			rect.SetParent(header, false);
			// Use the gap above the column headings, leaving the rarity totals on the right.
			rect.anchorMin = new Vector2(0.02f, 1.08f);
			rect.anchorMax = new Vector2(0.86f, 1.74f);
			rect.offsetMin = rect.offsetMax = Vector2.zero;
			var style = QuestSearchBarBuilder.GetStashSearchField();
			var bg = root.GetComponent<Image>();
			QuestSearchBarBuilder.ApplyBackgroundStyle(bg, null, style);
			_input.targetGraphic = bg;
			_input.contentType = TMP_InputField.ContentType.Standard;
			_input.lineType = TMP_InputField.LineType.SingleLine;
			_input.richText = false;
			var viewport = QuestSearchBarBuilder.CreateViewport(rect, style, 115f);
			TMP_Text Label(RectTransform parent, bool placeholder, string value)
			{
				var label = QuestSearchBarBuilder.CreateText(parent, null, style, placeholder, value);
				if (screen._currentProgressValueText?.font != null && style == null)
					label.font = screen._currentProgressValueText.font;
				label.enableAutoSizing = true;
				label.fontSizeMin = 10f;
				label.fontSizeMax = 18f;
				label.alignment = TextAlignmentOptions.MidlineLeft;
				label.richText = false;
				return label;
			}
			_input.textViewport = viewport;
			_input.textComponent = Label(viewport, false, string.Empty);
			_input.placeholder = Label(viewport, true, "搜索成就");
			_input.placeholder.color = new Color(0.75f, 0.81f, 0.84f, 0.7f);
			_count = Label(rect, false, string.Empty);
			_count.name = "Matches";
			_count.fontSizeMax = 14f;
			_count.alignment = TextAlignmentOptions.MidlineRight;
			_count.rectTransform.anchorMin = new Vector2(1f, 0f);
			_count.rectTransform.offsetMin = new Vector2(-118f, 2f);
			_count.rectTransform.offsetMax = new Vector2(-42f, -2f);
			var clear = Label(rect, false, "×");
			clear.name = "Clear";
			clear.alignment = TextAlignmentOptions.Center;
			clear.rectTransform.anchorMin = new Vector2(1f, 0f);
			clear.rectTransform.offsetMin = new Vector2(-40f, 0f);
			clear.raycastTarget = true;
			var button = clear.gameObject.AddComponent<Button>();
			button.targetGraphic = clear;
			button.onClick.AddListener((UnityAction)(Action)Clear);
			_input.SetTextWithoutNotify(_query);
			_listener = RuntimeCompat.CreateUnityAction<string>(Changed);
			_input.onValueChanged.AddListener(_listener);
			root.SetActive(true);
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
				_count.text = rows.Count + " 项";
			}
			catch (Exception ex) { Report(ex); }
		}

		private static bool Matches(Achievement achievement)
		{
			var template = achievement?.Template;
			if (template == null) return false;
			bool Match(string value) => PinyinSearch.Matches(SearchHighlight.StripTags(value), _query);
			if (Settings.AchievementTitle.Value && Match(template.Title)) return true;
			if (Settings.AchievementDescription.Value && Match(template.Description)) return true;
			if (Settings.AchievementRarity.Value)
			{
				string rarity = template.Rarity.ToString();
				if (Match(rarity) || Match(("Achievements/Tab/" + rarity + "Rarity").Localized(null))) return true;
			}
			if (Settings.AchievementSide.Value && Match(template.PlayerSide switch
			{
				ETaskPlayerSide.All => "全部阵营",
				ETaskPlayerSide.Savage => "Scav 拾荒者",
				ETaskPlayerSide.Pmc => "PMC",
				_ => "PMC " + template.PlayerSide
			})) return true;
			return Settings.AchievementStatus.Value && Match(achievement.IsComplete ? "已达成 已完成" : "尚未达成 未完成");
		}

		internal static void OnSettingsChanged()
		{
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
