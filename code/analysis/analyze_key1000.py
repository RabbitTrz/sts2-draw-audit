#!/usr/bin/env python3
"""First-pass Python summaries for the 1000-seed key experiments.

Inputs : sim_data/key1000/results_q1_1000.csv, results_q5_1000.csv, results_relic_1000.csv
Outputs: results/key1000/q1_curves_1000.csv, q1_deck_contrast_1000.csv,
         q5_upgrade_1000.csv, q5_variance_1000.csv, q5_variance_summary_1000.csv,
         relic_table_1000.csv
Also validates that the first 100 seeds (S00000-S00099) reproduce the official
100-seed per-seed results for Q1 and Q5.

This is a fast exploratory summary; formal report numbers can be re-checked
with the Baltamatica scripts on the same raw CSVs.
"""
import csv
import os
from collections import defaultdict

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
KDIR = os.path.join(ROOT, "sim_data", "key1000")
OUT = os.path.join(ROOT, "results", "key1000")
os.makedirs(OUT, exist_ok=True)
B = 1000
RNG = np.random.default_rng(20261214)


def q95(v):
    return float(np.percentile(v, 95))


def boot_mean_ci(v):
    idx = RNG.integers(0, len(v), (B, len(v)))
    bs = v[idx].mean(axis=1)
    return float(np.percentile(bs, 2.5)), float(np.percentile(bs, 97.5))


def read_csv(name):
    return list(csv.DictReader(open(os.path.join(KDIR, name), encoding="utf-8")))


def validate_first100(new_rows, official_path, question_id):
    old = [r for r in csv.DictReader(open(official_path, encoding="utf-8"))
           if r["question_id"] == question_id]
    old_by = {(r["experiment_id"], r["seed"]): r for r in old}
    bad = 0
    checked = 0
    for r in new_rows:
        seed = r["seed"]
        if int(seed[1:]) >= 100:
            continue
        o = old_by.get((r["experiment_id"], seed))
        if o is None:
            continue
        checked += 1
        if (int(r["combat_hp_loss"]) != int(o["combat_hp_loss"]) or
                int(r["turns"]) != int(o["turns"]) or
                int(r["win"]) != int(o["win"])):
            bad += 1
    print(f"validate {question_id}: checked={checked} mismatches={bad}")


# ---------------- Q1 ----------------
def analyze_q1():
    rows = read_csv("results_q1_1000.csv")
    official = os.path.join(ROOT, "sim_data", "final", "results_2026-12-14_official.csv")
    validate_first100(rows, official, "Q1")
    cells = defaultdict(list)
    for r in rows:
        key = (r["experiment_id"], r["deck_id"], r["policy"], int(r["energy"]), int(r["draw"]))
        cells[key].append(r)

    curve_rows = []
    for key in sorted(cells, key=lambda k: (k[2], k[1], k[3], k[4])):
        exp_id, deck, policy, energy, draw = key
        rs = cells[key]
        v = np.array([int(r["combat_hp_loss"]) for r in rs], dtype=float)
        turns = np.array([int(r["turns"]) for r in rs], dtype=float)
        win = np.array([int(r["win"]) for r in rs], dtype=float)
        curve_rows.append({
            "experiment_id": exp_id, "deck_id": deck, "policy": policy,
            "energy": energy, "draw": draw, "n": len(v),
            "hp_mean": f"{v.mean():.6f}", "hp_std": f"{v.std(ddof=1):.6f}",
            "hp_q95": f"{q95(v):.1f}", "turns_mean": f"{turns.mean():.6f}",
            "win_rate": f"{win.mean():.6f}",
        })
    with open(os.path.join(OUT, "q1_curves_1000.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(curve_rows[0].keys()))
        w.writeheader()
        w.writerows(curve_rows)

    # paired Bash vs Twin: twin - bash, same policy/energy/draw/seed
    by_seed = defaultdict(dict)
    for r in rows:
        by_seed[(r["policy"], int(r["energy"]), int(r["draw"]), r["seed"])][r["deck_id"]] = int(r["combat_hp_loss"])
    groups = defaultdict(list)
    for k, d in by_seed.items():
        if "q1_bash" in d and "q1_twin" in d:
            policy, energy, draw, _ = k
            groups[(policy, energy, draw)].append(d["q1_twin"] - d["q1_bash"])
    contrast = []
    for key in sorted(groups):
        policy, energy, draw = key
        v = np.array(groups[key], dtype=float)
        lo, hi = boot_mean_ci(v)
        contrast.append({
            "policy": policy, "energy": energy, "draw": draw, "n_pairs": len(v),
            "mean_delta_twin_minus_bash": f"{v.mean():.6f}",
            "ci_lo": f"{lo:.6f}", "ci_hi": f"{hi:.6f}",
            "delta_sd": f"{v.std(ddof=1):.6f}", "delta_q95": f"{q95(v):.1f}",
        })
    with open(os.path.join(OUT, "q1_deck_contrast_1000.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(contrast[0].keys()))
        w.writeheader()
        w.writerows(contrast)
    print("Q1 cells", len(cells), "rows", len(rows))


# ---------------- Q5 ----------------
def analyze_q5():
    rows = read_csv("results_q5_1000.csv")
    official = os.path.join(ROOT, "sim_data", "final", "results_2026-12-14_official.csv")
    validate_first100(rows, official, "Q5")
    pair = defaultdict(dict)
    for r in rows:
        key = (r["deck_id"], r["enemy_id"], r["policy"], r["seed"])
        pair[key][r["upgrade_variant"]] = r
    layers = defaultdict(list)
    for (deck, enemy, policy, seed), d in pair.items():
        assert "defend" in d and "shrug" in d
        layers[(deck, enemy, policy)].append(d)

    up_rows = []
    var_rows = []
    deck_names = ["q5_base", "q5_atk", "q5_def"]
    enemy_names = ["nibbit", "shrinker_beetle", "seapunk"]
    policy_names = ["aggressive", "defensive", "balanced"]
    for deck in deck_names:
        for enemy in enemy_names:
            for policy in policy_names:
                pairs = layers[(deck, enemy, policy)]
                xd = np.array([int(p["defend"]["combat_hp_loss"]) for p in pairs], dtype=float)
                xs = np.array([int(p["shrug"]["combat_hp_loss"]) for p in pairs], dtype=float)
                delta = xd - xs
                md, ms = xd.mean(), xs.mean()
                dmean = md - ms
                dlo, dhi = boot_mean_ci(delta)
                qd, qs = q95(xd), q95(xs)
                vd, vs = xd.var(ddof=1), xs.var(ddof=1)
                ratio = vd / vs
                rb = np.empty(B)
                for b in range(B):
                    ii = RNG.integers(0, len(xd), len(xd))
                    jj = RNG.integers(0, len(xs), len(xs))
                    vdb = xd[ii].var(ddof=1)
                    vsb = xs[jj].var(ddof=1)
                    rb[b] = vdb / vsb if vsb > 0 else 1.0
                rlo, rhi = np.percentile(rb, [2.5, 97.5])
                sig = int(rhi < 1 or rlo > 1)
                better = "defend" if dmean < 0 else ("shrug" if dmean > 0 else "tie")
                up_rows.append({
                    "deck_id": deck, "enemy_id": enemy, "policy": policy, "n_pairs": len(delta),
                    "hp_mean_defend": f"{md:.6f}", "hp_mean_shrug": f"{ms:.6f}",
                    "delta_hp_mean": f"{dmean:.6f}",
                    "delta_hp_mean_ci_lo": f"{dlo:.6f}", "delta_hp_mean_ci_hi": f"{dhi:.6f}",
                    "delta_hp_std": f"{delta.std(ddof=1):.6f}",
                    "hp_q95_defend": f"{qd:.1f}", "hp_q95_shrug": f"{qs:.1f}",
                    "delta_hp_q95": f"{qd - qs:.1f}",
                    "better_hp_mean": better, "ci_excludes_0": int(dlo > 0 or dhi < 0),
                })
                var_rows.append({
                    "deck_id": deck, "enemy_id": enemy, "policy": policy, "n_pairs": len(delta),
                    "hp_mean_defend": f"{md:.6f}", "hp_mean_shrug": f"{ms:.6f}",
                    "delta_hp_mean": f"{dmean:.6f}",
                    "hp_sd_defend": f"{xd.std(ddof=1):.6f}", "hp_sd_shrug": f"{xs.std(ddof=1):.6f}",
                    "hp_var_defend": f"{vd:.6f}", "hp_var_shrug": f"{vs:.6f}",
                    "var_ratio": f"{ratio:.6f}",
                    "var_ratio_ci_lo": f"{rlo:.6f}", "var_ratio_ci_hi": f"{rhi:.6f}",
                    "var_ratio_sig": sig,
                    "var_lower": "defend" if ratio < 1 else ("shrug" if ratio > 1 else "tie"),
                    "hp_q95_defend": f"{qd:.1f}", "hp_q95_shrug": f"{qs:.1f}",
                    "delta_hp_q95": f"{qd - qs:.1f}",
                    "risk10_defend": f"{(xd > 10).mean():.6f}",
                    "risk10_shrug": f"{(xs > 10).mean():.6f}",
                    "q95_lower": "defend" if qd < qs else ("shrug" if qd > qs else "tie"),
                })

    with open(os.path.join(OUT, "q5_upgrade_1000.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(up_rows[0].keys()))
        w.writeheader()
        w.writerows(up_rows)
    with open(os.path.join(OUT, "q5_variance_1000.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(var_rows[0].keys()))
        w.writeheader()
        w.writerows(var_rows)

    # aggregate summary by policy + all
    summary = []
    by_pol = {p: [r for r in var_rows if r["policy"] == p] for p in policy_names}
    by_pol["all"] = var_rows
    for pol, rs in by_pol.items():
        ratios = [float(r["var_ratio"]) for r in rs]
        summary.append({
            "policy": pol, "n": len(rs),
            "var_defend_lower": sum(1 for r in rs if float(r["var_ratio"]) < 1),
            "var_defend_lower_sig": sum(1 for r in rs if int(r["var_ratio_sig"]) == 1 and float(r["var_ratio"]) < 1),
            "var_shrug_lower_sig": sum(1 for r in rs if int(r["var_ratio_sig"]) == 1 and float(r["var_ratio"]) > 1),
            "var_sig_none": sum(1 for r in rs if int(r["var_ratio_sig"]) == 0),
            "geo_mean_var_ratio": f"{np.exp(np.mean(np.log(ratios))):.6f}",
            "median_var_ratio": f"{np.median(ratios):.6f}",
            "mean_delta_hp": f"{np.mean([float(r['delta_hp_mean']) for r in rs]):.6f}",
            "mean_lower_defend": sum(1 for r in rs if float(r["delta_hp_mean"]) < 0),
            "mean_lower_shrug": sum(1 for r in rs if float(r["delta_hp_mean"]) > 0),
            "q95_lower_defend": sum(1 for r in rs if r["q95_lower"] == "defend"),
            "q95_lower_shrug": sum(1 for r in rs if r["q95_lower"] == "shrug"),
            "q95_equal": sum(1 for r in rs if r["q95_lower"] == "tie"),
            "risk10_lower_defend": sum(1 for r in rs if float(r["risk10_defend"]) < float(r["risk10_shrug"])),
            "risk10_lower_shrug": sum(1 for r in rs if float(r["risk10_defend"]) > float(r["risk10_shrug"])),
        })
    with open(os.path.join(OUT, "q5_variance_summary_1000.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(summary[0].keys()))
        w.writeheader()
        w.writerows(summary)
    print("Q5 layers", len(var_rows), "rows", len(rows))


# ---------------- relic / old Choker tables ----------------
def analyze_relic():
    path = os.path.join(KDIR, "results_relic_1000.csv")
    if not os.path.exists(path):
        print("relic output not ready")
        return
    rows = read_csv("results_relic_1000.csv")
    by_sc = defaultdict(list)
    for r in rows:
        by_sc[r["scenario_id"]].append(r)
    out = []
    for sid in sorted(by_sc):
        rs = by_sc[sid]
        v = np.array([int(r["combat_hp_loss"]) for r in rs], dtype=float)
        turns = np.array([int(r["turns"]) for r in rs], dtype=float)
        out.append({
            "group": rs[0]["group"], "scenario_id": sid, "arm": rs[0]["arm"],
            "deck_id": rs[0]["deck_id"], "enemy_id": rs[0]["enemy_id"],
            "enemy_hp": rs[0]["enemy_hp"], "policy": rs[0]["policy"],
            "n": len(v), "hp_mean": f"{v.mean():.6f}", "hp_sd": f"{v.std(ddof=1):.6f}",
            "hp_var": f"{v.var(ddof=1):.6f}", "hp_q95": f"{q95(v):.1f}",
            "turns_mean": f"{turns.mean():.6f}",
            "win_rate": f"{np.mean([int(r['win']) for r in rs]):.6f}",
        })
    with open(os.path.join(OUT, "relic_table_1000.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(out[0].keys()))
        w.writeheader()
        w.writerows(out)
    print("relic scenarios", len(out), "rows", len(rows))


if __name__ == "__main__":
    for fn, name in [(analyze_q1, "Q1"), (analyze_q5, "Q5"), (analyze_relic, "relic")]:
        if os.path.exists(os.path.join(KDIR, {
            "Q1": "results_q1_1000.csv",
            "Q5": "results_q5_1000.csv",
            "relic": "results_relic_1000.csv",
        }[name])):
            fn()
        else:
            print(name, "not ready")
