using System;
using SearchBarExtended;
using SearchBarExtended.Patch;
using static SearchBarExtended.Patch.SearchHighlight;

const string mark = "<mark=#FFF00080>";
int total = 0;
void Check(bool ok, string name)
{
	if (!ok) throw new Exception("Failed: " + name);
	total++;
}

Check(PinyinSearch.Initialize(), "load pinyin library");
Check(PinyinSearch.Matches("螺栓", "螺"), "one character");
Check(PinyinSearch.Matches("螺栓", "LUO SHUAN"), "full pinyin");
Check(PinyinSearch.Matches("螺栓", "ls"), "initials");
foreach (var query in new[] { "lvxingjia", "LÜ XING JIA", "lu:xingjia", "luxingjia", "lxj" })
	Check(PinyinSearch.Matches("旅行家", query), "traveller " + query);
Check(PinyinSearch.TryGetPinyinMatchRange("V 旅行家", "lvxingjia", out int offset, out int size)
	&& offset == 2 && size == 3, "umlaut offsets");
Check(!PinyinSearch.Matches("V 旅行家", "uluxingjia"), "preserve literal v");
Check(PinyinSearch.Matches("四海为家", "shwj"), "achievement initials");
Check(PinyinSearch.Matches("生存大师", "shengcundashi"), "achievement title");
Check(PinyinSearch.Matches("从任意地点撤离", "cheli"), "achievement description");
Check(PinyinSearch.Matches("尚未达成", "wdc"), "achievement status");
Check(PinyinSearch.Matches("冰淇淋蛋筒", "bqldt"), "task title");
Check(PinyinSearch.Matches("海关", "haiguan"), "task location");
Check(PinyinSearch.Matches("上交物品", "sjwp"), "task objective");
Check(!PinyinSearch.CanMatchPinyin("海关") && !PinyinSearch.CanMatchPinyin("h"), "native task queries");
Check(!PinyinSearch.Matches("螺栓", "l"), "minimum length");
Check(!PinyinSearch.Matches("螺栓", ""), "empty input");
Check(PinyinSearch.TryGetPinyinMatchRange("A 螺栓 B", "ls", out int start, out int length)
	&& start == 2 && length == 2, "pinyin source range");
Check(MarkMatchPreservingTags("<b>螺</b>栓", "ls") == $"<b>{mark}螺</mark></b>{mark}栓</mark>", "pinyin across tags");
Check(MarkMatchPreservingTags("螺<b>栓</b>螺栓", "螺栓") == $"{mark}螺</mark><b>{mark}栓</mark></b>{mark}螺栓</mark>", "repeated text across tags");
Check(MarkMatchPreservingTags("<color=red>red</color> RED", "red") == $"<color=red>{mark}red</mark></color> {mark}RED</mark>", "ignore tag attributes");
Check(MarkMatchPreservingTags("a < 5", "5") == $"a < {mark}5</mark>", "literal less-than");
Check(MarkMatchPreservingTags("abc", "xx") == "abc", "no match");
Check(MarkMatchPreservingTags("abab", "ab") == $"{mark}ab</mark>{mark}ab</mark>", "adjacent matches");
Settings.IsPinyinResultHighlightEnabled = false;
Check(MarkMatchPreservingTags("螺栓", "ls") == "螺栓", "pinyin highlight off");
Settings.IsPinyinInitialSearchEnabled = false;
Check(!PinyinSearch.Matches("螺栓", "ls"), "initials off");
Check(PinyinSearch.Matches("螺栓", "luoshuan"), "full pinyin still works");
Check(!PinyinSearch.Matches("旅行家", "lxj"), "achievement initials off");
Settings.IsPinyinSearchEnabled = false;
Check(!PinyinSearch.CanMatchPinyin("haiguan"), "task pinyin off");
Check(PinyinSearch.Matches("旅行家", "旅行") && !PinyinSearch.Matches("旅行家", "lvxingjia"), "literal achievement only");
Check(!PinyinSearch.Matches("螺栓", "luoshuan"), "pinyin off");
Check(PinyinSearch.Matches("Test", "TEST"), "literal still works");
PinyinSearch.Shutdown();
Console.WriteLine($"PASS {total} search and highlight checks");

namespace SearchBarExtended
{
	internal static class Settings
	{
		internal static bool IsPinyinSearchEnabled = true;
		internal static bool IsPinyinInitialSearchEnabled = true;
		internal static bool IsPinyinResultHighlightEnabled = true;
		internal static int PinyinSearchMinimumLengthValue => 2;
		internal static UnityEngine.Color32 HighlightColorValue => new(255, 240, 0, 128);
	}

	internal static class SearchBarExtendedPlugin
	{
		internal static void LogInfo(string message) => Console.WriteLine(message);
		internal static void LogError(string message) => throw new Exception(message);
	}
}

namespace UnityEngine
{
	internal record struct Color32(byte r, byte g, byte b, byte a);
}
