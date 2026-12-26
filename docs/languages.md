# 多语言搜索与来源 · Search languages and credits

适用于 `main` 的 SPT 5.0 IL2CPP 构建。已发布的 v1.6.0 压缩包未更新。以下功能随游戏当前语言切换，玩家无需另装词库或联网查询。

## 在游戏中使用

通过游戏设置切换语言，打开 F12，搜索 `Volcano`（中文下搜索“火山”）。模组名称、分组、选项、说明、搜索框提示、结果计数和成就状态词会一同切换。F12 管理器自身的按钮由管理器负责翻译。配置文件沿用原有键名，切换语言不会丢失开关、颜色或长度设置。不支持的语言使用英语。

| Game language | Try typing | Matches | Options in F12 |
| --- | --- | --- | --- |
| 中文 `ch` | `ls`、`luoshuan`、`lvxingjia` | 螺栓、旅行家 | 全拼、首字母、最小长度、拼音与别名高亮 |
| English `en` | `ak74`, `AK 74` | AK-74 | Ignore separators |
| Русский `ru` | `елка`, `bolty`, `klyuch` | ёлка, Болты, ключ | Не различать ё и е, транслитерация |
| 日本語 `jp` | `ぼると`、`ﾎﾞﾙﾄ`、`boruto`、`でんし`、`densi` | ボルト、電子部品 | かな・全角半角の統一、ローマ字検索、漢字の読みで検索 |
| 한국어 `kr` | `ㅂㅌ`, `ㅂㅗㄹㅌㅡ`, `드ㄹ`, `응급처치` | 볼트, 드라이버, 응급 처치 | 초성 검색, 자모 검색, 띄어쓰기 무시 |

- **English** — Change the game language to switch the mod's F12 labels and search options. Type `ak74` to match `AK-74`.
- **Русский** — Выберите русский язык в игре. В F12 можно отдельно отключить транслитерацию и поиск без различия «ё» и «е».
- **日本語** — ゲームを日本語にすると F12 の設定も切り替わります。漢字の読みを使う場合は「漢字の読みで検索」を有効にしてください。ローマ字検索は2文字から使えます。
- **한국어** — 게임 언어를 한국어로 변경하면 F12 설정도 자동으로 바뀝니다. 초성 검색, 자모 검색, 띄어쓰기 무시를 각각 설정할 수 있습니다.

## 范围与限制

- 原文匹配优先。扩展规则应用于跳蚤市场、手册、预设配装分类、仓库物品选择、商人任务、角色任务、剧情和成就。各页面继续遵守自身的过滤条件，剧情仅定位可见章节和已取得的记录，成就目标只查公开内容。
- 中文、日文和韩文可以分别设置当前界面的东亚文字最小长度。假名、韩文音节及字母默认可单字搜索。俄语拉丁转写和日语罗马字从两个字符开始匹配。中文拼音沿用单独的长度设置。
- 有高亮功能的界面会把读音映射回原文。一个词对应多个假名时，按整个词高亮。剧情和成就仍有独立开关。原文高亮不受扩展高亮开关影响。
- 非英文界面可开启英文物品别名。例如在日语界面输入 `Bolts` 找到「ボルト」。支持分类搜索、仓库物品选择和角色任务的公开奖励物品。在分类中只有英文别名命中时，高亮整条名称。
- 英文名按物品的本地化键查找。优先使用游戏已加载的英文资源，缺失时读取本机 `SPT_Runtime/SPT_Data/database/locales/global/en.json` 中的名称和简称。两者都不存在时，仍可用当前语言搜索。仓库不包含游戏语言文件、物品表或玩家数据。
- 汉字读音采用最长词优先，同形词取词典成本最低的一条。人名、地名、多音字、专有名词和没有收录的词可能读错。日语支持常见罗马字及输入法拼法，例如 `denshi` 和 `densi`。俄语使用简化键入规则，例如 ж → zh、х → kh、щ → shch、ю → yu、я → ya。两种转写均不保证覆盖所有写法。
- 韩语初声匹配适用于连续初声，字母匹配适用于拆分输入及部分音节。仅处理现代韩文，未引入韩语词典。模组不替换游戏字体。

## 数据和实现出处 · Sources

| 内容 | 来源与使用方式 |
| --- | --- |
| 中文拼音 | [hyjiacan.pinyin4net 4.1.1](https://www.nuget.org/packages/hyjiacan.pinyin4net/4.1.1) 提供汉字读音。保留项目现有的 `lib/hyjiacan.py4n.dll`，依据 MIT 许可分发。 |
| 日语读音 | [MeCab 仓库中的 IPADIC](https://github.com/taku910/mecab/tree/61b90ba6e669dc2d7d533d4a80d206f3b31d52b1/mecab-ipadic)，固定提交 `61b90ba6e669dc2d7d533d4a80d206f3b31d52b1`。[原始许可](https://github.com/taku910/mecab/blob/61b90ba6e669dc2d7d533d4a80d206f3b31d52b1/mecab-ipadic/COPYING) 包含 NAIST 版权及 ICOT 免责条款。仅分发处理后的读音表，不使用 MeCab 引擎。 |
| 韩文分解 | 依据 [Unicode 16.0 核心规范第 3 章 §3.12](https://www.unicode.org/versions/Unicode16.0.0/core-spec/chapter-3/) 的音节分解算法自行实现，结合现代初声、元音和终声表。 |
| 日语宽度与假名 | 使用 .NET 的 Unicode FormKC 处理半角假名和组合浊点，参见 [Unicode UAX #15](https://www.unicode.org/reports/tr15/)。假名、罗马字转换及少量复合词修正见 [Japanese.cs](../IL2CPP/Japanese.cs)。 |
| 其他规则与文案 | 英文分隔符、俄语转写、韩语初声和高亮位置映射由项目实现，见 [LanguageSearch.cs](../IL2CPP/LanguageSearch.cs)。译文见 [translations.txt](../IL2CPP/translations.txt)。英文别名来自玩家本机的 SPT 语言数据，见 [EnglishNames.cs](../IL2CPP/EnglishNames.cs)。 |

完整版权及许可条款见 [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)。重新分发时请随插件保留此文件。

## 重建日语读音表

常规构建使用已提交的压缩表。只有更新词典时才需要 Git 和 Python 3。以下命令在项目根目录执行。

```powershell
git clone --filter=blob:none --sparse https://github.com/taku910/mecab.git artifacts/mecab
git -C artifacts/mecab sparse-checkout set mecab-ipadic
git -C artifacts/mecab checkout 61b90ba6e669dc2d7d533d4a80d206f3b31d52b1
python tools/build_readings.py artifacts/mecab/mecab-ipadic
dotnet run --project Tests/Regression.csproj -c Release
```

[生成脚本](../tools/build_readings.py) 读取 10 个 EUC-JP CSV 文件，提取含汉字且具有片假名读音的词条，统一送假名的写法并去重，按词形排序后生成 133,109 条记录。生成的 `IL2CPP/readings.tsv.gz` 随 DLL 嵌入，仅在日语读音功能启用时加载。
