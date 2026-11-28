# RimWorld MCP Companion

面向 RimWorld 1.6 的本地 MCP 接口 Mod。它让外部 AI 操作端读取殖民地状态、执行征召移动、工作优先级、储存区、建造、交易和远征等操作；本身不是玩法 Mod，不改贴图，不改平衡，不需要 DLC。

**当前版本：0.19.0**  
**支持游戏：RimWorld 1.6**  
**协议：MIT**

## 装之前必须先有 Harmony

本 Mod 依赖 **Harmony**，没有 Harmony 不能运行。

- 创意工坊：<https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077>
- 先订阅并启用 Harmony，再启用本 Mod。

## 安装目录

把整个 `RimWorldMcp` 文件夹放到游戏的 `Mods` 目录，最终结构应为：

```text
<RimWorld 安装目录>\Mods\RimWorldMcp\
├─ About\
│  └─ About.xml
├─ Assemblies\
│  ├─ RimWorldMcp.dll
│  └─ 0Harmony.dll
└─ LICENSE-Harmony.txt
```

不要只复制 `RimWorldMcp.dll` 一个文件；`About.xml` 和 `0Harmony.dll` 也必须一起在。

装好后启动游戏：

1. 在 Mod 列表里启用 **Harmony** 和 **RimWorld MCP Companion**；
2. 载入存档；
3. 建议在 `选项 → 常规` 打开 **后台运行模式**，否则游戏失焦后可能停止处理请求。

## 怎么确认它活着

- Mod 列表里能看到 **RimWorld MCP Companion**；
- 游戏日志 `Player.log` 里出现：

```text
[RimWorldMCP] listening on 127.0.0.1:47821
[RimWorldMCP] GameComponent ready
```

- 使用 MCP 客户端时，可以先调用只读的 `mod_check`，确认 DLL 版本、About 版本、Harmony 和两条 patch 都正常。

## 出问题先看日志

日志路径：

```text
C:\Users\<你的用户名>\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Player.log
```

常见原因：

- 没装或没启用 Harmony：先补 Harmony；
- `Player.log` 里有 `bootstrap failed`：Harmony 或游戏版本不匹配；
- Mod 列表能看到但外部端连不上：确认 `127.0.0.1:47821` 没有被别的程序占用；
- 覆盖 DLL 后行为没变：游戏进程可能还锁着旧 DLL，完全退出游戏再覆盖。

## 文档

- [接口说明书（全部动作、参数、回执、错误文案）](docs/接口说明书.md)
- [执行端接口手册（操作端视角）](docs/执行端接口手册.md)
- [操作记录与坑](docs/操作记录与坑.md)
- [版本对应表](docs/版本对应表.md)

说明：接口文档面向执行端，普通玩家只需要本 README 的安装和排错部分。

## 许可证

MIT，见 [LICENSE](LICENSE)。
