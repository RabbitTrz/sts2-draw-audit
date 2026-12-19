# 基础数值分析（DDL1）

本目录是 `docs/需求文档_B_数值分析.md` 的 DDL1 实现：数据质检、`summary.csv`、Q1–Q5 核心分析。

## 输入

- `sim_data/final/results_2026-12-14_official.csv`（17,100 行）
- `sim_data/final/experiments.csv`（171 格）
- 其他 `sim_data/final/` 元数据（需求文档参考）

## 数据准备（Python，仅做编码/质检）

```bash
cd code/analysis
python prepare_analysis_input.py
```

输出：
- `results/analysis_data_numeric.csv`：结果数值矩阵（18 列，无表头，列顺序见脚本 `DATA_COLS`）
- `results/analysis_meta_numeric.csv`：171 格数值元数据（10 列）
- `results/data_qa.md`

> 说明：正式统计分析与所有交付 CSV 由北太天元完成；Python 只负责把 CSV 编码成数值矩阵并做数据质检/独立核对。

## 北太天元分析（主流程）

从 `code/analysis/` 运行（CLI 路径按本机）：

```bash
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

辅助函数：`boot_mean_ci.m`、`boot_q95_ci.m`、`boot_diff_q95_ci.m`、`cellvec.m`。

## 输出（`results/`）

| 文件 | 内容 |
|---|---|
| `summary.csv` | 171 格核心汇总（n、胜率、战损、q95、CI 等） |
| `q1_curves.csv` | Q1 54 格曲线数据 |
| `q1_marginal.csv` | Q1 能量/抽牌边际效应（配对差值） |
| `q1_deck_contrast.csv` | Q1 TwinStrike−Bash 配对差值 |
| `q2_paired.csv` | Q2 plus/minus−base 配对差值 |
| `q3_balance.csv` | Q3a Ironclad vs Silent 平衡指标 |
| `q3_enemy.csv` | Q3b Ironclad 切片敌人难度 |
| `q4_variance.csv` | Q4 R²/方差分解/首打回合效应 |
| `q4_conditional.csv` | Q4 按首次抽到/打出回合条件统计 |
| `q4_card_summary.csv` | Q4 四张研究牌汇总对比 |
| `q5_upgrade.csv` | Q5 Defend−Shrug 配对差值/决策数据 |
| `q5_variance.csv` | Q5 逐层方差/标准差/方差比及 Bootstrap CI、q95、风险 P(loss>10)（2026-12-19 补充分析） |
| `q5_variance_summary.csv` | Q5 按 policy/总体聚合的方差与尾部统计（`run_q5_variance.m`） |
| `q1_response_surface.csv` | Q1 分层二次响应面系数/CI（DDL2） |
| `q1_response_diagnostics.csv` | Q1 响应面模型 R²/adj/LOO（DDL2） |
| `q1_iso_curves.csv` | Q1 响应面预测网格（DDL2） |
| `q1_optimization.csv` | Q1 离散约束优化 + 实际验证（DDL2） |
| `q5_response_surface.csv` | Q5 可选升级响应面（DDL2，探索性） |
| `q5_response_diagnostics.csv` | Q5 响应面诊断（DDL2） |
| `q5_fdr.csv` | Q5 27 个配对检验的 BH-FDR（DDL2） |
| `data_qa.md` | 数据质检报告 |
| `analysis_notes.md` | 口径、方法、限制 |
| `analysis_report_draft.md` | 结果章节初稿 |

## 注意

- 同种子重跑/重算应一致；Bootstrap 使用固定 `rng(20261214)` 和固定重采样索引 `IDX`。
- `summary.csv` 的 `first_draw_rate`/`first_play_mean` 仅 Q4 有值；非 Q4 留空。
- 胜率在官方矩阵中饱和（全胜），主分析看 `combat_hp_loss`/`hp_loss_pct`/`q95`/`turns`。
