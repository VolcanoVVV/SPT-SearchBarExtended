using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace SearchBarExtended
{
	internal static partial class Settings
	{
		private static readonly Color DefaultHighlightColor = new Color(1f, 240f / 255f, 0f, 128f / 255f);

		internal static ConfigEntry<bool> ModEnabled;
		internal static ConfigEntry<bool> FixFleaSearch;
		internal static ConfigEntry<bool> FixHandbookSearch;
#if !SPT_3_11
		internal static ConfigEntry<bool> FixStashSearch;
#endif
		internal static ConfigEntry<bool> EnableTaskListSearchBar;
		internal static ConfigEntry<bool> SearchTaskTitle;
		internal static ConfigEntry<bool> SearchTaskDescription;
		internal static ConfigEntry<bool> SearchTaskObjectives;
		internal static ConfigEntry<bool> SearchTaskLocation;
		internal static ConfigEntry<bool> SearchUnacceptedObjectives;
		internal static ConfigEntry<bool> KeepTaskSearchHistoryOnFocus;
		internal static ConfigEntry<bool> KeepFleaSearchHistory;
		internal static ConfigEntry<bool> KeepHandbookSearchHistory;
		internal static ConfigEntry<bool> KeepBuildsSearchHistory;
#if !SPT_3_11
		internal static ConfigEntry<bool> KeepStashSearchHistory;
#endif
		internal static ConfigEntry<Color> HighlightColor;
		internal static ConfigEntry<int> FleaSearchLatinMinLength;
		internal static ConfigEntry<int> FleaSearchCjkMinLength;
		internal static ConfigEntry<float> FleaSearchDebounceSeconds;
		internal static ConfigEntry<int> HandbookSearchLatinMinLength;
		internal static ConfigEntry<int> HandbookSearchCjkMinLength;
		internal static ConfigEntry<float> HandbookSearchDebounceSeconds;
#if !SPT_3_11
		internal static ConfigEntry<float> StashSearchDebounceSeconds;
#endif
		internal static ConfigEntry<bool> EnablePinyinSearch;
		internal static ConfigEntry<bool> EnablePinyinInitialSearch;
		internal static ConfigEntry<bool> EnablePinyinResultHighlight;
		internal static ConfigEntry<int> PinyinSearchMinimumLength;

		internal static bool IsModEnabled => ModEnabled == null || ModEnabled.Value;
		internal static bool IsFleaSearchFixEnabled => IsModEnabled && (FixFleaSearch == null || FixFleaSearch.Value);
		internal static bool IsHandbookSearchFixEnabled => IsModEnabled && (FixHandbookSearch == null || FixHandbookSearch.Value);
#if !SPT_3_11
		internal static bool IsStashSearchFixEnabled => IsModEnabled && (FixStashSearch == null || FixStashSearch.Value);
#endif
		internal static bool IsTaskSearchBarEnabled => IsModEnabled && (EnableTaskListSearchBar == null || EnableTaskListSearchBar.Value);
		internal static bool IsSearchTaskTitleEnabled => IsModEnabled && (SearchTaskTitle == null || SearchTaskTitle.Value);
		internal static bool IsSearchTaskDescriptionEnabled => IsModEnabled && (SearchTaskDescription == null || SearchTaskDescription.Value);
		internal static bool IsSearchTaskObjectivesEnabled => IsModEnabled && (SearchTaskObjectives == null || SearchTaskObjectives.Value);
		internal static bool IsSearchTaskLocationEnabled => IsModEnabled && (SearchTaskLocation == null || SearchTaskLocation.Value);
		internal static bool IsSearchUnacceptedObjectivesEnabled => IsSearchTaskObjectivesEnabled && (SearchUnacceptedObjectives == null || SearchUnacceptedObjectives.Value);
		internal static bool IsKeepTaskSearchHistoryOnFocus => IsModEnabled && (KeepTaskSearchHistoryOnFocus == null || KeepTaskSearchHistoryOnFocus.Value);
		internal static bool IsKeepFleaSearchHistoryEnabled => IsModEnabled && (KeepFleaSearchHistory == null || KeepFleaSearchHistory.Value);
		internal static bool IsKeepHandbookSearchHistoryEnabled => IsModEnabled && (KeepHandbookSearchHistory == null || KeepHandbookSearchHistory.Value);
		internal static bool IsKeepBuildsSearchHistoryEnabled => IsModEnabled && (KeepBuildsSearchHistory == null || KeepBuildsSearchHistory.Value);
#if !SPT_3_11
		internal static bool IsKeepStashSearchHistoryEnabled => IsModEnabled && (KeepStashSearchHistory == null || KeepStashSearchHistory.Value);
#endif
		internal static Color HighlightColorValue => HighlightColor != null ? HighlightColor.Value : DefaultHighlightColor;
		internal static int FleaSearchLatinMinLengthValue => ClampMinLength(FleaSearchLatinMinLength != null ? FleaSearchLatinMinLength.Value : 2);
		internal static int FleaSearchCjkMinLengthValue => ClampMinLength(FleaSearchCjkMinLength != null ? FleaSearchCjkMinLength.Value : 1);
		internal static float FleaSearchDebounceSecondsValue => Mathf.Clamp(FleaSearchDebounceSeconds != null ? FleaSearchDebounceSeconds.Value : 0.2f, 0.05f, 1f);
		internal static int HandbookSearchLatinMinLengthValue => ClampMinLength(HandbookSearchLatinMinLength != null ? HandbookSearchLatinMinLength.Value : 2);
		internal static int HandbookSearchCjkMinLengthValue => ClampMinLength(HandbookSearchCjkMinLength != null ? HandbookSearchCjkMinLength.Value : 1);
		internal static float HandbookSearchDebounceSecondsValue => Mathf.Clamp(HandbookSearchDebounceSeconds != null ? HandbookSearchDebounceSeconds.Value : 0.2f, 0.05f, 1f);
#if !SPT_3_11
		internal static float StashSearchDebounceSecondsValue => Mathf.Clamp(StashSearchDebounceSeconds != null ? StashSearchDebounceSeconds.Value : 0.15f, 0.05f, 1f);
#endif
		internal static bool IsPinyinSearchEnabled => IsModEnabled &&
#if SPT_5_0_IL2CPP
			LanguageText.Code == "ch" &&
#endif
			(EnablePinyinSearch == null || EnablePinyinSearch.Value);
		internal static bool IsPinyinInitialSearchEnabled => IsPinyinSearchEnabled && (EnablePinyinInitialSearch == null || EnablePinyinInitialSearch.Value);
		internal static bool IsPinyinResultHighlightEnabled => IsPinyinSearchEnabled && (EnablePinyinResultHighlight == null || EnablePinyinResultHighlight.Value);
		internal static int PinyinSearchMinimumLengthValue => Mathf.Clamp(PinyinSearchMinimumLength != null ? PinyinSearchMinimumLength.Value : 2, 1, 6);

#if SPT_5_0_IL2CPP
		internal static LocalizedConfig Localized;
		internal static bool ExtendedHighlightEnabled => IsModEnabled && (LanguageText.Code == "ch"
			? EnablePinyinResultHighlight?.Value != false : Localized?.ExtendedHighlight?.Value != false);
#endif

		internal static void Bind(ConfigFile file)
		{
#if SPT_5_0_IL2CPP
			var config = Localized = new LocalizedConfig(file);
#else
			var config = file;
#endif
			ModEnabled = config.Bind("1. 通用", "模组启用", true, "控制整个模组是否启用。");
			FixFleaSearch = config.Bind("1. 通用", "跳蚤市场 搜索修复", true, "修复跳蚤市场搜索的最小长度和防抖时间。");
			FixHandbookSearch = config.Bind("1. 通用", "手册与预设配装 搜索修复", true, "修复手册和预设配装分类搜索的最小长度、防抖时间与拼音匹配。");
#if !SPT_3_11
			FixStashSearch = config.Bind("1. 通用", "仓库搜索优化", true, "为仓库物品选择窗口加入输入防抖、名称缓存与拼音搜索。");
#endif
			EnableTaskListSearchBar = config.Bind("1. 通用", "任务列表 搜索栏", true, "商人任务列表是否显示搜索输入框。角色任务页使用游戏原有的输入框。");

			FleaSearchCjkMinLength = config.Bind(
				"2. 跳蚤市场",
				"搜索栏中文最小长度",
				1,
				new ConfigDescription("中文搜索最小长度（1-3，3 为游戏默认）。", new AcceptableValueRange<int>(1, 3)));
			FleaSearchLatinMinLength = config.Bind(
				"2. 跳蚤市场",
				"搜索栏英文数字最小长度",
				2,
				new ConfigDescription("英文/数字搜索最小长度（1-3，3 为游戏原始值）。", new AcceptableValueRange<int>(1, 3)));
			FleaSearchDebounceSeconds = config.Bind(
				"2. 跳蚤市场",
				"搜索防抖时间（秒）",
				0.2f,
				new ConfigDescription("停止输入后等待多久开始搜索（0.05-1 秒，游戏默认 1 秒）。", new AcceptableValueRange<float>(0.05f, 1f)));
			KeepFleaSearchHistory = config.Bind("2. 跳蚤市场", "保持搜索历史", true, "再次打开跳蚤市场分类搜索时是否保留上次搜索内容；关闭后每次打开均清空。");

			HandbookSearchCjkMinLength = config.Bind(
				"3. 手册与预设配装",
				"搜索栏中文最小长度",
				1,
				new ConfigDescription("手册与预设配装的中文搜索最小长度（1-3）。", new AcceptableValueRange<int>(1, 3)));
			HandbookSearchLatinMinLength = config.Bind(
				"3. 手册与预设配装",
				"搜索栏英文数字最小长度",
				2,
				new ConfigDescription("手册与预设配装的英文/数字搜索最小长度（1-3）。", new AcceptableValueRange<int>(1, 3)));
			HandbookSearchDebounceSeconds = config.Bind(
				"3. 手册与预设配装",
				"搜索防抖时间（秒）",
				0.2f,
				new ConfigDescription("手册与预设配装停止输入后等待多久开始搜索（0.05-1 秒）。", new AcceptableValueRange<float>(0.05f, 1f)));
			KeepHandbookSearchHistory = config.Bind("3. 手册与预设配装", "手册 保持搜索历史", true, "再次打开手册分类搜索时是否保留上次搜索内容；关闭后每次打开均清空。");
			KeepBuildsSearchHistory = config.Bind("3. 手册与预设配装", "预设配装 保持搜索历史", true, "再次打开预设配装分类搜索时是否保留上次搜索内容；关闭后每次打开均清空。");

#if !SPT_3_11
			StashSearchDebounceSeconds = config.Bind(
				"4. 仓库搜索",
				"搜索防抖时间（秒）",
				0.15f,
				new ConfigDescription("仓库物品选择窗口停止输入后等待多久开始搜索（0.05-1 秒）。", new AcceptableValueRange<float>(0.05f, 1f)));
			KeepStashSearchHistory = config.Bind("4. 仓库搜索", "保持搜索历史", true, "再次打开仓库物品选择窗口时是否保留上次搜索内容；关闭后每次打开均清空。");
#endif

			EnablePinyinSearch = config.Bind("3. 拼音搜索", "启用拼音搜索", true, "允许使用不带声调的完整拼音搜索中文名称，例如 luoshuan 搜索螺栓。");
			EnablePinyinInitialSearch = config.Bind("3. 拼音搜索", "启用拼音首字母搜索", true, "允许使用每个汉字的拼音首字母搜索，例如 ls 搜索螺栓。跳蚤市场需要同时将英文数字最小长度设为 2。");
			EnablePinyinResultHighlight = config.Bind("3. 拼音搜索", "高亮拼音匹配结果", true, "使用拼音或首字母搜索时，在支持高亮的界面标记对应的中文字符。");
			PinyinSearchMinimumLength = config.Bind(
				"3. 拼音搜索",
				"拼音搜索最小长度",
				2,
				new ConfigDescription("至少输入多少个拼音字母后参与拼音匹配（1-6）。", new AcceptableValueRange<int>(1, 6)));

			SearchTaskTitle = config.Bind("3. 任务列表", "允许搜索任务标题", true, "任务标题是否参与搜索匹配。");
			SearchTaskDescription = config.Bind("3. 任务列表", "允许搜索任务说明", true, "任务说明是否参与搜索匹配。");
			SearchTaskObjectives = config.Bind("3. 任务列表", "允许搜索任务目标", true, "任务目标是否参与搜索匹配。");
			SearchTaskLocation = config.Bind("3. 任务列表", "允许搜索任务地点", true, "任务地点是否参与搜索匹配。");
			SearchUnacceptedObjectives = config.Bind("3. 任务列表", "允许搜索未接受的任务目标", false, "是否搜索尚未接受任务的目标内容。");
			KeepTaskSearchHistoryOnFocus = config.Bind("3. 任务列表", "保持搜索历史", true, "再次打开任务列表时是否保留上次搜索内容。");
			HighlightColor = config.Bind("3. 任务列表", "高亮颜色设置", DefaultHighlightColor, "各搜索界面共用的匹配文本高亮颜色。");

#if SPT_5_0_IL2CPP
			BindCharacterSearch(config);
			config.BindRules();
#endif
			RemoveLegacyEntries(file);
		}

		internal static int GetFleaSearchMinLength(string text)
		{
			return ContainsCjk(text) ? FleaSearchCjkMinLengthValue : FleaSearchLatinMinLengthValue;
		}

		internal static int GetHandbookSearchMinLength(string text)
		{
			return ContainsCjk(text) ? HandbookSearchCjkMinLengthValue : HandbookSearchLatinMinLengthValue;
		}

		private static int ClampMinLength(int value)
		{
			return Mathf.Clamp(value, 1, 3);
		}

		private static void RemoveLegacyEntries(ConfigFile config)
		{
			PropertyInfo property = typeof(ConfigFile).GetProperty("OrphanedEntries", BindingFlags.Instance | BindingFlags.NonPublic);
			IDictionary orphaned = property != null ? property.GetValue(config, null) as IDictionary : null;
			if (orphaned == null)
			{
				return;
			}

			ConfigDefinition[] legacyDefinitions =
			{
				new ConfigDefinition("1. 通用", "模组启动"),
				new ConfigDefinition("1. 通用", "跳蚤市场 搜索栏修复"),
				new ConfigDefinition("3. 任务列表", "允许搜索任务名称"),
				new ConfigDefinition("3. 任务列表", "允许搜索任务正文"),
				new ConfigDefinition("3. 任务列表", "保留搜索历史"),
				new ConfigDefinition("任务列表", "允许搜索任务名称"),
				new ConfigDefinition("任务列表", "允许搜索任务正文"),
				new ConfigDefinition("任务列表", "允许搜索任务目标"),
				new ConfigDefinition("任务列表", "允许搜索未接受的任务目标"),
				new ConfigDefinition("任务列表", "保留搜索历史"),
				new ConfigDefinition("任务列表", "高亮颜色设置"),
				new ConfigDefinition("跳蚤市场", "搜索栏英文数字最小长度"),
				new ConfigDefinition("跳蚤市场", "搜索栏中文最小长度"),
				new ConfigDefinition("通用", "模组启动"),
				new ConfigDefinition("通用", "跳蚤市场 搜索栏修复"),
				new ConfigDefinition("通用", "任务列表 搜索栏"),
				new ConfigDefinition("通用", "跳蚤市场搜索栏修复"),
				new ConfigDefinition("通用", "任务列表搜索栏")
			};

			bool changed = false;
			for (int i = 0; i < legacyDefinitions.Length; i++)
			{
				if (!orphaned.Contains(legacyDefinitions[i])) continue;
				orphaned.Remove(legacyDefinitions[i]);
				changed = true;
			}
			if (changed)
			{
				config.Save();
			}
		}

		private static bool ContainsCjk(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}

			for (int i = 0; i < text.Length; i++)
			{
				char c = text[i];
#if SPT_5_0_IL2CPP
				if (Patch.LanguageSearch.IsEastAsian(c)) return true;
#endif
				if ((c >= '\u3400' && c <= '\u4DBF') ||
					(c >= '\u4E00' && c <= '\u9FFF') ||
					(c >= '\uF900' && c <= '\uFAFF'))
				{
					return true;
				}
			}

			return false;
		}
	}
}
