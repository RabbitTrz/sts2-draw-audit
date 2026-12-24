#!/usr/bin/env python3
"""Encode the 1000-seed interpolation and relic tables into numeric matrices
for Baltamatica: results/key1000/{interp_data_numeric,relic_data_numeric}.csv.
Also writes scenario metadata CSVs used only to join labels after Baltamatica
computes the group statistics.
"""
import csv
import json
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
KDIR = os.path.join(ROOT, "sim_data", "key1000")
OUT = os.path.join(ROOT, "results", "key1000")
os.makedirs(OUT, exist_ok=True)


def encode(spec_name, results_name, numeric_name, scenario_csv):
    spec = json.load(open(os.path.join(KDIR, spec_name), encoding="utf-8"))
    order = {}
    meta = []
    for i, s in enumerate(spec, 1):
        order[s["scenario_id"]] = i
        meta.append({
            "scenario_index": i,
            "group": s.get("group", ""),
            "scenario_id": s["scenario_id"],
            "arm": s.get("arm", ""),
            "deck_id": s.get("deck_id", s["scenario_id"]),
            "enemy_id": s.get("enemy_id", ""),
            "enemy_hp": s.get("enemy_hp", ""),
            "policy": s.get("policy", ""),
        })
    with open(os.path.join(OUT, scenario_csv), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(meta[0].keys()))
        w.writeheader()
        w.writerows(meta)
    rows = list(csv.DictReader(open(os.path.join(KDIR, results_name), encoding="utf-8")))
    out = []
    for r in rows:
        idx = order[r["scenario_id"]]
        out.append((
            idx,
            int(r["seed"][1:]),
            int(r["win"]),
            int(r["combat_hp_loss"]),
            int(r["net_hp_loss"]),
            int(r["turns"]),
        ))
    out.sort(key=lambda x: (x[0], x[1]))
    with open(os.path.join(OUT, numeric_name), "w", encoding="utf-8", newline="") as f:
        for row in out:
            f.write(",".join(map(str, row)) + "\n")
    print(numeric_name, len(out), "rows,", len(meta), "scenarios")


if __name__ == "__main__":
    encode("interp_choker_philo_spec.json", "results_interp_1000.csv",
           "interp_data_numeric.csv", "interp_scenarios.csv")
    encode("relic_tables_spec.json", "results_relic_1000.csv",
           "relic_data_numeric.csv", "relic_scenarios.csv")
