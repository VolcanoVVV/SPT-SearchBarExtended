# Volcano SearchBarExtended

F12 中的名称为 **火山家的搜索栏修复&拓展**。

`main` 以 SPT 5.0 IL2CPP 为当前开发目标，保留旧版 Mono 构建配置。[4.1-legacy](https://github.com/VolcanoVVV/SPT-SearchBarExtended/tree/4.1-legacy) 保存迁移前的 Mono 源码。

本模组修复游戏搜索栏对中文短词支持不完整的问题，并为跳蚤市场、手册、预设配装、任务列表和仓库物品选择窗口加入拼音搜索、结果高亮、搜索历史及性能优化。

> 这是非官方社区模组，与 Battlestate Games 或 SPT 官方团队无关。

## 主要功能

- 中文搜索最短支持 1 个汉字，英文和数字默认最短支持 2 个字符。
- 支持完整拼音搜索，例如输入 `luoshuan` 搜索“螺栓”。
- 支持拼音首字母搜索，例如输入 `ls` 搜索“螺栓”。
- 高亮任务列表、跳蚤市场、手册和预设配装中的命中文字。
- 为商人任务列表添加搜索栏，可搜索任务标题、说明、目标和地点。
- SPT 5.0 的角色任务页支持拼音搜索，成就页新增带结果数和清空按钮的搜索栏。
- 优化仓库物品选择窗口的搜索防抖、名称缓存和拼音匹配。
- 兼容 UIFixes 的“在仓库子菜单中搜索”，可正确保留自动填入的物品名称。
- 商人任务、成就、跳蚤市场、手册、预设配装和仓库窗口可分别设置是否保留本次游戏的上一次输入。
- 所有主要功能均可在 BepInEx 配置文件中单独开关和调整。

## 版本兼容性

| 功能 | SPT 3.11 Mono | SPT 4.0 Mono | SPT 4.1 Mono | SPT 5.0 IL2CPP |
| --- | :---: | :---: | :---: | :---: |
| 跳蚤市场搜索 | ✓ | ✓ | ✓ | ✓ |
| 手册与预设配装搜索 | ✓ | ✓ | ✓ | ✓ |
| 商人任务列表搜索 | ✓ | ✓ | ✓ | ✓ |
| 角色任务页拼音搜索 | — | — | — | ✓ |
| 成就搜索栏 | — | — | — | ✓ |
| 仓库物品选择窗口搜索 | — | ✓ | ✓ | ✓ |

SPT 3.11 对应的游戏版本中没有本模组所适配的仓库搜索窗口，因此该版本不会显示相关配置项。5.0 对应 EFT 48982。Mono 与 IL2CPP 安装包不可混用。

表中的勾选表示该构建包含对应功能。1.7.0 已通过四个目标的编译检查。使用 SPT 5.0.0 正式版程序集离线验证了插件识别、29 个补丁目标和 18 个反射成员。新增界面的实际显示和交互仍需在游戏内验证。

## 安装

1. 从 GitHub Releases 下载与你的 SPT 版本及运行时完全对应的压缩包。5.0 请选择文件名含 `5.0-IL2CPP` 的包。
2. 将压缩包内的 `BepInEx` 文件夹解压到 SPT 游戏根目录。
3. 确认最终文件位于：

   ```text
   BepInEx/plugins/SearchBarExtended/SearchBarExtended.dll
   BepInEx/plugins/SearchBarExtended/hyjiacan.py4n.dll
   ```

4. 启动游戏。

升级旧版时，请先确认 `BepInEx/plugins` 下没有同时存在旧的 `SearchBarFix.dll` 或重复的 `SearchBarExtended.dll`。

## 配置

首次启动后，配置文件会生成在：

```text
BepInEx/config/com.Volcano.searchbarextended.cfg
```

主要配置包括：

- 各搜索界面的启用状态、中文/英文最小搜索长度及防抖时间。
- 完整拼音、拼音首字母和拼音结果高亮。
- 任务标题、说明、目标、地点及未接受任务目标的搜索范围。
- 跳蚤市场、手册、预设配装、任务列表和仓库窗口各自的搜索历史选项。
- 搜索结果高亮颜色。

### SPT 5.0 角色界面

在 F12 的 **火山家的搜索栏修复&拓展** 中调整以下两组设置。两页共用“3. 拼音搜索”的总开关、首字母开关和最小长度。

- **5. 角色任务页** 在支线任务和行动任务的原生输入框内补充全拼、首字母匹配。例如输入 `xssl` 搜索“新手上路”。标题、说明、商人、地点、目标和公开的奖励物品可分别开启。关闭某项只停止该项的拼音匹配，游戏原有的文本搜索继续生效。
- **6. 成就** 在总进度与排序栏之间显示搜索框。可按名称、描述、稀有度、适用阵营或达成状态筛选。输入 `lxj` 或 `lvxingjia` 搜索“旅行家”，也可试试“撤离”“普通”或“未达成”。只搜索原列表中的公开条目，排序时保留关键词，点击 `×` 恢复完整列表。右侧显示命中数，顶部进度仍统计全部成就。可独立关闭搜索栏或会话内的搜索历史。

## 从源代码构建

### 环境要求

- Windows
- Visual Studio 2022 或兼容的 MSBuild/.NET SDK
- Mono 构建需要 .NET Framework 4.7.1 Developer Pack
- IL2CPP 构建需要 .NET 10 SDK
- 你合法安装的对应 SPT 游戏版本。全新安装 5.0 后，请先通过 SPT 启动器正常启动一次客户端，待生成 `BepInEx/interop/Assembly-CSharp.dll` 后再编译。

本仓库不会分发 EFT 的程序集或反编译游戏源码。构建时需要引用你本机游戏目录中的程序集。

### 配置本机路径

复制 `GamePaths.props.example` 为 `GamePaths.props`，填写要构建的版本对应的游戏目录。`GamePaths.props` 已被 Git 忽略，不会提交个人路径。

```xml
<GamePath311>D:\SPT\3.11</GamePath311>
<GamePath40>D:\SPT\4.0</GamePath40>
<GamePath41>D:\SPT\4.1</GamePath41>
<GamePath50>D:\SPT\5.0-IL2CPP</GamePath50>
```

也可以在命令行使用 `-p:GamePath=...` 临时指定单个游戏目录。

### 构建配置

Mono 项目提供以下六个配置：

- `3.11-Debug` / `3.11-Release`
- `4.0-Debug` / `4.0-Release`
- `4.1-Debug` / `4.1-Release`

解决方案另提供 `5.0-IL2CPP-Debug` / `5.0-IL2CPP-Release`，也可以直接构建 IL2CPP 项目：

```powershell
dotnet build IL2CPP\SearchBarExtended.IL2CPP.csproj -c Release -p:DeployToGame=false
```

例如，仅构建 SPT 4.1 Mono Release 且不自动部署：

```powershell
dotnet build SearchBarExtended.sln -c 4.1-Release -p:DeployToGame=false
```

构建并生成四个版本的 Release 压缩包：

```powershell
.\build-release.ps1
```

压缩包将生成到 `artifacts/release`。

### 回归测试

安装 .NET 10 SDK 后可独立运行搜索和高亮测试。测试使用项目自带的拼音库，无需启动游戏。

```powershell
dotnet run --project Tests/Regression.csproj -c Release
```

手动验收时，在 5.0 角色任务页用 `xssl` 和“新手上路”对比结果，切换拼音范围后确认中文搜索仍有效。在成就页用 `lxj` 搜索后切换排序，再清空搜索框并检查列表、总进度和历史。然后在跳蚤市场、手册与预设配装中对比单字、全拼、首字母和原生多词搜索。再切换任务的平面与分层视图，确认清空关键词后仍保留原有状态筛选。最后在仓库连续输入、删除和清空，检查是否出现旧结果，并分别验证各界面的历史开关。

## 问题反馈

提交 Bug 时，请附上：

- SPT 版本和所使用的模组压缩包版本。
- 可以稳定复现问题的操作步骤。
- 搜索内容、出现问题的搜索界面和相关截图。
- `BepInEx/LogOutput.log` 中与 `SearchBarExtended` 有关的错误；请先移除账号、路径等隐私信息。

## 参与贡献

请参阅 [CONTRIBUTING.md](CONTRIBUTING.md)。请勿在 Issue、提交或 Pull Request 中上传 EFT 游戏程序集、资源或反编译源码。

## 开源许可与第三方组件

项目代码使用 [MIT License](LICENSE)。

拼音功能使用 `hyjiacan.pinyin4net 4.1.1`，其许可信息见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
