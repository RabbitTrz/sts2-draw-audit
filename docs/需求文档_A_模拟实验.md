# 需求文档 A：模拟实验

**岗位：** 模拟实验工程师  
**状态：** v1.0 
**上游：** `docs/实验技术决策.md`、`docs/全实验方案.md`  
**下游：** 岗位 B（北太天元分析）读取 `results.csv`；岗位 C（可视化）读取 `summary.csv`

## 写在前面

- 请按照第4点的要求逐个完成。
- 完成4.1并确认无误后，请在群里报告。不需要停止，继续完成后续内容。
- 有任何问题，随时在群里提出。
- 整个part的DDL是本周三（12.16）晚上24:00。由于你的任务比较靠前，DDL也会相对靠前，请尽量理解。
- 全部完成后，请按照下文要求交付，并在群里报告。在我验收通过后，你的工作就全部完成了。

## 0. 一句话

把现有 C# `SimRunner` 从“原型”改造成能按 `experiments.csv` 批量跑正式单战斗实验、输出可复现 `results.csv` 的模拟器；你不做统计分析和前端。

## 1. 背景与位置

- 项目：用《杀戮尖塔 2》v0.114.0 的高保真单战斗模拟 + 蒙特卡洛，研究抽牌系统设计参数。
- 你负责“实验数据生成”：输入实验网格，输出每场战斗的结果。
- 所有正式数字必须由你产出的 `results.csv` 计算；B 不会重新跑模拟，C 不会实时模拟。
- 现有原型已经能跑 Q1 能量 smoke（240 场），但**不是最终实验**：角色、敌人、AI、牌组、字段都要改。

## 2. 你会拿到什么（输入）

### 2.1 代码与数据

- `code/SimRunner/`：当前 C# 原型。
- `sim_data/prototype/`：原型 CSV、smoke 结果、北太天元脚本。
- `sim_data/final/`：正式实验数据目录（你先创建/生成）。
- `vendor/sts2-sim/`：git submodule，固定在 v0.114.0 commit；**不要修改它**。

### 2.2 规格文档（必须读）

- `docs/实验技术决策.md`：角色/敌人/牌组/AI/指标/字段的冻结决策。
- `docs/全实验方案.md`：Q1–Q5 的实验矩阵、每格 seeds、分析计划。
- 本文件：你的功能清单与验收标准。

### 2.3 输入 CSV

`experiments.csv`：

```text
experiment_id,question_id,character_id,deck_id,enemy_id,policy,energy,draw,upgrade_variant,tracked_card,seeds
```

- `question_id`：Q1/Q2/Q3a/Q4/Q5。
- `character_id`：ironclad/silent。
- `policy`：aggressive/defensive/balanced。
- `upgrade_variant`：none/defend/shrug（Q5）。
- `tracked_card`：none/setup_strike/dismantle/anticipate/flechettes（Q4）。
- `seeds`：核心格 100；原型可用 20。
- Q3b 不单独跑：分析时从 Q3a 的 Ironclad 行切片。

`enemies.csv`（原型）与正式敌人：

- 原型：`id,hp,script`（dummy/burst/tank）。
- 正式：Nibbit、ShrinkerBeetle、Seapunk，使用实际 MonsterModel；HP 固定为 46/41/48；Nibbit 必须 `IsAlone=true`；删除 SludgeSpinner。
- 正式敌人可以不在 `enemies.csv` 里写脚本，用 `enemy_id -> C# 类型` 映射；但必须在 `data_dictionary.md` 写清。

`decks.csv`：

```text
deck_id,card_id,count
```

- 正式牌组见《实验技术决策.md》第 5 节。
- Q5 升级变体不是单独牌组，而是 `upgrade_variant` 控制“升级哪一张”。

`cards.csv`（建议新增）：

- AI 元数据：`card_id,cost,damage,hits,block,draw,energy,vulnerable,weak,setup,payoff,temporary,discard,priority`。
- 如果暂时写在 C# 表里，也必须有一份等价文档；B/C 不需要读它。

## 3. 你要产出什么（输出）

### 3.1 results.csv

```text
experiment_id,question_id,seed,character_id,deck_id,enemy_id,policy,
energy,draw,upgrade_variant,tracked_card,win,combat_hp_loss,net_hp_loss,
hp_loss_pct,turns,death,timeout,first_draw_turn,first_play_turn,
energy_wasted,final_hp,max_hp,enemy_hp_remaining,
survivor_played,discard_card,forced_discard,tracked_card_discarded
```

- 一行 = 一场单战斗。
- `win`/`death`/`timeout`/`survivor_played`/`forced_discard`/`tracked_card_discarded` 用 0/1。
- `combat_hp_loss = max_hp - final_hp`。
- `net_hp_loss`：Ironclad 胜利时 `max(0, combat_hp_loss - 6)`；其他同 combat。
- `hp_loss_pct = combat_hp_loss / max_hp`。
- `first_draw_turn`/`first_play_turn`：仅 Q4 tracked card；其他留空或 -1。
- `discard_card`：Survivor 弃掉的卡 id；没有则空。
- `timeout`：50 回合仍未结束。

### 3.2 其他交付

- `run_log.txt`：命令、开始/结束时间、总行数、异常/跳过。
- `versions.md`：`sts2-sim` commit、.NET 版本、seed 范围、experiments 文件名、运行日期。
- `data_dictionary.md`：字段含义、单位、空值约定、Q3b 切片说明。
- 可选：`policy_audit.csv`，只对验收用 seeds 记录 AI 决策（不必全量）。

**不要**产出 `summary.csv`、图表、dashboard；那是 B/C 的职责。

## 4. 功能清单（编号可勾选）

### 4.1 跑通现有原型

- [ ] `git submodule update --init --recursive`
- [ ] `dotnet build code/SimRunner/SimRunner.csproj -c Release`
- [ ] 跑 `sim_data/prototype/experiments_q1_energy.csv`，输出 240 行。
- [ ] 同 seed 重跑，结果一致。

### 4.2 实际角色、牌组、初始遗物

- [ ] 使用实际 `Ironclad` / `Silent` 角色类（不是原型 `SimCharacter`）。
- [ ] 保留初始遗物：
  - Ironclad：`BurningBlood`，胜利后回 6；runner 在 `engine.Won` 后显式调用 `Hook.AfterCombatVictory`。
  - Silent：`RingOfTheSnake`，第一回合 +2 抽；由 hook 自动处理。
- [ ] 支持 `character_id + deck_id` 覆盖：Q1/Q2/Q4/Q5 用自定义牌组，Q3a 用实际初始牌组。
- [ ] Q5 构建牌组时只升级指定一张（Defend 或 Shrug），其余不升级。
- [ ] Q4 记录研究牌首次抽到/打出回合。

### 4.3 敌人

- [ ] Nibbit：`IsAlone=true`；固定 HP 46；Butt→Slice→Hiss。
- [ ] ShrinkerBeetle：固定 HP 41；Shrink→Chomp→Stomp。
- [ ] Seapunk：固定 HP 48；SeaKick→2×4→block+strength。
- [ ] 删除 SludgeSpinner。
- [ ] `AddMonster` 后把 `MaxHp`/`CurrentHp` 设为固定值，避免敌人 HP 随机。
- [ ] 敌人行为完全确定；不消耗洗牌以外的 RNG。

### 4.4 牌组

- [ ] Q1：`q1_bash`（5 Strike + 4 Defend + Bash）、`q1_twin`（Bash→TwinStrike）。
- [ ] Q2：Silent 10/12/14 张（± 一对 Strike/Defend）。
- [ ] Q4：四组，每组只放一张研究牌（SetupStrike/Dismantle/Anticipate/Flechettes）。
- [ ] Q5：5/4/1、6/3/1、4/5/1 + Shrug；升级变体。
- [ ] 所有牌组 id 与《实验技术决策.md》一致。

### 4.5 玩家 AI

- [ ] 删除 Random；实现 Aggressive / Defensive / Balanced。
- [ ] Balanced：
  - `lostSoFar = MaxHp - CurrentHp`；
  - `projectedLoss = max(0, incoming - block)`；
  - 预算本场 ≤8、本回合 ≤3；
  - 能击杀则全攻；否则按预算格挡/输出；
  - 不读牌堆顺序/未来抽牌。
- [ ] 卡牌元数据驱动；setup/payoff 顺序；目标/平局确定性。
- [ ] `incoming` 用当前意图基础伤害；Weak/Vulnerable/力量修正每次出牌后重估。

### 4.6 Survivor 弃牌

- [ ] 实现 `PolicyCardSelectionSource : ICardSelectionDecisionSource`。
- [ ] 战斗开始前设置 `combatState.CardSelectionSource`；默认 `Rejecting` 会抛异常。
- [ ] gate：能击杀跳过；需要格挡且有安全弃牌才打；只有研究牌/关键牌可弃时非致命跳过。
- [ ] keep score：研究牌保护、组合保护、策略/预算修正、重复副本降分。
- [ ] Q4 研究牌永不主动弃；被迫时记 `tracked_card_discarded=1`，分析阶段排除/单列。
- [ ] 记录 `survivor_played`、`discard_card`、`forced_discard`、`tracked_card_discarded`。

### 4.7 批量 runner

- [ ] 读 `experiments.csv`，按 `question_id`/`character_id`/`deck_id`/`enemy_id`/`policy`/`upgrade_variant`/`tracked_card` 分派。
- [ ] 每个实验格用 `S00000`–`S{seeds-1:D5}`；所有变体共用同一批种子。
- [ ] 每场最多 50 回合；超时记 `timeout=1`。
- [ ] 输出 `results.csv` 全字段；每格完成后 flush。
- [ ] 记录进度、异常、跳过；不静默吞错。

### 4.8 可复现与测试

- [ ] 同 state/seed：AI 决策一致；同 seed 重跑：结果逐字节一致（除路径/时间）。
- [ ] AI 验收用例：
  1. Seapunk 11 / 3 Defend + 2 Strike / 已掉 0 → Balanced 2 Defend + 1 Strike；
  2. 已掉 8 → 3 Defend；
  3. 敌人 6 血 → 击杀；
  4. 致命 incoming → 优先格挡；
  5. SetupStrike 先于攻击；Anticipate 先于格挡；
  6. Dismantle 与 Bash 同手 → 先 Bash；
  7. Survivor 需要格挡 + 有低价值牌 → 打并弃低价值；
  8. 只有研究牌可弃 → 非致命跳过；
  9. 能击杀 → 跳过 Survivor；
  10. 重复 Defend/Strike → 弃重复副本。
- [ ] Q4 `tracked_card_discarded` 全为 0（或异常已标记）。
- [ ] Q5 升级配对：同 seed 下 `upgrade_defend`/`upgrade_shrug` 都完整。
- [ ] 无未解释 timeout。

## 5. 数据与协作契约

- `results.csv` 字段是 B/C 的接口；**改字段必须先改 `docs/实验技术决策.md` 并通知 B/C**。
- CSV 用 ASCII 表头；不要写 `#` 注释行。
- 正式 full run 可以在任何满足同一版本/种子的机器上跑，也可按 question 分片；建议指定一台跑 official full run，但不是硬性要求。
- 不要把 `bin/obj`、大日志、游戏文件提交到 git；`results.csv` 可以提交。
- 每次正式跑更新 `versions.md`；结果文件命名 `results_<date>_<tag>.csv`。

## 6. 验收标准

### 6.1 原型验收（先做）

```bash
dotnet build code/SimRunner/SimRunner.csproj -c Release
dotnet run -c Release --project code/SimRunner -- \
  --data sim_data/prototype \
  --experiments experiments_q1_energy.csv \
  --out results_q1_energy.csv
```

- 输出 240 行；列名与原型样例一致；
- 同 seed 重跑一致；
- 能在北太天元 `run_analyze_q1_energy.m` 出 summary。

### 6.2 正式验收

- `results.csv` 行数 = 17,100（按最终 experiments 矩阵核对；Q3b 不额外跑）。
- 每格 100 seeds；同一 seed 集。
- 字段完整；Q4 tracked 字段有值；Q5 升级配对完整。
- 同 seed 重跑至少 1,000 行逐字节一致。
- AI 验收用例全部通过；Q4 `tracked_card_discarded=0`。
- `versions.md`、`data_dictionary.md`、`run_log.txt` 齐全。
- PR review 通过，main 上可复现。

## 7. 环境与运行

- Windows 10/11；.NET 9 SDK；Git。
- 从仓库根目录运行；`--data` 指向 `sim_data/prototype` 或 `sim_data/final`。
- 北太天元不是 A 的必需项；如果本地没有，B 做分析。
- 不需要游戏本体。

## 8. 已知坑

- `vendor/sts2-sim` 是 submodule；空目录先 `git submodule update --init --recursive`。
- `BurningBlood` 的 `AfterCombatVictory` 不会由裸 `CombatEngine` 自动触发；胜利后显式调用 `Hook.AfterCombatVictory`。
- 实际敌人 HP 会随机滚；固定 HP 要在 `AddMonster` 后设置。
- Nibbit 不设 `IsAlone=true` 会走前后排分支。
- `RejectingCardSelectionDecisionSource` 默认会抛异常；Survivor 必须设置选择源。
- `CardSelectionRequest` 有 `MinCount/MaxCount/Bundles`；不要假设永远只选 1。
- Q4 研究牌不能被 Survivor 弃掉；否则数据污染。
- Q1 控制组（Bash→TwinStrike）不是等强度；不要把它当平衡结论。
- Q5 只升级一张；不要升级其他牌。
- Q3b 不额外跑；从 Q3a Ironclad 切片。
- 只有洗牌是环境随机；AI/敌人/HP 不能引入额外随机。
- CSV 不要 `#` 注释；北太天元 `readtable` 会读错。
- 不要修改 `vendor/sts2-sim`；需要改时先和组长讨论。

## 9. 样例与 starter

- `code/SimRunner/Program.cs`：当前原型；可作为改造起点。
- `sim_data/prototype/experiments_q1_energy.csv`：Q1 能量 smoke。
- `sim_data/prototype/results_q1_energy.csv`、`summary_q1_energy.csv`：样例输出。
- `docs/实验技术决策.md` 第 5–8 节：牌组、AI、字段。
- `docs/全实验方案.md` 第 5 节：正式实验矩阵。

## 10. AI 使用建议

**可以让 AI 做：**

- 生成 C# 子类/样板代码（卡牌、敌人、relic hook）；
- 解释编译/运行错误；
- 生成验收测试用例；
- 重构重复代码；
- 写 README/数据字典草稿。

**必须人工核对：**

- 所有数值/卡牌/敌人行为是否与 `sts2-sim` 源码一致；
- CSV 字段是否与契约一致；
- 同 seed 重跑是否一致；
- AI 验收用例是否真的通过；
- Q4 研究牌是否被弃；
- 是否引入了隐藏随机/时间依赖。

**不能让 AI：**

- 编造 results/数字；
- 改 CSV schema 不通知；
- 修改 `vendor/sts2-sim`；
- 跳过 build/测试直接说完成；
- 把 AI 生成的代码直接提交而不运行。

**Prompt 模板：**

```text
上下文：这是 sts2-sim 的 SimRunner，目标/输入/输出如下…
请只修改 <文件/函数>，保持 results.csv 字段不变。
验收命令：dotnet build …；dotnet run …；期望 <行数/字段/测试>。
先解释你准备改什么，再给 patch；不要编造运行结果。
```

## 11. Git、协作与交付

- 分支：`feat/sim-<topic>`；PR 到 `main`；至少一人 review。
- 提交前：build + smoke + 相关验收；不要提交 `bin/obj`。
- 每次改动结果字段/行为：更新 `docs/实验技术决策.md`，通知 B/C。
- Definition of Done：
  1. 代码合并；
  2. build 通过；
  3. smoke + 正式验收通过；
  4. `results.csv`/`versions.md`/`data_dictionary.md` 更新；
  5. PR 描述写清怎么验证、影响谁。
- 进度：在 PR/群里说明“做了什么、卡在哪、下一步”。

## 12. 非目标

- 不搭完整遗物/药水/地图/连续战斗系统。
- 不写最优玩家 solver；策略固定、可解释。
- 不做北太天元统计/图表/dashboard。
- 不新增研究问题或改实验矩阵；需要时先找组长。
- 不修改 `vendor/sts2-sim` 上游代码。
- 不引入随机策略（Random 已删除）。

## 13. 当前原型差距表

| 需求 | 当前原型 | 需要改成 |
|---|---|---|
| 角色 | 自定义 `SimCharacter` 50 HP | 实际 Ironclad/Silent + 初始遗物 |
| 牌组 | d15/d20/d25 + q1_bash/q1_twin | Q1/Q2/Q4/Q5 正式牌组 |
| 敌人 | 脚本 dummy/burst/tank | 实际 Nibbit/Shrinker/Seapunk，固定 HP |
| AI | Random/Greedy/Heuristic | Aggressive/Defensive/Balanced，8/3 预算 |
| Survivor | 无选择源 | Gate + keep score + `PolicyCardSelectionSource` |
| 追踪牌 | 仅 Bash | 通用 tracked_card（Q4 四张） |
| 输出字段 | 基础字段 | 全字段（survivor/tracked/net 等） |
| seeds | 20 smoke | 100 核心格 |
| 实验矩阵 | Q1 能量 smoke | 17,100 场正式矩阵 |

## 14. 参考

- `docs/实验技术决策.md`
- `docs/全实验方案.md`
- `README.md`
- `vendor/sts2-sim/README.md`（MIT；非官方模拟器）
