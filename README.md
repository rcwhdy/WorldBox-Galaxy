# 星系 / Galaxy 3.0.0 · 星海远征

为 WorldBox 增加从早期文明到星际航行的科技进程。探索太阳系、曙光和余烬的 15 个天体，建立殖民地，开通补给航线，派遣舰队护航、封锁和登陆。

## 安装

1. 准备 WorldBox 0.51.2 和 NeoModLoader 1.2.1，备份存档并禁用 BigWorlds。
2. [下载 3.0.0 源码包](https://github.com/rcwhdy/WorldBox-Galaxy/archive/refs/tags/v3.0.0.zip)，解压后将 **src 下的 Galaxy 文件夹**复制到游戏的 Mods 目录。
3. 确认文件路径为 `Mods/Galaxy/mod.json`，重启游戏。在地面拉远滚轮进入太空，点击顶部的 **星图** 切换恒星系，或打开 **星际指挥** 管理国家、货运与舰队。

[玩法、兼容性和版本记录](src/Galaxy/README.md)

## 开发

NeoModLoader 加载 [C# 源码](src/Galaxy/Source)。[着色器](src/Galaxy/Shaders) 的预构建资源已随模组提供。如需重新构建，请在仓库根目录运行 PowerShell 命令 `./tools/build_shader.ps1 -Unity "C:\Unity\Editor\Unity.exe"`，并将路径换成本机 Unity 2022.3 编辑器路径。

- 使用 .NET 10 SDK，在仓库根目录运行 `dotnet run --project tests/GalaxyTests.csproj`，可独立验证存档升级、物流、外交和轨道战斗等逻辑。
- 新舰船的模型生成脚本位于 [tools/orbit_frontier.py](tools/orbit_frontier.py)。创建 `dist` 目录后，使用 Blender 5.2 运行 `blender -b --factory-startup -P tools/orbit_frontier.py` 可重新生成五种舰船的网格与可编辑工程。

本项目采用 [MIT 许可证](LICENSE)。游戏本体和 NeoModLoader 需另行安装。
