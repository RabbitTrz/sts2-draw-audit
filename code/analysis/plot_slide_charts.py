#!/usr/bin/env python3
"""Dark-theme charts for the showcase slides, generated from the 1000-seed
Baltamatica outputs (q1_deck_contrast_1000, q5_upgrade_1000,
interp_choker_contrast)."""
import csv
import os

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RES = os.path.join(ROOT, "results", "key1000")
OUT = os.path.join(ROOT, "code", "presentation", "assets", "charts")
os.makedirs(OUT, exist_ok=True)

BG = "#0b1220"
FG = "#e8eef8"
MUTED = "#a9b7cd"
FAINT = "#7587a3"
GRID = "#f0c67429"
TEAL = "#5eead4"
GOLD = "#f0c674"
ROSE = "#f07178"

plt.rcParams.update({
    "font.family": ["Microsoft YaHei", "SimHei", "DejaVu Sans"],
    "axes.unicode_minus": False,
    "figure.facecolor": BG,
    "axes.facecolor": BG,
    "savefig.facecolor": BG,
    "text.color": FG,
    "axes.labelcolor": MUTED,
    "xtick.color": MUTED,
    "ytick.color": MUTED,
})


def dark_ax(ax):
    ax.grid(True, color=GRID, linewidth=0.8)
    ax.set_axisbelow(True)
    for s in ax.spines.values():
        s.set_color("#f0c67447")


def q1_contrast():
    rows = list(csv.DictReader(open(os.path.join(RES, "q1_deck_contrast_1000.csv"), encoding="utf-8")))
    rows = [r for r in rows if r["policy"] == "balanced"]
    rows.sort(key=lambda r: (int(r["energy"]), int(r["draw"])))
    labels = [f"能量 {r['energy']} / 抽牌 {r['draw']}" for r in rows]
    mean = np.array([float(r["mean_delta_hp"]) for r in rows])
    lo = np.array([float(r["ci_hp_lo"]) for r in rows])
    hi = np.array([float(r["ci_hp_hi"]) for r in rows])
    y = np.arange(len(rows))
    fig, ax = plt.subplots(figsize=(9.2, 5.4), dpi=160)
    ax.axvline(0, color=FAINT, linewidth=1, linestyle="--")
    colors = [TEAL if v < 0 else GOLD for v in mean]
    for yi, m, l, h, c in zip(y, mean, lo, hi, colors):
        ax.plot([l, h], [yi, yi], color=c, linewidth=1.6, alpha=0.85)
        ax.plot([m], [yi], marker="o", color=c, markersize=6)
        ax.text(h + 0.35, yi, f"{m:.2f} [{l:.2f}, {h:.2f}]", va="center", fontsize=8.5, color=MUTED)
    ax.set_yticks(y)
    ax.set_yticklabels(labels, fontsize=9)
    ax.invert_yaxis()
    ax.set_xlabel("配对差 Twin − Bash（HP）", fontsize=9.5)
    ax.set_title("Q1 · 替换 Bash 的配对效应", fontsize=13, loc="left", color=FG, pad=18)
    ax.text(0, 1.015, "均衡策略 · Twin − Bash · n=1000 对/层 · 点=配对均值差，线=95% CI",
            transform=ax.transAxes, fontsize=9, color=MUTED)
    dark_ax(ax)
    ax.set_xlim(min(lo) - 2.5, max(hi) + 9.5)
    fig.tight_layout()
    fig.savefig(os.path.join(OUT, "q1_contrast_balanced.svg"), bbox_inches="tight")
    plt.close(fig)


def q5_mean():
    rows = list(csv.DictReader(open(os.path.join(RES, "q5_upgrade_1000.csv"), encoding="utf-8")))
    policies = ["aggressive", "defensive", "balanced"]
    labels = ["激进策略", "防御策略", "均衡策略"]
    colors = [GOLD, TEAL, "#8ab4f8"]
    fig, ax = plt.subplots(figsize=(9.2, 5.4), dpi=160)
    ax.axhline(0, color=FAINT, linewidth=1, linestyle="--")
    rng = np.random.default_rng(11)
    for i, pol in enumerate(policies):
        rs = [r for r in rows if r["policy"] == pol]
        vals = np.array([float(r["delta_hp_mean"]) for r in rs])
        x = i + rng.uniform(-0.16, 0.16, len(vals))
        ax.scatter(x, vals, s=42, color=colors[i], alpha=0.95, zorder=3)
        ax.hlines(vals.mean(), i - 0.28, i + 0.28, color=FG, linewidth=1.8, zorder=4)
        ax.text(i, 2.05, f"均值 {vals.mean():+.2f}", ha="center", color=colors[i], fontsize=9)
        n_def = sum(1 for v in vals if v < 0)
        ax.text(i, 1.72, f"Defend 更低 {n_def}/9", ha="center", color=MUTED, fontsize=8.5)
    ax.set_xticks(range(3))
    ax.set_xticklabels(labels, fontsize=10)
    ax.set_ylabel("Δ均值 = Defend − Shrug（HP）", fontsize=9.5)
    ax.set_ylim(-3.6, 2.4)
    ax.set_title("Q5 · 同为 +3 格挡，升级选择随策略改变", fontsize=13, loc="left", color=FG, pad=18)
    ax.text(0, 1.015, "Δ均值 = Defend − Shrug（HP）· 每层 n=1000 对 · 青色/负值偏 Defend，琥珀/正值偏 Shrug",
            transform=ax.transAxes, fontsize=9, color=MUTED)
    dark_ax(ax)
    fig.tight_layout()
    fig.savefig(os.path.join(OUT, "q5_mean.svg"), bbox_inches="tight")
    plt.close(fig)


def interp_choker():
    rows = list(csv.DictReader(open(os.path.join(RES, "interp_choker_contrast.csv"), encoding="utf-8")))
    x = np.array([int(r["cloak_copies"]) for r in rows])
    ch = np.array([float(r["delta_mean_choker"]) for r in rows])
    ch_lo = np.array([float(r["delta_mean_choker_lo"]) for r in rows])
    ch_hi = np.array([float(r["delta_mean_choker_hi"]) for r in rows])
    ph = np.array([float(r["delta_mean_philo"]) for r in rows])
    ph_lo = np.array([float(r["delta_mean_philo_lo"]) for r in rows])
    ph_hi = np.array([float(r["delta_mean_philo_hi"]) for r in rows])
    chv = np.array([float(r["delta_var_choker"]) for r in rows])
    phv = np.array([float(r["delta_var_philo"]) for r in rows])

    fig, axes = plt.subplots(1, 2, figsize=(11.2, 4.5), dpi=160)
    for ax in axes:
        dark_ax(ax)
        ax.set_xticks(x)
        ax.set_xticklabels(["0", "1/3", "2/3", "1"])
        ax.set_xlabel("小刀组件比例 λ（0=3×Dash+，1=3×Cloak+）", fontsize=9.2)

    ax = axes[0]
    ax.axhline(0, color=FAINT, linewidth=1, linestyle="--")
    ax.errorbar(x, ch, yerr=[ch - ch_lo, ch_hi - ch], marker="o", color=ROSE,
                capsize=3, linewidth=2, label="Velvet Choker")
    ax.errorbar(x, ph, yerr=[ph - ph_lo, ph_hi - ph], marker="s", color="#8ab4f8",
                capsize=3, linewidth=2, label="Philosopher's Stone")
    for xi, v in zip(x, ch):
        ax.annotate(f"{v:.2f}", (xi, v), textcoords="offset points", xytext=(0, -16),
                    ha="center", fontsize=8.5, color=ROSE)
    for xi, v in zip(x, ph):
        ax.annotate(f"{v:.2f}", (xi, v), textcoords="offset points", xytext=(0, 10),
                    ha="center", fontsize=8.5, color="#8ab4f8")
    ax.set_ylabel("Δ = 使用遗物 − 无遗物（均值）", fontsize=9.2)
    ax.set_title("配对均值差（1000 seeds，95% CI）", fontsize=10, color=FG)
    ax.legend(frameon=False, fontsize=8.5, labelcolor=MUTED)

    ax = axes[1]
    ax.plot(x, chv, marker="o", color=ROSE, linewidth=2, label="Velvet Choker")
    ax.plot(x, phv, marker="s", color="#8ab4f8", linewidth=2, label="Philosopher's Stone")
    for xi, v in zip(x, chv):
        ax.annotate(f"{v:.1f}", (xi, v), textcoords="offset points", xytext=(0, 10),
                    ha="center", fontsize=8.5, color=ROSE)
    for xi, v in zip(x, phv):
        ax.annotate(f"{v:.1f}", (xi, v), textcoords="offset points", xytext=(0, -16),
                    ha="center", fontsize=8.5, color="#8ab4f8")
    ax.set_ylabel("Var(Δ)（配对差方差）", fontsize=9.2)
    ax.set_title("配对差方差（1000 seeds）", fontsize=10, color=FG)
    ax.legend(frameon=False, fontsize=8.5, labelcolor=MUTED)

    fig.suptitle("Choker vs 贤者之石：组成线性插值下的遗物效应（异鸟 90 HP，balanced）",
                 fontsize=12, color=FG)
    fig.tight_layout(rect=[0, 0, 1, 0.94])
    fig.savefig(os.path.join(OUT, "interp_choker.svg"), bbox_inches="tight")
    plt.close(fig)


if __name__ == "__main__":
    q1_contrast()
    q5_mean()
    interp_choker()
    print("wrote dark slide charts to", OUT)
