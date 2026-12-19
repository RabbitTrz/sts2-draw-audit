# 需求文档 C：展示网页与可视化

**岗位：** 展示网页与可视化  
**状态：** v2.0（2026-12-19；取代 v1.0 的 dashboard 需求）  
**上游：** B 的 `results/*.csv`（含 Q5 方差补充）、`docs/展示要点.md`、`docs/展示讲解稿.md`、`docs/展示网页_逐页设计.md`、`sim_data/final/` 元数据  
**下游：** 课堂展示网页（非 PPT）、组长主讲/视频/报告图复用  

## 写在前面

- 展示日期：12 月 24 日（下周四）；**12 月 21 日 24:00 前交付可排练完整版**，之后只做 bug/文案修补。
- 本版任务以**课堂展示网页**为第一优先；v1.0 的 dashboard 要求**不再单独交付**。若 C 已有 dashboard 的图表组件/直方图/构建脚本，直接复用到展示网页的“课题详情/附录”页。
- Live Demo 已冻结（`code/live-demo/` 与 `code/SimRunner/`，由组长维护）；**不要修改 Live 代码**。展示网页只需链接/截图/录屏备份 + 预计算表。
- 你只做展示与数据呈现：**不做统计推断/不重算 CI/不改 A/B 的 CSV**；所有正式数字以 `results/` 的 CSV 为准；Live 探索数字以 `docs/展示要点.md` 为准并标注“探索性”。
- 逐页内容、图表、数字、导航、验收细节见 **`docs/展示网页_逐页设计.md`**（本文件与它共同构成需求；冲突时以逐页设计 + `展示要点.md` 为准，并在群里确认）。
- 有问题随时在群里提出；完成后按第 11 节交付并报告，组长验收后本岗位完成。

## 0. 一句话

做一个**离线、可导航、可投屏的展示网页**：围绕“蒙特卡洛能在多大程度上替代玩家测试、哪些不可替代”，完整呈现 Q1–Q5 五个课题（Q1/Q5 主讲、Q2/Q3/Q4 详情不能漏），把天鹅绒项圈对比实验与“删 Strike/Bash”预计算表放进来，并给出 Live Demo 的入口、启动说明和备份素材。

## 1. 展示主线与页面结构

- **总时长约 20 分钟**：开场（玩家测试 vs MC）→ 三条路线比较（玩家测试/静态 SVD/MC）→ MC 方法与数据（网页详写，讲述简略）→ Q1 能量悬崖 → 加费遗物实验（Fasting/Philosopher's Stone/Velvet Choker/合模性）→ Q5 升级决策（均值 + 方差/尾部两个点）→ Live Demo（工具工作台 + Choker 预计算 + 删 Strike/Bash）→ 局限与展望 → Q&A。
- **五个课题 Q1–Q5 必须在展示网页全部出现**：Q1、Q5 是主叙事页；Q2、Q3a/Q3b、Q4 在 `topics` 详情页**完整**呈现（不能只有标题/占位/一句带过）；DDL2 作为探索性附录。
- 推荐**单页滚动 + 固定导航 + anchor**（也可是多页，但 id 必须一致）：`overview / opening / routes / method / q1 / relics / q5 / live / limits / topics / appendix`。详情见 `展示网页_逐页设计.md` 第 1 节。

## 2. 你会拿到什么（输入）

- **正式结果**（唯一统计来源）：
  - `results/summary.csv`（171 格）
  - `results/q1_curves.csv` / `q1_marginal.csv` / `q1_deck_contrast.csv`
  - `results/q2_paired.csv`
  - `results/q3_balance.csv` / `q3_enemy.csv`
  - `results/q4_variance.csv` / `q4_conditional.csv` / `q4_card_summary.csv`
  - `results/q5_upgrade.csv` / **`q5_variance.csv` / `q5_variance_summary.csv`**（2026-12-19 新增方差/尾部补充分析）/ `q5_fdr.csv`
  - `results/q1_response_*.csv` / `q1_iso_curves.csv` / `q1_optimization.csv` / `q5_response_*.csv`（DDL2 附录，探索性）
  - `results/analysis_notes.md`（口径/限制/新增方差分析说明）
- **文字与数字契约**：
  - `docs/展示要点.md`（20 分钟版；含 Q1/Q5 数字、天鹅绒项圈表、删 Strike/Bash 预跑表、方法要点、Q&A）
  - `docs/展示讲解稿.md`（主讲顺序与逐字稿；页面 anchor 与它一致）
  - `docs/展示网页_逐页设计.md`（逐页内容/图表/数据源/验收）
  - `sim_data/final/data_dictionary.md`、`versions.md`（口径/版本/扩展卡与敌人说明）
- **Live 相关**：
  - `code/live-demo/index.html`（已冻结；可打开看样式/功能；不要改）
  - 预计算数字：天鹅绒项圈表、旧 preset 表、删 Strike/Bash 500 seeds 表——全部已写在 `docs/展示要点.md` §4.1/§6 与附录 A；直接引用，标注“Live 探索性”。
  - 截图/录屏备份由 C 或组长放入 `code/presentation/assets/`（见交付）。

## 3. 你要产出什么（交付物）

```text
code/presentation/
  index.html                展示网页（单页滚动或 pages/ 多页，anchor 与逐页设计一致）
  styles.css / app.js       本地样式与交互（可合并；无 CDN/网络依赖）
  presentation_data.js      由 build_presentation_data.py（或等价脚本）从 results/*.csv 生成
  build_presentation_data.py  可重复生成 presentation_data.js（仅读取/格式化，不做统计推断）
  assets/                   Live Demo 截图/录屏占位（如 live-baseline.png、live-choker.png、live-bash.png；或录屏 mp4/gif 本地文件）
  README.md                 如何重建数据、如何离线打开、anchor 列表、数据来源、限制
figures/presentation/       关键图 SVG/PNG 导出（供网页回退/报告/视频复用；可选但推荐）
```

- 不生成/不修改 `results.csv` / `summary.csv` / `q*.csv`；不改 `code/live-demo/` 与 `code/SimRunner/`；不做视频/PPT/报告排版/统稿（组长负责；但图表资产可复用）。
- 页面数据全部来自本地文件；支持 `file://` 双击打开（不要依赖 `fetch` 本地 JSON，见第 8 节）。

## 4. 功能清单（按逐页设计；必须逐条覆盖）

### 4.1 页面与内容

- [ ] **P0 `overview`**：主标题“蒙特卡洛能在多大程度上替代玩家测试？”+副标题“《杀戮尖塔 2》抽牌系统的设计审计”；主问题；17,100 场 / 5 个课题 / 2 个核心发现；正式矩阵 vs Live 扩展徽章；入口按钮。
- [ ] **P1 `opening`**：Anthony/STS Early Access 方法、STS2 EA ±1 调整；玩家测试优点=体验与风格、缺点=成本高（样本量取决于投入）；个体开发者/mod 制作者极端情况；我们固定 3 AI 难覆盖不同牌组/玩家风格；MC 与玩家测试结构相似/不同；主线问题。
- [ ] **P2 `routes`**：真实玩家测试 / 静态 SVD / 蒙特卡洛三路线对比表；静态 SVD 失败三点（非线性/共线不可识别/无 ground truth）；为什么转向 MC；三者分工而非替代。
- [ ] **P3 `method`**：管线图（CSV→C# SimRunner→北太天元；Python 仅编码/QA）；实验矩阵与设定（171×100、单战斗、固定敌人、洗牌唯一随机源、3 策略、初始遗物、同种子配对）；MC 定义/估计量/LLN/CLT/Bootstrap/CI/q95/风险/CRN/分层/FDR/验证（self-test 11、replay 0 diff、E0015 逐行一致）；指标口径表；**Q1–Q5 总览表（五个课题齐全，链接详情）**；胜率饱和说明；DDL2 只作附录。
- [ ] **P4 `q1`**：能量 2/3/4 折线/热图（Bash/Twin，均值+q95）；Twin−Bash 控制组图（energy 2/3/4 × draw 4/5/6）；边际效应、策略敏感性、尾部数字；结论“2 费牌在 2 能量下非线性”。
- [ ] **P5 `relics`**：Fasting / Philosopher's Stone / Velvet Choker 旧牌组表；天鹅绒项圈新实验（卡组1/2 × 异鸟/珊瑚 × Free/Choker）完整表 + 0 费 Shiv 链/6 张上限解释；“合模性”参考框；新卡/新敌人卡片并标“Live 扩展，不进入正式矩阵”。
- [ ] **P6 `q5`**：**两个点**并列：①均值与策略依赖（19/8；defensive/balanced 9/9 Defend，aggressive 8/9 Shrug；均值差 −1.41/−1.71/+0.63）；②方差/尾部（`q5_variance_summary.csv` 表；方差比图；`q5_def/seapunk/defensive` 0.28 与 `q5_atk/shrinker_beetle/balanced` 1.80 例子）；“不同统计量不同意义”；100 seeds 不确定性脚注。
- [ ] **P7 `live`**：工具定位（不是求解器/不直接给数值答案）；启动命令 + 打开按钮（新标签 `http://localhost:5173`）+ 截图/录屏占位；功能清单（三页、模板库、牌组/升级、修正器、覆写含费用、追踪、基线/历史、直方图/CDF、风险阈值、配对 CI/bootstrap q95、1D 扫描、保存/导出）；Baseline E0015 校验；天鹅绒项圈预计算表；删 Strike/Bash 500 seeds 表与差 0.06 / +Predator 0.89、操作步骤、Anthony 梗；工具化结论。
- [ ] **P8 `limits`**：两条主线（MC vs 玩家测试：可替代/不可替代、固定 3 AI 局限、模型边界/胜率饱和/尾部抽样；设计工具：当前边界 + 全部展望项：全角色/牌组/遗物、多幕/经济、自定义 AI、自定义卡牌、mod 作者 API、与玩家测试混合）。
- [ ] **P9 `topics`（五个课题详情，不能漏）**：tabs Q1/Q2/Q3/Q4/Q5；Q2（q2_paired 柱/森林图+数字+解释）、Q3（Q3a combat vs net 翻转 + Q3b 均值 vs q95）、Q4（四牌 R²/late−early/never + 方差分解 + 176 never-played 说明）必须完整；Q1/Q5 可复用主页面板或链接；无数据组合显示空状态。
- [ ] **P10 `appendix`**：术语表（覆盖页面所有英文/缩写：ground truth、deck、seed、CRN、q95、Bootstrap、BH-FDR、DDL2 等）；MC 公式/细节；DDL2 探索性附录（标小样本、非主线）；备用数字/Q&A 速查；版本/复现/数据来源。
- [ ] 页脚/页面标注：`results_2026-12-14_official.csv · 171 格 × 100 seeds · 正式矩阵 13 卡/3 敌/3 策略`；Live 数字标注“探索性，非正式矩阵”。

### 4.2 图表与交互

- [ ] 图表用本地 SVG/Canvas/JS 或本地库；**不用 CDN/在线字体/外部图片**；关键图有静态 SVG/PNG 回退。
- [ ] 所有图有标题、坐标轴/单位、图例、n、CI（如适用）、来源脚注；数值保留 2 位小数（按 CSV 显示）；不隐藏样本量。
- [ ] 导航：固定顶栏/侧栏、当前章节高亮、hash 直达（`#q1`、`#q5`、`#live`、`#topics` 等）；`topics` 内 5 个 tab 可切换；可选 ←/→ 章节切换。
- [ ] 可选交互：Q1 deck/policy 筛选、Q5 policy 筛选、图表 hover tooltip；不影响离线与静态可读性。
- [ ] 投屏：1920×1080 与 1366×768 不破版；正文 ≥16px；关键数字大号；深色主题与 Live 工作台一致色系。

### 4.3 真实游戏图片（素材与落位；详见逐页设计 §1.1）

- **素材范围（最少必要集）**：卡牌 20 张按 `cards.csv` 的 `card_id` 命名（`cards/card_<card_id>.png`）；遗物 4 个（BurningBlood、RingOfTheSnake、Philosopher's Stone、Velvet Choker；可选 Sozu/Ectoplasm）；敌人 5 个（Nibbit、ShrinkerBeetle、Seapunk、Byrdonis、SkulkingColony/coral）；**Fasting 不可假装成 StS2 官方内容**：用自定义徽章（`fallback/fasting_custom_badge.svg`）或纯文字并标注“StS1 / 自定义 modifier”。
- **目录**：`code/presentation/assets/game/{cards,relics,enemies}/` + `assets_manifest.json`（file/label/source/gameVersion）+ `assets/live/`（Live 截图/录屏，与游戏原图分开）；命名必须与 manifest 同步。
- **放置（按逐页设计 §1.1.2 表执行）**：
  - P0：Bash、Twin Strike、Velvet Choker、Philosopher's Stone、Byrdonis、SkulkingColony 小拼贴（可减到 4 张）；
  - P4：Bash/Twin 卡图（图例/标题下 44–80px）；
  - P5（重点）：初始遗物小图标 + Philosopher's Stone/Velvet Choker 图标；卡组1（Dash/Predator/LegSweep）与卡组2（Sucker Punch/Cloak and Dagger+/Blade Dance+/Shiv）卡图 72–96px；Byrdonis/SkulkingColony 120–150px；
  - P6：Defend/Shrug 卡图 72–88px；
  - P7：Velvet Choker 表头 + Strike/Bash 删牌实验旁 56–72px（可选 Predator）；
  - P9：Q2 的 Silent 四牌、Q3 的初始遗物 + 三敌人、Q4 的四张研究牌；Q1/Q5 复用；
  - P1/P2/P3/P8 不放游戏图片，保持文字/图表密度。
- **尺寸/回退**：卡图 `contain` 不拉伸；卡 44–80px（行内/图例）、96–120px（展示）、遗物 40–56px、敌人 96–144px；本地 PNG/WebP 单张尽量 ≤50–80KB、整页 ≤2MB；所有 `<img>` 有 `alt` 与相邻文字；`onerror` 回退到色块+名称，不出现破图。
- **版权/仓库**：游戏美术版权归 Mega Crit，仅非商业课堂展示；**建议 `assets/game/` 不提交公开仓库**（`.gitignore`/主讲机本地提供），仓库保留 manifest、README 声明与 fallback；页面/README 写 `Images © Mega Crit; used for non-commercial classroom presentation only; not included in public repository.` 课程若要求提交完整网页先和组长确认，只保留最小必要缩略图并注明来源。
- **素材来源**：C 可自行从官方/社区 wiki 或本地游戏资源查找（图片容易找到），但每个文件必须在 manifest 记录 source；图片只做识别锚点，不替代文字/数据。

## 5. 数据契约与口径

- **正式数字**只读 `results/*.csv`（`summary.csv`、`q1_curves.csv`、`q1_marginal.csv`、`q1_deck_contrast.csv`、`q2_paired.csv`、`q3_balance.csv`、`q3_enemy.csv`、`q4_variance.csv`、`q4_conditional.csv`、`q4_card_summary.csv`、`q5_upgrade.csv`、`q5_variance.csv`、`q5_variance_summary.csv`、`q5_fdr.csv`、DDL2 文件）。不重新做统计推断/不重算 CI；`build_presentation_data.py` 只做读取、筛选、格式化、转 JS。
- **Live 预计算数字**（Choker 表、Fasting/Philosopher 旧 preset、删 Strike/Bash 500 seeds）不在正式 `results/` 中；直接引用 `docs/展示要点.md` 的表格与数字，页面标注“Live 探索性 / 100 或 500 seeds / 非正式矩阵”，不要与正式表混排到同一“正式结论”区域。
- **五个课题口径**：
  - Q1：均值/q95 的配对差与曲线；2→3 悬崖、控制组、边际、策略敏感。
  - Q2：`plus/minus − base` 同 seed 配对；负值=战损更低；q95 同向。
  - Q3a：combat 与 net（BurningBlood 回 6）都要展示；dominance 由 `q3_balance.csv` 给出；Q3b 用 `q3_enemy.csv` 的 mean/q95 排名。
  - Q4：R²/var_between/var_total（排除 first_play_turn=-1 的 176 行，保留 n_never）；late−early 定义 `first_play_turn>=3` vs `<=2`；四牌汇总在 `q4_card_summary.csv`。
  - Q5：均值（`q5_upgrade.csv`）+ 方差/尾部（`q5_variance*.csv`）两个点并列；`delta = defend − shrug`，负=Defend 战损更低；方差比 CI 显著层仅 15/27，不能写成“Defend 全面更强”。
- **版本/标注**：展示页页脚显示数据版本、171×100、正式 vs Live 边界；不修改 A/B 的 CSV；发现数字不一致记录并通知 B/组长。
- **直方图**（若做）：可从 official results 分箱，counts 和必须等于 n=100；只用于展示分布形状，不作为推断；优先复用 `summary.csv`/`q1_curves.csv` 的预聚合数据。

## 6. 验收标准

### 6.1 内容与数据
1. P0–P10 全部存在且可从导航到达；`topics` 中 Q1–Q5 全部完整（Q2/Q3/Q4 不得为空/占位/只有一句话）；Q3a/Q3b 都在 Q3 中。
2. 数字与 `results/` 抽查一致：Q1、Q5 均值/方差、Q2、Q3、Q4 各至少 3 个数字；Live 表与 `展示要点.md` 一致并标注探索性；无手工编造。
3. Q5 同时呈现均值/策略与方差/尾部；Q1–Q5 总览表与详情页链接正确。
4. 术语表覆盖页面英文/缩写；指标口径、n、CI、数据来源可见。

### 6.2 交互与展示
5. 离线双击 Chrome/Edge 可打开；无外部网络请求；无 console error；`file://` 可用。
6. 1920×1080 / 1366×768 投屏可读、不破版；关键表/图 10 秒内可读；深色主题与 Live 一致。
7. 固定导航/hash 跳转正常；`topics` 五个 tab 可切换；`live` 区含启动命令、打开按钮、至少 2 张截图或录屏占位；后台未启动时页面仍完整可见。
8. `README.md`：如何重建 `presentation_data.js`、如何离线打开、anchor 列表、数据来源与限制；build 脚本可重复运行。
9. 关键图导出 SVG/PNG 到 `figures/presentation/`（至少 Q1 主图、Q5 方差/均值图、Q2/Q3a/Q4 图各 1 张；供报告/视频复用）。
10. 不改 A/B CSV、不改 Live 代码；PR 到 main，至少一人 review；按第 11 节报告。
11. 图片按 4.3 落位：关键页有对应卡牌/遗物/敌人图；所有 `<img>` 有 alt/相邻文字；删掉任一图片时 fallback 正常无破图；`assets_manifest.json` 与版权声明/README 完整；`assets/game/` 不进入公开仓库（或按组长确认的替代方案执行）。

## 7. 环境

- Windows 笔记本 + Chrome/Edge；离线可用；无需 .NET/北太天元/游戏本体（仅当主持人启动 Live Demo 时需要 .NET 9；展示网页本身不依赖）。
- Python 3 仅用于构建数据脚本（可选）；无 CDN/在线字体/外部图片；系统字体。
- 推荐页面自包含或在 `code/presentation/` 内引用本地 JS/CSS/图片；本地 `file://` 打开；必要时 README 说明本地 HTTP 打开方法（但不是必须）。

## 8. 已知坑

- `file://` 下 `fetch('*.json')` 可能被浏览器拦截：用 `presentation_data.js`（`window.PRESENTATION_DATA`）或内联 JSON，不要把数据只放在 JSON 里靠 fetch 读。
- 不要引入 CDN/在线字体/图标库；投屏现场可能没网。
- 不要把 Live Demo 的 iframe 当唯一入口（本地服务未启动会空白/跨域）；必须同时有启动命令、按钮和截图/录屏。
- `topics` 别把 Q2/Q3/Q4 做成空页；这是本版硬性验收点。Q3b 不是独立课题，放在 Q3 内；Q4 只有 tracked_card 有 `first_*`，无数据组合不要画空曲线。
- Q5 不要只画均值热图：必须加 `q5_variance_summary.csv` 的方差/尾部表与解读；不要把“Defend 19 / Shrug 8”写成全面结论。
- 正式矩阵（13 卡/3 敌）与 Live 扩展（20 卡/5 敌、Choker 实验、删牌实验）要明确分区/标注；Choker 表数字是 Live 探索性 100 seeds，不要写成正式实验。
- 胜率在正式矩阵饱和（全胜）；不要用“胜率提升”讲故事，主指标是战损/q95/方差/回合。
- 中文路径/编码：数据字段建议 ASCII；页面 UTF-8；文件名避免空格/特殊符号。
- 图表数字不要手工抄 CSV 后改；发现不一致先报告。
- 字体：不要依赖未安装字体；使用系统字体栈。

## 9. AI 使用建议

**可以让 AI 做：**
- HTML/CSS/JS 骨架、导航/章节切换、图表组件（SVG/Canvas/本地库）；
- `build_presentation_data.py` 的 CSV→JS 转换（只读取/格式化）；
- 图表布局、配色、图注/README 草稿、浏览器报错排查。

**必须人工核对：**
- 所有数字与 `results/` / `展示要点.md` 一致（尤其 Q1、Q5 方差、Q2/Q3/Q4 详情）；
- 五个课题都不漏、Q5 两个点都在；
- 离线打开、无网络请求、投屏字号/布局；
- Live 链接/启动命令/截图占位可用；
- 正式 vs Live 探索性标注正确；
- 没有把预计算/探索性结果说成活/实时或正式结论。

**不能让 AI：**
- 编造数据/图；改 A/B 的 CSV；自行重算统计量替代 B；修改 Live 代码；引入 CDN/网络依赖；把 Q2/Q3/Q4 留空还宣称完成。

## 10. 预工作（不用等）

- 先读 `展示要点.md`、`展示讲解稿.md`、`展示网页_逐页设计.md`；确认 anchor/页面顺序。
- 用 `results/` 当前文件搭 `presentation_data.js` 结构和导航骨架；先做 P0/P3/Q1/Q5/Live 页；再补 P1/P2/relics/limits/topics/appendix。
- 先截 Live Demo 图（Baseline 结果页、Choker 模板/结果、删 Strike/Bash 对比）放 assets；即使 Live 现场失败也能演示。
- 按 `展示网页_逐页设计.md` 第 4 节验收清单自测；12/21 24:00 前让主讲能完整 20 分钟走一遍。

## 11. 交付与协作

- 分支 `feat/viz-presentation`（或约定分支）；PR 到 `main`，至少一人 review。
- 交付：`code/presentation/`（`index.html`、本地 JS/CSS、`presentation_data.js`、build 脚本、`assets/`、`README.md`）+ `figures/presentation/` 关键图；PR 描述改了哪些页面、如何离线验证、数据来源。
- 数据契约/数字疑问：先查 `展示要点.md` / `results/`，不一致在群里报告组长/B，不要自行改源 CSV 或 Live。
- Definition of Done：第 6 节验收全过 + PR 合并 + 群里报告；12/21 24:00 前完成。

## 12. 非目标

- 不修改 `code/live-demo/`、`code/SimRunner/`、A/B 的 CSV、实验矩阵；不重跑模拟。
- 不做实时模拟/不在展示网页内实现 Live 工作台（Live 独立页面，链接+截图即可）。
- 不做统计推断/重新计算 CI/配对检验（B 负责；q5_variance 是 B/分析组的输出，C 只展示）。
- 不做视频/PPT/报告排版统稿（组长负责；图表资产可复用）。
- 不引入在线 CDN/网络依赖；不把 DDL2 写成主线方法深度。

## 13. 参考

- `docs/展示要点.md`（20 分钟版：数字/口径/备用 Q&A）
- `docs/展示讲解稿.md`（主讲顺序与逐字稿）
- `docs/展示网页_逐页设计.md`（逐页内容/图表/数据源/验收）
- `docs/展示与live-demo构想.md`
- `results/analysis_notes.md`、`code/analysis/README.md`
- `sim_data/final/data_dictionary.md`、`sim_data/final/versions.md`
- `code/live-demo/index.html`（只读参考/截图）
