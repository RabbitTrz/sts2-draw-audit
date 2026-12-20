# C：离线课堂展示网页

按 2026-12-19 v2.0 需求实现；当前是供主讲排练、组内 review 的**无游戏图片版本**。Q1/Q5 为主线，Q2/Q3a/Q3b/Q4 在课题详情完整展示。无需联网、安装 .NET 或运行模拟即可查看。

## 打开

解压后双击本目录 `index.html`，用 Chrome 或 Edge 打开。必须保留同目录 JS、CSS 与 `assets/`，不要只复制一个 HTML 文件。Windows 也可双击 `open_presentation.cmd`：自动检查本地图片、刷新素材目录，再打开页面。

固定导航依次为 `overview / opening / routes / method / q1 / relics / q5 / live / limits / topics / appendix`。支持 `#q1` 等直接定位、←/→ 切换章节、课题 tabs 与表格排序；在课题区可用 1–5 切换课题。数据和图表均预先生成，页面筛选不发起网络请求、不重新估计统计量。

Live 是独立程序。只有点击“打开 Live Demo”才访问 `http://localhost:5173`；在**完整项目仓库**根目录运行：

```powershell
dotnet run -c Release --project code/SimRunner -- --serve --open
```

Live 需要 .NET 9；本交付包不另附被冻结的 Live/SimRunner 源码。服务未启动时，展示页的预计算表、操作说明、三个备份占位仍完整可用。本次未运行或修改 Live；占位不是实机截图。

## 数据与图表重建

从仓库或交付包根目录执行（Python 3.10+）：

```powershell
python code/presentation/build_presentation_data.py
python -m pip install -r code/presentation/requirements.txt
python code/presentation/render_figures.py
```

第一步只使用标准库，读取 20 张 B 交付表与项目文档，生成 `presentation_data.js`、`data_validation.json`。检查 171 格 / 17,100 场、100 个种子/格、Q1 与 summary 一致、Q4 未打出 176 场、Q5 27 个配对层。正式原始战斗数据只用于校验和展示分箱计数；不会重新推断、重算 CI 或改写 CSV。

图表脚本需要 ReportLab 4.x，输出 22 张 SVG 到 `figures/presentation/`，同步到 `assets/charts/`。`figure_sources.json` 记录每张图的源表与筛选。Windows 使用系统 Microsoft YaHei；其他系统请安装可显示中文的相应字体后检查 SVG。直接阅读交付文件无需 ReportLab。

交付的 `source_version.json` 保存上游版本；无 `.git` 的解压包仍可重建。源文件 SHA-256 保存在数据与验收 JSON 中。相同输入重复构建，输出应逐字节相同。

## 图片后续接入

本次按分工不找图、不下载或生成游戏图片。固定尺寸槽位显示缩写与相邻名称；无图时不请求不存在的文件，因此不产生破图或控制台错误。

主讲按 `assets/assets_manifest.json` 约定放入 PNG，并补 `source`：

- 卡牌：`assets/game/cards/card_<card_id>.png`（20 张）。
- 遗物：`assets/game/relics/relic_<id>.png`（4 个必需、2 个可选）。
- 敌人：`assets/game/enemies/enemy_<id>.png`（5 个）。
- 真实截图：`assets/live/live-baseline.png`、`live-choker.png`、`live-bash.png`。

放入或删除图片后，双击 `open_presentation.cmd` 即自动接入/恢复占位；不需要编辑页面代码。如果直接打开 HTML，先运行 `python code/presentation/refresh_assets.py` 更新目录。升级牌复用基础牌图片，叠加“升级”标记。Fasting 仅用文字注明“StS1 / 自定义 modifier”。图片建议每张 50–80 KB、整页不超过 2 MB。

`assets/game/` 已忽略，不提交公开仓库。图片仅在主讲本地保存；源链接由实际插图者填写。

Images © Mega Crit; used for non-commercial classroom presentation only; not included in public repository.

## 来源与边界

| 内容 | 唯一来源 / 口径 |
|---|---|
| 正式统计 | `results/summary.csv` 与 19 张 `q*.csv`；171×100，13 卡 / 3 敌人 / 3 策略 |
| Live 旧模板、Choker | `docs/展示要点.md` 原表，100 seeds；探索性 |
| 删牌 500 seeds 表 | `docs/展示网页_逐页设计.md` P7 的完整六行；配对差与 CI 同 `展示要点.md` §6 |
| 方法、验证与讲述 | `展示要点.md`、`展示讲解稿.md`、逐页设计、`results/analysis_notes.md` |
| 卡牌、敌人、版本 | `sim_data/final/` 元数据；游戏 0.114.0，模拟器 398078538d5c8120e99582a1384e2cc32d2df097 |

正式矩阵全胜，不能讲“胜率提升”；以战损、尾部、回合与波动为主。Q3 combat/net 分开；Q4 排除未打出样本的方差分解保留 n_never；Q5 同时展示均值、方差比、尾部，不能概括为 Defend 全面更强。DDL2 明确标为小样本探索性。

q95 点估计与 CI 保留 B 的原口径：点估计使用 quantile 插值，Bootstrap CI 使用重采样第 95 个顺序统计量近似。不自行统一或替换。空值显示“—”，不变成 0。数值展示通常保留两位；方差比汇总按需求保留三位，文档原表维持原精度。

## 验收与待办

见 `QA.md` 和 `qa/`。已实际后台验证 Chrome、Edge 的 `file://` 离线打开、1366×768 / 1920×1080 / 390×844 布局、全部导航/筛选、源表一致、临时图片插入/删除回退。没有修改 A/B 的 CSV、实验矩阵或 Live 代码。

剩余组内流程：至少一位成员 review、主讲 20 分钟排练、确认后合并与群内交付。图片/真实 Live 截图由主讲后续补入。自动验收不是组员人工 review；本次 AI 辅助页面实现、数据转换、图表制作和验收，统计计算仍为 B 的交付。
