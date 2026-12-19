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

### Q5 方差与尾部补充（2026-12-19，`run_q5_variance.m`）

- 背景：升级一张 Defend 与升级一张 Shrug 都是每次牌组循环 +3 格挡，总数值提升相同；只看均值容易漏掉“稳定性（方差）/尾部风险”差异。
- 输出：`q5_variance.csv`（逐层方差、SD、方差比及配对 bootstrap CI、q95、P(loss>10)、均值差）+ `q5_variance_summary.csv`（按 policy/总体聚合）。
- 总体（27 层）：Defend 方差更低 17/27；方差比 bootstrap CI 不含 1 的有 12 层偏向 Defend、3 层偏向 Shrug、12 层不显著；几何平均方差比 0.861、中位数 0.794；q95 更低：Defend 14 / Shrug 7 / 相等 6；P(loss>10) 更低：Defend 14 / Shrug 8；均值差（D−S）平均 −0.827。
- 按策略：
  - `defensive`：方差更低 8/9，显著 Defend 6 / Shrug 0；几何平均方差比 0.630（≈方差降 37%）、中位数 0.654；均值差平均 −1.407（9/9 Defend 更低）；q95 更低 Defend 7 / Shrug 1 / 相等 1；P(loss>10) 更低 6/1。
  - `balanced`：方差更低 5/9，显著 Defend 4 / Shrug 1；几何平均比 0.926；均值差平均 −1.706（9/9 Defend 更低）；q95 更低 7/1/1；P(loss>10) 更低 5/1。
  - `aggressive`：方差更低 4/9，显著 Defend 2 / Shrug 2；几何平均比 1.097；均值差平均 +0.631（Shrug 更低 8/9）；q95 更低 Defend 0 / Shrug 5 / 相等 4；P(loss>10) 更低 3/6。
- 典型例子：`q5_def/seapunk/defensive` 方差比 0.28 [0.14,0.49]，SD 1.68 vs 3.20，q95 4 vs 10，均值差仅 −1.87；`q5_atk/shrinker_beetle/balanced` 均值差 −2.53（Defend 更低）但方差比 1.80 [1.31,2.55]，q95 10 vs 10（相等）。
- 解释：均值、方差、q95、风险阈值为不同统计量；同一 +3 格挡的升级在均值上差异有限（多数 1–2 HP，方向随策略），但方差/尾部在部分分层差异可达数倍。不能说“Defend 全面更好”；应同时报告均值 + 方差/SD + q95/风险。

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
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q5_variance.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_ddl2_q1.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_ddl2_q5.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_ddl2_fdr.m
```

## 6. DDL2 可选进阶（已做的部分）

### 6.1 Q1 响应面

- 采用 `deck_id × policy` 分层拟合二次响应面（每层 9 格）：
  `y = b0 + b1*e + b2*d + b3*e^2 + b4*d^2 + b5*e*d`；n=9, k=6, df=3；系数 CI 用 `t_{0.975,3}=3.182`。
- `hp_mean`：R² 0.960–0.999，adj R² 0.895–0.997，LOO RMSE 0.73–4.72；`hp_q95`：R² 0.966–0.995，LOO RMSE 2.78–8.86。
- 线性/交互模型明显更差（hp_mean R² 0.81–0.96，LOO 最高 12.9；q95 LOO 最高 18.0），因此采用二次面。
- 每层仅 9 点、6 参数，响应面是探索性近似；不要外推到 2–4 能量 / 4–6 抽牌范围之外。
- 输出：`q1_response_surface.csv`（系数/CI）、`q1_response_diagnostics.csv`（linear/interaction/quadratic 的 R²/adj/LOO）、`q1_iso_curves.csv`（486 个网格预测）。

### 6.2 Q1 优化

- energy/draw 是离散档位，直接枚举每层 9 个格点（离散约束优化；连续 `fmincon`/SA 不增加新的可行设计点）。
- 约束：预测 `hp_q95 <= 10/12/15`；每层做无约束 + 3 个约束 = 4 行，共 24 行；23 行可行，1 行不可行（q1_bash/aggressive q95≤10）。
- 预测最优 vs 实际网格：`hp_mean` 误差 −0.55 ~ +0.08，`hp_q95` 误差 −1.94 ~ +0.89；最优设计多为 energy=4、draw=4–6（各层不同）。
- 注意：q95 约束在大多数层不活跃（最优预测均值与无约束相同）；q95 响应面误差大于 hp_mean，涉及尾部约束时要谨慎。
- 输出：`q1_optimization.csv`（含 predicted/actual/error/feasible）。

### 6.3 Q5 响应面（可选）

- `delta_hp_mean ~ 1 + strike_count + enemy dummies + policy dummies + strike×policy`（27 个 deck×enemy×policy 层，8 参数）。
- `delta_hp_mean`：R² 0.769，adj R² 0.684，LOO RMSE 0.902；`delta_hp_q95`：R² 0.587，adj 0.434，LOO 2.345。仅作探索性，不替代 `q5_upgrade.csv` 的决策图。
- 输出：`q5_response_surface.csv`、`q5_response_diagnostics.csv`。

### 6.4 多重比较（BH-FDR，探索性）

- 对 Q5 27 个配对 t 检验（`delta_hp_mean`，df=99）做 Benjamini–Hochberg FDR（q=0.05）：**14/27 拒绝**；`q5_fdr.csv` 给出原始 p、BH q 值、reject 标记与排序。
- 主结论仍以效应量 + 95% CI 为准；FDR 仅用于探索性筛选。

### 6.5 未做/限制

- Balanced 预算 6/2、10/4 子集需要新模拟，DDL2 未跑；未改实验矩阵。
- Sobol/ANOVA 参数重要性、BCa 分位 CI、seed 重采样稳定性表未单独实现；已有 Bootstrap 1000 次 CI。
- 响应面每层 n=9，属于小样本探索；q95 面比均值面更不稳；优化结果是设计建议，需真实模拟复核。
