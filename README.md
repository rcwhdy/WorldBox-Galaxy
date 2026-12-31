# 星系 / Galaxy

为 WorldBox 增加从早期文明到太空时代的科技进程。建设工业设施和航天基地，发射飞船，探索太阳系，或在轨道上部署战斗机和对地武器。

## 安装

1. 准备 WorldBox 0.51.2 和 NeoModLoader 1.2.1，备份存档并禁用 BigWorlds。
2. [下载 2.8.0 源码包](https://github.com/rcwhdy/WorldBox-Galaxy/archive/refs/tags/v2.8.0.zip)，解压后将 **src 下的 Galaxy 文件夹**复制到游戏的 Mods 目录。
3. 确认文件路径为 `Mods/Galaxy/mod.json`，重启游戏。在星球视图滚轮拉远即可进入太阳系。

[玩法、兼容性和版本记录](src/Galaxy/README.md)

## 开发

NeoModLoader 加载 [C# 源码](src/Galaxy/Source)。[着色器](src/Galaxy/Shaders) 的预构建资源已随模组提供。如需重新构建，请在仓库根目录运行 PowerShell 命令 `./tools/build_shader.ps1 -Unity "C:\Unity\Editor\Unity.exe"`，并将路径换成本机 Unity 2022.3 编辑器路径。

本项目采用 [MIT 许可证](LICENSE)。游戏本体和 NeoModLoader 需另行安装。
