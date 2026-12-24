#!/usr/bin/env python3
"""Encode the 1000-seed Q1/Q5 results into numeric matrices for Baltamatica.

Inputs : sim_data/key1000/experiments_q1q5_1000.csv
         sim_data/key1000/results_q1_1000.csv
         sim_data/key1000/results_q5_1000.csv
Outputs: results/key1000/analysis_data_numeric.csv
         results/key1000/analysis_meta_numeric.csv
Same column layout / coding as the original 100-seed prepare_analysis_input.py,
so the adapted Baltamatica scripts (run_*_1000.m) use the exact same logic.
"""
import csv
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
KDIR = os.path.join(ROOT, "sim_data", "key1000")
OUT = os.path.join(ROOT, "results", "key1000")
os.makedirs(OUT, exist_ok=True)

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
ENEMYCODE = {"nibbit": 1, "shrinker_beetle": 2, "seapunk": 3,
             "byrdonis": 4, "coral": 5}


def main():
    exps = list(csv.DictReader(open(os.path.join(KDIR, "experiments_q1q5_1000.csv"),
                                    encoding="utf-8")))
    exp_num = {e["experiment_id"]: i + 1 for i, e in enumerate(exps)}
    print("experiments", len(exps))

    meta_path = os.path.join(OUT, "analysis_meta_numeric.csv")
    with open(meta_path, "w", encoding="utf-8", newline="") as f:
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

    rows = []
    for name in ["results_q1_1000.csv", "results_q5_1000.csv"]:
        rows.extend(csv.DictReader(open(os.path.join(KDIR, name), encoding="utf-8")))
    rows.sort(key=lambda r: (exp_num[r["experiment_id"]], int(r["seed"][1:])))
    data_path = os.path.join(OUT, "analysis_data_numeric.csv")
    with open(data_path, "w", encoding="utf-8", newline="") as f:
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
    print("rows", len(rows), "->", meta_path, data_path)


if __name__ == "__main__":
    main()
