# 若娜瓦 · 死之执政 / Ronova: Ruler of Death

《杀戮尖塔 2》的非官方角色模组，灵感来自《原神》的若娜瓦。角色拥有 80 张奖励卡，以及专属初始牌、遗物和两张先古特殊牌。完整版含战斗、商店和营火等场景的 3D 角色表现，支持简体中文、英文、日文和韩文。

**当前工坊版本为 0.13.108。** [Steam 创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3815059136)

## 安装

1. 在 Steam 创意工坊订阅[若娜瓦](https://steamcommunity.com/sharedfiles/filedetails/?id=3815059136)和 [BaseLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3737335127)。
2. 下载完成后退出并重启游戏，在模组列表里启用两项。若此前手动装过若娜瓦，只保留一份。
3. 开始新的一局并选择若娜瓦。

Windows 版范围为 v0.107.1、v0.111.0 及测试版 v0.113.0、v0.114.0。常规版本需要 BaseLib 3.4.7 或更高版本，测试版使用 BaseLib 3.4.8 或更高版本。推荐先单人游玩，多人模式的实战覆盖有限。

## 玩法

- **磨损**会降低敌人输出、提高敌人受到的伤害。可以持续累积，也可以用专属卡牌消耗来换取收益。
- **死契**让一些牌提前兑现收益。打出或消耗契约可以触发不同效果，留到回合结束会付出生命。
- **暂死**让敌人暂时停止行动并保留格挡。判断敌人何时归来，可以用来安排进攻和防御。

## 源码

本仓库公开 C# 战斗与卡牌实现、多版本加载器、离线规则测试、模组清单和八语文本（简中、英语、日语、韩语、俄语、西班牙语、德语、法语，西语含西班牙和拉美两个选项）。完整可玩版本可从 Steam 工坊或 [GitHub Releases](https://github.com/Hccxsmile/Ronova/releases/latest) 安装。构建主要代码所需的游戏接口和 BaseLib 由开发者在本地提供。[构建说明](BUILDING.md)

## 反馈与署名

提交问题时请附游戏版本、BaseLib 版本、相关牌名和可复现步骤。有闪退时请附游戏日志。

若娜瓦角色来自 HoYoverse 的《原神》。3D 模型来自 Subutai Production，建模为 SnazzyPaps，绑定包括 BonnyAnimations、Enthralpy、Llama 和 Mken。更多素材署名见工坊条目和模组随包说明。

## English

Ronova is an unofficial *Slay the Spire 2* character mod inspired by *Genshin Impact*, built around Wear, Death Contracts and Temporary Death. This repository contains the main C# sources and localized game text. Subscribe to the [mod](https://steamcommunity.com/sharedfiles/filedetails/?id=3815059136) and [BaseLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3737335127) on Steam for the playable build.
