# 需求文档 C：可视化

**岗位：** 可视化与展示  
**状态：** v1.0
**上游：** B 的 `summary.csv` / `q*.csv`；A 的 `results.csv`（直方图）；`experiments.csv`  
**下游：** 报告图、dashboard；组长视频/排版

## 写在前面

- 整个part的DDL是下周一（12.21）晚上24:00。忽视下文DDL1和DDL2的表述。原型数据部分可以跳过。
- 你的范围：**预计算 dashboard + 报告图 + dashboard 说明**；视频、报告排版/统稿由组长负责，不做 PPT。
- 只做展示：**不做统计推断**；mean/q95/CI/配对差值等以 B 的 CSV 为准。直方图由你从 `results.csv` 分箱，B 只对账 `n`。
- 上游未交付时**不要等**：先用 `sim_data/prototype` 的 Q1 数据把 dashboard 骨架、数据适配器、图表组件跑通。
- 有问题随时在群里提出；完成后按第 11 节交付并在群里报告，组长验收通过后本岗位完成。

## 0. 一句话

把 B 的统计结果和 A 的原始结果做成**离线、可交互的预计算 dashboard** 和**报告图**；不实时跑模拟、不做统计推断、不做视频/排版。

## 1. 背景与上下游

- 项目：用《杀戮尖塔 2》高保真单战斗模拟 + 蒙特卡洛，研究抽牌系统设计参数对胜率/战损/尾部风险的影响。
- A 产 `results.csv`；B 产 `summary.csv` / `q*.csv`；你负责把它们变成可看的图/页面；组长做视频和报告排版。
- 你的核心价值：让 171 个实验格、5 个问题、多种筛选条件能在一页里被直观比较；数字必须和 B 的 summary 一致。
- 原型阶段：`sim_data/prototype/` 里有 Q1 能量 smoke 的 `results/summary`，可先做。

## 2. 你会拿到什么（输入）

### 2.1 数据文件

- `summary.csv`（B 交付）：每实验格一行（171 格），字段见 B 文档 3.1；
  - 关键列：`experiment_id, question_id, character_id, deck_id, enemy_id, policy, energy, draw, upgrade_variant, tracked_card, n, win_rate, hp_mean, hp_median, hp_q95, hp_win_mean, turns_mean, first_draw_rate, first_play_mean, *ci*`。
- `q1_curves.csv` / `q2_paired.csv` / `q3_balance.csv` / `q3_enemy.csv` / `q4_variance.csv` / `q5_upgrade.csv`；
- `experiments.csv`：元数据；筛选项/标签用；
- `results.csv`（或分片）：原始结果，17,100 行；**你只在构建脚本里用它做直方图/ECDF 分箱**；
- `versions.md`：数据版本/seed/commit；dashboard 上显示数据来源用。
- 原型样例：`sim_data/prototype/results_q1_energy.csv`、`summary_q1_energy.csv`、`experiments_q1_energy.csv`。

### 2.2 文档（必须读）

- `docs/实验技术决策.md`：指标定义、AI、字段、种子、已知坑。
- `docs/全实验方案.md`：Q1–Q5 的问题、矩阵、预期分析。
- `docs/需求文档_B_数值分析.md`：`summary.csv`/`q*.csv` 的列定义（你的数据契约）。
- 本文件：你的功能清单与验收。

## 3. 你要产出什么（输出）

```text
code/dashboard/
  dashboard.html          单页多 tab，离线打开
  dashboard_data.js       由 build_dashboard.py 生成；预计算数据
  build_dashboard.py      读 CSV → 生成 dashboard_data.js
  README.md              如何重建、数据来源、指标定义、限制
figures/
  q1_*.svg / q1_*.png     报告图（每问题至少 1 张）
  q2_*.svg / ...
  q3_*.svg / ...
  q4_*.svg / ...
  q5_*.svg / ...
report/figures/           如组长需要，可放副本；以实际约定为准
```

- `dashboard_data.js` 里包含：
  - `meta`：生成时间、`versions.md` 摘要、seed 数、数据来源；
  - `experiments` / `summary`（171 格）；
  - `hist`（每格直方图/ECDF 分箱）；
  - `analysis`（q1–q5 的分析表）。
- 不生成 `results.csv`/`summary.csv`；不改 A/B 的文件。
- 不做视频/PPT/报告排版。

## 4. 功能清单

### 4.1 DDL1：骨架（用原型数据）

- [ ] 建 `code/dashboard/` 目录与 `dashboard.html` 单页框架：Overview / Q1 / Q2 / Q3 / Q4 / Q5 / 数据表 的 tab。
- [ ] 写 `build_dashboard.py`：从 `sim_data/prototype/summary_q1_energy.csv` + `experiments_q1_energy.csv` + `results_q1_energy.csv` 生成 `dashboard_data.js`。
- [ ] Q1 页面：牌组/policy/energy/draw 筛选；指标切换（胜率/战损均值/q95）；至少一个图（曲线或热图）+ 数据表。
- [ ] 直方图组件：从原型 `results_q1_energy.csv` 分箱；确认每格 counts 之和 = summary 的 `n`。
- [ ] 离线加载：`dashboard_data.js` 用 `<script src>` 引入；不依赖 CDN/网络/fetch 文件；Chrome/Edge 双击可开。
- [ ] 指标定义/tooltip：战损、q95、CI、n、seed 数；页面标注“预计算，非实时”。
- [ ] 空状态/无数据提示；控制台无报错。
- [ ] `README.md`：如何重建、如何打开、数据来源。

### 4.2 DDL2：正式版

- [ ] 接 B 的 `summary.csv`（171 格）与 `q*.csv`；数据适配器兼容列名；数值与 summary 一致。
- [ ] 完成以下页面（见 4.3 表）。
- [ ] 直方图/ECDF：
  - 从 `results.csv` 分箱；每格 count 和 = n；
  - 支持绝对战损；Q3a 角色对比额外支持战损占最大 HP 比例（或切换）；
  - 原型 20 seeds 与正式 100 seeds 都要标注 n。
- [ ] 表格视图：筛选/排序；显示 `n`、CI、Q4 的 `first_*`、Q5 的 upgrade 变体。
- [ ] 统一风格：配色、字体、图例、单位、标题；色盲友好；中文显示正常。
- [ ] 数据来源/版本/seed 数/日期显示在页脚或 Overview。
- [ ] 报告图：Q1–Q5 每问题至少 1 张 SVG/PNG（见 4.4）；图注/数据来源；与 B 的 CSV 一致。
- [ ] `build_dashboard.py` 可重复生成 `dashboard_data.js`；`README.md` 更新。
- [ ] 浏览器验收（Chrome/Edge，离线）。

### 4.3 Dashboard 页面

| 页面 | 数据 | 交互 | 图/内容 |
|---|---|---|---|
| 概览 | meta + experiments | 无/少量 | 项目一句话、问题列表、171 格/100 seeds、指标定义、数据来源 |
| Q1 参数弹性 | q1_curves / summary | deck / policy / metric | 能量×抽牌热图或曲线；Bash vs TwinStrike；CI |
| Q2 Silent ± 一对 | q2_paired | policy / 对比方向 | 配对差值柱/森林图（带 CI） |
| Q3 角色与敌人 | q3_balance / q3_enemy | 敌人 / policy / 角色 | 角色分布对比（mean/q95/胜率）；敌人 mean vs q95 散点；Q3b 不单独建页 |
| Q4 牌序方差 | q4_variance | 研究牌 / 敌人 / policy | 首抽/首打回合条件均值/胜率；方差分解条形图 |
| Q5 升级选择 | q5_upgrade | deck / 敌人 / policy / 指标 | 热图：Defend vs Shrug 的 Δ 战损/Δ 胜率/Δ q95 |
| 数据表 | summary | 筛选/排序 | 可排序表；n、CI、指标、tracked/upgrade 字段 |
| 直方图/分布 | results（构建时） | 选实验格/指标 | 战损直方图/ECDF；Q3a 可切换百分比 |

- Q3b 是 Q3a 的 Ironclad 切片，放在 Q3 页面切换，不单独页面。
- Q4 只有 tracked card 有 `first_*`；其他页面不要显示空字段。
- Q5 只有 `upgrade_defend`/`upgrade_shrug` 两个变体；两两配对，展示 Δ。
- 没有数据的组合显示空状态，不要留空白图。

### 4.4 报告图（C 负责）

- Q1：能量×抽牌热图/等值线；Bash vs TwinStrike 对比；可含 CI。
- Q2：paired 差值森林图/柱状图（含 CI）。
- Q3：Ironclad vs Silent 分布/均值-q95；敌人难度散点。
- Q4：首次打出回合条件曲线；方差分解条形图；四牌对比。
- Q5：升级决策热图（牌组×敌人或×策略）。
- 要求：SVG/PNG 清晰（300 dpi 或矢量）；坐标轴/单位/图例/图注完整；颜色一致；可直接插入报告/视频。
- 数字来源是 B 的 CSV；不要手工抄数字；图的数据可回溯。

## 5. 数据契约与直方图

### 5.1 `summary.csv` / `q*.csv`

- 以 B 文档为准；C 不新增统计列；显示时只做筛选、排序、格式化。
- `summary.csv` 171 行；每格 `n=100`（原型 20）；`n` 显示在 tooltip/表格。
- CI 是 95% CI；分位/均值的 CI 可能宽；不要隐藏样本量。

### 5.2 直方图由 C 从 `results.csv` 分箱

- 输入：`results.csv` 的 `combat_hp_loss`（绝对）和 `hp_loss_pct`（可选）；
- 每 `experiment_id` 一组；bins 固定（建议绝对：5 HP 一档；百分比：5% 一档）；输出到 `dashboard_data.js` 的 `hist`；
- 校验：每格 counts 之和 = `summary.csv` 的 `n`；若不相等，先在 `data_qa`/群里报告；
- B 的 `summary.csv` 仍是权威统计（mean/q95/CI）；C 的直方图只用于展示分布形状，不参与推断。
- 原型阶段用 `results_q1_energy.csv` 先做；正式版换 `results.csv`。

### 5.3 `dashboard_data.js`（C 定义）

- 结构由 C 定，但至少包含：`meta`、`experiments`、`summary`、`hist`、`analysis`；
- 构建脚本可重复生成；数据版本写入 `meta`；
- 不要把 17k 行 raw 结果整份塞进页面；构建时预聚合/分箱；
- 不依赖网络。

## 6. 验收标准

### 6.1 DDL1 骨架

1. 原型 dashboard 可离线打开（Chrome/Edge），无控制台错误；
2. Q1 页面筛选/指标切换/图表/表格可用；
3. 直方图 counts 之和 = 原型 summary 的 `n`；
4. `README.md` 说明如何重建和打开。

### 6.2 DDL2 正式版

1. 171 格全部可查；Q1–Q5 页面/数据表完整；筛选无死路；
2. 页面数字与 `summary.csv`/`q*.csv` 一致（抽查 + 脚本核对）；
3. 直方图每格 count 和 = n；Q3a 支持绝对/百分比（或说明只做绝对）；
4. CI、n、seed 数、数据来源/版本可见；页面标注“预计算，非实时”；
5. Q4 无 tracked 的格子不显示空曲线；Q5 两升级变体完整；
6. 报告图 Q1–Q5 至少各 1 张，图注/来源齐全；
7. `build_dashboard.py` 可复现生成数据；`README.md` 完整；
8. PR review 通过，main 上可离线打开。

## 7. 环境

- 任意笔记本 + 浏览器（Chrome/Edge）；离线可用；
- Python 3（构建脚本）；不需要 .NET、北太天元、游戏本体；
- 不依赖在线图表库/CDN/网络字体；使用系统字体/本地资源；
- 若需要本地 HTTP 服务，`README` 说明；但推荐 `dashboard_data.js` + `<script>`，双击 `dashboard.html` 即可。

## 8. 已知坑

- `file://` 下 `fetch('*.json')` 可能被浏览器拦截；用 `dashboard_data.js`（`window.DASHBOARD_DATA`）或本地 HTTP 服务。
- 直方图 counts 要和 summary 的 `n` 对账；原型 20 seeds 与正式 100 seeds 不要混。
- Q3b 没有独立行；不要显示成空页。
- Q4 只有 tracked card 有 `first_*`；其他格子不要画空曲线。
- Q5 只有两个 upgrade 变体；缺失要处理。
- 不要改 A/B 的 CSV；发现数字不一致，记录并通知 B。
- 不要用 CDN/在线字体/外部图片；离线演示会挂。
- 6 页报告图不要过大；矢量优先；颜色/图例统一。
- 不要自己算 p 值/CI 替代 B；显示 B 的结果。
- 文件名/路径含中文时注意浏览器编码；建议数据字段 ASCII。

## 9. AI 使用建议

**可以让 AI 做：**

- HTML/CSS/JS 骨架、筛选器、图表组件（SVG/Canvas 或本地库）；
- `build_dashboard.py` 的 CSV→JS 转换；
- SVG/PNG 图模板、布局、配色；
- README/图注草稿；
- 浏览器报错排查。

**必须人工核对：**

- 页面数字与 `summary.csv`/`q*.csv` 一致；
- 直方图 counts 之和 = n；
- 所有筛选组合不出现空白/错误；
- 离线打开、无网络请求；
- 图注/指标定义与 B 的口径一致；
- 没有把相关性/预计算说成实时/因果。

**不能让 AI：**

- 编造数据/图；
- 改 A/B 的 CSV；
- 自己算一套统计结果替代 B；
- 引入 CDN/在线依赖；
- 把未完成页面说成完成。

**Prompt 模板：**

```text
上下文：这是 dashboard 的数据 schema / summary 列 / 页面需求…
请只修改 <文件/组件>，保持数据来自 dashboard_data.js，不引入网络依赖。
验收：离线打开、筛选 X/Y、数字与 summary 一致、无 console error。
先说明改动，再给 patch；不要编造运行结果。
```

## 10. 上游未交付时的 C 预工作

先做这些，不用等 B：

- [ ] 用 `sim_data/prototype` 的 Q1 数据搭 dashboard 骨架；
- [ ] 写 `build_dashboard.py` 和 `dashboard_data.js` 结构（用原型 CSV）；
- [ ] 做可复用组件：折线/柱状带 CI、热图、直方图/ECDF、森林图、可排序表；
- [ ] 搭 Q1–Q5 页面空状态/占位和筛选器；
- [ ] 设计配色/字体/tooltip/指标定义；
- [ ] 直方图组件用原型 `results_q1_energy.csv` 试跑，核对 counts = n；
- [ ] 报告图模板（Q1–Q5）用原型数据/占位；
- [ ] `README.md` 和离线打开验证。

B 交付 `summary.csv`/`q*.csv` 后，只需换数据源、核对数字、补 Q2–Q5 图和报告图。

## 11. 交付与协作

- 分支 `feat/viz-<topic>`；PR 到 `main`；至少一人 review。
- 交付：`code/dashboard/`（`dashboard.html`、`dashboard_data.js`、`build_dashboard.py`、`README.md`）、`figures/`、报告图；DDL1/DDL2 分别报告。
- 字段/数据契约变更：先通知 B/组长；以 B 的 summary 为准。
- PR 描述：改了什么、怎么离线验证、影响哪些图/页面。
- Definition of Done：DDL1/DDL2 对应验收通过 + PR 合并 + 群报告。

## 12. 非目标

- 不做视频、PPT、报告排版/统稿（组长负责）。
- 不做统计推断/重新算 CI/配对检验（B 负责）。
- 不重新跑模拟、不改 A/B 的 CSV、不改实验矩阵。
- 不做实时模拟；页面只用预计算数据。
- 不引入在线 CDN/网络依赖。
- 不因可视化改变 B 的统计口径。

## 13. 参考

- `docs/实验技术决策.md`
- `docs/全实验方案.md`
- `docs/需求文档_B_数值分析.md`
- `sim_data/prototype/`（Q1 能量 smoke）
- `README.md`
