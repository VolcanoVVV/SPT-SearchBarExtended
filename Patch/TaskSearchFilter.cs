using System;
using System.Collections;
using System.Collections.Generic;
using static SearchBarExtended.Patch.SearchHighlight;
using System.Text;
using EFT;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;
#if SPT_5_0_IL2CPP
using GameQuest = EFT.Quests.Quest;
using GameConditionCollection = EFT.Quests.ConditionCollection;
using QuestListItem = EFT.UI.QuestListItemView;
using TextChangedAction = Il2CppSystem.Action<UnityEngine.Object>;
using Il2CppInterop.Runtime;
#elif SPT_4_1
using GameQuest = EFT.Quests.Quest;
using GameConditionCollection = EFT.Quests.ConditionCollection;
using TextChangedAction = System.Action<UnityEngine.Object>;
#elif SPT_3_11
using GameQuest = QuestClass;
using GameConditionCollection = GClass3878;
using TextChangedAction = System.Action<UnityEngine.Object>;
#else
using GameQuest = QuestClass;
using GameConditionCollection = GClass1631;
using TextChangedAction = System.Action<UnityEngine.Object>;
#endif

namespace SearchBarExtended.Patch
{
	[HarmonyPatch(typeof(QuestsListView), "Close")]
	internal static class QuestSearchFilterClosePatch
	{
		private static void Prefix(QuestsListView __instance)
		{
			if (!Settings.IsKeepTaskSearchHistoryOnFocus)
			{
				QuestSearchBarBuilder.ClearSearchText(__instance);
			}
			QuestSearchFilterManager.Detach(__instance);
		}
	}

#if SPT_5_0_IL2CPP
	[HarmonyPatch(typeof(FlatQuestListDisplayView), "UpdateSingleQuestVisibility")]
	internal static class QuestSearchFilterVisibilityPatch
	{
		private static void Postfix(FlatQuestListDisplayView __instance, QuestListItem questView)
		{
			QuestsListView view = __instance != null ? __instance.GetComponentInParent<QuestsListView>(true) : null;
			QuestSearchFilterManager.ApplyFilterToItem(view, questView);
		}
	}

	[HarmonyPatch(typeof(TieredQuestListDisplayView), "ApplyFilters")]
	internal static class TieredQuestSearchFilterPatch
	{
		private static void Prefix(TieredQuestListDisplayView __instance)
		{
			QuestSearchFilterManager.RestoreTieredVisibility(__instance);
		}

		private static void Postfix(TieredQuestListDisplayView __instance)
		{
			QuestsListView view = __instance != null ? __instance.GetComponentInParent<QuestsListView>(true) : null;
			QuestSearchFilterManager.ApplyTieredFilter(view, __instance);
		}
	}
#else
	[HarmonyPatch(typeof(QuestsListView), "UpdateSingleQuestVisibility")]
	internal static class QuestSearchFilterVisibilityPatch
	{
		private static void Postfix(QuestsListView __instance, QuestListItem questView)
		{
			QuestSearchFilterManager.ApplyFilterToItem(__instance, questView);
		}
	}
#endif

	[HarmonyPatch(typeof(QuestListItem), "UpdateView")]
	internal static class QuestListItemHighlightPatch
	{
		private static void Postfix(QuestListItem __instance)
		{
			QuestSearchFilterManager.RefreshListItemHighlight(__instance);
		}
	}

	[HarmonyPatch(typeof(QuestView), "UpdateView")]
	internal static class QuestViewHighlightPatch
	{
		private static void Postfix(QuestView __instance)
		{
			QuestSearchFilterManager.HighlightQuestView(__instance);
		}
	}

	[HarmonyPatch(typeof(NotesTaskDescription), "Show")]
	internal static class NotesTaskDescriptionHighlightPatch
	{
		private static void Postfix(NotesTaskDescription __instance)
		{
			QuestSearchFilterManager.HighlightQuestViewFromChild(__instance);
		}
	}

	[HarmonyPatch(typeof(QuestObjectiveView), "Show")]
	internal static class QuestObjectiveViewHighlightPatch
	{
		private static void Postfix(QuestObjectiveView __instance)
		{
			QuestSearchFilterManager.HighlightQuestViewFromChild(__instance);
		}
	}

	internal static class QuestSearchFilterManager
	{
		private const string SearchBarName = "QuestSearchBar";
		private const float DebounceSeconds = 0.15f;
		private const int MaxConditionCount = 256;

		private static readonly Dictionary<QuestsListView, string> _filters = new Dictionary<QuestsListView, string>();
		private static readonly Dictionary<QuestsListView, int> _versions = new Dictionary<QuestsListView, int>();
		private static readonly Dictionary<QuestsListView, ListenerRegistration> _listeners = new Dictionary<QuestsListView, ListenerRegistration>();
		private static readonly Dictionary<string, QuestSearchData> _questCache = new Dictionary<string, QuestSearchData>();
		private static readonly Dictionary<GameQuest, CachedQuestMatch> _matchCache = new Dictionary<GameQuest, CachedQuestMatch>();
		private static readonly Dictionary<QuestListItem, string> _titleOriginals = new Dictionary<QuestListItem, string>();
		private static readonly Dictionary<QuestListItem, int> _listOrderOriginals = new Dictionary<QuestListItem, int>();
		private static readonly Dictionary<TMP_Text, string> _textOriginals = new Dictionary<TMP_Text, string>();
		private static readonly Dictionary<TMP_Text, bool> _richTextOriginals = new Dictionary<TMP_Text, bool>();
		private static readonly Dictionary<QuestView, string> _questViewIds = new Dictionary<QuestView, string>();
		private static readonly Dictionary<QuestView, EQuestStatus> _questViewStatuses = new Dictionary<QuestView, EQuestStatus>();
		private static readonly HashSet<TMP_Text> _ignoreTextChanged = new HashSet<TMP_Text>();
#if SPT_5_0_IL2CPP
		private static readonly Dictionary<TieredQuestListDisplayView, List<GameObject>> _hiddenBySearch =
			new Dictionary<TieredQuestListDisplayView, List<GameObject>>();
		private static readonly TextChangedAction _textChangedHandler = DelegateSupport.ConvertDelegate<TextChangedAction>(new Action<Object>(OnTextChanged));
#else
		private static readonly TextChangedAction _textChangedHandler = OnTextChanged;
#endif

		private static readonly GameMember _titleField = GameMember.Find(typeof(QuestListItem), "_title");
		private static readonly GameMember _questField = GameMember.Find(typeof(QuestView), "_quest");
		private static readonly GameMember _questViewField = GameMember.Find(typeof(QuestsListView), "_questView");
#if SPT_5_0_IL2CPP
		private static readonly GameMember _questListContainerField = GameMember.Find(typeof(FlatQuestListDisplayView), "_questListContainer");
#else
		private static readonly GameMember _questListContainerField = GameMember.Find(typeof(QuestsListView), "_questListContainer");
#endif
		private static readonly GameMember _questViewTitleField = GameMember.Find(typeof(QuestView), "_title");
		private static readonly GameMember _notesTitleField = GameMember.Find(typeof(NotesTaskDescription), "_title");
		private static readonly GameMember _notesLocationField = GameMember.Find(typeof(NotesTaskDescription), "_location");
		private static readonly GameMember _notesDescriptionField = GameMember.Find(typeof(NotesTaskDescription), "_description");
		private static readonly GameMember _objectiveDescriptionField = GameMember.Find(typeof(ObjectiveView<QuestObjectiveView>), "_description");

		private static bool _textEventHooked;
		private static int _nextVersion;
		private static QuestsListView _lastActiveListView;
		private static string _searchHistory = string.Empty;

		internal static void Attach(QuestsListView view, bool restoreHistory = true)
		{
			if (view == null)
			{
				return;
			}

			PruneDestroyedViewCaches();
			_lastActiveListView = view;
			UnregisterListener(view);
			if (!Settings.IsTaskSearchBarEnabled)
			{
				DisableView(view);
				return;
			}

			EnsureTextChangeHook();
			TMP_InputField input = FindSearchInput(view.transform);
			if (input == null)
			{
				return;
			}
			if (restoreHistory && Settings.IsKeepTaskSearchHistoryOnFocus)
			{
				if (string.IsNullOrEmpty(input.text) && !string.IsNullOrEmpty(_searchHistory))
				{
					input.text = _searchHistory;
				}
			}
			else if (restoreHistory)
			{
				_searchHistory = string.Empty;
				if (!string.IsNullOrEmpty(input.text)) input.text = string.Empty;
			}

			UnityAction<string> listener = RuntimeCompat.CreateUnityAction<string>(value => OnSearchChanged(view, value));
			_listeners[view] = new ListenerRegistration(input, listener);
			input.onValueChanged.AddListener(listener);
			OnSearchChanged(view, input.text);
		}

		internal static void Detach(QuestsListView view)
		{
			if (view == null)
			{
				return;
			}

			UnregisterListener(view);
			Invalidate(view);
			ClearFilterAndRestore(view);
			ClearViewCaches(view);
			_filters.Remove(view);
			_versions.Remove(view);
			QuestSearchBarBuilder.SetSearchInProgress(view, false);
			if (_lastActiveListView == view)
			{
				_lastActiveListView = null;
			}
		}

		internal static void OnSettingsChanged()
		{
			_questCache.Clear();
			_matchCache.Clear();
			if (!Settings.IsKeepTaskSearchHistoryOnFocus)
			{
				_searchHistory = string.Empty;
			}
			QuestsListView view = _lastActiveListView;
			if (view == null)
			{
				return;
			}

			QuestSearchBarBuilder.TryAttach(view);
			if (Settings.IsTaskSearchBarEnabled)
			{
				Attach(view, restoreHistory: false);
			}
			else
			{
				DisableView(view);
			}
		}

		internal static void Shutdown()
		{
			QuestsListView[] views = new QuestsListView[_listeners.Count];
			_listeners.Keys.CopyTo(views, 0);
			for (int i = 0; i < views.Length; i++)
			{
				UnregisterListener(views[i]);
			}

			if (_lastActiveListView != null)
			{
				ClearFilterAndRestore(_lastActiveListView);
			}

			if (_textEventHooked)
			{
				TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(_textChangedHandler);
				_textEventHooked = false;
			}

#if SPT_5_0_IL2CPP
			foreach (var display in new List<TieredQuestListDisplayView>(_hiddenBySearch.Keys))
				RestoreTieredVisibility(display);
#endif
			_filters.Clear();
			_versions.Clear();
			_listeners.Clear();
			_questCache.Clear();
			_matchCache.Clear();
			_titleOriginals.Clear();
			_listOrderOriginals.Clear();
			_textOriginals.Clear();
			_richTextOriginals.Clear();
			_questViewIds.Clear();
			_questViewStatuses.Clear();
			_ignoreTextChanged.Clear();
			_lastActiveListView = null;
			_searchHistory = string.Empty;
		}

		internal static void ApplyFilterToItem(QuestsListView view, QuestListItem item)
		{
			if (!Settings.IsTaskSearchBarEnabled || view == null || item == null)
			{
				return;
			}

			string filter = GetFilter(view);
			if (string.IsNullOrEmpty(filter))
			{
				ClearListTitleHighlight(item);
				return;
			}

			GameQuest quest = item.Quest;
			QuestMatchType match = quest != null ? GetMatchType(quest, filter) : QuestMatchType.None;
			if (match == QuestMatchType.None)
			{
				item.gameObject.SetActive(false);
				ClearListTitleHighlight(item);
				return;
			}

			if (match == QuestMatchType.Title)
			{
				ApplyListTitleHighlight(item, filter);
			}
			else
			{
				ClearListTitleHighlight(item);
			}
		}

#if SPT_5_0_IL2CPP
		// Undo only our changes before the game reapplies its status and completion filters.
		internal static void RestoreTieredVisibility(TieredQuestListDisplayView display)
		{
			List<GameObject> hidden;
			if (!_hiddenBySearch.TryGetValue(display, out hidden)) return;
			_hiddenBySearch.Remove(display);
			if (display == null) return;
			foreach (GameObject obj in hidden)
			{
				if (obj != null) obj.SetActive(true);
			}
		}

		internal static void ApplyTieredFilter(QuestsListView view, TieredQuestListDisplayView display)
		{
			if (!Settings.IsTaskSearchBarEnabled || view == null || display == null) return;
			string filter = GetFilter(view);
			QuestListItem[] items = display.GetComponentsInChildren<QuestListItem>(true);
			if (string.IsNullOrEmpty(filter))
			{
				if (_titleOriginals.Count > 0)
					foreach (var item in items) ClearListTitleHighlight(item);
				return;
			}

			var hidden = new List<GameObject>();
			_hiddenBySearch[display] = hidden;
			foreach (QuestListItem item in items)
			{
				if (item == null || !item.gameObject.activeSelf) continue;
				ApplyFilterToItem(view, item);
				if (!item.gameObject.activeSelf) hidden.Add(item.gameObject);
			}
			foreach (BaseQuestAccessoryGroupView group in display.EnumerateGroups())
			{
				if (group == null || !group.gameObject.activeSelf) continue;
				bool hasVisibleQuest = false;
				QuestListItem[] groupItems = group.GetComponentsInChildren<QuestListItem>(true);
				for (int i = 0; i < groupItems.Length; i++)
				{
					if (groupItems[i] != null && groupItems[i].gameObject.activeSelf)
					{
						hasVisibleQuest = true;
						break;
					}
				}
				// A collapsed group may not have spawned any rows yet.
				if (!hasVisibleQuest && groupItems.Length > 0)
				{
					hidden.Add(group.gameObject);
					group.gameObject.SetActive(false);
				}
			}
			display.UpdateCounter();
		}
#endif

		internal static void RefreshListItemHighlight(QuestListItem item)
		{
			if (item == null)
			{
				return;
			}

			QuestsListView view = item.GetComponentInParent<QuestsListView>(true);
			string filter = view != null ? GetFilter(view) : string.Empty;
			GameQuest quest = item.Quest;
			if (Settings.IsTaskSearchBarEnabled && !string.IsNullOrEmpty(filter) && quest != null &&
				GetMatchType(quest, filter) == QuestMatchType.Title)
			{
				ApplyListTitleHighlight(item, filter);
			}
			else
			{
				ClearListTitleHighlight(item);
			}
		}

		internal static void HighlightQuestView(QuestView view)
		{
			if (view == null)
			{
				return;
			}

			ResetQuestViewCacheIfNeeded(view);
			string filter = Settings.IsTaskSearchBarEnabled ? GetActiveFilter(view) : string.Empty;
			if (string.IsNullOrEmpty(filter))
			{
				RestoreQuestViewText(view);
				return;
			}

			ApplyQuestViewHighlight(view, filter);
		}

		internal static void HighlightQuestViewFromChild(Component child)
		{
			QuestView view = child != null ? child.GetComponentInParent<QuestView>(true) : null;
			if (view != null)
			{
				HighlightQuestView(view);
			}
		}

		private static void OnSearchChanged(QuestsListView view, string value)
		{
			if (!Settings.IsTaskSearchBarEnabled || view == null)
			{
				return;
			}
			_searchHistory = Settings.IsKeepTaskSearchHistoryOnFocus ? value ?? string.Empty : string.Empty;

			int version = ++_nextVersion;
			_versions[view] = version;
			QuestSearchBarBuilder.SetSearchInProgress(view, true);
			SearchBarExtendedPlugin plugin = SearchBarExtendedPlugin.Instance;
			if (plugin == null)
			{
				ApplyFilter(view, value);
				return;
			}

			plugin.RunCoroutine(ApplyFilterDelayed(view, value, version));
		}

		private static IEnumerator ApplyFilterDelayed(QuestsListView view, string value, int version)
		{
			yield return new WaitForSecondsRealtime(DebounceSeconds);
			int current;
			if (view == null || !_versions.TryGetValue(view, out current) || current != version)
			{
				yield break;
			}

			ApplyFilter(view, value);
		}

		private static void ApplyFilter(QuestsListView view, string value)
		{
			try
			{
				if (view == null || !Settings.IsTaskSearchBarEnabled)
				{
					return;
				}

				string normalized = string.IsNullOrEmpty(value) ? string.Empty : value.Trim();
				_filters[view] = normalized;
				_lastActiveListView = view;
				RefreshList(view);
				SortListByMatch(view, normalized);
				HighlightActiveQuestView(view);
			}
			catch (Exception ex)
			{
				LogError("Task search filtering failed", ex);
			}
			finally
			{
				QuestSearchBarBuilder.SetSearchInProgress(view, false);
			}
		}

		private static void DisableView(QuestsListView view)
		{
			UnregisterListener(view);
			Invalidate(view);
			ClearFilterAndRestore(view);
			QuestSearchBarBuilder.SetSearchInProgress(view, false);
		}

		private static void Invalidate(QuestsListView view)
		{
			_versions[view] = ++_nextVersion;
		}

		private static void UnregisterListener(QuestsListView view)
		{
			ListenerRegistration registration;
			if (_listeners.TryGetValue(view, out registration))
			{
				if (registration.Input != null)
				{
					registration.Input.onValueChanged.RemoveListener(registration.Listener);
				}
				_listeners.Remove(view);
			}
		}

		private static void ClearFilterAndRestore(QuestsListView view)
		{
			if (view == null)
			{
				return;
			}

			_filters[view] = string.Empty;
			try
			{
				RefreshList(view);
			}
			catch (Exception ex)
			{
				LogError("Could not restore the task list visibility", ex);
			}

			QuestListItem[] items = GetListItems(view);
			RestoreOriginalOrder(items);
			for (int i = 0; i < items.Length; i++)
			{
				ClearListTitleHighlight(items[i]);
			}
			HighlightActiveQuestView(view);
		}

		private static void HighlightActiveQuestView(QuestsListView listView)
		{
			QuestView questView = listView != null && _questViewField != null
				? _questViewField.GetValue(listView) as QuestView
				: null;
			if (questView == null && listView != null)
			{
				questView = listView.GetComponentInChildren<QuestView>(true);
			}
			if (questView != null)
			{
				HighlightQuestView(questView);
			}
		}

		private static void RefreshList(QuestsListView view)
		{
#if SPT_5_0_IL2CPP
			BaseQuestListDisplayView display = view != null ? view._activeDisplay : null;
			FlatQuestListDisplayView flatDisplay = RuntimeCompat.As<FlatQuestListDisplayView>(display);
			if (flatDisplay != null)
			{
				flatDisplay.UpdateVisibility();
			}
			else if (display != null)
			{
				display.ApplyFilters(view._questListExcludeFilter, view._listShowCompleted);
			}
#else
			view.UpdateVisibility();
#endif
		}

		private static void SortListByMatch(QuestsListView view, string filter)
		{
			QuestListItem[] items = GetListItems(view);
#if SPT_5_0_IL2CPP
			if (view == null || RuntimeCompat.As<FlatQuestListDisplayView>(view._activeDisplay) == null)
			{
				RestoreOriginalOrder(items);
				return;
			}
#endif
			if (string.IsNullOrEmpty(filter))
			{
				RestoreOriginalOrder(items);
				return;
			}

			CacheOriginalOrderIfNeeded(items);
			List<QuestSortEntry> entries = new List<QuestSortEntry>(items.Length);
			for (int i = 0; i < items.Length; i++)
			{
				QuestListItem item = items[i];
				if (item == null)
				{
					continue;
				}
				GameQuest quest = item.Quest;
				QuestMatchType match = quest != null ? GetMatchType(quest, filter) : QuestMatchType.None;
				entries.Add(new QuestSortEntry(item, GetMatchPriority(match), GetOriginalOrderIndex(item)));
			}

			entries.Sort((left, right) =>
			{
				int priority = left.Priority.CompareTo(right.Priority);
				return priority != 0 ? priority : left.OriginalIndex.CompareTo(right.OriginalIndex);
			});
			for (int i = 0; i < entries.Count; i++)
			{
				entries[i].Item.transform.SetSiblingIndex(i);
			}
		}

		private static QuestListItem[] GetListItems(QuestsListView view)
		{
			RectTransform container = null;
#if SPT_5_0_IL2CPP
			BaseQuestListDisplayView active = view != null ? view._activeDisplay : null;
			if (active == null) return new QuestListItem[0];
			FlatQuestListDisplayView display = RuntimeCompat.As<FlatQuestListDisplayView>(active);
			if (display == null) return active.GetComponentsInChildren<QuestListItem>(true);
			if (_questListContainerField != null)
			{
				container = _questListContainerField.GetValue(display) as RectTransform;
			}
#else
			if (view != null && _questListContainerField != null)
			{
				container = _questListContainerField.GetValue(view) as RectTransform;
			}
#endif
			if (container == null && view != null)
			{
				container = view.GetComponent<RectTransform>();
			}
			return container != null ? container.GetComponentsInChildren<QuestListItem>(true) : new QuestListItem[0];
		}

		private static void CacheOriginalOrderIfNeeded(QuestListItem[] items)
		{
			for (int i = 0; i < items.Length; i++)
			{
				QuestListItem item = items[i];
				if (item != null && !_listOrderOriginals.ContainsKey(item))
				{
					_listOrderOriginals[item] = item.transform.GetSiblingIndex();
				}
			}
		}

		private static void RestoreOriginalOrder(QuestListItem[] items)
		{
			if (_listOrderOriginals.Count == 0) return;
			Array.Sort(items, (left, right) => GetOriginalOrderIndex(left).CompareTo(GetOriginalOrderIndex(right)));
			for (int i = 0; i < items.Length; i++)
			{
				int original;
				if (items[i] != null && _listOrderOriginals.TryGetValue(items[i], out original))
				{
					items[i].transform.SetSiblingIndex(original);
					_listOrderOriginals.Remove(items[i]);
				}
			}
		}

		private static int GetOriginalOrderIndex(QuestListItem item)
		{
			int index;
			return item != null && _listOrderOriginals.TryGetValue(item, out index)
				? index
				: (item != null ? item.transform.GetSiblingIndex() : int.MaxValue);
		}

		private static int GetMatchPriority(QuestMatchType match)
		{
			switch (match)
			{
				case QuestMatchType.Title: return 0;
				case QuestMatchType.Objectives: return 1;
				case QuestMatchType.Location: return 2;
				case QuestMatchType.Description: return 3;
				default: return 4;
			}
		}

		private static QuestMatchType GetMatchType(GameQuest quest, string query)
		{
			if (quest == null)
			{
				return QuestMatchType.None;
			}

			CachedQuestMatch cachedMatch;
			if (_matchCache.TryGetValue(quest, out cachedMatch) &&
				cachedMatch.Status == quest.QuestStatus &&
				string.Equals(cachedMatch.Query, query, StringComparison.Ordinal))
			{
				return cachedMatch.Match;
			}

			QuestSearchData data = GetSearchData(quest);
			QuestMatchType result = QuestMatchType.None;
			if (Settings.IsSearchTaskTitleEnabled && Contains(data.Title, query)) result = QuestMatchType.Title;
			else if (Settings.IsSearchTaskObjectivesEnabled && Contains(data.Objectives, query)) result = QuestMatchType.Objectives;
			else if (Settings.IsSearchTaskLocationEnabled && Contains(data.Location, query)) result = QuestMatchType.Location;
			else if (Settings.IsSearchTaskDescriptionEnabled && Contains(data.Description, query)) result = QuestMatchType.Description;
			_matchCache[quest] = new CachedQuestMatch(query, quest.QuestStatus, result);
			return result;
		}

		private static QuestSearchData GetSearchData(GameQuest quest)
		{
			if (quest == null)
			{
				return default(QuestSearchData);
			}

			string id = quest.Id ?? quest.GetHashCode().ToString();
			QuestSearchData cached;
			if (_questCache.TryGetValue(id, out cached) && cached.Status == quest.QuestStatus)
			{
				return cached;
			}

			QuestSearchData data = new QuestSearchData
			{
				Title = quest.Template != null ? StripTags(quest.Template.Name) : string.Empty,
				Description = quest.Template != null ? StripTags(quest.Template.Description) : string.Empty,
				Objectives = Settings.IsSearchTaskObjectivesEnabled ? ExtractObjectivesText(quest) : string.Empty,
				Location = Settings.IsSearchTaskLocationEnabled ? ExtractLocationText(quest) : string.Empty,
				Status = quest.QuestStatus
			};
			_questCache[id] = data;
			return data;
		}

		internal static string ExtractObjectivesText(GameQuest quest, bool characterPage = false)
		{
			if (quest == null || quest.Template == null ||
				((characterPage || !Settings.IsSearchUnacceptedObjectivesEnabled) && !IsQuestAccepted(quest)))
			{
				return string.Empty;
			}

			IEnumerable<Condition> conditions = null;
			if (IsQuestAccepted(quest))
			{
				conditions = quest.NecessaryConditions;
			}
			else
			{
				GameConditionCollection statusConditions;
				if (quest.Conditions != null && quest.Conditions.TryGetValue(EQuestStatus.AvailableForFinish, out statusConditions))
				{
#if SPT_4_1 || SPT_5_0_IL2CPP
					conditions = statusConditions;
#else
					conditions = statusConditions.IEnumerable_0;
#endif
				}
			}

			StringBuilder builder = new StringBuilder();
			HashSet<Condition> visited = new HashSet<Condition>();
			int count = 0;
			if (conditions != null)
			{
				foreach (Condition condition in conditions)
				{
					AppendConditionTree(builder, condition, visited, ref count);
					if (count >= MaxConditionCount) break;
				}
			}
			return builder.ToString();
		}

		private static void AppendConditionTree(StringBuilder builder, Condition condition, HashSet<Condition> visited, ref int count)
		{
			if (condition == null || count >= MaxConditionCount || !visited.Add(condition))
			{
				return;
			}
			count++;
			Append(builder, StripTags(condition.FormattedDescription));

#if SPT_5_0_IL2CPP
			var children = condition.ChildConditions;
#else
			IEnumerable children = GameMember.Find(condition.GetType(), "ChildConditions")?.GetValue(condition) as IEnumerable;
#endif
			if (children == null)
			{
				return;
			}
			foreach (object child in children)
			{
				AppendConditionTree(builder, child as Condition, visited, ref count);
				if (count >= MaxConditionCount) break;
			}
		}

		private static string ExtractLocationText(GameQuest quest)
		{
			if (quest == null || quest.Template == null || string.IsNullOrEmpty(quest.Template.LocationId))
			{
				return string.Empty;
			}

			string id = quest.Template.LocationId;
			string localized = (id + " Name").Localized(null);
			return string.IsNullOrEmpty(localized) ? id : localized + " " + id;
		}

		private static bool IsQuestAccepted(GameQuest quest)
		{
			return quest != null && quest.QuestStatus != EQuestStatus.Locked && quest.QuestStatus != EQuestStatus.AvailableForStart;
		}

		private static bool Contains(string text, string query)
		{
			return PinyinSearch.Matches(text, query);
		}

		private static string GetFilter(QuestsListView view)
		{
			string filter;
			return view != null && _filters.TryGetValue(view, out filter) ? filter : string.Empty;
		}

		private static string GetActiveFilter(QuestView questView)
		{
			QuestsListView parent = questView != null ? questView.GetComponentInParent<QuestsListView>(true) : null;
			if (parent != null)
			{
				return GetFilter(parent);
			}
			return GetFilter(_lastActiveListView);
		}

		private static void ApplyListTitleHighlight(QuestListItem item, string query)
		{
			TMP_Text title = _titleField != null ? _titleField.GetValue(item) as TMP_Text : null;
			if (title == null)
			{
				return;
			}
			string original;
			if (!_titleOriginals.TryGetValue(item, out original) || !ContainsMarkTag(title.text))
			{
				original = title.text;
				_titleOriginals[item] = original;
			}
			SetTextSafely(title, MarkMatchPreservingTags(original, query));
		}

		private static void ClearListTitleHighlight(QuestListItem item)
		{
			if (item == null) return;
			string original;
			TMP_Text title = _titleField != null ? _titleField.GetValue(item) as TMP_Text : null;
			if (title != null && _titleOriginals.TryGetValue(item, out original))
			{
				if (ContainsMarkTag(title.text)) SetTextSafely(title, original);
				_titleOriginals.Remove(item);
			}
		}

		private static void ApplyQuestViewHighlight(QuestView view, string query)
		{
			TMP_Text[] texts = view.GetComponentsInChildren<TMP_Text>(true);
			for (int i = 0; i < texts.Length; i++)
			{
				TMP_Text text = texts[i];
				QuestTextKind kind = GetTextKind(text);
				if (kind == QuestTextKind.None)
				{
					continue;
				}
				string original;
				if (!_textOriginals.TryGetValue(text, out original))
				{
					original = text.text;
					_textOriginals[text] = original;
					_richTextOriginals[text] = text.richText;
				}
				else if (!ContainsMarkTag(text.text))
				{
					original = text.text;
					_textOriginals[text] = original;
				}
				if (IsHighlightEnabled(kind) && Contains(StripTags(original), query))
				{
					text.richText = true;
					SetTextSafely(text, MarkMatchPreservingTags(original, query));
				}
				else
				{
					RestoreText(text);
				}
			}
		}

		private static QuestTextKind GetTextKind(TMP_Text text)
		{
			if (text == null) return QuestTextKind.None;
			QuestView questView = text.GetComponentInParent<QuestView>(true);
			if (questView != null && _questViewTitleField != null && RuntimeCompat.SameObject(_questViewTitleField.GetValue(questView), text))
			{
				return QuestTextKind.Title;
			}

			NotesTaskDescription notes = text.GetComponentInParent<NotesTaskDescription>(true);
			if (notes != null)
			{
				if (_notesTitleField != null && RuntimeCompat.SameObject(_notesTitleField.GetValue(notes), text)) return QuestTextKind.Title;
				if (_notesLocationField != null && RuntimeCompat.SameObject(_notesLocationField.GetValue(notes), text)) return QuestTextKind.Location;
				if (_notesDescriptionField != null && RuntimeCompat.SameObject(_notesDescriptionField.GetValue(notes), text)) return QuestTextKind.Description;
			}

			QuestObjectiveView objective = text.GetComponentInParent<QuestObjectiveView>(true);
			if (objective != null && _objectiveDescriptionField != null && RuntimeCompat.SameObject(_objectiveDescriptionField.GetValue(objective), text))
			{
				return QuestTextKind.Objective;
			}
			return QuestTextKind.None;
		}

		private static bool IsHighlightEnabled(QuestTextKind kind)
		{
			switch (kind)
			{
				case QuestTextKind.Title: return Settings.IsSearchTaskTitleEnabled;
				case QuestTextKind.Objective: return Settings.IsSearchTaskObjectivesEnabled;
				case QuestTextKind.Location: return Settings.IsSearchTaskLocationEnabled;
				case QuestTextKind.Description: return Settings.IsSearchTaskDescriptionEnabled;
				default: return false;
			}
		}

		private static void RestoreQuestViewText(QuestView view)
		{
			if (view == null) return;
			TMP_Text[] texts = view.GetComponentsInChildren<TMP_Text>(true);
			for (int i = 0; i < texts.Length; i++)
			{
				RestoreText(texts[i]);
			}
		}

		private static void RestoreText(TMP_Text text)
		{
			if (text == null) return;
			string original;
			if (_textOriginals.TryGetValue(text, out original))
			{
				if (ContainsMarkTag(text.text)) SetTextSafely(text, original);
				_textOriginals.Remove(text);
			}
			bool richText;
			if (_richTextOriginals.TryGetValue(text, out richText))
			{
				text.richText = richText;
				_richTextOriginals.Remove(text);
			}
		}

		private static void EnsureTextChangeHook()
		{
			if (_textEventHooked) return;
			TMPro_EventManager.TEXT_CHANGED_EVENT.Add(_textChangedHandler);
			_textEventHooked = true;
		}

		private static void OnTextChanged(Object changedObject)
		{
			if (_lastActiveListView == null || string.IsNullOrEmpty(GetFilter(_lastActiveListView))) return;
			TMP_Text text = RuntimeCompat.As<TMP_Text>(changedObject);
			if (text == null || _ignoreTextChanged.Contains(text)) return;
			QuestTextKind kind = GetTextKind(text);
			if (kind == QuestTextKind.None) return;

			QuestView view = text.GetComponentInParent<QuestView>(true);
			string filter = Settings.IsTaskSearchBarEnabled ? GetActiveFilter(view) : string.Empty;
			string original;
			if (!_textOriginals.TryGetValue(text, out original))
			{
				if (ContainsMarkTag(text.text)) return;
				original = text.text;
				_textOriginals[text] = original;
				_richTextOriginals[text] = text.richText;
			}
			else if (!ContainsMarkTag(text.text))
			{
				original = text.text;
				_textOriginals[text] = original;
				if (!_richTextOriginals.ContainsKey(text)) _richTextOriginals[text] = text.richText;
			}
			if (!string.IsNullOrEmpty(filter) && IsHighlightEnabled(kind) && Contains(StripTags(original), filter))
			{
				text.richText = true;
				SetTextSafely(text, MarkMatchPreservingTags(original, filter));
			}
			else
			{
				RestoreText(text);
			}
		}

		private static void SetTextSafely(TMP_Text text, string value)
		{
			if (text == null || text.text == value) return;
			_ignoreTextChanged.Add(text);
			try
			{
				text.text = value;
			}
			finally
			{
				_ignoreTextChanged.Remove(text);
			}
		}

		private static void ResetQuestViewCacheIfNeeded(QuestView view)
		{
			string id = view.QuestId ?? string.Empty;
			GameQuest quest = _questField != null ? _questField.GetValue(view) as GameQuest : null;
			EQuestStatus status = quest != null ? quest.QuestStatus : EQuestStatus.Locked;
			string previousId;
			EQuestStatus previousStatus;
			bool changed = !_questViewIds.TryGetValue(view, out previousId) || previousId != id ||
				!_questViewStatuses.TryGetValue(view, out previousStatus) || previousStatus != status;
			if (!changed) return;

			_questViewIds[view] = id;
			_questViewStatuses[view] = status;
			TMP_Text[] texts = view.GetComponentsInChildren<TMP_Text>(true);
			for (int i = 0; i < texts.Length; i++)
			{
				_textOriginals.Remove(texts[i]);
				_richTextOriginals.Remove(texts[i]);
			}
		}

		private static void ClearViewCaches(QuestsListView listView)
		{
			QuestListItem[] items = GetListItems(listView);
			for (int i = 0; i < items.Length; i++)
			{
				_titleOriginals.Remove(items[i]);
				_listOrderOriginals.Remove(items[i]);
			}
			QuestView view = _questViewField != null ? _questViewField.GetValue(listView) as QuestView : null;
			if (view != null)
			{
				RestoreQuestViewText(view);
				_questViewIds.Remove(view);
				_questViewStatuses.Remove(view);
			}
		}

		private static void PruneDestroyedViewCaches()
		{
#if SPT_5_0_IL2CPP
			RemoveDestroyedKeys(_hiddenBySearch);
#endif
			RemoveDestroyedKeys(_filters);
			RemoveDestroyedKeys(_versions);
			RemoveDestroyedKeys(_listeners);
			RemoveDestroyedKeys(_titleOriginals);
			RemoveDestroyedKeys(_listOrderOriginals);
			RemoveDestroyedKeys(_textOriginals);
			RemoveDestroyedKeys(_richTextOriginals);
			RemoveDestroyedKeys(_questViewIds);
			RemoveDestroyedKeys(_questViewStatuses);
		}

		private static void RemoveDestroyedKeys<TKey, TValue>(Dictionary<TKey, TValue> dictionary) where TKey : Object
		{
			List<TKey> destroyed = null;
			foreach (TKey key in dictionary.Keys)
			{
				if (key != null) continue;
				if (destroyed == null) destroyed = new List<TKey>();
				destroyed.Add(key);
			}
			if (destroyed == null) return;
			for (int i = 0; i < destroyed.Count; i++) dictionary.Remove(destroyed[i]);
		}

		private static TMP_InputField FindSearchInput(Transform root)
		{
			Transform bar = FindChild(root, SearchBarName);
			return bar != null ? bar.GetComponent<TMP_InputField>() : null;
		}

		private static Transform FindChild(Transform root, string name)
		{
			if (root == null) return null;
			Transform direct = root.Find(name);
			if (direct != null) return direct;
			for (int i = 0; i < root.childCount; i++)
			{
				Transform found = FindChild(root.GetChild(i), name);
				if (found != null) return found;
			}
			return null;
		}

		private static void Append(StringBuilder builder, string value)
		{
			if (string.IsNullOrWhiteSpace(value)) return;
			builder.Append(value);
			builder.Append(' ');
		}

		private static void LogError(string context, Exception exception)
		{
			SearchBarExtendedPlugin.LogError(context + ": " + exception);
		}

		private sealed class ListenerRegistration
		{
			internal readonly TMP_InputField Input;
			internal readonly UnityAction<string> Listener;

			internal ListenerRegistration(TMP_InputField input, UnityAction<string> listener)
			{
				Input = input;
				Listener = listener;
			}
		}

		private struct QuestSearchData
		{
			internal string Title;
			internal string Objectives;
			internal string Location;
			internal string Description;
			internal EQuestStatus Status;
		}

		private struct CachedQuestMatch
		{
			internal readonly string Query;
			internal readonly EQuestStatus Status;
			internal readonly QuestMatchType Match;

			internal CachedQuestMatch(string query, EQuestStatus status, QuestMatchType match)
			{
				Query = query;
				Status = status;
				Match = match;
			}
		}

		private struct QuestSortEntry
		{
			internal readonly QuestListItem Item;
			internal readonly int Priority;
			internal readonly int OriginalIndex;

			internal QuestSortEntry(QuestListItem item, int priority, int originalIndex)
			{
				Item = item;
				Priority = priority;
				OriginalIndex = originalIndex;
			}
		}

		private enum QuestMatchType
		{
			None,
			Title,
			Objectives,
			Location,
			Description
		}

		private enum QuestTextKind
		{
			None,
			Title,
			Objective,
			Location,
			Description
		}
	}
}
