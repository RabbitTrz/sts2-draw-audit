#!/usr/bin/env python3
"""Analyze the 1000-seed Choker / Philosopher's Stone interpolation experiment.

Input : sim_data/key1000/results_interp_1000.csv
Output: results/key1000/interp_choker_*.csv
Uses paired seeds (same S00000-S00999 in all arms) and paired bootstrap CIs.
"""
import csv
import os
from collections import defaultdict

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
IN = os.path.join(ROOT, "sim_data", "key1000", "results_interp_1000.csv")
OUT = os.path.join(ROOT, "results", "key1000")
os.makedirs(OUT, exist_ok=True)

MIX_ORDER = ["interp_m0", "interp_m1", "interp_m2", "interp_m3"]
ARMS = ["none", "choker", "philo"]
B = 4000
RNG = np.random.default_rng(20261224)


def q95(v):
    return float(np.percentile(v, 95))


def boot_mean_ci(v):
    idx = RNG.integers(0, len(v), (B, len(v)))
    bs = v[idx].mean(axis=1)
    return float(np.percentile(bs, 2.5)), float(np.percentile(bs, 97.5))


def boot_var_ci(v):
    idx = RNG.integers(0, len(v), (B, len(v)))
    bs = v[idx].var(axis=1, ddof=1)
    return float(np.percentile(bs, 2.5)), float(np.percentile(bs, 97.5))


def boot_mean_diff_ci(x, y):
    idx = RNG.integers(0, len(x), (B, len(x)))
    bs = (x[idx] - y[idx]).mean(axis=1)
    return float(np.percentile(bs, 2.5)), float(np.percentile(bs, 97.5))


def boot_var_ratio_ci(x, y):
    idx = RNG.integers(0, len(x), (B, len(x)))
    bs = x[idx].var(axis=1, ddof=1) / y[idx].var(axis=1, ddof=1)
    return float(np.percentile(bs, 2.5)), float(np.percentile(bs, 97.5))


def read_rows():
    rows = list(csv.DictReader(open(IN, encoding="utf-8")))
    data = defaultdict(dict)
    for r in rows:
        data[(r["deck_id"], r["seed"])][r["arm"]] = int(r["combat_hp_loss"])
    # QA: 1000 seeds per arm/mix, same seed sets across arms
    seeds = sorted({s for _, s in data})
    assert len(seeds) == 1000 and seeds[0] == "S00000" and seeds[-1] == "S00999"
    for mix in MIX_ORDER:
        for s in seeds:
            assert set(data[(mix, s)]) == set(ARMS), (mix, s, data[(mix, s)])
    wins = sum(int(r["win"]) for r in rows)
    deaths = sum(int(r["death"]) for r in rows)
    timeouts = sum(int(r["timeout"]) for r in rows)
    print(f"rows={len(rows)} mixes={len(MIX_ORDER)} seeds={len(seeds)} "
          f"wins={wins} deaths={deaths} timeouts={timeouts}")
    return data, seeds


def main():
    data, seeds = read_rows()
    arm_rows = []
    contrast_rows = []
    for k, mix in enumerate(MIX_ORDER):
        lam = k / 3.0
        arr = {a: np.array([data[(mix, s)][a] for s in seeds], dtype=float) for a in ARMS}
        dc = arr["choker"] - arr["none"]
        dp = arr["philo"] - arr["none"]
        for arm in ARMS:
            v = arr[arm]
            rec = {
                "mix_index": k,
                "mix_id": mix,
                "dash_copies": 3 - k,
                "cloak_copies": k,
                "lambda_cloak": f"{lam:.6f}",
                "arm": arm,
                "n": len(v),
                "mean_hp_loss": f"{v.mean():.4f}",
                "sd_hp_loss": f"{v.std(ddof=1):.4f}",
                "var_hp_loss": f"{v.var(ddof=1):.4f}",
                "q95_hp_loss": f"{q95(v):.1f}",
            }
            if arm != "none":
                d = dc if arm == "choker" else dp
                mlo, mhi = boot_mean_ci(d)
                vlo, vhi = boot_var_ci(d)
                rec.update({
                    "mean_delta_vs_none": f"{d.mean():.4f}",
                    "mean_delta_ci_lo": f"{mlo:.4f}",
                    "mean_delta_ci_hi": f"{mhi:.4f}",
                    "sd_delta_vs_none": f"{d.std(ddof=1):.4f}",
                    "var_delta_vs_none": f"{d.var(ddof=1):.4f}",
                    "var_delta_ci_lo": f"{vlo:.4f}",
                    "var_delta_ci_hi": f"{vhi:.4f}",
                    "q95_delta_vs_none": f"{q95(d):.1f}",
                })
            arm_rows.append(rec)

        md = dc.mean() - dp.mean()
        md_lo, md_hi = boot_mean_diff_ci(dc, dp)
        vrd = dc.var(ddof=1) / dp.var(ddof=1)
        vrd_lo, vrd_hi = boot_var_ratio_ci(dc, dp)
        vrr = arr["choker"].var(ddof=1) / arr["philo"].var(ddof=1)
        vrr_lo, vrr_hi = boot_var_ratio_ci(arr["choker"], arr["philo"])
        contrast_rows.append({
            "mix_index": k,
            "mix_id": mix,
            "dash_copies": 3 - k,
            "cloak_copies": k,
            "lambda_cloak": f"{lam:.6f}",
            "mean_none": f"{arr['none'].mean():.4f}",
            "mean_choker": f"{arr['choker'].mean():.4f}",
            "mean_philo": f"{arr['philo'].mean():.4f}",
            "sd_choker": f"{arr['choker'].std(ddof=1):.4f}",
            "sd_philo": f"{arr['philo'].std(ddof=1):.4f}",
            "var_choker": f"{arr['choker'].var(ddof=1):.4f}",
            "var_philo": f"{arr['philo'].var(ddof=1):.4f}",
            "q95_none": f"{q95(arr['none']):.1f}",
            "q95_choker": f"{q95(arr['choker']):.1f}",
            "q95_philo": f"{q95(arr['philo']):.1f}",
            "delta_mean_choker": f"{dc.mean():.4f}",
            "delta_mean_choker_lo": f"{boot_mean_ci(dc)[0]:.4f}",
            "delta_mean_choker_hi": f"{boot_mean_ci(dc)[1]:.4f}",
            "delta_mean_philo": f"{dp.mean():.4f}",
            "delta_mean_philo_lo": f"{boot_mean_ci(dp)[0]:.4f}",
            "delta_mean_philo_hi": f"{boot_mean_ci(dp)[1]:.4f}",
            "delta_mean_choker_minus_philo": f"{md:.4f}",
            "delta_mean_diff_lo": f"{md_lo:.4f}",
            "delta_mean_diff_hi": f"{md_hi:.4f}",
            "delta_var_choker": f"{dc.var(ddof=1):.4f}",
            "delta_var_philo": f"{dp.var(ddof=1):.4f}",
            "delta_var_ratio_choker_over_philo": f"{vrd:.4f}",
            "delta_var_ratio_lo": f"{vrd_lo:.4f}",
            "delta_var_ratio_hi": f"{vrd_hi:.4f}",
            "raw_var_ratio_choker_over_philo": f"{vrr:.4f}",
            "raw_var_ratio_lo": f"{vrr_lo:.4f}",
            "raw_var_ratio_hi": f"{vrr_hi:.4f}",
            "delta_q95_choker": f"{q95(dc):.1f}",
            "delta_q95_philo": f"{q95(dp):.1f}",
        })

    arm_fields = list(arm_rows[0].keys())
    for row in arm_rows:
        for key in row:
            if key not in arm_fields:
                arm_fields.append(key)
    with open(os.path.join(OUT, "interp_choker_arm_summary.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=arm_fields)
        w.writeheader()
        w.writerows(arm_rows)
    with open(os.path.join(OUT, "interp_choker_contrast.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(contrast_rows[0].keys()))
        w.writeheader()
        w.writerows(contrast_rows)

    # Endpoint linear-interpolation check on delta means (M0 + M3 endpoints)
    check = []
    for k, mix in enumerate(MIX_ORDER):
        if k in (0, 3):
            continue
        a = k / 3.0
        for arm, dkey in [("choker", "delta_mean_choker"), ("philo", "delta_mean_philo")]:
            actual = float(contrast_rows[k][dkey])
            y0 = float(contrast_rows[0][dkey])
            y3 = float(contrast_rows[3][dkey])
            pred = y0 + a * (y3 - y0)
            check.append({
                "mix_index": k,
                "mix_id": mix,
                "lambda_cloak": f"{a:.6f}",
                "arm": arm,
                "actual_delta_mean": f"{actual:.4f}",
                "endpoint_linear_pred": f"{pred:.4f}",
                "error_pred_minus_actual": f"{pred - actual:.4f}",
            })
    with open(os.path.join(OUT, "interp_choker_linear_check.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(check[0].keys()))
        w.writeheader()
        w.writerows(check)

    # OLS fits (mean and variance of paired delta vs lambda)
    xs = np.array([0.0, 1 / 3, 2 / 3, 1.0])
    fits = []
    for arm in ["choker", "philo"]:
        for metric in ["delta_mean", "delta_var"]:
            ys = []
            for row in contrast_rows:
                if metric == "delta_mean":
                    ys.append(float(row[f"delta_mean_{arm}"]))
                else:
                    ys.append(float(row[f"delta_var_{arm}"]))
            ys = np.array(ys)
            slope, intercept = np.polyfit(xs, ys, 1)
            pred = intercept + slope * xs
            ss_res = float(((ys - pred) ** 2).sum())
            ss_tot = float(((ys - ys.mean()) ** 2).sum())
            fits.append({
                "arm": arm,
                "metric": metric,
                "slope_per_lambda": f"{slope:.4f}",
                "intercept": f"{intercept:.4f}",
                "r2_linear": f"{(1 - ss_res / ss_tot) if ss_tot else 0:.4f}",
                "values_m0_m1_m2_m3": ";".join(f"{v:.4f}" for v in ys),
            })
    with open(os.path.join(OUT, "interp_choker_linear_fit.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(fits[0].keys()))
        w.writeheader()
        w.writerows(fits)

    print("wrote", OUT)


if __name__ == "__main__":
    main()
