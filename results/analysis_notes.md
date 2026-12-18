# 分析笔记（DDL1 基础内容）

## 1. 输入与工具

- 输入：`sim_data/final/results_2026-12-14_official.csv`、`sim_data/final/experiments.csv`。
- 数据质检与数值编码：`code/analysis/prepare_analysis_input.py`（Python；只做编码/QA）。
- 统计分析与所有可交付 CSV：北太天元 2025 社区版脚本 `run_summary.m`、`run_q1.m` – `run_q5.m`。
- 辅助函数：`boot_mean_ci.m`、`boot_q95_ci.m`、`boot_diff_q95_ci.m`、`cellvec.m`。
- 北太天元 `readtable` 读 17,100 行 × 28 列很慢（实测 2,000 行 >60s）；因此 Python 先编码成纯数值矩阵，北太天元用 `readmatrix`（17,100 行约 0.09s）读入再分析。这是工具限制，不影响“北太天元做统计”的分工。
- 没有重新跑模拟、没有修改 `results.csv`/`experiments.csv`。

## 2. 通用口径

- 每格 `n=100`；种子 `S00000`–`S00099`；所有对比使用配对种子。
- 战损主指标为 `combat_hp_loss`；`net_hp_loss` 只对 Ironclad 胜利减 6。
- 胜率饱和：17,100 场全胜、无死亡/超时；因此 `win` 无区分度，主分析看 `combat_hp_loss` / `hp_loss_pct` / `hp_q95` / `turns`。
- Bootstrap：每个格子对 100 个种子做 1000 次重采样，固定 `rng(20261214)` 和同一重采样索引矩阵 `IDX = randi(100, 1000, 100)`；CI 为 2.5%/97.5% 分位。
- `hp_q95` 点估计：`quantile(x, 0.95)`；q95 的 Bootstrap CI 用每行重采样排序后的第 95 个顺序统计量近似（`S(:,95)`）；两者数值接近但不完全同一插值口径。
- 均值 CI 用同一 `IDX` 的 percentile bootstrap；`win` 全为 1，CI 退化为 [1,1]。
- `summary.csv` 的 `first_draw_rate` = `mean(first_draw_turn>=0)`；`first_play_mean` = 已打出样本的 `first_play_turn` 均值（仅 Q4；非 Q4 留空）。
- `cohen_dz` = `mean(delta)/std(delta)`；`std=0` 时记 0。

## 3. 逐问题定义

### Q1

- 网格：`q1_bash`/`q1_twin` × energy 2/3/4 × draw 4/5/6 × 3 policies × 100 seeds（54 格）。
- `q1_curves.csv`：由 `summary.csv` 的 Q1 行抽取的曲线数据。
- `q1_marginal.csv`：配对差值 `to_level - from_level`；`axis=energy` 时 `fixed_level=draw`，`axis=draw` 时 `fixed_level=energy`；负的战损差值 = 更高等级战损更低。
- `q1_deck_contrast.csv`：同 energy/draw/policy 下 `TwinStrike - Bash` 的配对差值；负值表示 TwinStrike 战损更低。
- 覆盖指标：`combat_hp_loss`、`win`（win 全为 0 差值）。

### Q2

- 对比：`q2_plus - q2_base`、`q2_minus - q2_base`，同 policy、同 seed 配对。
- `q2_paired.csv` 指标：`combat_hp_loss`、`net_hp_loss`、`hp_loss_pct`、`turns`、`win`。
- 负的 war loss 差值 = 该牌组比 base 战损更低。

### Q3a / Q3b

- Q3a：同 enemy/policy/seed 下 `Silent - Ironclad` 配对差值。
- `q3_balance.csv` 指标：`win`、`combat_hp_loss`、`net_hp_loss`、`hp_loss_pct`、`hp_q95`、`hp_loss_pct_q95`、`turns`。
- `dominance`：以 `win`（高好）、`combat_hp_loss` 均值（低好）、`hp_q95`（低好）三项判定；一方三项都不差且至少一项严格更好 → `*_dominates`；否则 `tradeoff`；三项相等 → `tie`。
- Q3b：只用 Q3a 的 Ironclad 切片；`rank_mean`/`rank_q95` 在每个 policy 内按 3 个敌人排名（1=最难，即数值最高）。`q3_enemy.csv` 中 `rank` 是均值/q95 的难度排名。

### Q4

- `q4_variance.csv` 的方差分解只用 `first_play_turn>=0` 的已打出样本（`n_played`）；`first_play_turn=-1` 记为 `n_never`，不进入 R² 分解。
- `var_total/var_between/var_within` 为总体方差口径（除以 `n_played`）；`r2_turn = var_between/var_total`（T=first_play_turn 的类别解释力，等价 η²）。
- `r2_linear` 为 `first_play_turn` 与 `combat_hp_loss` 的 Pearson 相关平方；`slope_hp_per_turn` 为一元线性回归斜率。
- `early` 定义 `first_play_turn<=2`，`late` 定义 `first_play_turn>=3`；`late_minus_early = mean(hp|late)-mean(hp|early)`；某组为空时为 NaN（本数据未出现）。
- `q4_conditional.csv`：按 `turn_type=draw/play`、`turn` 分组（play 的 `turn=-1` 即 never played）统计 n/均值/中位/q95/胜率/回合。
- `q4_card_summary.csv`：按 tracked_card 对 9 个 enemy×policy 层的平均。
- 已检查 `tracked_card_discarded=0`（见 `data_qa.md`）。

### Q5

- 同 `(deck, enemy, policy, seed)` 对比 `upgrade_defend` 与 `upgrade_shrug`。
- `delta = defend - shrug`（`delta_hp_mean`、`delta_hp_q95`、`delta_win`、`delta_turns` 同号）；负的 HP 差值 = 升级 Defend 战损更低。
- `better_hp_mean`：`delta_hp_mean<0` → `defend`，`>0` → `shrug`，否则 `tie`。
- `ci_excludes_0`：delta HP 均值的 95% CI 是否不含 0。
- `delta_hp_y95` 的 CI 用配对 bootstrap（对 defend/shrug 各自重采样 q95 后取差）。
- `delta_win` 全为 0（胜率饱和）。

## 4. 限制

- 胜率饱和（全胜、无死亡/超时），`win` 只能作为“没有区分度”的说明；不能做胜率平衡结论。
- 单战斗、固定敌人 HP/序列、无遗物/药水/地图；AI 为三种固定策略（aggressive/defensive/balanced），结论是设计代理，不是整局胜率或因果结论。
- 100 seeds/格；q95 及其 CI 仍有抽样不确定性；Bootstrap 使用同一重采样索引矩阵，只做边际 CI，不用于跨格联合推断。
- `first_play_turn=-1` 的 176 行在 Q4 方差分解中被排除（报告 `n_never`）；条件表保留其分组。
- 所有数字以 `results/` 下 CSV 为准；`summary.csv` 是 C 的输入。

## 5. 复现

```bash
cd code/analysis
python prepare_analysis_input.py
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_summary.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q1.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q2.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q3.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q4.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q5.m
```
