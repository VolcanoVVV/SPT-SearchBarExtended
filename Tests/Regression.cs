using System;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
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
Check(PinyinSearch.Matches("陨落星辰", "ylxc"), "story chapter");
Check(PinyinSearch.Matches("陨落星辰", "yunluoxingchen"), "story full pinyin");
Check(PinyinSearch.Matches("我和 Mechanic 聊到了坠毁的飞机", "mechanic"), "story mixed text");
Check(PinyinSearch.Matches("在森林找到飞机", "feiji"), "story objective");
var marks = new SearchMarks();
var label = new TMPro.TMP_Text { text = "作为PMC，从塔科夫的每个地区撤离" };
Check(marks.Apply(label, "cheli") && label.text.EndsWith(mark + "撤离</mark>"), "achievement pinyin highlight");
Check(marks.Apply(label, "PMC") && !label.text.Contains(mark + "撤离"), "replace query");
marks.Clear();
Check(!label.richText && label.text == "作为PMC，从塔科夫的每个地区撤离", "restore original");
label.text = "旅行家";
marks.Apply(label, "lxj");
label.text = "四海为家";
marks.Clear();
Check(label.text == "四海为家", "do not overwrite pooled row");
Check(!marks.Apply(label, "四海", false) && !label.richText, "section highlight off");
marks.Entire(label);
Check(label.text == mark + "四海为家</mark>", "metadata highlight");
marks.Clear();
const string objective = "以幸存状态撤离海关: 0/1";
foreach (string term in new[] { "海关", "haiguan", "hg" })
{
	label.text = objective;
	Check(PinyinSearch.Matches(objective, term) && marks.Apply(label, term) &&
		label.text == $"以幸存状态撤离{mark}海关</mark>: 0/1", "objective tooltip " + term);
	marks.Clear();
	Check(label.text == objective && !label.richText, "restore objective tooltip " + term);
}
label.text = "我和 <b>Mechanic</b> 聊到了飞机";
label.richText = true;
Check(marks.Apply(label, "feiji") && label.text == "我和 <b>Mechanic</b> 聊到了" + mark + "飞机</mark>", "story note pinyin");
marks.Clear();
Check(label.richText && label.text == "我和 <b>Mechanic</b> 聊到了飞机", "restore story markup");
Settings.IsPinyinResultHighlightEnabled = false;
Check(!SearchMarks.CanHighlight("普通", "putong") && SearchMarks.CanHighlight("普通", "普通"), "metadata pinyin setting");
Check(!marks.Apply(label, "feiji") && marks.Apply(label, "飞机"), "literal highlight when pinyin highlight off");
marks.Clear();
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
// With an IL2CPP build supplied, check the overload selected by the compiler.
if (args.Length == 1)
{
	using var pe = new PEReader(File.OpenRead(args[0]));
	var metadata = pe.GetMetadataReader();
	bool found = false;
	foreach (var handle in metadata.MemberReferences)
	{
		var member = metadata.GetMemberReference(handle);
		if (metadata.GetString(member.Name) != "AddDisposable" || member.Parent.Kind != HandleKind.TypeReference)
			continue;
		var owner = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
		if (metadata.GetString(owner.Name) != "CompositeDisposable") continue;
		var signature = metadata.GetBlobReader(member.Signature);
		Check(!signature.ReadSignatureHeader().IsGeneric, "avoid AddDisposable<System.Action>");
		found = true;
	}
	Check(found, "IL2CPP cleanup callback registered");
}
Console.WriteLine($"PASS {total} regression checks");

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

namespace TMPro
{
	internal sealed class TMP_Text
	{
		public string text;
		public bool richText;
		public int GetInstanceID() => GetHashCode();
	}
}

namespace UnityEngine
{
	internal record struct Color32(byte r, byte g, byte b, byte a);
}
