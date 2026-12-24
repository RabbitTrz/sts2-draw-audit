# sts2-draw-audit

**游戏数值设计中的蒙特卡洛方法——以《杀戮尖塔 2》为例**

单战斗高保真模拟 + 蒙特卡洛 + 设计参数分析。

- 组长：张佳铭
- 组员：谢远方、上官嘉怡、余宣乐
- 课程：数值方法期末大作业
- 游戏基线：Slay the Spire 2 v0.114.0
- 模拟器：`iRyougi/sts2-sim`（MIT，C#/.NET 9），以 git submodule 固定在 `vendor/sts2-sim`

> 除课程展示所用的少量卡牌、遗物与战斗截图素材（版权归 Mega Crit，仅课程非商业展示使用）外，本仓库不包含游戏本体文件或美术资源。`sts2-sim` 是非官方模拟器，存在已知保真偏差；我们的结论是“设计代理”，不声称与客户端逐位一致。

## 目录

```text
docs/                项目文档：选题说明、技术决策、全实验方案、需求文档
code/SimRunner/      C# 批量单战斗模拟器（实验数据生成）
sim_data/prototype/  当前原型数据与 smoke 结果
sim_data/final/      正式实验数据（后续生成）
results/             正式结果与 summary（后续生成）
report/              报告草稿/图
vendor/sts2-sim/     git submodule，固定 commit
```

## 环境

- Windows 10/11
- .NET 9 SDK
- Git
- 北太天元 2025 社区版（数值分析；岗位 B）
- Python 3（可选，数据整理/dashboard）

不需要安装游戏本体。

## 克隆与初始化

```bash
git clone https://github.com/RabbitTrz/sts2-draw-audit.git
cd sts2-draw-audit
git submodule update --init --recursive
dotnet build code/SimRunner/SimRunner.csproj -c Release
```

如果 `vendor/sts2-sim` 是空目录，执行：

```bash
git submodule update --init --recursive
```

## 跑原型实验（Q1 能量 smoke）

在仓库根目录执行：

```bash
dotnet run -c Release --project code/SimRunner -- \
  --data sim_data/prototype \
  --experiments experiments_q1_energy.csv \
  --out results_q1_energy.csv
```

输出：`sim_data/prototype/results_q1_energy.csv`。

北太天元汇总（在 `sim_data/prototype` 下）：

```bash
cd sim_data/prototype
C:/baltamatica/lib/baltamaticaCLI.exe -ce -m run_analyze_q1_energy.m
```

输出：`summary_q1_energy.csv`。

## Live Demo（课堂展示用）

在仓库根目录执行：

```bash
dotnet run -c Release --project code/SimRunner -- --serve --open
```

浏览器打开 `http://localhost:5173`（或加 `--port 5174`）。页面为 `code/live-demo/index.html`（单文件离线、无 CDN），是“抽牌系统设计工作台”：

- 自定义角色、敌人（5 个，含精英怪异鸟/珊瑚；可改 HP）、策略、能量、抽牌、seeds、追踪牌；
- 牌组编辑器（19 张可入组卡牌计数 + 每卡升级数量、模板载入、费用曲线）；
- 可叠加修正器（能量、抽牌、玩家力量/敏捷、敌人力量、每回合最多出牌）；
- 卡牌数值覆写（伤害/格挡/抽牌/费用；同步 AI 估值与费用 hook）；
- 页面分页：参数设置 / 结果展示 / 历史记录；
- 参数模板库（之前用例 + 天鹅绒项圈对比实验：Silent 卡组1/2 × 异鸟/珊瑚 × Free+1/Choker）；
- 任意结果设为基线、运行历史、直方图/CDF、风险阈值 `P(loss > X)`、同 seed 配对 CI、bootstrap q95 CI、1D 参数扫描、命名场景保存（localStorage）；
- 导出配置链接（`?s=...`）、逐 seed CSV、场景 JSON、分布图 PNG。

新卡：Dash/Predator/Leg Sweep/Sucker Punch/Cloak and Dagger/Blade Dance（+ Shiv token）；新精英：Byrdonis（异鸟，90 HP）、Skulking Colony（珊瑚，80 HP）。快捷预设（Free +1、Philosopher's Stone、Velvet Choker、Fasting、Fasting+）以修正器套装保留；旧 URL 参数 `?preset=fasting`、`?strike=10`、`?seeds=50` 仍兼容。默认官方基线（Ironclad 初始 / Seapunk / balanced / 100 seeds）与 `results/summary.csv` 的 E0015 逐行一致；live 结果仅作探索性演示，正式结论以 `results/` 为准。更多说明见 `docs/展示与live-demo构想.md`。

## 数据工作流

```text
experiments.csv / decks.csv / enemies.csv
        ↓
C# SimRunner（code/SimRunner）
        ↓ results.csv
北太天元（code/analysis 或 sim_data 下的 .m）
        ↓ summary.csv
预计算 dashboard（code/dashboard）
```

规则：

- 正式 full run 可以由一台机器跑，也可以按 question 分片跑；任何机器只要同一 `sts2-sim` commit、.NET 9、同一 seed 集即可。每片记录 `versions.md`/`run_tag`，合并后核对行数与重叠 seed。
- CSV 使用 ASCII 表头，不要写 `#` 注释行（北太天元 `readtable` 会读错）。
- 同种子重跑必须逐字节一致；原正式矩阵种子集为 `S00000`–`S00099`，关键实验已扩展到 1000 seeds（`S00000`–`S00999`，见 `results/key1000/README.md`）。
- 不要提交 `bin/`、`obj/`、大日志；`results.csv`/`summary.csv` 可以提交。

### 多机/分片跑法（可选）

- 按 `question_id` 拆 `experiments.csv`：`experiments_Q1.csv`、`experiments_Q2.csv`……每台机器跑一片；
- 输出 `results_Q1.csv` 等；合并时保留一份表头，核对总行数 = 各片之和；
- 每台机器记录同一 `sts2-sim` commit、.NET 版本、seed 范围；
- 选 1–2 个 experiment 在两台机器上重叠跑，确认结果逐字节一致。

## Git 协作

- `main` 保护；每个人从 `feat/<role>-<topic>` 分支开发，PR 至少一人 review。
- 不要直接 push 到 `main`（除组长紧急修复）。
- 改动 `experiments.csv` / `results.csv` / `summary.csv` 字段前先更新 `docs/实验技术决策.md` 并通知 B/C。
- 每个 PR 描述：改了什么、怎么验证、影响哪些下游。
- 不在仓库里放游戏文件、账号、个人隐私数据。

## 文档

- `docs/报告脚本_给B统稿.md`、`docs/需求文档_B_统稿.md`、`docs/视频脚本.md`（报告脚本、统稿需求、视频脚本）
- `results/analysis_report_draft.md`、`results/key1000/README.md`（数据分析完整正文与 1000-seed 北太天元口径）
- `docs/选题说明_第4组_抽牌系统.md`
- `docs/实验技术决策.md`
- `docs/全实验方案.md`
- `docs/本阶段计划书_选岗_2026-12-04.md`
- `docs/需求文档_A_模拟实验.md`

## 已知坑

- `sts2-sim` 是 submodule；首次 clone 后必须 `git submodule update --init --recursive`。
- `BurningBlood` 的 `AfterCombatVictory` 不会被裸 `CombatEngine` 自动触发；runner 胜利后要显式调用 `Hook.AfterCombatVictory`。
- 实际敌人 HP 会随机滚；为保持“洗牌唯一随机”，runner 需固定 HP。
- Nibbit 必须设 `IsAlone=true`，否则走前后排分支。
- Survivor 需要 `ICardSelectionDecisionSource`；默认 `Rejecting` 源会抛异常。
- Random 策略已删除；保留 Aggressive/Defensive/Balanced。
- 北太天元 `system`、`webread`、`histogram`/`histcounts` 不可用；绘图用 Python/btk 插件。CSV 用 `readtable`（带表头）或纯数值 `readmatrix`。

## 远程仓库

<https://github.com/RabbitTrz/sts2-draw-audit>

- 组员直接 clone；首次 clone 后执行 `git submodule update --init --recursive`。
- 组长在 GitHub Settings → Collaborators 邀请组员。
- 维护者推送：

```bash
git push origin main
```

## License / attribution

- `vendor/sts2-sim` 为 MIT License；保留其 LICENSE 与 attribution。
- 本仓库代码与文档为课程作业使用；游戏内容版权归 Mega Crit 所有。
