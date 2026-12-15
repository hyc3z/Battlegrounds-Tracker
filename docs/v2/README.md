# Battlegrounds Tracker 2.0 开发方案

**AI 教练、站位优化与对局推演** · 设计提案 · 2026-12-15

本文以 [v2.0.0-alpha.10](https://github.com/hyc3z/Battlegrounds-Tracker/tree/v2.0.0-alpha.10)（`e1d6889`）为基线。下文将已有能力和计划开发的功能分开列出。里程碑表示建议的交付顺序，具体版本与发布日期待定。

**第一步是让教练在玩家做选择时给出可核对的建议。** 以时空扭曲酒馆为例，玩家有 2 枚时光标记，面前有一张价格为 2 的牌和两张价格为 1 的牌。教练应能列出两种花完标记的组合，根据手牌解释取舍。买走一张牌后，旧建议立即撤下。赛后可以查看当时有哪些选择、为什么推荐、玩家选了什么。

从 [首版实现与验收](decision-coach-mvp.md) 开始开发。需要了解技术边界时，参阅[项目分工](#项目分工)、[开发路线](#开发路线)、[站位与复盘](#站位与复盘)和 [TavernGym 接入方案](#taverngym-接入方案)。

## 项目分工

三个项目都要表示玩家局面、识别当前决策阶段、选择下一步操作。可复用的部分取决于各自能看到的数据和能验证的结果。

| 项目 | 已有能力 | 在 Tracker 中的用途 | 限制 |
| --- | --- | --- | --- |
| [Tracker v2](../../README.md) | C# / WPF，日志与 HearthMirror，Bob's Buddy，中文教练和复盘 | 记录玩家可见信息，承担界面、实时战斗模拟和对局历史 | 现有教练主要交换自然语言，复盘快照不足以直接重建游戏 |
| [HsBgAI](https://github.com/kanshufan-1107/HsBgAI/tree/5e831f9a4e47cc8be2913cd0e26334d2bc7d1122) | 游戏内插件，按阶段调度，结合统计与规则选牌、升本 | 参考阶段划分、策略数据组织和低延迟规则判断 | 仓库未附四份策略 JSON，另依赖外部模型项目 |
| [AutoTavern](https://github.com/MCG-NJU/AutoTavern/tree/1c2086a997afde46d68c6c5992cab194ddcfce88) | Rust 单排八人模拟器、Python 接口、脚本对手和决策评测集 | 离线比较多条路线，验证规则和模型表现 | 未发布训练好的 TavernAgent、权重和训练代码。实局也缺少模拟器的完整内部状态 |

HsBgAI 的[回合调度](https://github.com/kanshufan-1107/HsBgAI/blob/5e831f9a4e47cc8be2913cd0e26334d2bc7d1122/HsBgAI/Ai/MainProcess.cs#L623-L644)按固定顺序尝试操作。[选英雄](https://github.com/kanshufan-1107/HsBgAI/blob/5e831f9a4e47cc8be2913cd0e26334d2bc7d1122/HsBgAI/Tools/BotUtils.cs#L98-L120)主要按平均名次排序，[选卡和升本](https://github.com/kanshufan-1107/HsBgAI/blob/5e831f9a4e47cc8be2913cd0e26334d2bc7d1122/HsBgAI/Firestone/FirestoneClient.cs#L15-L148)分别参考卡牌平均名次与基础曲线。可以把这些方法做成对照组，评估加入手牌、场面和经济信息之后是否真的改善决策。

## 开发路线

首版聚焦单人战棋的只读建议。玩家自行操作，新增模块不调用鼠标控制器。双打、观战及无法确定阶段的局面沿用原有界面。现有自动化开关保持独立，离线评测不连接游戏客户端。

| 阶段 | 交付给玩家的功能 | 进入下一阶段前要验证的结果 |
| --- | --- | --- |
| 2.0 第一阶段 | 普通商店、特殊商店和发现使用同一份局面。建议会随选择失效，复盘能看到候选和实际选择 | 通过[首版验收用例](decision-coach-mvp.md#验收用例)，无模型、无模拟器时可用 |
| 2.0 第二阶段 | 英雄、发现、升本和买牌方案对比。结合场上核心、手牌与全局加成提示转型机会 | 逐步核算费用和空位，统计有版本与样本说明，缺数据时能说明原因 |
| 2.0 第三阶段 | 针对下一家历史阵容优化站位，可切换保命、击杀、综合目标 | 显示对手和上次交战回合，基准阵容与候选使用同一份对手输入 |
| 2.1 | 在本地用 TavernGym 对照战斗与招募结果 | 通过版本、卡牌映射、重复模拟与不支持机制测试，服务故障不影响 Tracker |
| 2.2 | 从复盘中选择一个决策点，比较原路线与替代路线 | 能区分当时所见、事后揭示和推演假设。旧记录仍能阅读 |
| 2.3 | 比较规则、不同模型和提示词，生成分场景评测报告 | 固定测试集、模型配置和规则版本，同一输入可复查 |
| 长期研究 | 个人偏好、轻量选牌模型、模仿学习和自博弈 | 先在独立留出的对局上超过规则基线，再考虑引入新的运行依赖 |

## 数据流与模块职责

```mermaid
flowchart TD
    events[日志、HearthMirror、选择事件] --> snapshot[只读决策快照]
    snapshot --> rules[本地规则生成并校验候选]
    stats[可选统计与个人战绩] --> rank[方案排序]
    rules --> rank
    snapshot --> combat[Bob's Buddy 战斗模拟]
    combat --> rank
    rank --> text[本地说明或可选模型解释]
    text --> guard{局面仍然相同且候选有效}
    guard -->|是| overlay[中文覆盖层]
    guard -->|否| discard[丢弃过期结果]
    snapshot --> history[本地复盘]
    overlay --> history
    events -->|实际选择及战果| history
    history --> gym[可选 TavernGym 离线推演]
    gym --> report[复盘对照与评测报告]
```

| 现有入口 | 开发时保留的部分 | 需要补充的部分 |
| --- | --- | --- |
| [局面序列化](../../BattlegroundsTracker/Automation/BattlegroundsStateSerializer.cs) | 中文卡名、卡牌说明、经济和近期操作 | 先生成不可变快照，再从快照生成提示词、界面和复盘 |
| [回合控制器](../../BattlegroundsTracker/Automation/BattlegroundsAutomationController.cs)与[模型客户端](../../BattlegroundsTracker/Automation/LlmAdvisorClient.cs) | 手动提问、回合触发、取消和已有模型设置 | 绑定快照版本，模型只对合法候选排序和解释 |
| [站位优化器](../../BattlegroundsTracker/Automation/PositioningOptimizer.cs)与[战斗模拟入口](../../BattlegroundsTracker/BobsBuddy/BobsBuddyInvoker.cs) | 站位粗筛、精算和原阵容对照 | 支持指定历史对手和评分目标，区分实战、重跑和假设结果 |
| [回合记录器](../../BattlegroundsTracker/Automation/BattlegroundsMatchRecorder.cs) | 原有 `match.json`、`review.md`、截图和重连续记 | 追加决策快照、候选、玩家选择、模拟版本和结果来源 |

### 招募、选英雄与转型

- **招募决策**。先比较“升本后能买什么”和“留本补强能买什么”，分别列出剩余资源、空位、即时战力与后续条件。刷新和发现会产生新信息，默认推演到此为止，等新牌出现再生成下一步。
- **选英雄与升本**。分开显示总体平均名次、本局种族参考、个人历史和样本量。基础曲线只提供候选时点，结合当前升本费、可用金币、免费刷新和当回合生存压力重新判断。数据来源、补丁、分段或样本量不清时不输出精确推荐分。
- **发现与特殊商店**。只展示本次可见候选，写明选择理由、消耗的货币及放弃的机会。没有可靠价格时可以比较卡牌关联，暂停预算判断。
- **阵容识别与转型**。根据已有核心、手牌、可用种族和[全局加成](../../BattlegroundsTracker/Controls/Overlay/Battlegrounds/Session/BattlegroundsGlobalStatsViewModel.cs)列出当前方向、缺失组件与转型成本。证据不足时保留多个方向，避免把过渡随从误判成最终流派。

## 站位与复盘

### 从上一家扩展到下一家

1. 通过 [OnNextOpponentPlayerId](../../BattlegroundsTracker/LogReader/Handlers/TagChangeActions.cs) 获得下一家玩家 ID。现有 [GetSnapshot](../../BattlegroundsTracker/Hearthstone/BattlegroundsBoardState.cs) 接收英雄实体 ID，内部才按玩家 ID 查询。调用方应先做映射，或新增明确按玩家 ID 查询的接口。
2. 按对局和对手保存最后一次交战时的随从、站位、可见技能、相关加成、采集回合及采集时点。目前历史快照只含随从实体和回合，不能直接充当完整模拟输入。重新构建时采用当前回合适用的伤害上限等规则。
3. 扩展 `TryCreateRerunContext` 以显式选择对手，保留“重跑上一场”。`BuildReorderedInput` 需要我方随从的零基下标排列，不能直接传实体 ID。比较前后都要验证阵容及顺序未变化。
4. 保命优先看自身淘汰率和期望掉血，击杀优先看对手淘汰率，综合沿用现有评分作对照。多对手比较需标出纳入的对手和权重。差异处于模拟波动范围时保留原站位。

界面示例为“对手上次出现于第 7 回合，距今 3 回合”。未交战、缺少关键效果或版本不支持时，仅给通用站位提示。不能把针对旧阵容的结果标成下一场的真实胜率。

### 赛后重新推演

复盘按**当时可见信息 → 实际选择 → 后续战果 → 替代方案**展示。原局记录只读，每次试算建独立分支。允许玩家替换购买、升本、出牌顺序或站位，并标出首次引入假设的位置。

实战中看不到其他玩家手牌、完整卡池和未来随机结果。模拟刷新或多回合运营时，显式记录抽样规则、对手策略和种子。赛后揭示的信息可用于解释战果，不能倒填到当时的推荐。单场战斗胜率与整局平均名次分开报告。

## TavernGym 接入方案

先在开发环境做离线验证，保留 Bob's Buddy 实时路径。建议由 Tracker 启动可选的本地 Python 子进程，通过标准输入输出逐行交换 UTF-8 JSON。通信协议由本项目定义。未安装、超时、崩溃或规则不匹配时，仅停用该项推演，不阻塞 WPF 界面。

### 接入顺序

1. **确认版本**。调用 [Python 包接口](https://github.com/MCG-NJU/AutoTavern/blob/1c2086a997afde46d68c6c5992cab194ddcfce88/python/taverngym/__init__.py#L11-L39) 读取 `game_version()`、`server_rules_version()`、`build_info()` 和卡牌目录。随结果存档引擎指纹、规则版本和适配器版本。跨版本使用动作名称和目标映射，避免写死动作编号。
2. **构建受控样例**。参考[上游 Python 测试](https://github.com/MCG-NJU/AutoTavern/blob/1c2086a997afde46d68c6c5992cab194ddcfce88/tests/test_debug.py#L8-L64)，建立已完成选英雄且无待处理选择的招募局。用 `Game.debug` 设置回合、玩家、英雄、场面、手牌和酒馆。清除初始局面残留效果，核对存活人数、伤害上限及附魔，防止重复加成。使用 `view` 逐项对账，无法还原的机制记录为不支持。
3. **对照战斗**。用 [combat_preview](https://github.com/MCG-NJU/AutoTavern/blob/1c2086a997afde46d68c6c5992cab194ddcfce88/crates/taverngym/src/debug.rs#L1558-L1659) 对原站位和候选使用相同种子组。换位比较只用开战效果触发前的快照，省略 `first_attacker`。效果已结算、首次普通攻击前的快照只能续演，需 `after_start=true` 和已知先手。时点不明时跳过。用 `details=true` 返回的有效试验计算掉血和淘汰率，单列截断样本。
4. **扩展招募**。对已验证的状态用 `Game.copy()` 分支，逐步检查 `legal_mask` 并调用 `step`。对照预算、位置和触发结果。只有模拟器自己的完整存档才能用 `Game.from_json` 恢复，不能直接传 Tracker 的复盘 JSON。
5. **验收适配器**。固定引擎与种子时结果可复现，预览前后原存档不变。有效试验的胜平负比例之和约为 1。无有效试验时返回不可评估。未知卡、缺失先手、版本不匹配和进程退出均有明确降级原因。

### 版本与数据边界

截至 2026-12-15，[国服已发布 37.2.2](https://hs.blizzard.cn/news/24323167/index.html)，[TavernGym 主线](https://github.com/MCG-NJU/AutoTavern/blob/1c2086a997afde46d68c6c5992cab194ddcfce88/docs/TAVERNGYM.md) 对应 37.0.2，[TavernBench](https://github.com/MCG-NJU/AutoTavern/blob/1c2086a997afde46d68c6c5992cab194ddcfce88/docs/TAVERNBENCH.md) 题库使用 36.6.3。适配 37.2.2 的 [PR #5](https://github.com/MCG-NJU/AutoTavern/pull/5) 当时尚未合并。每次更新重新核对，不把某个赛季的商店、货币或动作表固化成全局规则。

## 评测与发布检查

- **固定题库**。TavernBench 共 960 题、40 个场景，含 368 题评测子集。按战斗、站位、操作顺序、目标、选择、策略、经济和规则分别统计。复现历史标签时锁定相应版本，把当前赛季实局样例单独报告。
- **对照实验**。同一组局面依次运行本地规则、规则加统计、规则加模型、规则加模拟。记录候选覆盖率、非法建议数、过期建议展示数、响应耗时中位数与 P95、单局调用成本。按整局划分调试集和评测集，避免同局相邻回合泄漏。
- **结果解释**。玩家采纳率衡量使用情况。评价决策质量还需对比合法性、专家标注或固定条件下的模拟结果。胜率预测用多场样本检查校准，不以一场输赢判定算法好坏。
- **依赖与许可**。参考 [HsBgAI 的 GPL-3.0 许可](https://github.com/kanshufan-1107/HsBgAI/blob/5e831f9a4e47cc8be2913cd0e26334d2bc7d1122/LICENSE)、[AutoTavern 的 MIT 许可](https://github.com/MCG-NJU/AutoTavern/blob/1c2086a997afde46d68c6c5992cab194ddcfce88/LICENSE)、[第三方内容声明](https://github.com/MCG-NJU/AutoTavern/blob/1c2086a997afde46d68c6c5992cab194ddcfce88/NOTICE)和[本项目声明](../../NOTICE.md)。首版自行实现策略规则，不复制插件代码或打包外部统计数据。引入第三方代码、数据或客户端组件前分别核实许可。
- **客户端边界**。发布前核查适用地区的游戏规则和[国服处罚公告](https://hs.blizzard.cn/news/20260202/40863_1284970.html)。本计划不扩展自动匹配、挂机、领奖或代替玩家操作。只读建议也不代表已获官方授权。

下一步可按[首版任务清单](decision-coach-mvp.md#任务清单)拆分开发与评审。
