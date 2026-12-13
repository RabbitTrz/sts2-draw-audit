# SimRunner v1

单场战斗、固定敌人脚本、唯一随机源为洗牌种子。

## 文件

- `cards` 不单独建表：v1 使用 `sts2-sim` 已有 Ironclad 卡，映射见 `Program.cs` 的 `SimCatalog.CardTypes`：
  - `strike` = StrikeIronclad
  - `defend` = DefendIronclad
  - `bash` = Bash（2 费，8 伤害 + 2 易伤）
  - `pommel` = PommelStrike（1 费，9 伤害 + 抽 1）
  - `shrug` = ShrugItOff（1 费，8 格挡 + 抽 1）
  - `blood` = Bloodletting（0 费，失 3 HP + 2 能量）
- `enemies.csv`：`id,hp,script`，脚本用 `;` 分隔固定循环，支持 `attack:N`、`block:N`。
- `decks.csv`：`deck_id,card_id,count`。
- `experiments_smoke.csv` / `experiments_full.csv`：由 `make_experiments.py` 生成。
- `results.csv`：运行输出。

## 运行

```sh
cd code/SimRunner
dotnet run -c Release -- --data sim_data --experiments experiments_smoke.csv --out results_smoke.csv
```

全量：

```sh
dotnet run -c Release -- --data sim_data --experiments experiments_full.csv --out results_full.csv
```

## results.csv 字段

`exp_num,exp_id,seed_num,win,hp_loss,turns,bash_draw_turn,energy_wasted,timeout,policy,energy,draw,deck_id,enemy_id`

- `seed_num` 对应的种子字符串是 `S00000`...；同一 seed_num 在不同实验间复用，作为共同随机数。
- `bash_draw_turn = 0` 表示整场没抽到 Bash。
- `timeout = 1` 表示 50 回合内未结束。

## 注意

- 敌人没有随机意图；随机性只来自洗牌。`random` 策略的随机选择是策略内部的确定性种子随机，不属于环境随机。
- v1 使用现有卡；后续做数值定制时，加 `CardModel` 子类并注册到 `SimCatalog.CardTypes`。
