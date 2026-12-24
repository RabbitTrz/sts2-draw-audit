# 翻页版展示网页（新版本）

本目录是新的 **整页翻页** 展示网页，独立于原有的 `code/presentation/index.html`、`app.js`、`styles.css` 与 `presentation_data.js`；没有覆盖或修改原文件。原有的无图片长页版本与 `code/live-demo/` 也都保留原样。

## 打开

双击 `index.html`，或双击 `open_slides.cmd`（仅打开本地文件，不启动服务、不占用 5173 端口）。Chrome / Edge 离线可用。

## 操作

- **滚轮 ↓ / ↑**：一次切换一页（平滑翻页动画）
- `↓` / `→` / `PageDown` / `Space`：下一页；`↑` / `←` / `PageUp`：上一页；`Home` / `End`：首尾页
- 右侧圆点：点击跳页；悬停显示页标题
- `F`：切换浏览器全屏
- 支持触屏上下滑动；地址栏 `#slide-N` 可直达第 N 页

## 结构

- 彩蛋：第 1 页封面拼贴加入「闪亮登场」，第 24 页结论页加入「华丽收场」。
- 主线页序：封面 → 开场 → **游戏机制（真实截图）** → 三条路线 → **蒙特卡洛精髓：建模→采样→估计** → **我们的建模：战损期望** → 方法 I/II → Q1 → 遗物/Choker → Q5 → Live → 局限 → 五课题详情 → 结论/附录。

- 25 页固定 1600×900 舞台，按视口等比缩放；统一背景 `assets/images/bg/background.jpg` + 压暗蒙版。
- `index.html`：全部页面内容；`deck.css`：主题、布局、装饰与翻页动画；`deck.js`：缩放/滚轮/键盘/导航。
- 图片已统一整理为英文命名并复制到 `code/presentation/assets/images/`（原 `assets/img/` 未改动、未删除）：
  - `cards/card_<id>.png`（含 `_plus` 升级牌与 `shiv`）
  - `relics/relic_<id>.png`、`enemies/enemy_<id>.png`、`characters/character_<id>.png`
  - `decor/`（banner/panel 边框与图标）、`bg/background.jpg`、`screenshots/game_combat.png`
  - `manifest.json` 记录原文件名 → 英文名映射
- 数据与图表不重算：图表来自 `../assets/charts/*.svg`；文字数字沿用 `docs/展示要点.md` 与原展示页口径；slide 6 为内联 SVG 重绘（同一数据）。

## 图片识别备注

- `先制打击` 图 → `card_sucker_punch.png`（按项目内卡牌 id 对应）；`预备打击` 图 → `card_setup_strike.png`；`打击/防御` 分 Ironclad 与 Silent 两套。
- `异鸟` → `enemy_byrdonis.png`；`珊瑚` → `enemy_coral.png`（数据 id 为 `coral`，Skulking Colony）。
- Fasting 无 StS2 官方图，继续使用文字/自定义标签，不伪造官方图片。
