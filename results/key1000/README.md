# 1000-seed 关键实验与北太天元正式输出

**日期：** 2026-12-24  
**口径：** 关键实验 1000 seeds（`S00000`–`S00999`），同一 seed 跨条件配对；Q2/Q3a/Q3b/Q4 仍为原 100-seed 补充实验。

## 数据量

| 实验 | 设计 | 场数 |
|---|---|---:|
| Q1 能量/抽牌 | 2 牌组 × 3 策略 × 3 能量 × 3 抽牌，Seapunk | 54,000 |
| Q5 升级 | 3 牌组 × 3 敌人 × 3 策略 × 2 升级 | 54,000 |
| 旧遗物 / Choker 表 | Ironclad 6 场景 + Silent Choker 8 场景 | 14,000 |
| 新插值 + 贤者之石对照 | 4 混合组 × 3 臂（none/choker/philo）× 异鸟 | 12,000 |
| **合计** | | **134,000** |

关键实验全部获胜、无死亡/超时；主指标 `combat_hp_loss`。
校验：1000-seed 的前 100 个种子与官方 100-seed 结果逐行一致（Q1/Q5 各 5,400 行，0 mismatch）；新插值自定义路径的 Ironclad baseline 前 100 seeds 与 E0015 逐行一致；旧 Choker 端点前 100 seeds 与旧表一致。

## 北太天元正式输出（本目录）

在 `code/analysis/` 下运行（需北太天元 CLI）：

```bash
python prepare_key1000_input.py
python prepare_key1000_custom_input.py
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_summary_1000.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q1_1000.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q5_1000.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_q5_variance_1000.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_interp_1000.m
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_relic_1000.m
```

- 输入数值矩阵：`analysis_data_numeric.csv`、`analysis_meta_numeric.csv`、`interp_data_numeric.csv`、`relic_data_numeric.csv`
- 北太天元输出：
  - `summary_1000.csv`、`q1_curves_1000.csv`、`q1_marginal_1000.csv`、`q1_deck_contrast_1000.csv`
  - `q5_upgrade_1000.csv`、`q5_variance_1000.csv`、`q5_variance_summary_1000.csv`
  - `interp_choker_contrast.csv`、`interp_choker_linear_check.csv`、`interp_choker_linear_fit.csv`
  - `relic_stats_balt.csv`（由 `run_relic_1000.m` 输出；与 `relic_scenarios.csv` 拼接为 `relic_table_1000.csv`）
- `python_preview/` 保存了此前 Python 快速核对版；仅用于交叉检查，正式口径以北太天元输出为准。

## 口径提醒

- Q5 1000-seed 方差结论（北太天元）：Defend 方差更低 17/27，但方差比 CI 显著为 **11 Defend / 8 Shrug / 8 不显著**；几何平均比 0.982、中位比 0.920；defensive geo 0.800，balanced geo 1.227。不能写“Defend 方差全面更低”。
- 新插值实验：牌组组成线性，但响应非线性；端点线性插值预测 M1/M2 的 ΔChoker 误差 +1.03 / +2.85 HP（线性拟合 R²=0.68）。
- 原 100-seed 数字（如 Q1 34.02/8.49/4.53、Q5 geo 0.861/12/3/12）只作历史参考，不再作为报告主数字。
