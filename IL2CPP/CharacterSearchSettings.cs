using BepInEx.Configuration;

namespace SearchBarExtended
{
	internal static partial class Settings
	{
		internal const string CharacterTasksSection = "5. 角色任务页";
		internal const string AchievementsSection = "6. 成就";

		internal static ConfigEntry<bool> CharacterPinyin, CharacterTitle, CharacterDescription,
			CharacterTrader, CharacterLocation, CharacterTargets, CharacterRewards;
		internal static ConfigEntry<bool> AchievementBar, AchievementTitle, AchievementDescription,
			AchievementRarity, AchievementSide, AchievementStatus, AchievementHistory;

		internal static bool ShowAchievementBar => IsModEnabled && AchievementBar?.Value == true;

		private static void BindCharacterSearch(ConfigFile config)
		{
			CharacterPinyin = config.Bind(CharacterTasksSection, "启用拼音搜索", true, "在支线任务和行动任务的原生搜索栏中补充拼音匹配，沿用全局拼音设置。关闭下列选项只影响拼音，不改变原生搜索。");
			CharacterTitle = config.Bind(CharacterTasksSection, "任务标题", true, "使用拼音搜索任务名称。");
			CharacterDescription = config.Bind(CharacterTasksSection, "任务说明", true, "使用拼音搜索任务说明。");
			CharacterTrader = config.Bind(CharacterTasksSection, "商人", true, "使用拼音搜索商人昵称和全名。");
			CharacterLocation = config.Bind(CharacterTasksSection, "地点", true, "使用拼音搜索任务地图。");
			CharacterTargets = config.Bind(CharacterTasksSection, "任务目标", true, "使用拼音搜索已接任务的目标和子目标。");
			CharacterRewards = config.Bind(CharacterTasksSection, "奖励物品", true, "使用拼音搜索已公开的物品奖励名称和简称。");

			AchievementBar = config.Bind(AchievementsSection, "显示搜索栏", true, "在成就排序栏上方显示搜索栏，支持中文、英文、全拼和首字母。");
			AchievementTitle = config.Bind(AchievementsSection, "成就名称", true, "搜索成就名称，如旅行家、lvxingjia 或 lxj。");
			AchievementDescription = config.Bind(AchievementsSection, "成就描述", true, "搜索达成要求，如撤离、移动服务。");
			AchievementRarity = config.Bind(AchievementsSection, "稀有度", true, "搜索普通、罕见、传奇、赛季或对应的英文名称。");
			AchievementSide = config.Bind(AchievementsSection, "适用阵营", true, "按成就标注的阵营搜索，如 PMC 或全部阵营。");
			AchievementStatus = config.Bind(AchievementsSection, "达成状态", true, "搜索已达成、未达成、已完成或未完成。");
			AchievementHistory = config.Bind(AchievementsSection, "保持搜索历史", true, "再次打开成就页时保留本次游戏中的上一次输入。");
		}
	}
}
