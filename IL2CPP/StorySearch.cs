using System;
using System.Collections;
using System.Collections.Generic;
using EFT;
using EFT.Quests;
using EFT.UI.Quests;
using HarmonyLib;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SearchBarExtended.Patch
{
	[HarmonyPatch(typeof(MainQuestChapterListView), nameof(MainQuestChapterListView.UpdateChapters))]
	internal static class StoryChaptersPatch
	{
		private static void Postfix(MainQuestChapterListView __instance) =>
			StorySearch.Open(__instance.GetComponentInParent<MainQuestTabView>(true));
	}

	[HarmonyPatch(typeof(MainQuestTabView), nameof(MainQuestTabView.ShowHistory))]
	internal static class StoryHistoryPatch
	{
		private static void Postfix(MainQuestTabView __instance) => StorySearch.Repaint(__instance);
	}

	[HarmonyPatch(typeof(MainQuestTabView), nameof(MainQuestTabView.SelectChapter))]
	internal static class StorySelectionPatch
	{
		private static void Postfix(MainQuestTabView __instance) => StorySearch.Selected(__instance);
	}

	internal static class StorySearch
	{
		private enum Section { Title, Note, Objective }
		private readonly record struct Hit(QuestChapter Chapter, Section Section, string Id);
		private static readonly List<Hit> Hits = new();
		private static readonly SearchMarks Marks = new();
		private static MainQuestTabView _tab;
		private static TMP_InputField _input;
		private static TMP_Text _count;
		private static UnityAction<string> _listener;
		private static string _query = string.Empty;
		private static int _index, _revision;
		private static bool _navigating;
		private static bool Active => _tab != null && _tab.isActiveAndEnabled && _input != null && _input.isActiveAndEnabled;

		internal static void Open(MainQuestTabView tab)
		{
			if (tab == null) return;
			try
			{
				if (!RuntimeCompat.SameObject(tab, _tab))
				{
					Shutdown();
					_tab = tab;
					// Passing System.Action directly selects AddDisposable<T>, which tries to
					// box a managed delegate as an IL2CPP object.
					var onClose = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)(() =>
					{
						if (RuntimeCompat.SameObject(tab, _tab)) Shutdown();
					}));
					tab.UI.AddDisposable(onClose);
				}
				if (!Settings.ShowStoryBar) return;
				if (_input != null)
				{
					Clear();
					return;
				}
				// The chapter panel starts two units below the 50-unit tab strip.
				// Parenting here also hides the input when switching to side or daily tasks.
				_input = CharacterSearchBox.Create("StorySearchBar", tab.GetComponent<RectTransform>(),
					tab._chapterDescriptionView._nameField, LanguageText.Get("搜索剧情"), Clear, out _count, Move);
				var rect = _input.GetComponent<RectTransform>();
				_input.GetComponent<LayoutElement>().ignoreLayout = true;
				rect.anchorMin = new Vector2(0.58f, 1f);
				rect.anchorMax = Vector2.one;
				rect.offsetMin = new Vector2(0f, 11f);
				rect.offsetMax = new Vector2(-10f, 43f);
				_listener = RuntimeCompat.CreateUnityAction<string>(Changed);
				_input.onValueChanged.AddListener(_listener);
				_input.gameObject.SetActive(true);
			}
			catch (Exception ex)
			{
				Shutdown();
				Report(ex);
			}
		}

		internal static void Selected(MainQuestTabView tab)
		{
			if (_navigating) return;
			if (!RuntimeCompat.SameObject(tab, _tab) || _input == null)
			{
				Open(tab);
				return;
			}
			if (!Active || _query.Length == 0) return;
			// Manual chapter changes must not trigger another automatic switch.
			int found = Hits.FindIndex(hit => RuntimeCompat.SameObject(hit.Chapter, tab._selectedChapter));
			_index = found;
			UpdateCounter();
			Repaint(tab);
		}

		internal static void Repaint(MainQuestTabView tab)
		{
			if (_navigating || !Active || _query.Length == 0 || !RuntimeCompat.SameObject(tab, _tab)) return;
			SearchBarExtendedPlugin.Instance?.RunCoroutine(Display(++_revision, null));
		}

		private static void Changed(string text)
		{
			ResetResults();
			if (!string.IsNullOrWhiteSpace(text))
				SearchBarExtendedPlugin.Instance?.RunCoroutine(SearchAfterDelay(_revision));
		}

		private static IEnumerator SearchAfterDelay(int revision)
		{
			yield return new WaitForSecondsRealtime(0.25f);
			if (revision != _revision || !Active) yield break;
			try
			{
				_query = _input.text.Trim();
				if (_query.Length == 0) yield break;
				var list = _tab._chaptersListView._container;
				foreach (var icon in list.GetComponentsInChildren<MainQuestChapterIconView>(false))
				{
					if (icon == null || !icon.isActiveAndEnabled || icon._chapter == null) continue;
					try { AddChapter(icon._chapter); }
					catch (Exception ex) { Report(ex); }
				}
				Move(1);
			}
			catch (Exception ex) { Report(ex); }
		}

		private static bool Matches(string text) => PinyinSearch.Matches(SearchHighlight.StripTags(text), _query);

		private static void AddChapter(QuestChapter chapter)
		{
			if (chapter.QuestStatus == EQuestStatus.Locked) return;
			if (Settings.StoryTitle.Value && Matches(chapter.Name))
				Hits.Add(new Hit(chapter, Section.Title, null));

			// Use only the profile's discovered notes and the same visible condition set
			// used by the game. Never navigate through chapters to build the index.
			if (Settings.StoryNotes.Value)
			{
				foreach (var note in chapter.GetNotes(_tab._profile))
				{
					if (note != null && !string.IsNullOrEmpty(note.Locale) && Matches(note.Locale.Localized(null)))
						Hits.Add(new Hit(chapter, Section.Note, note.Id.ToString()));
				}
			}
			if (Settings.StoryObjectives.Value)
			{
				foreach (var pair in chapter.GetAllVisibleConditions(_tab._questController.Quests, false))
				{
					var condition = pair.Item2;
					if (condition != null && (Matches(condition.FormattedDescription) ||
						(condition.HasHint && Matches(condition.FormattedHint))))
						Hits.Add(new Hit(chapter, Section.Objective, condition.id.ToString()));
				}
			}
		}

		private static void Move(int step)
		{
			if (!Active || _query.Length == 0) return;
			if (Hits.Count == 0)
			{
				UpdateCounter();
				return;
			}
			try
			{
				_index = _index < 0 ? (step > 0 ? 0 : Hits.Count - 1) : (_index + step + Hits.Count) % Hits.Count;
				var hit = Hits[_index];
				UpdateCounter();
				Marks.Clear();
				_navigating = true;
				if (!RuntimeCompat.SameObject(_tab._selectedChapter, hit.Chapter)) _tab.SelectChapter(hit.Chapter);
				if (hit.Section == Section.Note && !_tab._showFullHistory) _tab.ExpandHistoryHandler();
				if (hit.Section == Section.Objective && !_tab._showExpandedTasks && !_tab._tasksView._alwaysExpanded)
					_tab.ExpandTasksHandler();
				SearchBarExtendedPlugin.Instance?.RunCoroutine(Display(++_revision, hit));
			}
			catch (Exception ex) { Report(ex); }
			finally { _navigating = false; }
		}

		private static void UpdateCounter()
		{
			if (_count != null) _count.text = Hits.Count == 0 ? LanguageText.Count(0) : (_index + 1) + "/" + Hits.Count;
		}

		private static IEnumerator Display(int revision, Hit? hit)
		{
			// Selection and expansion repopulate pooled rows and schedule a layout pass.
			yield return null;
			yield return null;
			if (!Active || revision != _revision || _query.Length == 0) yield break;
			try
			{
				if (hit.HasValue && !RuntimeCompat.SameObject(_tab._selectedChapter, hit.Value.Chapter)) yield break;
				Marks.Clear();
				bool highlight = Settings.StoryHighlight.Value;
				if (highlight && Settings.StoryTitle.Value)
					Marks.Apply(_tab._chapterDescriptionView._nameField, _query);
				RectTransform target = null;
				if (Settings.StoryNotes.Value)
				{
					foreach (var row in _tab.GetComponentsInChildren<MainQuestNoteView>(false))
					{
						if (row._note == null) continue;
						if (highlight) Marks.Apply(row._text, _query);
						if (hit?.Section == Section.Note && row._note.Id.ToString() == hit.Value.Id)
							target = row._text.rectTransform;
					}
				}
				if (Settings.StoryObjectives.Value)
				{
					foreach (var row in _tab.GetComponentsInChildren<MainQuestTaskView>(false))
					{
						if (row._condition == null) continue;
						if (highlight)
						{
							Marks.Apply(row._descriptionField, _query);
							Marks.Apply(row._titleField, _query);
							if (row._conditionView != null) Marks.Apply(row._conditionView._description, _query);
						}
						if (hit?.Section == Section.Objective && row._condition.id.ToString() == hit.Value.Id)
							target = row.GetComponent<RectTransform>();
					}
				}
				if (!hit.HasValue) yield break;
				Canvas.ForceUpdateCanvases();
				foreach (var icon in _tab._chaptersListView._container.GetComponentsInChildren<MainQuestChapterIconView>(false))
				{
					if (RuntimeCompat.SameObject(icon._chapter, hit.Value.Chapter))
						Reveal(icon.GetComponent<RectTransform>(), true);
				}
				if (target != null) Reveal(target, false);
			}
			catch (Exception ex) { Report(ex); }
		}

		private static void Reveal(RectTransform row, bool onlyIfOutside)
		{
			var scroll = row.GetComponentInParent<ScrollRect>();
			if (scroll == null || scroll.content == null) return;
			var viewport = scroll.viewport != null ? scroll.viewport : scroll.GetComponent<RectTransform>();
			float overflow = scroll.content.rect.height - viewport.rect.height;
			if (overflow <= 0f) return;
			Vector3 center = viewport.InverseTransformPoint(row.TransformPoint(row.rect.center));
			if (onlyIfOutside && center.y - row.rect.height / 2f >= viewport.rect.yMin &&
				center.y + row.rect.height / 2f <= viewport.rect.yMax) return;
			float offset = Mathf.Max(0f, (row.rect.height - viewport.rect.height) / 2f);
			scroll.StopMovement();
			scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
				(center.y + offset - viewport.rect.center.y) / overflow);
		}

		private static void ResetResults()
		{
			_revision++;
			Marks.Clear();
			Hits.Clear();
			_index = -1;
			_query = string.Empty;
			if (_count != null) _count.text = string.Empty;
		}

		private static void Clear()
		{
			if (_input != null) _input.SetTextWithoutNotify(string.Empty);
			ResetResults();
		}

		internal static void OnSettingsChanged(bool highlightOnly)
		{
			if (_input != null && RuntimeCompat.As<TMP_Text>(_input.placeholder) is TMP_Text hint)
				hint.text = LanguageText.Get("搜索剧情");
			if (!Settings.ShowStoryBar)
			{
				Release();
				return;
			}
			if (_tab == null || !_tab.isActiveAndEnabled) return;
			if (_input == null) Open(_tab);
			else if (highlightOnly) Repaint(_tab);
			else Changed(_input.text);
		}

		private static void Release()
		{
			ResetResults();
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

		internal static void Shutdown()
		{
			Release();
			_tab = null;
		}

		private static bool _reported;
		private static void Report(Exception ex)
		{
			if (_reported) return;
			_reported = true;
			SearchBarExtendedPlugin.LogError("Story search: " + ex);
		}
	}
}
