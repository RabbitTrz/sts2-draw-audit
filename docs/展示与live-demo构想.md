# 展示与 Live Demo 构想

日期：2026-12-19  
用途：课堂展示的现场实验；不是正式实验矩阵/报告主结论。正式数字仍来自 `results/` 的预计算 CSV。

## 1. 展示主线

- 背景：游戏平衡测试难（真实试玩成本高、样本少；静态卡牌评分上下文相关、不可靠）。
- 目标：给设计师用的工具，不是“怎么玩”的 solver。
- 思路转变：静态卡牌统计 → 高保真单战斗模拟 + 蒙特卡洛（固定敌人、洗牌唯一随机源）。
- 发现：Q1 能量悬崖 / Q3 初始遗物改变平衡结论 / Q5 升级选择依赖玩家策略 / Q4 牌序方差。
- 现场实验：任意卡牌数值实时模拟 + 能量代价实验。
- 局限与展望：胜率饱和、单战斗、AI 策略、固定敌人；未来多幕/真实玩家。

## 2. Live Demo 场景（按优先级）

### A. 卡牌数值实时滑条（原计划）

- 例：`StrikeIronclad.damage` 4–10；固定牌组/敌人/策略；50–100 seeds；
- baseline vs modified：HP loss 均值/q95、胜率、直方图、耗时；
- 目的：展示“改一个数值 → 模拟 → 分布变化”的设计工具。

### B. 能量遗物的代价（StS2 仓库已有对应 relic，可直接复用）

| 遗物 | 效果 | 单战斗可观察性 |
|---|---|---|
| `PhilosophersStone` | +1 最大能量；敌人 +1 力量 | 可观察；需要在 runner 中触发敌人力量（直接 `CombatState.AddMonster` 不会自动走 `AfterRoomEntered`/`AfterCreatureAddedToCombat`，需手动应用 `StrengthPower` 或调 hook） |
| `VelvetChoker` | +1 最大能量；每回合最多打 6 张牌 | 可观察；`ShouldPlay` 钩子限制出牌，直接 runner 需要验证 |
| `Sozu` | +1 最大能量；无法获得药水 | 单战斗不可见（无药水系统） |
| `Ectoplasm` | +1 最大能量；无法获得金币 | 单战斗不可见（无金币系统） |

现场可做的对比：

- baseline（3 能量） vs `PhilosophersStone`（4 能量 + 敌人 +1 力量）；
- baseline vs `VelvetChoker`（4 能量 + 每回合最多 6 张）；
- 说明：`Sozu`/`Ectoplasm` 的代价在单战斗里看不到，这正是单战斗模型的局限，也说明为什么完整设计需要多战斗/经济模型。

### C. Fasting（斋戒）式权衡

- StS1 的 Fasting：每回合 -1 能量，获得 +3 力量 +3 敏捷（升级后 +4/+4）；StS2 仓库中没有 `Fasting` 卡。
- demo 里作为**自定义 modifier/演示卡**复刻：`ModifyMaxEnergy` -1；战斗开始时给玩家 +3 Strength / +3 Dexterity；升级版 +4/+4。
- 对比：baseline（3 能量、无属性） vs Fasting（2 能量、+3/+3）；看 HP loss/q95/回合与直方图。
- 目的：展示“跨资源交换”（能量 ↔ 属性）不是简单加总；与 Q1 的 energy 弹性呼应。

## 3. 技术实现要点（后续做，不占 A 时间）

- 复用 merged `SimRunner`：`Program.InitializeModelDb`、`RunOneAsync`、`ReplaceDeck`、`AddEnemy` 等；
- 扩展 `ExperimentSpec` 或新增 `DemoSpec`，支持：
  - `relic` 选择：none / PhilosophersStone / VelvetChoker / FastingModifier；
  - `cardOverrides`：如 `StrikeIronclad.damage`；
  - `energy`/`draw`、`seeds`。
- 遗物接入：
  - 实际 `PhilosophersStone` / `VelvetChoker` 用 `ModelDb.Relic<T>().MutableClone()` + `AssignOwner` + `player.AddRelicInternal`；
  - `PhilosophersStone` 的敌人 +1 力量在直接 runner 中可能不触发 `AfterRoomEntered`/`AfterCreatureAddedToCombat`，需实测后手动 `PowerCmd.Apply<StrengthPower>(combatState, enemy, 1m, null, null)`；
  - `VelvetChoker` 的 `ShouldPlay` 需验证在 `CardModel.CanPlay` 路径里生效；
  - Fasting 用自定义 `DemoFastingRelic`：`ModifyMaxEnergy` 返回 -1；在战斗开始/玩家回合开始应用 Strength/Dexterity +3（或 +4）。
- 后端：本地 ASP.NET Core minimal API / `--serve`，`POST /api/simulate`；baseline 结果缓存；同 seed 配对；返回 summary + hist + elapsed；
- 前端：preset 按钮（baseline / Philosopher / Choker / Fasting / Strike damage slider），显示 Δ、CI、直方图、耗时；
- 性能：先测 50/100 seeds；前端 loading；录制一份演示视频/screenshots 作为备份；
- 一致性：无 modifier 的 baseline 必须与 `results/summary.csv` 对同 scenario/seeds 一致；同 seed 可复现。

## 4. 展示风险与备用

- Live 模拟延迟/失败：提前录屏/截图；按 preset 预跑一次；
- 单战斗看不到 Sozu/Ectoplasm 的代价：现场明确说明，作为局限/展望；
- 能量/属性数值的 demo 不是正式实验结论：标注“演示，非正式结果”；
- 展示时间：25 分钟上限；建议 15 分钟讲述 + 5 分钟 live + 5 分钟 Q&A。

## 5. 下一步

1. 实现 live demo 最小后端：baseline + Strike damage override + Philosopher's Stone；
2. 加 VelvetChoker / Fasting preset；
3. 前端页面（或 C 的展示页）接入 preset/滑条；
4. 录制备份 + 排练；
5. 同步 `展示要点.md` 给 C/B。
