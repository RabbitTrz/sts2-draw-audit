# 本地素材约定

交付为无游戏图片版本。页面以固定尺寸槽位显示缩写与相邻名称，不请求缺失文件，也不出现破图或控制台错误。主讲将文件放到约定路径后双击 `../open_presentation.cmd`，启动器自动刷新素材目录并打开网页，不需要改代码。也可执行 `python refresh_assets.py` 后直接打开 `index.html`。

- `game/cards/card_<card_id>.png`：卡牌，20 个 ID 见 `assets_manifest.json`。
- `game/relics/relic_<id>.png`：四个必需遗物；Sozu/Ectoplasm 为可选。
- `game/enemies/enemy_<id>.png`：五个敌人。
- `live/live-baseline.png`、`live/live-choker.png`、`live/live-bash.png`：真实 Live 截图；当前为明确标注的占位，未伪造截图。
- `charts/`：从 B 的 CSV 绘制的本地 SVG；由 `render_figures.py` 生成。

图片应保持原纵横比；卡图约 50–80 KB，素材总量建议不超过 2 MB。原图仅本地放置，不提交公开 GitHub。插图者须在 manifest 的 `source` 字段填写真实来源。

Fasting 只用文字标注“StS1 / 自定义 modifier”，不添加伪造的 StS2 官方图片。

Images © Mega Crit; used for non-commercial classroom presentation only; not included in public repository.
