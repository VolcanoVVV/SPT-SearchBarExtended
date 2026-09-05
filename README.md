# Volcano SearchBarExtended

一款面向 SPT 客户端的搜索栏中文修复与功能拓展模组。

本模组修复游戏搜索栏对中文短词支持不完整的问题，并为跳蚤市场、手册、预设配装、任务列表和仓库物品选择窗口加入拼音搜索、结果高亮、搜索历史及性能优化。

> 这是非官方社区模组，与 Battlestate Games 或 SPT 官方团队无关。

## 主要功能

- 中文搜索最短支持 1 个汉字，英文和数字默认最短支持 2 个字符。
- 支持完整拼音搜索，例如输入 `luoshuan` 搜索“螺栓”。
- 支持拼音首字母搜索，例如输入 `ls` 搜索“螺栓”。
- 高亮任务列表、跳蚤市场、手册和预设配装中的命中文字。
- 为任务列表添加搜索栏，可搜索任务标题、说明、目标和地点。
- 优化仓库物品选择窗口的搜索防抖、名称缓存和拼音匹配。
- 每个搜索界面可独立设置是否保留本次游戏会话中的上一次搜索内容。
- 所有主要功能均可在 BepInEx 配置文件中单独开关和调整。

## 版本兼容性

| 功能 | SPT 3.11 | SPT 4.0 | SPT 4.1 |
| --- | :---: | :---: | :---: |
| 跳蚤市场搜索 | ✓ | ✓ | ✓ |
| 手册与预设配装搜索 | ✓ | ✓ | ✓ |
| 任务列表搜索 | ✓ | ✓ | ✓ |
| 仓库物品选择窗口搜索 | — | ✓ | ✓ |

SPT 3.11 对应的游戏版本中没有本模组所适配的仓库搜索窗口，因此该版本不会显示相关配置项。

## 安装

1. 从 GitHub Releases 下载与你的 SPT 版本完全对应的压缩包。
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

## 从源代码构建

### 环境要求

- Windows
- Visual Studio 2022 或兼容的 MSBuild/.NET SDK
- .NET Framework 4.7.1 Developer Pack
- 你合法安装的对应 SPT 游戏版本

本仓库不会分发 EFT 的程序集或反编译游戏源码。构建时需要引用你本机游戏目录中的程序集。

### 配置本机路径

复制 `GamePaths.props.example` 为 `GamePaths.props`，然后填写自己的三个游戏目录。`GamePaths.props` 已被 Git 忽略，不会提交个人路径。

```xml
<GamePath311>D:\SPT\3.11</GamePath311>
<GamePath40>D:\SPT\4.0</GamePath40>
<GamePath41>D:\SPT\4.1</GamePath41>
```

也可以在命令行使用 `-p:GamePath=...` 临时指定单个游戏目录。

### 构建配置

项目提供以下六个配置：

- `3.11-Debug` / `3.11-Release`
- `4.0-Debug` / `4.0-Release`
- `4.1-Debug` / `4.1-Release`

例如，仅构建 SPT 4.1 Release 且不自动部署：

```powershell
dotnet build SearchBarExtended.sln -c 4.1-Release -p:DeployToGame=false
```

构建并生成三个版本的 Release 压缩包：

```powershell
.\build-release.ps1
```

压缩包将生成到 `artifacts/release`。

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
