# 参与贡献

感谢你愿意改进 SearchBarExtended。

## 开始之前

- Bug 和功能建议优先通过对应的 Issue 模板提交。
- 大型功能或会改变现有行为的修改，请先创建 Issue 讨论设计和兼容范围。
- 不要提交 EFT/BSG 的游戏程序集、资源、反编译源码或包含这些内容的压缩包。
- 不要提交个人游戏路径、BepInEx 配置、日志、构建目录或 Release 压缩包。

## 本地构建

1. 将 `GamePaths.props.example` 复制为 `GamePaths.props`。
2. 填写所需的 SPT 3.11、4.0、4.1 或 5.0 游戏路径。5.0 需先启动一次客户端以生成互操作程序集。
3. 使用对应配置构建，例如：

   ```powershell
   dotnet build SearchBarExtended.sln -c 4.1-Debug -p:DeployToGame=false
   ```

## 提交要求

- 日常修复和功能更新保留当前版本号。仅在项目维护者明确指定新版本时，同步修改插件元数据、程序集版本、IL2CPP 项目和打包脚本。

- 修改尽量保持单一目的，避免夹带无关格式化。
- 新增版本差异时优先使用明确的条件编译符号：`SPT_3_11`、`SPT_4_0`、`SPT_4_1`、`SPT_5_0_IL2CPP`。
- 新增用户可见配置时，提供清晰的中文名称、说明和安全默认值。
- 修改搜索逻辑后，至少检查跳蚤市场、手册、预设配装和任务列表。4.0 及以上还需检查仓库物品选择窗口，5.0 另需检查角色任务和成就页面。
- Pull Request 中说明已测试的 SPT 版本、构建配置和游戏内验证结果。

## 发布前检查

- 八个构建配置均为 `0 警告 / 0 错误`。
- 四个 Release 包只包含 `SearchBarExtended.dll`、`hyjiacan.py4n.dll` 和第三方许可声明。
- 插件 GUID 保持为 `com.Volcano.searchbarextended`，避免破坏已有配置。
- 压缩包必须使用 `BepInEx/plugins/SearchBarExtended` 目录结构。
