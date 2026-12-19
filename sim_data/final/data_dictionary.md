# 数据字典（results.csv）

正式结果：`sim_data/final/results_2026-12-14_official.csv`
一行 = 一场单战斗。CSV 使用 ASCII 表头，无 `#` 注释行。

## 标识字段

| 字段 | 类型 | 说明 |
|---|---|---|
| `experiment_id` | string | 实验格 id，如 `E0001`；与 `experiments.csv` 一致 |
| `question_id` | string | `Q1` / `Q2` / `Q3a` / `Q4` / `Q5` |
| `seed` | string | 洗牌种子，`S00000`–`S00099` |
| `character_id` | string | `ironclad` / `silent` |
| `deck_id` | string | 牌组 id，见 `decks.csv` |
| `enemy_id` | string | 正式矩阵：`nibbit` / `shrinker_beetle` / `seapunk`；live demo 额外扩展：`byrdonis`（异鸟，90 HP）/ `coral`（珊瑚，Skulking Colony，80 HP） |
| `policy` | string | `aggressive` / `defensive` / `balanced` |
| `energy` | int | 每回合基础能量（3 为原版） |
| `draw` | int | 每回合基础抽牌（5 为原版） |
| `upgrade_variant` | string | `none`（非 Q5）/ `defend` / `shrug`（Q5） |
| `tracked_card` | string | `none`（非 Q4）/ `setup_strike` / `dismantle` / `anticipate` / `flechettes`（Q4） |

## 结果字段

| 字段 | 类型 | 单位 | 说明 |
|---|---|---|---|
| `win` | 0/1 | — | 1 = 战斗胜利 |
| `combat_hp_loss` | int | HP | `max_hp - final_hp`，战斗内战损 |
| `net_hp_loss` | int | HP | Ironclad 胜利时 `max(0, combat_hp_loss - 6)`（BurningBlood 回 6）；其他情况等于 `combat_hp_loss` |
| `hp_loss_pct` | decimal | 比例 | `combat_hp_loss / max_hp`，保留 6 位小数 |
| `turns` | int | 回合 | 实际进行的玩家回合数；超时记为 50 |
| `death` | 0/1 | — | 1 = 玩家死亡 |
| `timeout` | 0/1 | — | 1 = 达到 50 回合仍未结束 |
| `first_draw_turn` | int | 回合 | Q4 研究牌首次进入手牌的回合；未抽到或非 Q4 为 `-1` |
| `first_play_turn` | int | 回合 | Q4 研究牌首次打出的回合；未打出或非 Q4 为 `-1` |
| `energy_wasted` | int | 能量 | 各回合结束时剩余能量之和；非超时场次不含最后一回合之后的能量 |
| `final_hp` | int | HP | 战斗结束时的玩家当前 HP |
| `max_hp` | int | HP | 玩家最大 HP（Ironclad 80 / Silent 70） |
| `enemy_hp_remaining` | int | HP | 战斗结束时敌人剩余 HP |
| `survivor_played` | 0/1 | — | 1 = 本场打出过 Survivor |
| `discard_card` | string | — | Survivor 弃掉的卡 id；多次弃牌用 `;` 连接；无弃牌为空 |
| `forced_discard` | 0/1 | — | 1 = 本可跳过但仍被迫弃牌（仅有研究牌/关键牌可弃且会致命时） |
| `tracked_card_discarded` | 0/1 | — | 1 = Q4 研究牌被弃（数据污染，分析时排除或单列） |

## 空值与特殊约定

- `first_draw_turn` / `first_play_turn` 用 `-1` 表示“不适用或未发生”，不使用空字符串，便于北太天元 `readtable` 直接读数值列。
- `discard_card` 是唯一可能为空的列：空表示本场没有任何 Survivor 弃牌。
- 所有 0/1 字段只写 `0` 或 `1`。

## 派生口径与注意事项

- 主指标是 `combat_hp_loss`（战斗内战损）；`net_hp_loss` 只对 Ironclad 胜利减去 BurningBlood 的 6 点回复。
- 死亡场次的 `combat_hp_loss` 等于 `max_hp`，均值会被截断，报告中应同时给胜率与胜局条件战损。
- Q3b 不单独运行：直接从 `question_id = Q3a` 且 `character_id = ironclad` 的行切片即可。
- Q4 的 `tracked_card_discarded` 预期全为 0；若为 1，该场应从 Q4 方差分析中排除或单列。
- Q5 升级配对：同一 `(deck_id, enemy_id, policy, seed)` 下 `upgrade_variant = defend` 与 `shrug` 各一行，可直接做配对差值。
- **胜率在本矩阵中饱和**：17,100 场全部获胜，`death` / `timeout` 均为 0，最低剩余 HP 为 13。
  因此 `win` 在 Q1–Q5 上没有区分度，主分析应聚焦 `combat_hp_loss` / `net_hp_loss` / `q95` / `turns`
  与 Q4 的上牌回合分布；这是三个弱怪 + 80/70 HP 的设计结果，不是标记缺失。
  若需要胜率维度的对比，需由组长决定是否调整敌人或初始 HP（属于改实验矩阵）。

## 策略实现口径（解读结果必读）

三种策略均确定性、无随机、不读牌堆顺序或未来抽牌；每出一张牌后重算 `incoming`、`block`、`projectedLoss`。

记 `incoming` = 敌人当前意图的总伤害（已应用力量/虚弱/易伤修正），`projected = max(0, incoming - block)`，`lost = MaxHp - CurrentHp`。

| 策略 | 规则 |
|---|---|
| `aggressive` | 伤害优先；只在致命或无攻击牌时格挡；允许突破掉血预算 |
| `defensive` | `projected > 0` 时优先格挡；`projected == 0` 时输出 |
| `balanced` | 能击杀则全攻；否则当 `projected > 3` 或（`projected > 0` 且 `lost + projected > 8`）时优先格挡；其余情况按 setup → payoff → damage 输出，剩余能量再格挡 |

> **注意 `balanced` 的第二个条件必须带 `projected > 0`。** 若省略，`lost` 一旦超过 8 该条件就永久成立，AI 会在敌人不攻击的回合也继续格挡、整场永不还手，造成大批“无输出死亡”假象（实测会让 Q1 低能量格胜率从 0.73 掉到 0.12）。该 bug 已修复，并由 `--self-test` 第 11 组回归守住。

## 上游保真说明

- 敌人行为与数值取自 `sts2-sim` 源码（v0.114.0），Ascension 0：
  - Nibbit：HP 46，`IsAlone = true`，Butt 13 → Slice 7 + 6 格挡 → Hiss +2 力量。
  - ShrinkerBeetle：HP 41，Shrink（-1 力量）→ Chomp 8 → Stomp 14。
  - Seapunk：HP 48，SeaKick 13 → 2 伤害 × 4 段 → 8 格挡 + 1 力量。
- 三处与《实验技术决策.md》文字表述的差异，均按源码执行：
  1. Seapunk 二段招式是 **2×4**（源码 `MultiAttackIntent(2, 4)`），文档写作“2×4”但易被读成 4×2 段。
  2. Nibbit Hiss 在 A0 为 **+2 力量**（文档一致；Ascension 提升后为 +3）。
  3. ShrinkerBeetle 的 Shrink 是 **-1 力量**，不是易伤。
- 敌人 HP 在 `AddMonster` 后强制写为固定值，不消耗 HP 随机数。
- 卡牌效果、虚弱/易伤/力量修正全部调用上游 `Hook.ModifyDamage` / `Hook.ModifyBlock`，AI 估值与实际结算同源。

## 扩展目录（live demo 用，不影响正式 171 格矩阵）

- `cards.csv` 追加 7 张 Silent 卡：`dash`（冲刺）、`predator`（猎杀者）、`leg_sweep`（扫腿）、`sucker_punch`（先制打击）、`cloak_and_dagger`（斗篷与匕首）、`blade_dance`（刀刃之舞）、`shiv`（小刀 token）；`shiv` 仅作策略/覆写元数据，不在牌组编辑器里直接添加。
- `enemies.csv` 追加 2 个精英怪：`byrdonis`（异鸟，Byrdonis，90 HP；Swoop 17 → Peck 3×3 → 循环，回合结束 +1 力量）、`coral`（珊瑚，SkulkingColony，80 HP；Zoom 14 → Zoom 14 → Inertia 9 +2 力量 → Piercing Stabs 7×2，开局 20 层硬化壳）。
- 这些扩展仅用于 live demo 的参数模板/自定义场景；正式结果 CSV 与 `experiments.csv` 未变，重跑 E0015 仍与官方逐行一致。
