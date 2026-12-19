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

## 5. 实现（2026-12-19；2026-12-19 P0 工作台升级）

**启动**（仓库根目录）：

```bash
dotnet run -c Release --project code/SimRunner -- --serve --open
```

- 默认 `http://localhost:5173`，可用 `--port`、`--web`、`--results`、`--data` 覆盖；
- 后端：`code/SimRunner/Demo.cs`（ASP.NET Core minimal API，`--serve` 复用 `Program.RunOneAsync`）；`GET /api/meta`、`POST /api/simulate`；串行执行 + 结果缓存 + 启动预热。
- 前端：`code/live-demo/index.html`（单文件离线，无 CDN）：**设计工作台**，支持：
  - 场景：角色（Ironclad/Silent）、策略（aggressive/defensive/balanced）、敌人与 HP、能量/抽牌/seeds；
  - 牌组编辑器：13 张支持卡牌的加减计数、模板载入（初始/Twin/Silent ±/Q4/Q5 等）、实时张数/费用曲线；
  - 可叠加修正器：能量、抽牌、玩家力量/敏捷、敌人力量、每回合最多出牌；快捷套装（Free +1、Philosopher's Stone、Velvet Choker、Fasting、Fasting+）等价于修正器组合；
  - 卡牌数值覆写：当前牌组内任意可改牌（Strike/Defend/Bash/Twin Strike/Neutralize/Survivor/Shrug/Setup Strike/Dismantle/Flechettes 等）的伤害/格挡/抽牌；同步 AI 策略使用的 `CardMeta` 与实际字段；
  - 工作台：任意结果设基线（自定义基线）、运行历史（载入/设基线）、直方图/CDF 切换、风险阈值 X 与 P(loss>X)、同 seed 配对 Δmean/CI、Δq95、Δrisk、net HP loss；
  - 导出：配置链接（`?s=...` 可复现完整场景与基线）、CSV（逐 seed + 基线列）、场景 JSON、分布图 PNG；
  - 兼容旧参数：`?preset=fasting`、`?strike=10`、`?seeds=50`。
- 实现要点：`StrikeIronclad` 等用反射字段覆写；Silent 基础牌用可注入数值的 `DemoStrikeSilent`/`DemoDefendSilent`；修正器聚合为 `DemoModifiers`（能量/抽牌通过 `ExperimentTuningRelic`，力量/敏捷/敌人力量在开战后 `PowerCmd.Apply`，出牌上限用 `DemoCardLimitRelic.ShouldPlay`）；自定义牌组按 `SimCatalog.CardOrder`（与 `decks.csv` 顺序一致）构造，保证与官方同 seed 逐行一致；覆盖期间在串行锁内临时替换 `SimCatalog` 元数据并恢复。
- 校验：自定义牌组默认场景 100 seeds 与官方 E0015 逐行一致（均值 8.16 / q95 13 / 回合 5.05）；正式 runner 单格回归 100 行与官方逐行一致；self-test 11 组全 PASS；全部 12 张可覆写牌（伤害/格挡/抽牌）API 测试通过；UI 通过 CDP 自动化测试（牌组编辑、修正器、模板、覆写、风险阈值、CDF、设基线、历史、导出、复制链接）。
- 实测（100 seeds，探索性）：Free +1 4.51/6；Philosopher's Stone 6.97/10（比 Free +1 高 2.46）；Velvet Choker 4.51/6（与 Free +1 逐 seed 相同，6 张上限不触发）；Fasting 7.48/19；Fasting+ 3.95/5；Strike 4→11.86/21，Strike 10→4.51/6；2 能量 32.67/51；6 能量 2.49/6。
- 性能：首次 baseline 约 3 s（JIT+预热），之后 100 seeds 约 0.6–1.5 s；重复设置命中缓存。

## 6. P1 + 展示小调整（2026-12-19 已完成）

- **P1 功能**：费用覆写（`DemoCostOverrideRelic.TryModifyEnergyCostInCombat`）；每卡升级数量（`ReplaceCustomDeck` 先覆写再 `Upgrade()`，自定义牌组顺序不变）；追踪牌（首抽/首打/never-played，复用 Q4 的 `TrackedCard` 与 Survivor 保护语义）；1D 参数扫描（能量/抽牌/敌人 HP/卡牌伤害/费用，前端逐点调用 `/api/simulate`，画 mean/q95 曲线+表）；bootstrap q95 CI（前端确定性重采样 1000 次，当前/基线与配对 Δq95 CI）；命名场景保存（localStorage）。
- **页面结构调整**：顶部改为三个分页 `参数设置 / 结果展示 / 历史记录`；参数页两列布局（场景+参数模板+修正器 / 牌组+卡牌覆写）；结果页含统计、追踪牌、分布图、配对比较、1D 扫描；历史页含已保存场景与运行历史。
- **参数模板**：后端 `/api/meta.scenarioTemplates` 提供 19 个全场景模板（之前用例 9 个 + 天鹅绒项圈对比实验 10 个），点击载入并运行；`/api/meta.deckTemplates` 追加 `silent_choker_a` / `silent_choker_b`（卡组2 带 `upgrades`）。
- **新卡牌（Silent）**：`dash` 冲刺（2 费 10 伤害 10 格挡）、`predator` 猎杀者（2 费 15 伤害，下回合 +2 抽）、`leg_sweep` 扫腿（2 费 11 格挡 2 虚弱）、`sucker_punch` 先制打击（1 费 8 伤害 1 虚弱）、`cloak_and_dagger` 斗篷与匕首（1 费 6 格挡，生成 1/2 张 Shiv）、`blade_dance` 刀刃之舞（1 费，生成 3/4 张 Shiv，消耗）、`shiv` 小刀（0 费 4 伤害 token）。`Policy` 新增 `generate_shiv` 处理；新增可注入数值的 `DemoSuckerPunch`/`DemoLegSweep`。
- **新精英敌人**：`byrdonis` 异鸟（90 HP；Swoop 17 → Peck 3×3 → 循环；回合结束 +1 力量）、`coral` 珊瑚（SkulkingColony，80 HP；Zoom 14×2 → Inertia 9 +2 力量 → Stabs 7×2；开局 20 层硬化壳）。
- **Choker 对比实验实测（100 seeds，balanced，3 能量/抽 5 基础）**：
  - 异鸟：Silent 初始 100% 死亡（均值 70）；卡组1 Free/Choker 均 7.08/16.1（6 张上限不触发）；卡组2 Free 10.58/20 vs Choker 20.21/31（Choker 显著更差）。
  - 珊瑚：Silent 初始 28.40/43；卡组1 Free/Choker 均 3.98/13；卡组2 Free 6.37/17.1 vs Choker 8.98/17.1。
  - 结论：卡组1 的高费牌让 Choker 的“每回合最多 6 张”代价不活跃；卡组2 的 0 费小刀链使上限触发，Choker 代价显现。
- **校验**：自定义默认场景仍与 E0015 逐行一致；正式 runner E0015 100 行一致；self-test 11 组 PASS；API 测试覆盖升级/费用/追踪/新卡覆写/新敌人；CDP 自动化测试覆盖模板点击、分页切换、升级、费用覆写、追踪牌、1D 扫描、保存/载入、基线固定与 bootstrap CI。

## 7. 下一步

1. 备份录屏/截图，排练现场节奏；
2. 把 `展示要点.md` 第 8 节的天鹅绒项圈对比数字同步给 C/B；
3. 如有余力再做视觉/文案打磨；P2（2D 热图、自定义牌模板、逐回合回放）暂不做。
