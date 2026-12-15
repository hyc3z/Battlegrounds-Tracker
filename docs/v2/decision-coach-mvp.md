# 决策快照和回合建议的首版实现与验收

[返回 2.0 开发方案](README.md) · 设计基线为 `v2.0.0-alpha.10`。下文区分当前实现与后续验收目标。

## 当前进度

**任务 1 和 2 已实现并通过离线检查**。招募开始后，自动教练和复盘共用一次[局面采集](../../BattlegroundsTracker/Automation/DecisionSnapshotCapture.cs)。手动提问会重新核对当时的局面。开启复盘时，`match.json` 每回合新增 `ShoppingState` 和 `CombatState`，并保留原来的中文文字快照。实际字段见[快照定义](../../BattlegroundsTracker/Automation/DecisionSnapshot.cs)，商店类型和标记余额位于 `Shop` 下，客户端版本通过 `HearthstoneBuild` 记录。

[决策会话](../../BattlegroundsTracker/Automation/DecisionSession.cs)为同一对局中观察到的不同局面分配递增的 `Revision`。每批 Power 日志处理完毕、商店切换或选择变化时，控制器核对等待中的自动建议、发出的请求和正在展示的建议。买牌、刷新、换位及价格或资源改变会撤下旧建议。鼠标悬停、采集时间及模拟摘要更新不影响修订号。停止后立即重问会分配新请求，回复到达界面时再次核对，对局或局面已变化的回复不会展示或写入复盘。

**使用方式**。单人对局中点击「AI建议」，或开启回合开始时自动分析。「当前建议」与历史日志分开显示。局面变化后可手动再问，系统不会因为每次买牌或刷新而额外调用模型。回合开始时会等待约 1.5 秒让商店加载，期间的主动操作可能取消本次自动建议。即使关闭战斗模拟器，进入战斗也会撤下招募建议。确认是同一对局的重连保留本地对局标识，重新采集后使用新修订号。

**待验证与后续工作**。费用缺失时显示未知。时光标记余额需要日志中同时存在总量和已用量，特殊价格要求匹配当前实体。特殊折扣、标记含义、重连和阶段事件在真实客户端中的时序仍需实测。候选生成、模型排序和逐次决策文件 `decisions.jsonl` 属于后续任务。

在 Windows 仓库根目录运行[离线检查](../../tests/DecisionSnapshots/Program.cs)。第一条命令构建主程序，第二条命令使用已有 Release 输出，避免重复构建 WPF 工程。

```powershell
.\build.ps1 -Configuration Release
dotnet run --project tests/DecisionSnapshots -c Release -p:BuildProjectReferences=false
```

快照检查覆盖铸币与标记、零价与未知价格、商店空槽、待选项优先级、快照隔离、战斗阶段隐藏商店及 JSON 往返。[会话检查](../../tests/DecisionSnapshots/SessionChecks.cs)覆盖分批加载、悬停、价格变化、模拟回复乱序、连续发现、停止后重问、重复阶段、重连和面板清空。以下 12 项为整个首版的验收目标。

**首版完成标准**。单人战棋玩家打开普通商店、时空扭曲酒馆或一次发现时，教练只比较眼前可选的方案。买牌、刷新、完成发现或进入战斗后，旧建议立即失效。开启复盘时，玩家可以回看某次建议所依据的局面和自己的实际选择。测试不依赖真实账户、模型密钥、Tier7 或 TavernGym。

## 任务清单

建议按以下顺序提交。每一项都可以通过固定样例独立验证。

| 任务 | 改动范围 | 完成条件 |
| --- | --- | --- |
| 1. 统一快照 | 新增只读 `DecisionSnapshot` 与采集器，改造 [BuildPromptContext](../../BattlegroundsTracker/Automation/BattlegroundsStateSerializer.cs) | 同一修订的商店、候选、手牌和资源只采集一次，中文摘要与快照一致 |
| 2. 处理阶段与失效 | 扩展[回合控制器](../../BattlegroundsTracker/Automation/BattlegroundsAutomationController.cs)，接入选择、商店和战斗事件 | 同回合变化能撤下旧建议，迟到的请求不能覆盖新状态 |
| 3. 生成可行方案 | 新增本地候选生成与校验，使用可配置的规则样例 | 可区分普通铸币和时光标记，能拒绝超支、满手及失效目标 |
| 4. 展示与解释 | 扩展[模型客户端](../../BattlegroundsTracker/Automation/LlmAdvisorClient.cs)及[教练面板](../../BattlegroundsTracker/Controls/Overlay/Battlegrounds/Automation/AutomationLogViewModel.cs) | 本地先显示选择和理由，模型只补充有效候选的解释，网络失败仍可用 |
| 5. 记录与回放 | 扩展[复盘记录器](../../BattlegroundsTracker/Automation/BattlegroundsMatchRecorder.cs)与[动作历史](../../BattlegroundsTracker/Automation/BattlegroundsActionHistory.cs) | 能按决策还原候选、建议与实际选择，兼容旧记录，关闭复盘后不写新增数据 |
| 6. 回归验证 | 增加脱敏局面样例、模拟延迟响应和事件回放测试 | 覆盖本文验收用例，保留样例、预期及实测差异 |

## 事件与数据来源

| 时机 | 源码入口 | 处理规则 |
| --- | --- | --- |
| 招募开始或普通商店变化 | [OnShoppingTurnStart](../../BattlegroundsTracker/Automation/BattlegroundsAutomationController.cs)、[OnPlayZoneChange](../../BattlegroundsTracker/Hearthstone/Watchers.cs) | 招募期读取 `game.Opponent.Board`，按槽位排序。商店与日志尚未一致时标为加载中。战斗时禁止把对手随从当成商品 |
| 特殊商店打开或关闭 | [特殊商店监听](../../HearthWatcher/SpecialShopChoicesStateWatcher.cs)、[现有棋盘读取](../../BattlegroundsTracker/Live/BoardStateWatcher.Battlegrounds.cs) | `IsActive` 为真时读取特殊商店的 `BoardCards`。空列表表示尚无可核对的候选，此时不回退到旧普通商店。关闭后等普通商店稳定再恢复 |
| 发现、技能或其他选择 | [IHsChoice](../../BattlegroundsTracker/LogReader/Interfaces/IHsChoice.cs)、[HandlePlayerEntityChoices 和 HandlePlayerEntitiesChosen](../../BattlegroundsTracker/GameEventHandler.cs) | 按对局和 `choice.Id` 关联。立即复制 `OfferedEntityIds`，完成时保存 `ChosenEntityIds`。结合来源和牌型区分选择类型，不能把所有 `GENERAL` 都当作三选一 |
| 资源和阵容变化 | [局面序列化](../../BattlegroundsTracker/Automation/BattlegroundsStateSerializer.cs)、[全局统计](../../BattlegroundsTracker/Controls/Overlay/Battlegrounds/Session/BattlegroundsGlobalStatsViewModel.cs) | 分开读取当回合可用铸币、免费刷新、下回合额外铸币、手牌和场上空位。技能耗用、升本费用和折扣变化也应使旧方案失效 |
| 战斗、结束与重连 | [阶段标签处理](../../BattlegroundsTracker/LogReader/Handlers/TagChangeActions.cs)、[战斗模拟](../../BattlegroundsTracker/BobsBuddy/BobsBuddyInvoker.cs)、[对局事件](../../BattlegroundsTracker/GameEventHandler.cs) | 阶段标签先过滤伪战斗，再通知控制器。即使模拟器未运行也要清理建议，同一回合的重复阶段通知只处理一次 |

若特殊商店内又出现一次选择，优先处理当前阻塞操作的选择。完成后重新采集下层商店，不能恢复旧候选。特殊商店的[变更比较](../../HearthWatcher/EventArgs/SpecialShopChoicesArgs.cs)通过 `HasSameOffers` 排除纯悬停，价格与资源另从游戏日志核对。监听事件只用于触发核对，是否重算由实际决策字段决定。

## 数据契约

建议在现有 `Automation` 模块中定义不依赖 WPF、实时实体或外部模拟器的只读对象。采集时复制值和有序列表，后台任务不再读取可变的 `Core.Game`。下表为最小字段集合，JSON 用于说明序列化格式。

| 对象 | 字段 | 约定 |
| --- | --- | --- |
| 决策身份 | `schemaVersion`、`matchId`、`revision`、`turn`、`phase`、`choiceId`、`gameVersion`、`capturedAtUtc` | 同一对局的修订号单调增加。无选择事件时 `choiceId` 可空。格式版本和游戏版本独立维护 |
| 玩家与环境 | `hero`、`powers`、`health`、`armor`、`tier`、`races`、`anomaly`、`effects` | 只记录当时可见信息。包含影响行动的全局加成、技能可用性及赛季机制 |
| 经济 | `gold`、`timewarpTokens`、`freeRefreshes`、`extraGoldNextTurn`、`upgradeCost` | 未知为 `null`，已确认免费为 `0`。未读到升本费用不等于已满本 |
| 卡牌与候选 | `board`、`hand`、`shop`、`offers` | 有序保存 `entityId`、`cardId`、`slot`、身材、关键词、金色、附魔、冻结、实际费用和币种。缺少实体 ID 时只允许快照内临时引用 |
| 方案 | `candidateId`、`steps`、`remaining`、`evidence` | ID 只在当前快照中有效。每步明确动作、目标、费用及币种。后续依赖未知事件时停止展开 |
| 建议 | `requestId`、`matchId`、`revision`、`candidateId`、`reason`、`source`、`elapsedMs` | 本地维护请求与快照的对应关系。来源区分规则、统计、模型和模拟 |
| 实际结果 | `beforeRevision`、`afterRevision`、`eventType`、`entityIds`、`observedCost`、`outcome` | 区分玩家动作、预测和真实战果。无法从事件确认的来源标成未知 |

### 费用校验样例

以下是一个用于单元测试的**精简输入**。卡牌 ID 为虚构占位符，三张牌均为普通买入手牌的测试对象，无额外触发。为便于跨界面定位，契约内槽位从 0 开始，展示给玩家时从 1 开始。

```json
{
  "schemaVersion": 1,
  "matchId": "example-01",
  "revision": 17,
  "turn": 6,
  "phase": "specialShop",
  "choiceId": null,
  "gold": 8,
  "timewarpTokens": 2,
  "handFreeSlots": 2,
  "shop": [
    { "entityId": 101, "cardId": "DEMO_A", "slot": 0, "cost": 2, "currency": "timewarpTokens" },
    { "entityId": 102, "cardId": "DEMO_B", "slot": 1, "cost": 1, "currency": "timewarpTokens" },
    { "entityId": 103, "cardId": "DEMO_C", "slot": 2, "cost": 1, "currency": "timewarpTokens" }
  ]
}
```

| 待检查方案 | 期望结果 |
| --- | --- |
| 购买 101 | 可行，剩余 0 枚标记、8 铸币、1 个手牌空位 |
| 购买 102，再购买 103 | 可行，剩余 0 枚标记、8 铸币、0 个手牌空位 |
| 购买 101，再购买 102 | 拒绝。标记不足，普通铸币不能补差价 |
| 购买 102 两次 | 拒绝。首次购买后该实体已离开商店 |
| 把 103 的费用改成 `null` | 停止对含 103 的路线做预算承诺，保留价格明确的其他路线 |

每一步在快照副本上检查余额、目标、手牌和场上容量，再应用已知变化。购买后按实体重新定位，避免沿用位移前的槽号。三连、购买时施放、随机发现和免费刷新会改变结果。已实现规则按实际效果结算，尚未支持时只给出下一步并等待新快照。

### 模型返回样例

假设本地已生成 `plan-a`（购买 101）和 `plan-b`（购买 102、103），模型只能引用本次请求中列出的方案。下例按顺序给出推荐与备选。

```json
{
  "ranking": [
    { "candidateId": "plan-a", "reason": "买完仍留一个手牌空位，后续拿牌更灵活。" },
    { "candidateId": "plan-b", "reason": "能多拿一张牌，但会占满手牌。" }
  ]
}
```

本地为结果补上请求 ID、修订号和耗时。拒绝空列表、重复 ID、未提供的方案或额外动作指令。模型不负责计算面板中的费用、胜率和余额。若两个方案只在购买顺序上不同，只有确认不存在顺序相关效果时才合并。

## 建议生成与失效

1. **采集**。维护稳定的本地对局标识，关联可用的游戏 ID。对可见卡牌及其顺序、价格、资源、选择、阶段和相关状态作比较。忽略悬停、时间戳和纯显示变化。对局相同且内容未变时复用当前快照。
2. **更新**。有效变化时递增 `revision`，立即撤下当前建议，取消旧请求和仍在等待的回合开始任务。重连后沿用已确认的对局标识并使旧修订失效。无法确认同一对局时隔离记录。
3. **本地决策**。先生成并逐步校验候选，显示费用、剩余资源及简短理由。候选为空或价格不全时说明缺失项。用户没有配置模型时，到此也能得到有用结果。
4. **可选解释**。沿用手动提问与回合自动建议设置。只在稳定快照上发送必要字段和候选。模型返回候选 ID、排序理由和取舍，卡名、费用与动作顺序由本地数据渲染。解析失败、未知 ID、超时或返回空内容时保留本地结果，不展示原始模型响应。
5. **发布**。在界面线程最终核对对局、修订、请求 ID、阶段和候选。成功、异常和取消回调均只允许更新自己所属的请求。旧请求的清理逻辑不得清空新请求或改变其忙碌状态。历史日志与“当前建议”分开。

例如，修订 17 发出请求 A，玩家购买 102 后进入修订 18，剩余 1 枚标记。此时 101 已不可购买。即使 A 最晚返回且仍推荐 101，也不能出现在当前建议或修订 18 的复盘里。手动停止后，同一修订再次提问也必须分配新的请求 ID。

## 复盘、兼容与隐私

- 在原有对局目录中新增 `decisions.jsonl`，每行记录一次快照、建议、已观察到的动作或战果。按对局、修订和事件序号关联，异步单写入，避免每次鼠标移动都重写整个复盘。文件缺失时照常展示旧版文字与截图。最后一行截断时保留此前完整记录并标注缺失。
- 尊重 `BgsSaveMatchReviews`。关闭时只保留运行期必要状态，不新增复盘文件。若扩展到选英雄阶段，应在第一次选择前初始化会话或暂存事件，以免首轮招募前丢失候选。
- 现有“入手/购入”和“出售/移除”记录无法证明一笔交易。用选择事件、区域变化、价格与资源差分联合核对，不能凭文字反推确定费用。只对可确认的选择统计采纳率。
- 战斗预测按对局、回合、模拟类型和运行 ID 在完成时写回，单独记录实际战果。不要用固定延迟读取上一轮摘要。末轮关档时标记未完成项，迟到结果只能关联原局。历史重跑不得覆盖实战预测。
- 模型请求正文不包含账号、对手昵称、原始日志、截图或密钥。密钥只用于请求认证。诊断日志仅记录请求 ID、耗时、状态和必要错误类别。新增路径不沿用完整提示词或响应正文写日志的做法。对外分享样例前移除可识别信息。

## 验收用例

建议先用固定事件序列与可控的模拟客户端测试，再用脱敏实局记录复查。验收时记录使用的客户端补丁和 Tracker 提交。

| 编号 | 输入或操作 | 必须观察到的结果 |
| --- | --- | --- |
| 01 | 普通商店有两张同名牌，价格不同 | 按实体分别计价，推荐指向正确槽位 |
| 02 | 普通商店 → 特殊商店空列表 → 候选到齐 → 退出 | 加载期间不引用普通牌，进入后用标记，退出后重新核对普通商店 |
| 03 | 使用上面的费用样例，再将空位减为 1 | 两张普通牌连续入手的方案失效，一张牌的方案仍可用 |
| 04 | 仅悬停不同卡牌，随后只改变价格 | 悬停不产生请求，价格变化使旧建议失效 |
| 05 | 发现完成后紧接另一次发现，第一次响应迟到 | 两次候选与选择分开存储，第一次响应不再显示 |
| 06 | 同回合刷新，旧请求在新请求之后成功或报错 | 旧结果和旧错误均不改变新建议、忙碌状态及归属 |
| 07 | 关闭 Bob's Buddy 后进入战斗，再触发重复通知 | 招募建议撤下，阶段仅记录一次，模拟结果显示未运行 |
| 08 | 无密钥、网络超时、未知候选 ID、非结构化响应 | 本地建议保留，界面可继续操作，不展示未校验的动作 |
| 09 | 同局重连后收到旧响应，随后开始新局 | 重连前建议失效，同局记录不重复，新局不沿用上局候选 |
| 10 | 末轮预测迟到，或旧复盘缺少新增文件 | 不把结果归到另一局，已有文字和截图仍可读取 |
| 11 | 关闭复盘、切入双打或观战 | 关闭时不新增决策文件，双打与观战不启动新决策流程 |
| 12 | 查看外发请求与诊断日志 | 请求正文不含身份信息、密钥、原始日志或截图。诊断日志不含密钥、完整提示词或响应正文 |

**首版通过条件**。上述固定用例中的非法方案展示数、过期建议展示数、跨局写入数均为零。另记录本地计算与模型响应的耗时、候选覆盖率和降级原因，留作下一版的比较基线。
