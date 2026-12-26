using System;
using System.Collections.Generic;
using static SearchBarExtended.Patch.SearchHighlight;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace SearchBarExtended.Patch
{
	[HarmonyPatch(typeof(NodeBaseView), nameof(NodeBaseView.Show))]
	internal static class CategoryNodeHighlightPatch
	{
		private static void Postfix(NodeBaseView __instance)
		{
			CategorySearchHighlightManager.Apply(__instance);
		}
	}

	[HarmonyPatch(typeof(BrowseCategoriesPanel), nameof(BrowseCategoriesPanel.Close))]
	internal static class CategorySearchHighlightClosePatch
	{
		private static void Prefix(BrowseCategoriesPanel __instance)
		{
			CategorySearchHistoryManager.BeforeBaseClose(__instance);
			CategorySearchHighlightManager.ClearPanel(__instance);
		}
	}

	internal static class CategorySearchHighlightManager
	{
		private static readonly GameMember _nameField = GameMember.Find(typeof(NodeBaseView), "CategoryElementName");
		private static readonly Dictionary<BrowseCategoriesPanel, string> _queries = new Dictionary<BrowseCategoriesPanel, string>();
		private static readonly Dictionary<TMP_Text, string> _originalTexts = new Dictionary<TMP_Text, string>();
		private static readonly Dictionary<TMP_Text, bool> _originalRichText = new Dictionary<TMP_Text, bool>();

		internal static void SetQuery(BrowseCategoriesPanel panel, string value)
		{
			if (panel == null) return;
			PruneDestroyedObjects();

			string query = NormalizeQuery(panel, value);
			if (string.IsNullOrEmpty(query))
			{
				_queries.Remove(panel);
			}
			else
			{
				_queries[panel] = query;
			}
			RefreshPanel(panel);
		}

		internal static void Apply(NodeBaseView view)
		{
			if (view == null || _nameField == null) return;
			TMP_Text label = _nameField.GetValue(view) as TMP_Text;
			if (label == null) return;

			BrowseCategoriesPanel panel = view.GetComponentInParent<BrowseCategoriesPanel>(true);
			string query;
			if (panel == null || !CategorySearchScope.IsEnabled(panel) || !_queries.TryGetValue(panel, out query) ||
				string.IsNullOrEmpty(query))
			{
				Restore(label);
				return;
			}

			string original;
			if (!_originalTexts.TryGetValue(label, out original))
			{
				original = label.text ?? string.Empty;
				_originalTexts[label] = original;
				_originalRichText[label] = label.richText;
			}
			else if (!ContainsMarkTag(label.text))
			{
				original = label.text ?? string.Empty;
				_originalTexts[label] = original;
			}

			string highlighted = MarkMatchPreservingTags(original, query);
#if SPT_5_0_IL2CPP
			if (highlighted == original && PinyinSearch.HighlightEnabled && EnglishNames.Matches(view.Node?.Data?.Name, query))
				highlighted = MarkMatchPreservingTags(original, StripTags(original));
#endif
			if (!string.Equals(highlighted, original, StringComparison.Ordinal))
			{
				label.richText = true;
				label.text = highlighted;
			}
			else
			{
				label.text = original;
				bool richText;
				if (_originalRichText.TryGetValue(label, out richText)) label.richText = richText;
			}
		}

		internal static void OnSettingsChanged()
		{
			PruneDestroyedObjects();
			BrowseCategoriesPanel[] panels = new BrowseCategoriesPanel[_queries.Count];
			_queries.Keys.CopyTo(panels, 0);
			for (int i = 0; i < panels.Length; i++)
			{
				BrowseCategoriesPanel panel = panels[i];
				if (panel == null) continue;
				if (!CategorySearchScope.IsEnabled(panel))
				{
					ClearPanel(panel);
				}
				else
				{
					RefreshPanel(panel);
				}
			}
		}

		internal static void ClearPanel(BrowseCategoriesPanel panel)
		{
			if (panel == null) return;
			_queries.Remove(panel);
			NodeBaseView[] views = panel.GetComponentsInChildren<NodeBaseView>(true);
			for (int i = 0; i < views.Length; i++)
			{
				TMP_Text label = _nameField != null ? _nameField.GetValue(views[i]) as TMP_Text : null;
				Restore(label);
			}
		}

		internal static void Shutdown()
		{
			TMP_Text[] labels = new TMP_Text[_originalTexts.Count];
			_originalTexts.Keys.CopyTo(labels, 0);
			for (int i = 0; i < labels.Length; i++) Restore(labels[i]);
			_queries.Clear();
			_originalTexts.Clear();
			_originalRichText.Clear();
		}

		private static string NormalizeQuery(BrowseCategoriesPanel panel, string value)
		{
			if (!CategorySearchScope.IsEnabled(panel) || string.IsNullOrEmpty(value) ||
				value.StartsWith("#", StringComparison.Ordinal))
			{
				return string.Empty;
			}
			string query = value.Trim();
			return query.Length >= CategorySearchScope.GetMinimumLength(panel, query) ? query : string.Empty;
		}

		internal static void RefreshPanel(BrowseCategoriesPanel panel)
		{
			if (panel == null) return;
			NodeBaseView[] views = panel.GetComponentsInChildren<NodeBaseView>(true);
			for (int i = 0; i < views.Length; i++) Apply(views[i]);
		}

		private static void Restore(TMP_Text label)
		{
			if (label == null) return;
			string original;
			if (_originalTexts.TryGetValue(label, out original))
			{
				if (ContainsMarkTag(label.text)) label.text = original;
				_originalTexts.Remove(label);
			}
			bool richText;
			if (_originalRichText.TryGetValue(label, out richText))
			{
				label.richText = richText;
				_originalRichText.Remove(label);
			}
		}

		private static void PruneDestroyedObjects()
		{
			RemoveDestroyedKeys(_queries);
			RemoveDestroyedKeys(_originalTexts);
			RemoveDestroyedKeys(_originalRichText);
		}

		private static void RemoveDestroyedKeys<TKey, TValue>(Dictionary<TKey, TValue> dictionary) where TKey : UnityEngine.Object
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
	}
}
