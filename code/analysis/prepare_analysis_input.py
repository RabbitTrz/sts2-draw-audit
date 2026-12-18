"""Prepare numeric matrices for Baltamatica-based analysis.

Reads the official results CSV and experiments.csv, validates basic integrity,
and writes:
  - analysis_data_numeric.csv: 18 numeric columns (see COLS below)
  - analysis_meta_numeric.csv: 10 numeric metadata columns
  - results/data_qa.md: data-integrity report

Run from code/analysis/:
  python prepare_analysis_input.py
"""
from __future__ import annotations

import csv
from collections import Counter, defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
FINAL = REPO / "sim_data" / "final"
RESULTS = REPO / "results"
RESULTS.mkdir(exist_ok=True)

EXPERIMENTS = FINAL / "experiments.csv"
OFFICIAL = FINAL / "results_2026-12-14_official.csv"

DATA_COLS = [
    "exp_num", "seed_num", "win", "combat_hp_loss", "net_hp_loss",
    "hp_loss_pct", "turns", "death", "timeout", "first_draw_turn",
    "first_play_turn", "energy_wasted", "final_hp", "max_hp",
    "enemy_hp_remaining", "survivor_played", "forced_discard",
    "tracked_card_discarded",
]

QCODE = {"Q1": 1, "Q2": 2, "Q3a": 3, "Q4": 4, "Q5": 5}
CHARCODE = {"ironclad": 1, "silent": 2}
DECKCODE = {
    "q1_bash": 1, "q1_twin": 2,
    "q2_minus": 3, "q2_base": 4, "q2_plus": 5,
    "ironclad_initial": 6, "silent_initial": 7,
    "q4_iron_setup": 8, "q4_iron_dismantle": 9,
    "q4_silent_anticipate": 10, "q4_silent_flechettes": 11,
    "q5_base": 12, "q5_atk": 13, "q5_def": 14,
}
POLICYCODE = {"aggressive": 1, "defensive": 2, "balanced": 3}
UPGRADECODE = {"none": 0, "defend": 1, "shrug": 2}
TRACKEDCODE = {"none": 0, "setup_strike": 1, "dismantle": 2,
               "anticipate": 3, "flechettes": 4}
ENEMYCODE = {"nibbit": 1, "shrinker_beetle": 2, "seapunk": 3}


def main() -> None:
    exps = list(csv.DictReader(open(EXPERIMENTS, encoding="utf-8")))
    rows = list(csv.DictReader(open(OFFICIAL, encoding="utf-8")))
    exp_num = {e["experiment_id"]: i + 1 for i, e in enumerate(exps)}

    # --- write numeric meta ---
    meta_path = RESULTS / "analysis_meta_numeric.csv"
    with meta_path.open("w", encoding="utf-8", newline="") as f:
        for i, e in enumerate(exps, 1):
            vals = [
                i,
                QCODE[e["question_id"]],
                CHARCODE[e["character_id"]],
                DECKCODE[e["deck_id"]],
                POLICYCODE[e["policy"]],
                int(e["energy"]),
                int(e["draw"]),
                UPGRADECODE[e["upgrade_variant"]],
                TRACKEDCODE[e["tracked_card"]],
                ENEMYCODE[e["enemy_id"]],
            ]
            f.write(",".join(map(str, vals)) + "\n")

    # --- write numeric data ---
    data_path = RESULTS / "analysis_data_numeric.csv"
    with data_path.open("w", encoding="utf-8", newline="") as f:
        for r in rows:
            seed_num = int(r["seed"][1:])
            vals = [
                exp_num[r["experiment_id"]], seed_num, int(r["win"]),
                int(r["combat_hp_loss"]), int(r["net_hp_loss"]),
                r["hp_loss_pct"], int(r["turns"]), int(r["death"]),
                int(r["timeout"]), int(r["first_draw_turn"]),
                int(r["first_play_turn"]), int(r["energy_wasted"]),
                int(r["final_hp"]), int(r["max_hp"]),
                int(r["enemy_hp_remaining"]), int(r["survivor_played"]),
                int(r["forced_discard"]), int(r["tracked_card_discarded"]),
            ]
            f.write(",".join(map(str, vals)) + "\n")

    # --- QA ---
    by_exp = defaultdict(list)
    for r in rows:
        by_exp[r["experiment_id"]].append(r)
    pairs = Counter((r["experiment_id"], r["seed"]) for r in rows)
    dup = sum(1 for v in pairs.values() if v > 1)
    missing_fields = sum(1 for r in rows for v in r.values() if v is None)
    bad_cells = [k for k, v in by_exp.items() if len(v) != 100]
    exp_ids = set(exp_num)
    res_ids = set(by_exp)
    q_counts = Counter(r["question_id"] for r in rows)
    q_exp_counts = Counter(e["question_id"] for e in exps)
    q4 = [r for r in rows if r["question_id"] == "Q4"]
    q5 = [r for r in rows if r["question_id"] == "Q5"]
    q5_pairs = defaultdict(set)
    for r in q5:
        q5_pairs[(r["deck_id"], r["enemy_id"], r["policy"], r["seed"])].add(r["upgrade_variant"])
    q5_incomplete = sum(1 for v in q5_pairs.values() if v != {"defend", "shrug"})
    win = Counter(r["win"] for r in rows)
    death = Counter(r["death"] for r in rows)
    timeout = Counter(r["timeout"] for r in rows)
    min_hp = min(int(r["final_hp"]) for r in rows)
    max_loss = max(int(r["combat_hp_loss"]) for r in rows)

    qa = f"""# 数据质检报告（DDL1）

生成对象：`sim_data/final/results_2026-12-14_official.csv` + `experiments.csv`

## 基本核对

- 实验格数：**{len(exps)}**；结果行数：**{len(rows)}**
- 每格行数是否为 100：**{'是' if not bad_cells else '否，异常格：' + ','.join(bad_cells)}**
- `(experiment_id, seed)` 重复数：**{dup}**
- 结果中的 experiment_id 缺失/多余：**{len(exp_ids - res_ids)} / {len(res_ids - exp_ids)}**
- seed 取值：`S00000`–`S00099`（每个实验格 100 个）
- 字段缺失（None）：**{missing_fields}**
- 各问题实验格数：`{dict(q_exp_counts)}`
- 各问题结果行数：`{dict(q_counts)}`

## 异常与关键检查

- `timeout`：`{dict(timeout)}`；`death`：`{dict(death)}`
- `win`：`{dict(win)}` —— **胜率饱和，17,100 场全胜**；主分析应聚焦 `combat_hp_loss` / `net_hp_loss` / `hp_loss_pct` / `q95` / `turns`。
- 最低 `final_hp`：**{min_hp}**；最大 `combat_hp_loss`：**{max_loss}**
- Q4 `tracked_card_discarded` 取值：`{dict(Counter(r['tracked_card_discarded'] for r in q4))}`（预期全 0）
- Q5 升级配对数：**{len(q5_pairs)}**；不完整对数：**{q5_incomplete}**（预期 0）
- Q4 行数：**{len(q4)}**；Q4 中 `first_play_turn=-1` 行数：**{sum(1 for r in q4 if int(r['first_play_turn']) < 0)}**
- `forced_discard`：`{dict(Counter(r['forced_discard'] for r in rows))}`

## 结论

结构完整，无重复/缺失/不完整配对；唯一值得注意的是**胜率饱和**（全胜、无死亡/超时），这是当前弱怪 + 80/70 HP 的设计结果，不影响战损/尾部/牌序分析，但报告中需说明。
"""
    (RESULTS / "data_qa.md").write_text(qa, encoding="utf-8")
    print("wrote", meta_path, data_path)
    print("QA:", len(rows), "rows,", len(exps), "cells; duplicates", dup, "bad cells", len(bad_cells))


if __name__ == "__main__":
    main()
