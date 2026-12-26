using System.Collections.Generic;
using System.Reflection;
using EFT.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using SearchBarExtended;

namespace SearchBarExtended.Patch
{
	[HarmonyPatch(typeof(QuestsListView), "Show")]
	internal static class QuestsListViewShowPatch
	{
		private static void Postfix(QuestsListView __instance)
		{
			try
			{
				QuestSearchBarBuilder.TryAttach(__instance);
				QuestSearchFilterManager.Attach(__instance);
			}
			catch (System.Exception ex)
			{
				SearchBarExtendedPlugin.LogError("Failed to initialize the task search bar: " + ex);
			}
		}
	}

	internal static class QuestSearchBarBuilder
	{
		private const string SearchBarName = "QuestSearchBar";
#if SPT_5_0_IL2CPP
		private static string PlaceholderText => LanguageText.Get("搜索任务");

		internal static void TranslatePlaceholders()
		{
			var fields = new TMP_InputField[_placeholderDefaults.Count];
			_placeholderDefaults.Keys.CopyTo(fields, 0);
			foreach (var input in fields)
			{
				if (input == null) continue;
				_placeholderDefaults[input] = PlaceholderText;
				var label = RuntimeCompat.As<TMP_Text>(input.placeholder);
				if (label != null && !input.isFocused) label.text = PlaceholderText;
			}
		}
#else
		private const string PlaceholderText = "搜索任务";
#endif

		private const float SearchBarHeight = 60f;
		private const float SearchBarSpacing = 0f;
		private const float SearchBarPaddingX = 12f;
		private const float SearchBarPaddingY = 4f;
		private const float SearchBarFontSize = 28f;
		private const float SearchIconSize = 24f;
		private const float SearchIconPadding = 14f;
		private const float SearchCursorWidth = 2f;
		private const float SearchCursorHeight = 16f;
		private const float SearchCursorGap = 6f;
		private const float SearchCursorBlinkSpeed = 2.2f;
		private const float SearchCursorTextOffset = 2f;
		private const float SpinnerSpeed = 180f;

		private static readonly GameMember _toggleShowCompleted = GameMember.Find(typeof(QuestsListView), "_toggleShowCompleted");
		private static readonly GameMember _toggleShowLocked = GameMember.Find(typeof(QuestsListView), "_toggleShowLocked");
#if !SPT_3_11
		private static TMP_InputField _stashSearchField;
#endif
		private static readonly Dictionary<RectTransform, Vector2> _listOffsetMaxOriginal = new Dictionary<RectTransform, Vector2>();
		private static readonly Dictionary<QuestsListView, SearchIndicator> _indicators = new Dictionary<QuestsListView, SearchIndicator>();
		private static readonly Dictionary<TMP_InputField, string> _placeholderDefaults = new Dictionary<TMP_InputField, string>();

		public static void TryAttach(QuestsListView view)
		{
			if (view == null)
			{
				return;
			}

			if (!Settings.IsTaskSearchBarEnabled)
			{
				HideExistingSearchBar(view);
				return;
			}

			Transform filters = FindChild(view.transform, "Filters");
			Transform list = FindList(view, filters);
			if (filters == null && list == null)
			{
				SearchBarExtendedPlugin.LogError("Task search bar could not locate the quest list container.");
				return;
			}

			Transform parent = list != null ? list.parent : filters.parent;
			if (parent == null)
			{
				return;
			}

			Transform existing = parent.Find(SearchBarName);
			if (existing != null)
			{
				UpdateExistingSearchBar(RuntimeCompat.As<RectTransform>(existing), RuntimeCompat.As<RectTransform>(filters), RuntimeCompat.As<RectTransform>(list), view);
				return;
			}

			Toggle completed = _toggleShowCompleted != null ? _toggleShowCompleted.GetValue(view) as Toggle : null;
			Toggle locked = _toggleShowLocked != null ? _toggleShowLocked.GetValue(view) as Toggle : null;
			Toggle styleSource = completed != null ? completed : locked;

			GameObject root = RuntimeCompat.CreateGameObject(SearchBarName, typeof(RectTransform), typeof(LayoutElement), typeof(Image), typeof(TMP_InputField));
			root.transform.SetParent(parent, false);
			if (list != null)
			{
				root.transform.SetSiblingIndex(list.GetSiblingIndex());
			}
			else
			{
				root.transform.SetAsLastSibling();
			}

			RectTransform rootRect = root.GetComponent<RectTransform>();
			ApplyFixedHeight(rootRect, SearchBarHeight);

			RectTransform listRect = RuntimeCompat.As<RectTransform>(list);
			RectTransform filtersRect = RuntimeCompat.As<RectTransform>(filters);
			PositionBetweenFiltersAndList(filtersRect, listRect, rootRect, SearchBarHeight, SearchBarSpacing);

			LayoutElement layout = root.GetComponent<LayoutElement>();
			layout.minHeight = SearchBarHeight;
			layout.preferredHeight = SearchBarHeight;
			layout.flexibleHeight = 0f;

			TMP_InputField stashField = GetStashSearchField();
			Image background = root.GetComponent<Image>();
			ApplyBackgroundStyle(background, styleSource, stashField);

			TMP_InputField input = root.GetComponent<TMP_InputField>();
			input.lineType = TMP_InputField.LineType.SingleLine;
			input.contentType = TMP_InputField.ContentType.Standard;
			input.interactable = true;
			input.targetGraphic = background;

			float rightPadding = SearchIconSize + SearchIconPadding + SearchCursorGap + SearchCursorWidth;
			RectTransform viewport = CreateViewport(root.transform, stashField, rightPadding);
			TMP_Text text = CreateText(viewport, styleSource, stashField, false, string.Empty);
			TMP_Text placeholder = CreateText(viewport, styleSource, stashField, true, PlaceholderText);
			if (stashField == null)
			{
				placeholder.color = new Color(placeholder.color.r, placeholder.color.g, placeholder.color.b, 0.5f);
			}

			input.textViewport = viewport;
			input.textComponent = text;
			input.placeholder = placeholder;

			ConfigurePlaceholderBehavior(input, placeholder);
			SearchIndicator indicator = CreateSearchIndicator(root.transform, stashField);
			if (indicator != null)
			{
				GameObject cursor = CreateSearchCursor(text, input);
				indicator.AttachCursor(cursor);
				RegisterIndicator(view, indicator);
			}
			AdjustListLayout(listRect, rootRect);
		}

		internal static void SetSearchInProgress(QuestsListView view, bool searching)
		{
			if (view == null)
			{
				return;
			}
			SearchIndicator indicator;
			if (_indicators.TryGetValue(view, out indicator))
			{
				indicator.SetSearching(searching);
			}
		}

		internal static void Release(QuestsListView view)
		{
			if (view == null)
			{
				return;
			}

			Transform bar = FindChild(view.transform, SearchBarName);
			if (bar != null)
			{
				TMP_InputField input = bar.GetComponent<TMP_InputField>();
				if (input != null)
				{
					_placeholderDefaults.Remove(input);
				}
				Object.Destroy(bar.gameObject);
			}

			_indicators.Remove(view);
			RestoreListLayout(view);
		}

		internal static void ClearSearchText(QuestsListView view)
		{
			if (view == null) return;
			Transform bar = FindChild(view.transform, SearchBarName);
			TMP_InputField input = bar != null ? bar.GetComponent<TMP_InputField>() : null;
			if (input != null && !string.IsNullOrEmpty(input.text))
			{
				input.text = string.Empty;
			}
		}

		internal static void Shutdown()
		{
			QuestsListView[] views = new QuestsListView[_indicators.Count];
			_indicators.Keys.CopyTo(views, 0);
			for (int i = 0; i < views.Length; i++)
			{
				Release(views[i]);
			}
			_indicators.Clear();
			_placeholderDefaults.Clear();
			_listOffsetMaxOriginal.Clear();
#if !SPT_3_11
			_stashSearchField = null;
#endif
		}

		private static void RegisterIndicator(QuestsListView view, SearchIndicator indicator)
		{
			if (view == null || indicator == null)
			{
				return;
			}
			SearchIndicator existing;
			if (_indicators.TryGetValue(view, out existing))
			{
				existing.Destroy();
				_indicators.Remove(view);
			}
			_indicators[view] = indicator;
		}

		private static void ConfigurePlaceholderBehavior(TMP_InputField input, TMP_Text placeholder)
		{
			if (input == null || placeholder == null)
			{
				return;
			}
			if (_placeholderDefaults.ContainsKey(input))
			{
				return;
			}

			_placeholderDefaults[input] = placeholder.text;
			input.onSelect.AddListener(RuntimeCompat.CreateUnityAction<string>(_ =>
			{
				placeholder.text = string.Empty;
				input.ActivateInputField();
			}));
			input.onDeselect.AddListener(RuntimeCompat.CreateUnityAction<string>(_ =>
			{
				if (string.IsNullOrEmpty(input.text))
				{
					placeholder.text = _placeholderDefaults[input];
				}
			}));
		}

		private static void HideExistingSearchBar(QuestsListView view)
		{
			if (view == null)
			{
				return;
			}
			Transform existing = FindChild(view.transform, SearchBarName);
			if (existing != null)
			{
				existing.gameObject.SetActive(false);
			}
			SetSearchInProgress(view, false);
			RestoreListLayout(view);
		}

		private static void UpdateExistingSearchBar(RectTransform barRect, RectTransform filtersRect, RectTransform listRect, QuestsListView view)
		{
			if (barRect == null)
			{
				return;
			}
			barRect.gameObject.SetActive(true);
			ApplyFixedHeight(barRect, SearchBarHeight);
			PositionBetweenFiltersAndList(filtersRect, listRect, barRect, SearchBarHeight, SearchBarSpacing);
			AdjustListLayout(listRect, barRect);
			EnsureIndicator(view, barRect);
		}

		private static void EnsureIndicator(QuestsListView view, RectTransform barRect)
		{
			if (view == null || barRect == null)
			{
				return;
			}
			SearchIndicator indicator;
			if (_indicators.TryGetValue(view, out indicator))
			{
				EnsureCursorForIndicator(indicator, barRect);
				return;
			}
			TMP_InputField stashField = GetStashSearchField();
			SearchIndicator created = CreateSearchIndicator(barRect, stashField);
			if (created != null)
			{
				EnsureCursorForIndicator(created, barRect);
				RegisterIndicator(view, created);
			}
		}

		private static void EnsureCursorForIndicator(SearchIndicator indicator, RectTransform barRect)
		{
			if (indicator == null || barRect == null)
			{
				return;
			}
			if (indicator.HasCursor)
			{
				return;
			}
			TMP_InputField input = barRect.GetComponent<TMP_InputField>();
			if (input == null)
			{
				return;
			}
			TMP_Text text = input.textComponent;
			if (text == null)
			{
				return;
			}
			GameObject cursor = CreateSearchCursor(text, input);
			indicator.AttachCursor(cursor);
		}

		private static SearchIndicator CreateSearchIndicator(Transform parent, TMP_InputField stashField)
		{
			RectTransform root = RuntimeCompat.CreateGameObject("SearchIndicator", typeof(RectTransform)).GetComponent<RectTransform>();
			root.SetParent(parent, false);
			root.anchorMin = new Vector2(1f, 0.5f);
			root.anchorMax = new Vector2(1f, 0.5f);
			root.pivot = new Vector2(1f, 0.5f);
			root.sizeDelta = new Vector2(SearchIconSize, SearchIconSize);
			root.anchoredPosition = new Vector2(-SearchIconPadding, 0f);

			GameObject icon = null;
			GameObject loader = null;
			if (stashField != null)
			{
				TryCloneIndicators(stashField.transform, root, out icon, out loader);
			}

			if (icon == null)
			{
				icon = CreateFallbackIcon(root);
			}
			if (loader == null)
			{
				loader = CreateFallbackLoader(icon, root);
			}

			SearchIndicator indicator = new SearchIndicator(root, icon, loader);
			indicator.SetSearching(false);
			return indicator;
		}

		private static GameObject CreateSearchCursor(TMP_Text text, TMP_InputField input)
		{
			if (text == null || input == null)
			{
				return null;
			}

			GameObject go = RuntimeCompat.CreateGameObject("SearchCursor", typeof(RectTransform), typeof(Image), typeof(SearchCursor));
			go.transform.SetParent(text.transform, false);
			RectTransform rect = go.GetComponent<RectTransform>();
			rect.anchorMin = new Vector2(0f, 0.5f);
			rect.anchorMax = new Vector2(0f, 0.5f);
			rect.pivot = new Vector2(0f, 0.5f);
			rect.sizeDelta = new Vector2(SearchCursorWidth, SearchCursorHeight);
			rect.anchoredPosition = Vector2.zero;

			Image image = go.GetComponent<Image>();
			image.color = text.color;

			SearchCursor cursor = go.GetComponent<SearchCursor>();
			cursor.Speed = SearchCursorBlinkSpeed;
			cursor.Initialize(text, input);
			return go;
		}

		private static void TryCloneIndicators(Transform sourceRoot, RectTransform targetParent, out GameObject icon, out GameObject loader)
		{
			icon = null;
			loader = null;

			Transform iconSource = FindChildByNameContains(sourceRoot, "Search") ?? FindChildByNameContains(sourceRoot, "Icon");
			Transform loaderSource = FindChildByNameContains(sourceRoot, "Loader") ?? FindChildByNameContains(sourceRoot, "Loading");

			if (iconSource != null)
			{
				icon = Object.Instantiate(iconSource.gameObject, targetParent, false);
				ResetRect(icon.GetComponent<RectTransform>());
			}
			if (loaderSource != null)
			{
				loader = Object.Instantiate(loaderSource.gameObject, targetParent, false);
				ResetRect(loader.GetComponent<RectTransform>());
				EnsureSpinner(loader);
			}
		}

		private static GameObject CreateFallbackIcon(RectTransform parent)
		{
			GameObject go = RuntimeCompat.CreateGameObject("SearchIcon", typeof(RectTransform), typeof(Image));
			go.transform.SetParent(parent, false);
			RectTransform rect = go.GetComponent<RectTransform>();
			ResetRect(rect);
			Image image = go.GetComponent<Image>();
			image.color = new Color(1f, 1f, 1f, 0.85f);
			return go;
		}

		private static GameObject CreateFallbackLoader(GameObject iconSource, RectTransform parent)
		{
			GameObject go;
			if (iconSource != null)
			{
				go = Object.Instantiate(iconSource, parent, false);
				go.name = "SearchLoader";
			}
			else
			{
				go = RuntimeCompat.CreateGameObject("SearchLoader", typeof(RectTransform), typeof(Image));
				go.transform.SetParent(parent, false);
			}
			ResetRect(go.GetComponent<RectTransform>());
			EnsureSpinner(go);
			return go;
		}

		private static void EnsureSpinner(GameObject loader)
		{
			if (loader == null)
			{
				return;
			}
			if (loader.GetComponent<Animator>() != null || loader.GetComponent<Animation>() != null)
			{
				return;
			}
			SearchSpinner spinner = loader.GetComponent<SearchSpinner>();
			if (spinner == null)
			{
				spinner = loader.AddComponent<SearchSpinner>();
				spinner.Speed = SpinnerSpeed;
			}
		}

		private static void ResetRect(RectTransform rect)
		{
			if (rect == null)
			{
				return;
			}
			rect.anchorMin = new Vector2(0.5f, 0.5f);
			rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.anchoredPosition = Vector2.zero;
			rect.sizeDelta = new Vector2(SearchIconSize, SearchIconSize);
		}

		private static Transform FindChildByNameContains(Transform root, string token)
		{
			if (root == null)
			{
				return null;
			}
			for (int i = 0; i < root.childCount; i++)
			{
				Transform child = root.GetChild(i);
				if (child.name.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return child;
				}
				Transform found = FindChildByNameContains(child, token);
				if (found != null)
				{
					return found;
				}
			}
			return null;
		}

		private static Transform FindChild(Transform root, string name)
		{
			if (root == null)
			{
				return null;
			}
			Transform direct = root.Find(name);
			if (direct != null)
			{
				return direct;
			}
			for (int i = 0; i < root.childCount; i++)
			{
				Transform found = FindChild(root.GetChild(i), name);
				if (found != null)
				{
					return found;
				}
			}
			return null;
		}

		internal static void ApplyBackgroundStyle(Image target, Toggle source, TMP_InputField stashField)
		{
			Image stashBg = stashField != null ? stashField.GetComponent<Image>() : null;
			if (stashBg != null)
			{
				target.sprite = stashBg.sprite;
				target.type = stashBg.type;
				target.color = stashBg.color;
				target.material = stashBg.material;
				target.raycastTarget = true;
				return;
			}

			Image sourceImage = source != null ? RuntimeCompat.As<Image>(source.targetGraphic) : null;
			if (sourceImage == null)
			{
				target.color = new Color(0f, 0f, 0f, 0.35f);
				return;
			}
			target.sprite = sourceImage.sprite;
			target.type = sourceImage.type;
			target.color = sourceImage.color;
			target.raycastTarget = true;
		}

		internal static TMP_InputField GetStashSearchField()
		{
#if SPT_3_11
			return null;
#else
			if (_stashSearchField != null)
			{
				return _stashSearchField;
			}

			TMP_InputField[] fields = Resources.FindObjectsOfTypeAll<TMP_InputField>();
			for (int i = 0; i < fields.Length; i++)
			{
				TMP_InputField field = fields[i];
				if (field == null)
				{
					continue;
				}
				if (field.GetComponentInParent<StashSearchWindow>(true) != null)
				{
					_stashSearchField = field;
					return _stashSearchField;
				}
			}
			return null;
#endif
		}

		internal static RectTransform CreateViewport(Transform parent, TMP_InputField stashField, float extraRight)
		{
			float padX = stashField != null ? SearchBarPaddingX : 8f;
			float padY = stashField != null ? SearchBarPaddingY : 3f;
			GameObject viewport = RuntimeCompat.CreateGameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
			viewport.transform.SetParent(parent, false);
			RectTransform rect = viewport.GetComponent<RectTransform>();
			rect.anchorMin = new Vector2(0f, 0f);
			rect.anchorMax = new Vector2(1f, 1f);
			rect.offsetMin = new Vector2(padX, padY);
			rect.offsetMax = new Vector2(-(padX + extraRight), -padY);
			return rect;
		}

		internal static TMP_Text CreateText(RectTransform parent, Toggle styleSource, TMP_InputField stashField, bool isPlaceholder, string text)
		{
			GameObject textGo = RuntimeCompat.CreateGameObject(isPlaceholder ? "Placeholder" : "Text", typeof(RectTransform), typeof(TextMeshProUGUI));
			textGo.transform.SetParent(parent, false);
			RectTransform rect = textGo.GetComponent<RectTransform>();
			rect.anchorMin = new Vector2(0f, 0f);
			rect.anchorMax = new Vector2(1f, 1f);
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;

			TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
			ApplyTextStyle(tmp, styleSource, stashField, isPlaceholder);
			tmp.raycastTarget = false;
			tmp.text = text;
			return tmp;
		}

		private static void ApplyTextStyle(TextMeshProUGUI target, Toggle source, TMP_InputField stashField, bool isPlaceholder)
		{
			TMP_Text stashText = stashField != null ? (isPlaceholder ? RuntimeCompat.As<TMP_Text>(stashField.placeholder) : stashField.textComponent) : null;
			if (stashText != null)
			{
				target.font = stashText.font;
				target.color = stashText.color;
				target.fontStyle = stashText.fontStyle;
				target.alignment = stashText.alignment;
				target.fontSize = SearchBarFontSize;
				return;
			}

			TMP_Text sourceText = source != null ? source.GetComponentInChildren<TMP_Text>(true) : null;
			if (sourceText != null)
			{
				target.font = sourceText.font;
				target.color = sourceText.color;
				target.fontStyle = sourceText.fontStyle;
				target.alignment = sourceText.alignment;
				target.fontSize = SearchBarFontSize;
				return;
			}
			target.fontSize = SearchBarFontSize;
			target.color = Color.white;
			target.alignment = TextAlignmentOptions.Left;
		}

		private static void ApplyFixedHeight(RectTransform rect, float height)
		{
			rect.sizeDelta = new Vector2(0f, height);
		}

		private static void PositionBetweenFiltersAndList(RectTransform filtersRect, RectTransform listRect, RectTransform barRect, float height, float spacing)
		{
			if (barRect == null)
			{
				return;
			}

			barRect.anchorMin = new Vector2(0f, 1f);
			barRect.anchorMax = new Vector2(1f, 1f);
			barRect.pivot = new Vector2(0.5f, 1f);

			float baseTop = 0f;
			if (listRect != null)
			{
				EnsureListBaseline(listRect);
				baseTop = _listOffsetMaxOriginal[listRect].y;
			}
			else if (filtersRect != null)
			{
				baseTop = -filtersRect.rect.height;
			}

			float yMax = baseTop - spacing;
			float yMin = yMax - height;
			barRect.offsetMin = new Vector2(0f, yMin);
			barRect.offsetMax = new Vector2(0f, yMax);
		}

		private static void AdjustListLayout(RectTransform listRect, RectTransform barRect)
		{
			if (listRect == null || barRect == null)
			{
				return;
			}

			EnsureListBaseline(listRect);
			float barBottom = barRect.offsetMin.y;
			Vector2 original = _listOffsetMaxOriginal[listRect];
			listRect.offsetMax = new Vector2(original.x, barBottom);
		}

		private static void EnsureListBaseline(RectTransform listRect)
		{
			if (!_listOffsetMaxOriginal.ContainsKey(listRect))
			{
				_listOffsetMaxOriginal[listRect] = listRect.offsetMax;
			}
		}

		private static Transform FindList(QuestsListView view, Transform filters)
		{
#if SPT_5_0_IL2CPP
			if (view._displayContainer != null) return view._displayContainer;
#endif
			return FindChild(filters != null ? filters.parent : view.transform, "List");
		}

		private static void RestoreListLayout(QuestsListView view)
		{
			if (view == null)
			{
				return;
			}
			Transform list = FindList(view, FindChild(view.transform, "Filters"));
			RectTransform listRect = RuntimeCompat.As<RectTransform>(list);
			Vector2 original;
			if (listRect != null && _listOffsetMaxOriginal.TryGetValue(listRect, out original))
			{
				listRect.offsetMax = original;
				_listOffsetMaxOriginal.Remove(listRect);
			}
		}

		private sealed class SearchIndicator
		{
			private readonly RectTransform _root;
			private readonly GameObject _icon;
			private readonly GameObject _loader;
			private GameObject _cursor;
			private SearchCursor _cursorBlinker;

			public SearchIndicator(RectTransform root, GameObject icon, GameObject loader)
			{
				_root = root;
				_icon = icon;
				_loader = loader;
				_cursor = null;
				_cursorBlinker = null;
			}

			public bool HasCursor
			{
				get { return _cursor != null; }
			}

			public void AttachCursor(GameObject cursor)
			{
				if (cursor == null)
				{
					return;
				}
				_cursor = cursor;
				_cursorBlinker = cursor.GetComponent<SearchCursor>();
			}

			public void SetSearching(bool searching)
			{
				if (_root == null)
				{
					return;
				}
				if (_icon != null)
				{
					_icon.SetActive(!searching);
				}
				if (_loader != null)
				{
					_loader.SetActive(searching);
				}
				if (_cursor != null && !_cursor.activeSelf)
				{
					_cursor.SetActive(true);
				}
				if (_cursorBlinker != null)
				{
					_cursorBlinker.SetActive(searching);
				}
			}

			public void Destroy()
			{
				if (_root != null)
				{
					Object.Destroy(_root.gameObject);
				}
				if (_cursor != null)
				{
					Object.Destroy(_cursor.gameObject);
				}
			}
		}

		internal sealed class SearchSpinner : MonoBehaviour
		{
			public float Speed = SpinnerSpeed;

#if SPT_5_0_IL2CPP
			public SearchSpinner(System.IntPtr pointer) : base(pointer) { }
#endif

			public void Update()
			{
				transform.Rotate(0f, 0f, -Speed * Time.unscaledDeltaTime);
			}
		}

		internal sealed class SearchCursor : MonoBehaviour
		{
			public float Speed = SearchCursorBlinkSpeed;

#if SPT_5_0_IL2CPP
			public SearchCursor(System.IntPtr pointer) : base(pointer) { }
#endif

			private Image _image;
			private TMP_Text _text;
			private TMP_InputField _input;
			private RectTransform _rect;
			private bool _active;
			private bool _forceActive;

			public void Awake()
			{
				_image = GetComponent<Image>();
				_rect = GetComponent<RectTransform>();
			}

			public void Initialize(TMP_Text text, TMP_InputField input)
			{
				_text = text;
				_input = input;
			}

			public void SetActive(bool active)
			{
				_forceActive = active;
				if (!_forceActive && !IsFocused())
				{
					_active = false;
					SetAlpha(0f);
				}
			}

			public void LateUpdate()
			{
				if (_image == null || _text == null || _input == null || _rect == null)
				{
					return;
				}
				bool shouldShow = _forceActive || IsFocused();
				if (!shouldShow)
				{
					if (_active)
					{
						_active = false;
						SetAlpha(0f);
					}
					return;
				}

				_active = true;
				UpdatePosition();
				float t = Mathf.PingPong(Time.unscaledTime * Speed, 1f);
				SetAlpha(0.2f + 0.8f * t);
			}

			private bool IsFocused()
			{
				return _input != null && _input.isFocused;
			}

			private void UpdatePosition()
			{
				_text.ForceMeshUpdate(true, true);
				int count = _text.textInfo.characterCount;
				float x = 0f;
				if (count > 0)
				{
					TMP_CharacterInfo info = _text.textInfo.characterInfo[count - 1];
					x = info.topRight.x + SearchCursorTextOffset;
				}
				float maxX = _text.rectTransform.rect.width - SearchCursorWidth;
				if (maxX < 0f)
				{
					maxX = 0f;
				}
				x = Mathf.Clamp(x, 0f, maxX);
				_rect.anchoredPosition = new Vector2(x, 0f);
			}

			private void SetAlpha(float alpha)
			{
				if (_image == null)
				{
					return;
				}
				Color color = _image.color;
				color.a = alpha;
				_image.color = color;
			}
		}
	}
}
