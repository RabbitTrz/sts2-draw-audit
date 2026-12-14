# 版本与复现信息

## 运行环境

| 项 | 值 |
|---|---|
| 操作系统 | Windows 11 |
| .NET SDK | 9.0.318 |
| 模拟器 | `iRyougi/sts2-sim`（MIT） |
| `sts2-sim` 固定 commit | `398078538d5c8120e99582a1384e2cc32d2df097` |
| 游戏基线 | Slay the Spire 2 v0.114.0（Ascension 0） |
| 运行日期 | 2026-12-14 |

`vendor/sts2-sim` 为 git submodule，本仓库只固定 commit，不提交上游副本。
本次运行使用的上游源码来自该 commit 的官方归档（codeload），SHA-256 与 commit 对应。

## 正式实验输入

| 文件 | 说明 |
|---|---|
| `sim_data/final/experiments.csv` | 正式实验矩阵，171 个实验格 |
| `sim_data/final/decks.csv` | 正式牌组定义 |
| `sim_data/final/enemies.csv` | 3 个正式敌人及固定 HP |
| `sim_data/final/cards.csv` | AI 卡牌元数据 |
| `sim_data/final/make_experiments.py` | 矩阵生成脚本，可重新生成并断言 171 格 / 17,100 场 |

## 种子

- 每格固定 100 seeds：`S00000`–`S00099`。
- 所有变体共用同一批种子（common random numbers / paired seeds）。
- 唯一随机源是洗牌；AI、敌人行为、敌人 HP 均不消耗额外随机数。

## 运行命令

```bash
dotnet build code/SimRunner/SimRunner.csproj -c Release

dotnet run -c Release --project code/SimRunner -- \
  --data sim_data/final \
  --experiments experiments.csv \
  --out results_2026-12-14_official.csv
```

AI 验收用例（10 组，确定性，不跑实验矩阵）：

```bash
dotnet run -c Release --project code/SimRunner -- --data sim_data/final --self-test
```

## 输出

| 文件 | 说明 |
|---|---|
| `sim_data/final/results_2026-12-14_official.csv` | 正式结果，17,100 行数据 |
| `sim_data/final/run_log.txt` | 正式 full run 的日志（= `run_log_results_2026-12-14_official.txt` 的副本），含命令、起止时间、逐格完成数 |
| `sim_data/final/run_log_results_smoke.txt` | 跨问题 smoke 的日志 |
| `sim_data/final/data_dictionary.md` | 字段字典 |
| `sim_data/final/results_smoke.csv` | 跨问题 smoke（12 格 × 2 seeds） |

## 复现校验

- 原型（240 场）：两次运行 SHA-256 一致。
- 正式全量：17,100 行，171 格 × 100 seeds，0 异常 0 跳过；
  `results_2026-12-14_official.csv` 的 SHA-256 为
  `075D356DCC7E335A01017917B555F6C03CBF1D897F7CB454D36B34D35A8BF4C5`。
- 同 seed 重跑子集：`experiments_replay.csv`（10 格 × 100 = 1,000 行，覆盖 Q1–Q5、
  两角色、三敌人与三种策略），与正式结果对应行逐字节一致，0 处差异。
- **整份全量重跑**：同一命令再次跑完 17,100 场，全文件 SHA-256 与上值完全一致，
  即不仅 1,000 行、而是 17,100 行整份逐字节可复现。
- 校验时只比较数据行与表头，不比较路径或时间戳。

## 已知修正

- `balanced` 的格挡触发条件修正为 `projected > 3 || (projected > 0 && lost + projected > 8)`。
  若缺少 `projected > 0`，一旦本场已掉血超过 8，该条件永久成立，AI 会在敌人不攻击的回合
  继续格挡、整场不还手，造成虚假的大批死亡（修复前 Q1 低能量格胜率 0.73→0.12，
  修复后恢复为 1.00 且战损随能量单调下降）。回归用例见 `--self-test` 第 11 组。
- 修复前的结果文件已废弃，不作为交付；正式结果以本文件记录的 SHA-256 为准。

