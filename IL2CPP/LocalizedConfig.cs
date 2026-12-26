using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using SearchBarExtended.Patch;

namespace SearchBarExtended
{
	// ConfigurationManager reads these public fields by name from ConfigDescription.Tags.
	// Keep the original ConfigDefinitions so switching languages never rewrites user settings.
	internal sealed class ConfigurationManagerAttributes
	{
		public string DispName, Category, Description;
		public bool? Browsable;
		public BepInPlugin PluginInfo;
	}

	internal sealed class LocalizedConfig(ConfigFile file)
	{
		internal const string LanguageSection = "8. 搜索语言";
		private readonly List<(ConfigEntryBase Entry, ConfigurationManagerAttributes Tag, string Language)> _entries = new();
		private readonly Dictionary<ConfigEntry<bool>, SearchRules> _rules = new();

		internal ConfigEntry<T> Bind<T>(string section, string key, T value, string description) =>
			Bind(section, key, value, new ConfigDescription(description));

		internal ConfigEntry<T> Bind<T>(string section, string key, T value, ConfigDescription description, string language = null)
		{
			var tag = new ConfigurationManagerAttributes();
			var entry = file.Bind(section, key, value, new ConfigDescription(description.Description, description.AcceptableValues, tag));
			_entries.Add((entry, tag, language));
			return entry;
		}

		internal ConfigEntry<bool> ExtendedHighlight { get; private set; }

		internal void BindRules()
		{
			void Rule(SearchRules flag, string key, string language, string tip) =>
				_rules.Add(Bind(LanguageSection, key, true, new ConfigDescription(tip), language), flag);
			Rule(SearchRules.Separators, "Ignore separators", "en", "Match AK-74 with ak74.");
			Rule(SearchRules.Yo, "Fold Yo", "ru", "Не различать ё и е.");
			Rule(SearchRules.Transliteration, "Transliterate", "ru", "Искать кириллицу латиницей.");
			Rule(SearchRules.Kana, "Kana", "jp", "かな・全角半角の統一。");
			Rule(SearchRules.Romaji, "Romaji", "jp", "ローマ字で検索します。");
			Rule(SearchRules.Readings, "Kanji", "jp", "IPADICで漢字の読みを検索します。");
			Rule(SearchRules.Initials, "Choseong", "kr", "초성으로 검색합니다.");
			Rule(SearchRules.Jamo, "Jamo", "kr", "자모로 검색합니다.");
			Rule(SearchRules.Spaces, "Spaces", "kr", "띄어쓰기를 무시합니다.");
			Rule(SearchRules.EnglishNames, "英文物品别名", null, "允许用英文全名或简称搜索本地化物品，命中后高亮整个名称。");
			ExtendedHighlight = Bind(LanguageSection, "扩展匹配高亮", true, "高亮使用语言规则命中的文字。");
			Translate();
			ApplyRules();
		}

		internal void Translate()
		{
			var plugin = new BepInPlugin(SearchBarExtendedPlugin.PluginGuid,
				LanguageText.Get(SearchBarExtendedPlugin.PluginName), SearchBarExtendedPlugin.PluginVersion);
			string code = LanguageText.Code;
			foreach (var (entry, tag, language) in _entries)
			{
				string key = entry.Definition.Key;
				string section = entry.Definition.Section;
				bool visible = language == null || language == code;
				if (section == "3. 拼音搜索") visible = code == "ch";
				if (key == "搜索栏中文最小长度") visible = code is "ch" or "kr" or "jp";
				if (key == "英文物品别名") visible = code != "en";
				if (entry == ExtendedHighlight) visible = code != "ch";
				tag.Browsable = visible;
				tag.PluginInfo = plugin;
				tag.Category = LanguageText.Get(section);
				string[] parts = LanguageText.Get(key).Split('~', 2);
				tag.DispName = parts[0];
				if (entry == Settings.EnablePinyinResultHighlight && code == "ch") tag.DispName = "高亮拼音与英文别名";
				if (entry == Settings.CharacterPinyin && code == "ch") tag.DispName = "启用扩展匹配";
				tag.Description = parts.Length == 2 ? parts[1] : entry.Description.Description;
				if (entry == Settings.EnablePinyinResultHighlight && code == "ch")
					tag.Description = "高亮拼音、首字母和英文物品别名的匹配结果，关闭后仍高亮原文。";
				if (entry == Settings.CharacterPinyin && code == "ch")
					tag.Description = "在支线与行动任务中补充拼音和公开奖励的英文别名匹配，不影响原生搜索。";
			}
		}

		internal void ApplyRules()
		{
			SearchRules flags = SearchRules.None;
			foreach (var (entry, tag, _) in _entries)
				if (tag.Browsable == true && entry is ConfigEntry<bool> option && option.Value &&
					_rules.TryGetValue(option, out var flag)) flags |= flag;
			LanguageSearch.Configure(Settings.IsModEnabled ? flags : SearchRules.None);
			if (LanguageSearch.Has(SearchRules.Readings)) Japanese.WarmDictionary();
		}

		internal static void RefreshWindow()
		{
			foreach (var plugin in IL2CPPChainloader.Instance.Plugins.Values)
			{
				object manager = plugin.Instance;
				if (manager?.GetType().FullName != "ConfigurationManager.ConfigurationManager") continue;
				manager.GetType().GetMethod("BuildSettingList", Type.EmptyTypes)?.Invoke(manager, null);
				break;
			}
		}
	}
}
