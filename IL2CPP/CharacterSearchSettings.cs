using BepInEx.Configuration;

namespace SearchBarExtended
{
	internal static partial class Settings
	{
		internal const string CharacterTasksSection = "5. 角色任务页";
		internal const string StorySection = "7. 剧情";
		internal const string AchievementsSection = "6. 成就";

		internal static ConfigEntry<bool> CharacterPinyin, CharacterTitle, CharacterDescription,
			CharacterTrader, CharacterLocation, CharacterTargets, CharacterRewards;
		internal static ConfigEntry<bool> AchievementBar, AchievementTitle, AchievementDescription, AchievementObjectives,
			AchievementRarity, AchievementSide, AchievementStatus, AchievementHistory, AchievementHighlight;
		internal static ConfigEntry<bool> StoryBar, StoryTitle, StoryNotes, StoryObjectives, StoryHighlight;
		internal static bool ShowStoryBar => IsModEnabled && StoryBar?.Value == true;

		internal static bool ShowAchievementBar => IsModEnabled && AchievementBar?.Value == true;

		private static void BindCharacterSearch(LocalizedConfig config)
		{
			CharacterPinyin = config.Bind(CharacterTasksSection, "启用拼音搜索", true, "在支线任务和行动任务的原生搜索栏中补充拼音匹配，沿用全局拼音设置。关闭下列选项只影响拼音，不改变原生搜索。");
			CharacterTitle = config.Bind(CharacterTasksSection, "任务标题", true, "使用拼音搜索任务名称。");
			CharacterDescription = config.Bind(CharacterTasksSection, "任务说明", true, "使用拼音搜索任务说明。");
			CharacterTrader = config.Bind(CharacterTasksSection, "商人", true, "使用拼音搜索商人昵称和全名。");
			CharacterLocation = config.Bind(CharacterTasksSection, "地点", true, "使用拼音搜索任务地图。");
			CharacterTargets = config.Bind(CharacterTasksSection, "任务目标", true, "使用拼音搜索已接任务的目标和子目标。");
			CharacterRewards = config.Bind(CharacterTasksSection, "奖励物品", true, "使用拼音搜索已公开的物品奖励名称和简称。");

			AchievementBar = config.Bind(AchievementsSection, "显示搜索栏", true, "在成就统计文字和进度条之间显示搜索栏，支持中文、英文、全拼和首字母。");
			AchievementTitle = config.Bind(AchievementsSection, "成就名称", true, "搜索成就名称，如旅行家、lvxingjia 或 lxj。");
			AchievementDescription = config.Bind(AchievementsSection, "成就描述", true, "搜索达成要求，如撤离、移动服务。");
			AchievementObjectives = config.Bind(AchievementsSection, "成就目标", true, "搜索悬浮提示中的公开目标。例如输入海关、haiguan 或 hg 可找到旅行家，悬停进度条可查看匹配文字。");
			AchievementRarity = config.Bind(AchievementsSection, "稀有度", true, "搜索普通、罕见、传奇、赛季或对应的英文名称。");
			AchievementSide = config.Bind(AchievementsSection, "适用阵营", true, "按成就标注的阵营搜索，如 PMC 或全部阵营。");
			AchievementStatus = config.Bind(AchievementsSection, "达成状态", true, "搜索已达成、未达成、已完成或未完成。");
			AchievementHighlight = config.Bind(AchievementsSection, "高亮搜索结果", true, "成就卡片和目标悬浮提示使用任务列表的高亮颜色。匹配稀有度或阵营时标记成就名称，匹配状态时标记达成时间。");
			AchievementHistory = config.Bind(AchievementsSection, "保持搜索历史", true, "再次打开成就页时保留本次游戏中的上一次输入。");

			StoryBar = config.Bind(StorySection, "显示搜索栏", true, "在剧情页右上方搜索已开放的章节。自动定位到第一项，用左右箭头切换结果。");
			StoryTitle = config.Bind(StorySection, "章节名称", true, "搜索当前角色可见的章节标题。");
			StoryNotes = config.Bind(StorySection, "剧情记录", true, "搜索已经获得的剧情记录，自动展开并滚动到命中段落。");
			StoryObjectives = config.Bind(StorySection, "剧情目标", true, "搜索可见的主要目标、可选目标和提示。");
			StoryHighlight = config.Bind(StorySection, "高亮搜索结果", true, "高亮当前章节中的匹配文本。颜色沿用任务列表设置，拼音命中遵循全局拼音高亮开关。");
		}
	}
}
