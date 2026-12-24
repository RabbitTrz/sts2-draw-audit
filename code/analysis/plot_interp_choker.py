#!/usr/bin/env python3
"""Plot the 1000-seed Choker / Philosopher's Stone interpolation experiment."""
import csv
import os

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "results", "key1000", "interp_choker_contrast.csv")
OUT = os.path.join(ROOT, "figures", "key1000")
os.makedirs(OUT, exist_ok=True)

plt.rcParams["font.family"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
plt.rcParams["axes.unicode_minus"] = False

rows = list(csv.DictReader(open(SRC, encoding="utf-8")))
x = np.array([int(r["cloak_copies"]) for r in rows])
lam = x / 3.0

ch_mean = np.array([float(r["delta_mean_choker"]) for r in rows])
ch_mean_lo = np.array([float(r["delta_mean_choker_lo"]) for r in rows])
ch_mean_hi = np.array([float(r["delta_mean_choker_hi"]) for r in rows])
ph_mean = np.array([float(r["delta_mean_philo"]) for r in rows])
ph_mean_lo = np.array([float(r["delta_mean_philo_lo"]) for r in rows])
ph_mean_hi = np.array([float(r["delta_mean_philo_hi"]) for r in rows])
ch_var = np.array([float(r["delta_var_choker"]) for r in rows])
ph_var = np.array([float(r["delta_var_philo"]) for r in rows])

colors = {"choker": "#c0392b", "philo": "#2e86c1"}
fig, axes = plt.subplots(1, 2, figsize=(11.2, 4.4), dpi=180)
for ax in axes:
    ax.set_facecolor("white")
    ax.grid(True, color="#e5e7eb", linewidth=0.8)
    ax.set_axisbelow(True)
    for s in ["top", "right"]:
        ax.spines[s].set_visible(False)
    ax.set_xticks(x)
    ax.set_xticklabels(["0", "1/3", "2/3", "1"])
    ax.set_xlabel("小刀组件比例 λ（0 = 3×Dash+，1 = 3×Cloak and Dagger+）")

ax = axes[0]
ax.axhline(0, color="#6b7280", linewidth=1, linestyle="--")
ax.errorbar(x, ch_mean, yerr=[ch_mean - ch_mean_lo, ch_mean_hi - ch_mean],
            marker="o", color=colors["choker"], capsize=3, linewidth=2, label="Velvet Choker")
ax.errorbar(x, ph_mean, yerr=[ph_mean - ph_mean_lo, ph_mean_hi - ph_mean],
            marker="s", color=colors["philo"], capsize=3, linewidth=2, label="Philosopher's Stone")
for xi, v in zip(x, ch_mean):
    ax.annotate(f"{v:.2f}", (xi, v), textcoords="offset points", xytext=(0, -17),
                ha="center", fontsize=9, color=colors["choker"])
for xi, v in zip(x, ph_mean):
    ax.annotate(f"{v:.2f}", (xi, v), textcoords="offset points", xytext=(0, 11),
                ha="center", fontsize=9, color=colors["philo"])
ax.set_ylabel("Δ = 使用遗物 − 无遗物（战损均值，负 = 改善）")
ax.set_title("配对均值差（1000 seeds，95% Bootstrap CI）", fontsize=11)
ax.legend(frameon=False, fontsize=9)

ax = axes[1]
ax.plot(x, ch_var, marker="o", color=colors["choker"], linewidth=2, label="Velvet Choker")
ax.plot(x, ph_var, marker="s", color=colors["philo"], linewidth=2, label="Philosopher's Stone")
for xi, v in zip(x, ch_var):
    ax.annotate(f"{v:.1f}", (xi, v), textcoords="offset points", xytext=(0, -17),
                ha="center", fontsize=9, color=colors["choker"])
for xi, v in zip(x, ph_var):
    ax.annotate(f"{v:.1f}", (xi, v), textcoords="offset points", xytext=(0, 11),
                ha="center", fontsize=9, color=colors["philo"])
ax.set_ylabel("Var(Δ)（配对差方差）")
ax.set_title("配对差方差（1000 seeds）", fontsize=11)
ax.legend(frameon=False, fontsize=9)

fig.suptitle("天鹅绒项圈 vs 贤者之石：组成线性插值下的遗物效应（异鸟 90 HP，balanced）", fontsize=13)
fig.tight_layout(rect=[0, 0, 1, 0.95])
for ext in ["png", "svg"]:
    fig.savefig(os.path.join(OUT, f"interp_choker_philo.{ext}"), bbox_inches="tight")
print("wrote", OUT)
