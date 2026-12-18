# 结果与分析草稿（DDL1 基础内容）

数据：`sim_data/final/results_2026-12-14_official.csv`（171 格 × 100 seeds = 17,100 场）。
本文件是 B 的 DDL1 结果章节初稿，供组长/B 统稿/展示使用；数字均来自 `results/` 下的 CSV。

## 0. 一句话

所有格子胜率饱和（17,100 场全胜、无死亡/超时），因此主分析指标是战损（combat_hp_loss / hp_loss_pct）、q95、回合数与 Q4 的首抽/首打回合；胜率只能说明“当前配置下没有失败”，不能作为平衡区分。

## 1. 数据与质检

- 171 格 / 17,100 行 / 100 seeds；无重复、无缺失；Q4 `tracked_card_discarded=0`；Q5 2,700 对完整。
- `win=1` 全 17,100 场；`death=0`；`timeout=0`；最低剩余 HP 13。
- 详见 `data_qa.md`。

## 2. Q1 参数弹性

Balanced 下 `combat_hp_loss` 均值：

| deck | energy=2 | energy=3 | energy=4 |
|---|---:|---:|---:|
| q1_bash | 34.02 | 8.49 | 4.53 |
| q1_twin | 17.08 | 7.44 | 4.43 |

- **能量 2→3 是悬崖**：Bash 从 34.02 降到 8.49，TwinStrike 从 17.08 降到 7.44；3→4 的边际收益明显变小（Bash 8.49→4.53，Twin 7.44→4.43）。
- **2 费 Bash vs 1 费 TwinStrike 控制组**：Balanced、energy=2 时，同 energy/draw 下 `Twin − Bash` 的配对差值约为 −13.2 / −16.0 / −21.6（draw=4/5/6），TwinStrike 显著更低战损；energy=3/4 时差值接近 0（大多在 ±2 内）。说明低能量下 2 费牌的决策/节奏代价很大，高能量下差距缩小。
- `q1_marginal.csv`：+1 能量、+1 抽牌的配对差值及 CI；`q1_deck_contrast.csv`：Bash vs Twin 的全部 energy×draw×policy 差值；`q1_curves.csv`：54 格曲线。

## 3. Q2 Silent ± 一对打防

同 seed 配对 `combat_hp_loss` 差值（负 = 比 base 战损更低）：

| policy | plus − base | minus − base |
|---|---:|---:|
| aggressive | +0.78 [−0.15, +1.64] | −1.91 [−2.86, −0.99] |
| defensive | +0.50 [−0.28, +1.22] | −0.46 [−1.12, +0.12] |
| balanced | +0.26 [−0.36, +0.86] | −1.24 [−1.85, −0.69] |

- 多一对打防（plus）略差但 CI 多含 0；少一对打防（minus）在 aggressive/balanced 下战损显著降低（−1.9 / −1.2）。
- 解释要谨慎：这不是“防御无用”，而是 Silent 初始牌组里多两张基础牌会稀释关键牌上手；`q2_paired.csv` 含多种指标。

## 4. Q3 角色与敌人平衡

### Q3a Ironclad vs Silent

- `Silent − Ironclad` 的 `combat_hp_loss` 配对差值大多为负；9 个 enemy×policy 层中 **`silent_dominates` 8 个、`tradeoff` 1 个**（seapunk + aggressive）。
- 例：nibbit/balanced 6.43 vs 2.28；shrinker_beetle/defensive 6.07 vs 1.33；seapunk/balanced 8.16 vs 4.27。
- `q3_balance.csv` 同时给了 `win`、`combat/net/hp_loss_pct`、`hp_q95`、`hp_loss_pct_q95`、`turns` 与 dominance。注意 `win` 全 1，dominance 实际由战损均值/q95 驱动；`net_hp_loss` 已计入 Ironclad BurningBlood 回 6。

### Q3b 敌人难度

- 用 Q3a 的 Ironclad 切片；`q3_enemy.csv` 给出每个 policy 下的 mean/q95 与排名（1=最难）。
- **Seapunk 的均值排名在 3 个 policy 下都是第 1（最难）**；q95 排名随 policy 变化（如 aggressive 下 shrinker_beetle 的 q95 最高）。因此“谁最难”取决于看均值还是尾部。
- 例：balanced 下 Seapunk mean 8.16 / q95 13；Nibbit 6.43 / 12；Shrinker 6.26 / 10。

## 5. Q4 牌序方差

`q4_card_summary.csv`（9 个 enemy×policy 层平均）：

| tracked_card | mean hp | mean R²(turn) | mean late−early | mean first play | mean never/100 |
|---|---:|---:|---:|---:|---:|
| setup_strike | 8.05 | 0.063 | +0.47 | 1.76 | 0.11 |
| dismantle | 6.97 | 0.128 | +1.06 | 1.95 | 0.78 |
| anticipate | 4.70 | 0.121 | +0.14 | 1.95 | 9.11 |
| flechettes | 4.16 | 0.193 | +0.10 | 2.29 | 9.56 |

- **Flechettes 的首次打出回合解释力最高（R²≈0.193）**；**Dismantle 的晚打惩罚最大（late−early≈+1.06 战损）**；SetupStrike 的 R² 最低（0.063）。
- Anticipate/Flechettes 在部分策略/敌人下约 9/100 场从未打出（`n_never`），说明“能不能用上”本身也是牌序/策略问题。
- `q4_variance.csv`：36 格的 n_played/n_never、R²、线性 R²、斜率、early/late 均值；`q4_conditional.csv`：按首次抽到/打出回合分组的条件统计；`tracked_card_discarded=0`。

## 6. Q5 升级选择

`delta = upgrade_defend − upgrade_shrug`（负 = 升级 Defend 战损更低）：

- 27 个 deck×enemy×policy 层中，`better_hp_mean`：**defend 19、shrug 8**。
- **策略分层明显**：defensive 9/9、balanced 9/9 都是 defend 更好；aggressive 下 8/9 是 shrug 更好（仅 1 层 defend）。
- Balanced 下按牌组平均 delta：q5_base −1.74、q5_atk −1.18、q5_def −2.20；aggressive 下转为正（+0.3 ~ +0.9），说明“升级哪张”依赖玩家风格，而不是普适答案。
- `q5_upgrade.csv` 含 ΔHP 均值/q95/turns、CI、`ci_excludes_0`、`better_hp_mean`；`delta_win` 全 0（胜率饱和）。

## 7. DDL2 可选进阶：响应面、优化与多重比较

- **Q1 响应面**：按 `deck × policy` 分层拟合二次响应面（每层 9 格、6 参数）。`hp_mean` 的 R² 0.960–0.999、LOO RMSE 0.73–4.72；`hp_q95` 的 R² 0.966–0.995、LOO 2.78–8.86；线性/交互模型更差。见 `q1_response_surface.csv` / `q1_response_diagnostics.csv` / `q1_iso_curves.csv`。
- **Q1 优化**：离散枚举 9 个格点（energy 2–4、draw 4–6），在 `hp_q95 <= 10/12/15` 约束下最小化预测 `hp_mean`；共 24 行，23 可行、1 不可行（q1_bash/aggressive q95≤10）。预测最优 vs 实际：`hp_mean` 误差 −0.55 ~ +0.08，`hp_q95` 误差 −1.94 ~ +0.89；最优设计多为 energy=4、draw=4–6。q95 约束在多数层不活跃。见 `q1_optimization.csv`。
- **Q5 响应面**（可选）：`delta_hp_mean` 对 strike_count/enemy/policy 及 strike×policy 的线性模型 R² 0.769、LOO 0.902；仅探索性，不替代 `q5_upgrade.csv`。
- **BH-FDR**：Q5 27 个配对 t 检验中 14/27 在 q=0.05 下显著（`q5_fdr.csv`）；主结论仍以效应量+CI 为准。
- 未做：预算 6/2、10/4 子集（需要新模拟）、Sobol/ANOVA、BCa、seed 稳定性表；已用 Bootstrap 1000 次 CI。

## 8. 局限

- 胜率饱和；只分析战损/q95/回合/牌序，不能报告胜率平衡结论。
- 单战斗、固定敌人 HP/序列、无遗物/药水/地图；三种固定 AI，不是真实玩家；结果是对设计参数的代理分析，不是因果或整局胜率。
- 100 seeds/格；Bootstrap CI 有抽样不确定性；Q4 方差分解排除了 176 行 never-played（保留 n_never 列）。
- 解释边界与完整方法见 `analysis_notes.md`。
