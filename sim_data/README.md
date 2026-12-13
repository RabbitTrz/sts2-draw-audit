# sim_data

- `prototype/`：当前原型数据与 smoke 结果，用于跑通链路、验收需求文档 A。
  - 敌人是脚本化的 dummy/burst/tank，不是最终实际敌人；
  - 玩家是自定义 50 HP 角色，不是最终 Ironclad/Silent；
  - AI 是旧的 Greedy/Heuristic，不是最终 Aggressive/Defensive/Balanced；
  - 仅用于开发与验收，不作为最终实验结论。
- `final/`：正式实验数据，按 `docs/全实验方案.md` 生成后再放入。
- 所有 CSV 使用 ASCII 表头；不要写 `#` 注释行（北太天元 `readtable` 会读错）。
