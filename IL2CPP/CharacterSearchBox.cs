using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SearchBarExtended.Patch
{
	internal static class CharacterSearchBox
	{
		internal static TMP_InputField Create(string name, RectTransform parent, TMP_Text fallback,
			string placeholder, Action clear, out TMP_Text count, Action<int> move = null)
		{
			var root = RuntimeCompat.CreateGameObject(name, typeof(RectTransform), typeof(LayoutElement), typeof(Image));
			root.SetActive(false);
			try
			{
				var rect = root.GetComponent<RectTransform>();
				rect.SetParent(parent, false);
				var input = root.AddComponent<TMP_InputField>();
				Configure(input, rect, fallback, placeholder, clear, out count, move);
				return input;
			}
			catch
			{
				UnityEngine.Object.Destroy(root);
				throw;
			}
		}

		private static void Configure(TMP_InputField input, RectTransform rect, TMP_Text fallback,
			string placeholderText, Action clear, out TMP_Text count, Action<int> move)
		{
			float right = move == null ? 115f : 187f;
			var style = QuestSearchBarBuilder.GetStashSearchField();
			var bg = rect.GetComponent<Image>();
			QuestSearchBarBuilder.ApplyBackgroundStyle(bg, null, style);
			input.targetGraphic = bg;
			input.contentType = TMP_InputField.ContentType.Standard;
			input.lineType = TMP_InputField.LineType.SingleLine;
			input.richText = false;
			var viewport = QuestSearchBarBuilder.CreateViewport(rect, style, right);
			TMP_Text Label(RectTransform parent, bool placeholder, string value)
			{
				var label = QuestSearchBarBuilder.CreateText(parent, null, style, placeholder, value);
				if (fallback?.font != null && style == null)
					label.font = fallback.font;
				label.enableAutoSizing = true;
				label.fontSizeMin = 10f;
				label.fontSizeMax = 18f;
				label.alignment = TextAlignmentOptions.MidlineLeft;
				label.richText = false;
				return label;
			}
			input.textViewport = viewport;
			input.textComponent = Label(viewport, false, string.Empty);
			input.placeholder = Label(viewport, true, placeholderText);
			input.placeholder.color = new Color(0.75f, 0.81f, 0.84f, 0.7f);
			count = Label(rect, false, string.Empty);
			count.name = "Matches";
			count.fontSizeMax = 14f;
			count.alignment = TextAlignmentOptions.MidlineRight;
			count.rectTransform.anchorMin = new Vector2(1f, 0f);
			count.rectTransform.offsetMin = new Vector2(-right - 3f, 2f);
			count.rectTransform.offsetMax = new Vector2(-right + 73f, -2f);
			void ButtonAt(string glyph, string name, float x, Action click)
			{
				var text = Label(rect, false, glyph);
				text.name = name;
				text.alignment = TextAlignmentOptions.Center;
				text.rectTransform.anchorMin = new Vector2(1f, 0f);
				text.rectTransform.offsetMin = new Vector2(x - 36f, 0f);
				text.rectTransform.offsetMax = new Vector2(x, 0f);
				text.raycastTarget = true;
				var button = text.gameObject.AddComponent<Button>();
				button.targetGraphic = text;
				button.onClick.AddListener((UnityAction)click);
			}
			ButtonAt("×", "Clear", -2f, clear);
			if (move != null)
			{
				ButtonAt("‹", "Previous", -74f, () => move(-1));
				ButtonAt("›", "Next", -38f, () => move(1));
			}
		}
	}
}
