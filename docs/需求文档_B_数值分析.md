# 需求文档 B：数值分析

**岗位：** 数值分析工程师  
**状态：** v1.0
**上游：** 岗位 A 的 `results.csv`（可含分片）+ `experiments.csv`  
**下游：** 岗位 C 的 dashboard / 报告图；报告“模型/算法/结果”章节

## 写在前面

- 请按第 4 节的顺序完成；**先完成 DDL1，再做 DDL2**。
- **DDL1（核心，必须）**：本周五**12/18 24:00**。完成数据质检、`summary.csv`、Q1–Q5 核心分析，提交并在群里报告。
- **DDL2（可选进阶）**：本周六 **12/19 24:00**。时间允许（即DDL1按时完成）再做响应面/优化、稳健性、多重比较等；**DDL1 完成后才做**，没做完不影响 DDL1 验收。
- 所有正式分析以**北太天元**为主；只处理 CSV，不重新跑模拟、不改 `results.csv`、不改实验设计。
- 有任何问题随时在群里提出；完成后按第 11 节交付并在群里报告，组长验收通过后本岗位完成。

## 0. 一句话

读 A 的 `results.csv`，做数据质检、分组统计、置信区间、配对比较和逐问题分析，输出 `summary.csv` 与各问题的分析表/图；时间允许再做 Q1 响应面与设计参数优化。

## 1. 背景与上下游

- 项目：用《杀戮尖塔 2》高保真单战斗模拟 + 蒙特卡洛，研究抽牌系统设计参数对胜率/战损/尾部风险的影响。
- 你负责“把模拟结果变成统计结论”：A 只产原始结果；C 依赖你的 `summary.csv` 做 dashboard；报告依赖你的分析表和图。
- 你不做：重新跑模拟、改 AI/牌组/敌人、写前端页面、改实验矩阵。
- 主工具：北太天元 2025 社区版；CSV 可读；绘图/少量缺失功能可用 Python 辅助，但要说明。

## 2. 你会拿到什么（输入）

### 2.1 结果文件

- `results.csv`（或分片 `results_Q1.csv` 等）：
  - 一行 = 一场单战斗；主矩阵 17,100 行；
  - 字段见第 6 节 / `docs/实验技术决策.md` 8.2。
- `experiments.csv`：每个实验格一行，含 `experiment_id, question_id, character_id, deck_id, enemy_id, policy, energy, draw, upgrade_variant, tracked_card, seeds`。
- `results/` 或 `sim_data/final/` 下的结果；`versions.md`、`run_log.txt`。
- 原型样例：`sim_data/prototype/results_q1_energy.csv`、`summary_q1_energy.csv`、`analyze_results.m`。

### 2.2 规格文档（必须读）

- `docs/实验技术决策.md`：指标定义、AI、字段、种子、已知坑。
- `docs/全实验方案.md`：Q1–Q5 的矩阵、分析计划、验收。
- 本文件：你的功能清单与 DDL。

### 2.3 实验规模（核对用）

| 问题 | 实验格数 | 跑数（100 seeds） |
|---|---:|---:|
| Q1 参数弹性 | 2 牌组 × 3 能量 × 3 抽牌 × 1 敌人 × 3 策略 = 54 | 5,400 |
| Q2 Silent ± 一对 | 3 牌组 × 3 策略 = 9 | 900 |
| Q3a 角色平衡 | 2 角色 × 3 敌人 × 3 策略 = 18 | 1,800 |
| Q3b 敌人平衡 | 复用 Q3a 的 Ironclad 切片 | 0 额外 |
| Q4 牌序方差 | 4 牌组 × 3 敌人 × 3 策略 = 36 | 3,600 |
| Q5 升级选择 | 3 牌组 × 2 升级 × 3 敌人 × 3 策略 = 54 | 5,400 |
| **合计** | **171 格** | **17,100** |

- 若按 question 分片，合并后应仍是 171 格 / 17,100 行。
- Q3b 不单独跑：筛选 Q3a `character_id=ironclad`。

## 3. 你要产出什么（输出）

### 3.1 `summary.csv`（核心交付，C 直接依赖）

每实验格一行，建议列：

```text
exp_num,experiment_id,question_id,character_id,deck_id,enemy_id,policy,
energy,draw,upgrade_variant,tracked_card,n,
win_rate,win_ci_lo,win_ci_hi,death_rate,timeout_rate,
hp_mean,hp_mean_ci_lo,hp_mean_ci_hi,hp_median,
hp_q95,hp_q95_ci_lo,hp_q95_ci_hi,hp_win_mean,
turns_mean,energy_wasted_mean,first_draw_rate,first_play_mean
```

- `n` 应为 100（每格）。
- CI：Bootstrap 1000 次（固定 RNG seed），或 CLT；分位数用 Bootstrap。
- `hp_win_mean`：胜局条件战损；`hp_mean` 含死亡截断。
- `first_draw_rate` / `first_play_mean`：仅 Q4 tracked card；其他留空。
- 列名冻结后不要随意改；如需加列，先通知 C/组长。

### 3.2 逐问题分析表

| 文件 | 内容 |
|---|---|
| `q1_curves.csv` | 能量/抽牌/牌组/策略的均值、q95、胜率、CI；等值线数据 |
| `q2_paired.csv` | plus−base、minus−base 的配对差值、CI、效应量 |
| `q3_balance.csv` | Ironclad vs Silent 的 win/mean/q95、combat/net/% 战损、dominance/Pareto |
| `q3_enemy.csv` | 三个敌人的难度排序、mean vs q95、死亡率 |
| `q4_variance.csv` | 首次抽到/打出回合的条件均值/胜率、R²/ANOVA、方差分解、四牌对比 |
| `q5_upgrade.csv` | 同 seed 下 `upgrade_defend - upgrade_shrug` 的 Δ 战损/Δ 胜率/Δ q95、决策图数据 |

### 3.3 其他交付

- `data_qa.md`：行数、重复、缺失、seed 完整性、异常、Q4 discard、timeout。
- `analysis_notes.md`：口径、公式、CI 方法、Bootstrap seed、局限。
- 报告“模型/算法/结果”章节初稿（可由你主笔，组长统稿）。
- 诊断图/图表数据；最终报告图由 C 统一制作（报告排版由组长负责）。
- DDL2 另见第 8 节。

## 4. 功能清单

### 4.1 DDL1：核心（必须）

- [ ] **数据质检**：合并分片；核对 171 格 / 17,100 行；每格 100 seeds；`(experiment_id, seed)` 唯一；字段无缺失；`timeout` 异常单列；Q4 `tracked_card_discarded=0`；Q5 两个升级变体完整。
- [ ] **summary.csv**：每格 n、胜率、死亡率、超时率、战损均值/中位数/q95、胜局战损、CI、回合、能量浪费、Q4 首抽/首打。
- [ ] **Q1**：按牌组/策略/能量/抽牌算均值、q95、胜率、CI；边际效应（+1 能量 / +1 抽牌）；Bash vs TwinStrike 曲线对比；策略敏感性。
- [ ] **Q2**：同 seed 配对差值（plus−base、minus−base）；均值/CI；按策略分层；报告关键牌上手/战损/胜率。
- [ ] **Q3a**：Ironclad vs Silent 在每个敌人/策略下的 win、combat/net/% 战损、q95；dominance/Pareto；CI。
- [ ] **Q3b**：从 Q3a 的 Ironclad 切片；敌人难度排序；mean vs q95；不只看均值。
- [ ] **Q4**：首次抽到/打出回合的条件均值/胜率；回归/ANOVA R²；方差分解；四张牌对比；检查 `tracked_card_discarded`。
- [ ] **Q5**：同 seed 配对 `upgrade_defend - upgrade_shrug`；按牌组/敌人/策略分层；决策图数据。
- [ ] **验收自测**：用 `sim_data/prototype/results_q1_energy.csv` 跑出 `summary_q1_energy.csv`，与现有样例核对（值可因版本略异，但列/行/口径一致）。
- [ ] `data_qa.md`、`analysis_notes.md`、报告章节初稿。

### 4.2 DDL2：可选进阶（时间允许）

- [ ] Q1 响应面：拟合 `hp_mean ~ energy + draw + energy*draw`（可加二次项/牌组/策略项）；报告系数、CI、R²/调整 R²、留一检验；输出等值线数据。
- [ ] Q1 优化：在响应面上做约束优化（如最小化平均战损，约束 q95/胜率）；用 `fmincon`/`simulannealbnd` 或枚举离散网格；输出最优参数、预测值、验证结果。
- [ ] Q5 可选：升级差值对牌组构成/敌人/策略的响应面或决策图扩展。
- [ ] 稳健性：策略敏感性、seed/Bootstrap 稳定性；可选 Balanced 预算 6/2、10/4 子集。
- [ ] 多重比较：对探索性显著表用 BH-FDR（q=0.05）；主结论仍用效应量+CI。
- [ ] 可选：Sobol/ANOVA 参数重要性；BCa 分位 CI。
- [ ] 详细验收见第 8 节；未完成不影响 DDL1。

### 4.3 上游未交付时的 B 预工作

A 的 full results / 正式 summary 没到之前，先把“分析管线”搭好，不要等：

- [ ] 建 `code/analysis/` 目录与 README（输入/输出/运行命令）。
- [ ] **数据质检/合并脚本**：合并 `results` 分片；检查 171 格 / 17,100 行、每格 100 seeds、`(experiment_id, seed)` 唯一、字段缺失；Q4 `tracked_card_discarded`、Q5 两升级配对、`timeout` 异常。
- [ ] **summary 生成器**：用 `sim_data/prototype/results_q1_energy.csv` 跑出与 `summary_q1_energy.csv` 同口径的 `summary.csv`，核对列名/行数/CI；参考现有 `analyze_results.m`。
- [ ] **统计工具函数**：Bootstrap mean/quantile CI（固定 `rng(seed)`）、配对差值、效应量、BH-FDR（可选）；用原型数据测试。
- [ ] **Q1–Q5 分析脚本骨架**：输入 `summary.csv`/`q*.csv`，先用原型或合成数据跑通，不写最终结论。
- [ ] **Q4 方差分解/回归/ANOVA** 脚本：用原型/合成数据验证公式与输出列。
- [ ] **DDL2 原型**：用原型 Q1 的 12 格数据试写响应面/优化脚本，验证 `fitlm`/`fmincon`/`simulannealbnd` 能跑；不追求结论。
- [ ] `data_qa.md`、`analysis_notes.md` 骨架；报告“模型/算法”章节草稿。
- [ ] 写清“输入文件 → 输出文件 → 命令”，A 的 full results 一到即可换文件、核对、出正式结果。

注意：

- 预工作只验证管线/代码，不产正式数字；正式结论等 A 的 full results。
- 不修改 A 的 results/实验设计；不依赖 C 的 dashboard。
- 原型数据是 20 seeds/格，仅用于验证；正式为 100 seeds。

## 5. 统计口径

- **强度**不是单一标量：报告胜率 + 战损均值 + 95% 分位；死亡时战损截断，主报告另给“胜局条件战损”。
- **配对种子**：Q1 各能量/抽牌、Q2 各牌组、Q4 各牌、Q5 两升级，用同一批 `S00000–S00099`；先算 per-seed 差值再聚合。
- **CI**：均值用 CLT 或 Bootstrap；分位数/胜率用 Bootstrap（1000 次，固定 seed）；报告 95% CI。
- **死亡/超时**：`death` 单列；`timeout` 应接近 0，异常单列；均值注明死亡截断。
- **平衡（Q3）**：win / mean / q95 三指标；一方全面占优才叫失衡；否则报告取舍（Pareto）。
- **Q4 方差分解**：\(Var(Y)=Var(E[Y|T])+E[Var(Y|T)]\)，T = `first_play_turn`；回归 R²/ANOVA；样本少时报告 CI，不强行因果。
- **Q5**：配对差值 \(\Delta_s = Y_{\text{defend},s}-Y_{\text{shrug},s}\)；报告均值/CI；分层看牌组/敌人/策略。
- **多重比较**：主结论靠效应量+CI；大量探索性检验才用 BH-FDR；不把 p 值当绝对证明。
- **解释边界**：这是单战斗设计代理，不是整局胜率；AI/敌人/牌组为固定参考条件。

## 6. 数据契约

### 6.1 results.csv（A 提供；B 只读）

关键字段：

```text
experiment_id,question_id,seed,character_id,deck_id,enemy_id,policy,
energy,draw,upgrade_variant,tracked_card,win,combat_hp_loss,net_hp_loss,
hp_loss_pct,turns,death,timeout,first_draw_turn,first_play_turn,
energy_wasted,final_hp,max_hp,enemy_hp_remaining,
survivor_played,discard_card,forced_discard,tracked_card_discarded
```

- `win/death/timeout/survivor_played/forced_discard/tracked_card_discarded`：0/1。
- `first_draw_turn`/`first_play_turn`：仅 Q4 tracked card；其他空或 -1。
- `combat_hp_loss = max_hp - final_hp`；`net_hp_loss` Ironclad 胜利减 6。
- 不能修改 results；发现异常先写 `data_qa.md` 并通知 A/组长。

### 6.2 summary.csv

- 171 行（或分片合并后 171）；每格 `n=100`。
- 字段见 3.1；`question_id` 用来筛选；Q3b 不新增行。
- 列名与行数核对通过后再交给 C。

### 6.3 分析表

- 每个 `q*.csv` 必须带 `question_id`/`policy`/`deck_id`/`enemy_id`/`metric` 等可追溯字段；
- 所有数值保留足够小数（建议 6 位）；CI 列成对出现；
- 不写 `#` 注释行；ASCII 表头。

## 7. 环境与北太天元

- 北太天元 2025 社区版；读 CSV 用 `readtable`（带表头）。
- 可用：`quantile`、`prctile`、`bootstrp`、`fitlm`/`regress`、`grpstats`、`linprog`/`quadprog`/`fmincon`/`simulannealbnd`。
- 不可用/慎用：`system`、`webread`、`histogram`/`histcounts`、标准 `plot`（用 Python/matplotlib 或 btk 插件）；`csvread` 会把 2×3 读成 1×3，别用。
- 坑：带表头 CSV 用 `readtable`；纯数值用 `readmatrix`；不要动态切片 `P(:,1:k)`（用 `cumsum` + 固定索引）；CSV 不要 `#` 注释。
- 分析脚本放 `code/analysis/`；输出 CSV 放 `results/` 或 `sim_data/final/`；脚本注明输入输出、随机 seed。
- Bootstrap/随机模拟固定 `rng(seed)`；报告可复现。

## 8. DDL2 详细要求：Q1 响应面与优化（可选）

> 目标：把 Q1 的离散网格结果拟合成“设计参数 → 指标”的响应面，并在响应面上做设计参数优化。**只在 DDL1 完成后做**；不做不影响 DDL1 验收。

### 8.1 数据

- 输入：`results.csv` 的 Q1 切片（54 格 × 100 seeds）或 `summary.csv` 的 Q1 行。
- 变量：`energy`（2/3/4）、`draw`（4/5/6）、`deck_id`（q1_bash/q1_twin）、`policy`（3 种）。
- 结果：`hp_mean`（主）、`win_rate`、`hp_q95`（约束/辅助）。

### 8.2 响应面拟合

- 建议模型（按策略分层或加策略哑变量，避免过拟合）：

  \[
  \widehat{\text{hp\_mean}} =
  \beta_0 + \beta_1 e + \beta_2 d + \beta_3 e^2 + \beta_4 d^2 + \beta_5 ed
  + \beta_6 \text{twin} + \beta_7(\text{twin}\cdot e) + \text{policy terms} + \varepsilon
  \]

- 最少做：
  1. `hp_mean ~ energy + draw`（线性）；
  2. 加 `energy*draw` 与二次项（二次响应面）；
  3. 对 `q1_bash`/`q1_twin` 分别拟合或加交互项，检查 2 费 Bash 的非线性；
  4. 可选：对 `win_rate` 做线性概率或 logistic 响应面（如北太天元有 `glmfit`）。
- 报告：系数、标准误/CI、R²/调整 R²、残差、留一细胞（leave-one-cell-out）RMSE；说明 3×3 网格样本少，响应面是探索性的。
- 输出：`q1_response_surface.csv`（系数/诊断）、`q1_iso_curves.csv`（网格上的预测均值/q95/胜率，用于画等值线）。

### 8.3 设计参数优化

- 目标示例：
  - 最小化预测 `hp_mean`，约束预测 `hp_q95 <= Q` 或 `win_rate >= W`；
  - 或在 `hp_mean <= L` 下最大化 `win_rate`；
  - 变量：`energy`、`draw`、`deck`（可选 `policy` 分层报告；policy 是玩家模型，不是设计旋钮）。
- 方法：
  - 离散网格枚举（18 个 deck/energy/draw 组合 × policy）作为精确对照；
  - 响应面上用 `fmincon`/`simulannealbnd` 求连续松弛，再四舍五入到离散值；
  - 可选画出 mean–q95 的 Pareto 前沿。
- 验证：
  - 若最优点在已跑网格内：比较预测 vs 实际 summary；
  - 若不在：请 A 跑该点 100 seeds 验证（或标注“待验证”），报告预测误差；
  - 输出 `optimization_result.csv`：objective、constraints、best params、predicted metrics、actual validation、assumptions。
- 报告限制：网格小、离散参数、响应面近似、q95 噪声大；优化结果是设计建议，不是游戏因果结论。

### 8.4 Q5 可选扩展

- 对 Q5 的配对 Δ 战损/Δ 胜率按牌组构成（5/4、6/3、4/5）、敌人、策略做简单响应面或决策热图；
- 如果时间不够，保留 `q5_upgrade.csv` 的决策图即可。

### 8.5 稳健性/多重比较（可选）

- 策略敏感性：3 种策略下参数排序/结论是否一致；
- seed/Bootstrap 稳定性：重采样看 top/bottom 是否稳定；
- 可选：Balanced 预算 6/2、10/4 子集；
- 若输出大量显著性表：用 BH-FDR（q=0.05），并在 `analysis_notes.md` 说明是探索性；主结论仍用效应量+CI。
- 可选：Sobol/ANOVA 参数重要性；BCa 分位 CI。

### 8.6 DDL2 验收

- `q1_response_surface.csv`、`q1_iso_curves.csv`、`optimization_result.csv`（含验证/限制）；
- 脚本 `q1_response_surface.m`、`q1_optimize.m`（可复现）；
- `analysis_notes.md` 增加响应面/优化/局限一节；
- 报告“模型/算法/结果”中增加对应小节；
- 若未完成：在群里说明，DDL1 仍有效。

## 9. 验收标准（DDL1）

1. 数据质检通过：171 格、17,100 行、每格 100 seeds；无重复 `(experiment_id, seed)`；无未解释 timeout；Q4 `tracked_card_discarded=0`；Q5 两升级配对完整。
2. `summary.csv` 171 行、列名符合契约、n=100、CI 列完整；C 能直接读。
3. 六个分析表（Q1/Q2/Q3a/Q3b/Q4/Q5）齐全；Q3b 来自 Q3a Ironclad 切片。
4. 用原型 `results_q1_energy.csv` 跑出 summary，与样例口径/列一致。
5. `data_qa.md`、`analysis_notes.md`、报告章节初稿齐全。
6. PR 通过 review；main 上可复现（脚本、输入、seed 记录）。

## 10. 已知坑

- `readtable` 不能跳 `#` 注释；CSV 不要写注释行。
- `readmatrix` 读带表头 CSV 会多一行（表头变 NaN）；带表头用 `readtable`。
- 动态切片 `P(:,1:k)` 可能失败；用 `cumsum` + 固定索引。
- `histcounts`/`histogram`/标准绘图不可用；图用 Python/matplotlib 或 btk。
- `system`/`webread` 不可用，不要尝试调用外部进程。
- `bootstrp` 每次随机；固定 `rng(seed)`，报告 seed。
- 死亡截断：均值会低估“死亡”的严重性；同时给胜率/胜局战损/q95。
- Q4 `tracked_card_discarded=1` 的 run 要排除/单列，否则污染方差结论。
- Q3b 不要额外算一套模拟；直接切 Q3a。
- Q5 升级配对要同 seed；不要跨 seed 比较。
- 不要修改 `results.csv` 或 `experiments.csv`；异常只记录并通知 A。
- 不要把相关性/设计代理说成因果或整局胜率。

## 11. 交付与协作

- 分支 `feat/analysis-<topic>`；PR 到 `main`；至少一人 review。
- 交付文件：`summary.csv`、`q*.csv`、`data_qa.md`、`analysis_notes.md`、脚本、图；DDL2 文件另放。
- PR 描述：改了什么、怎么复现、影响 C/报告哪些部分。
- 字段变更：先改 `docs/实验技术决策.md` / `docs/决策记录.md`，通知 C/组长。
- 进度：群里报告 DDL1/DDL2 完成情况；卡住及时说。
- Definition of Done：DDL1 文件齐全 + 验收通过 + PR 合并 + 群报告；DDL2 可选，完成则同样交付。

## 12. 非目标

- 不重新跑模拟、不改 AI/牌组/敌人、不改实验矩阵。
- 不写 dashboard/前端（C 的职责）。
- 不做玩家策略优化；不做整局胜率预测。
- 不为了显著性做 p-hacking；不把探索性结果当最终结论。
- 不修改 `vendor/sts2-sim` 或 A 的 `results.csv`。

## 13. 参考

- `docs/实验技术决策.md`
- `docs/全实验方案.md`
- `docs/需求文档_A_模拟实验.md`
- `sim_data/prototype/results_q1_energy.csv` / `summary_q1_energy.csv` / `analyze_results.m`
