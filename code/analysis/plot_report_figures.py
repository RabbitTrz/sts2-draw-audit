#!/usr/bin/env python3
"""Generate report-ready (light theme) figures from the 1000-seed key results."""
import csv
import os
import shutil

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
KRES = os.path.join(ROOT, "results", "key1000")
OUT = os.path.join(ROOT, "figures", "report")
os.makedirs(OUT, exist_ok=True)

plt.rcParams["font.family"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
plt.rcParams["axes.unicode_minus"] = False
plt.rcParams["figure.facecolor"] = "white"
plt.rcParams["axes.facecolor"] = "white"

C_BASH = "#c0392b"
C_TWIN = "#2e86c1"
C_AGGR = "#d35400"
C_DEF = "#1e8449"
C_BAL = "#2e86c1"


def style(ax):
    ax.grid(True, color="#e5e7eb", linewidth=0.8)
    ax.set_axisbelow(True)
    for s in ["top", "right"]:
        ax.spines[s].set_visible(False)


def q1_figure():
    curves = list(csv.DictReader(open(os.path.join(KRES, "q1_curves_1000.csv"), encoding="utf-8")))
    contrast = list(csv.DictReader(open(os.path.join(KRES, "q1_deck_contrast_1000.csv"), encoding="utf-8")))
    mean = {}
    for r in curves:
        if r["policy"] == "balanced" and r["draw"] == "5":
            mean[(r["deck_id"], int(r["energy"]))] = float(r["hp_mean"])
    xs = np.array([2, 3, 4])
    bash = [mean[("q1_bash", e)] for e in xs]
    twin = [mean[("q1_twin", e)] for e in xs]

    fig, axes = plt.subplots(1, 2, figsize=(11.2, 4.3), dpi=180)
    ax = axes[0]
    style(ax)
    ax.plot(xs, bash, marker="o", color=C_BASH, linewidth=2, label="Bash（2 费）")
    ax.plot(xs, twin, marker="s", color=C_TWIN, linewidth=2, label="TwinStrike（1 费）")
    for xi, v in zip(xs, bash):
        ax.annotate(f"{v:.2f}", (xi, v), textcoords="offset points", xytext=(0, 10),
                    ha="center", fontsize=9, color=C_BASH)
    for xi, v in zip(xs, twin):
        ax.annotate(f"{v:.2f}", (xi, v), textcoords="offset points", xytext=(0, -16),
                    ha="center", fontsize=9, color=C_TWIN)
    ax.set_xticks(xs)
    ax.set_xlabel("每回合能量")
    ax.set_ylabel("平均战损 combat_hp_loss")
    ax.set_title("能量悬崖：Balanced / Seapunk / 抽 5（1000 seeds）", fontsize=10.5)
    ax.legend(frameon=False, fontsize=9)

    ax = axes[1]
    style(ax)
    ax.axhline(0, color="#6b7280", linewidth=1, linestyle="--")
    colors = {4: "#7d3c98", 5: "#2e86c1", 6: "#117a65"}
    for draw in [4, 5, 6]:
        rs = sorted([r for r in contrast if r["policy"] == "balanced" and int(r["draw"]) == draw],
                    key=lambda r: int(r["energy"]))
        ex = np.array([int(r["energy"]) for r in rs])
        y = np.array([float(r["mean_delta_hp"]) for r in rs])
        lo = np.array([float(r["ci_hp_lo"]) for r in rs])
        hi = np.array([float(r["ci_hp_hi"]) for r in rs])
        ax.errorbar(ex, y, yerr=[y - lo, hi - y], marker="o", capsize=3,
                    linewidth=1.8, color=colors[draw], label=f"抽 {draw}")
    ax.set_xticks(xs)
    ax.set_xlabel("每回合能量")
    ax.set_ylabel("配对差：TwinStrike − Bash")
    ax.set_title("控制组配对差（Balanced，1000 seeds，95% CI）", fontsize=10.5)
    ax.legend(frameon=False, fontsize=9)

    fig.suptitle("Q1 能量悬崖与 Bash vs TwinStrike 控制组", fontsize=12.5)
    fig.tight_layout(rect=[0, 0, 1, 0.94])
    for ext in ["png", "svg"]:
        fig.savefig(os.path.join(OUT, f"fig_q1_energy_context.{ext}"), bbox_inches="tight")
    plt.close(fig)


def q5_figure():
    up = list(csv.DictReader(open(os.path.join(KRES, "q5_upgrade_1000.csv"), encoding="utf-8")))
    var = list(csv.DictReader(open(os.path.join(KRES, "q5_variance_1000.csv"), encoding="utf-8")))
    policies = ["aggressive", "defensive", "balanced"]
    pcolors = {"aggressive": C_AGGR, "defensive": C_DEF, "balanced": C_BAL}
    plabels = {"aggressive": "aggressive（激进）", "defensive": "defensive（防御）",
               "balanced": "balanced（均衡）"}

    fig, axes = plt.subplots(1, 2, figsize=(11.2, 4.5), dpi=180)
    rng = np.random.default_rng(7)

    ax = axes[0]
    style(ax)
    ax.axhline(0, color="#6b7280", linewidth=1, linestyle="--")
    for i, pol in enumerate(policies):
        rs = [r for r in up if r["policy"] == pol]
        vals = np.array([float(r["delta_hp_mean"]) for r in rs])
        jitter = rng.uniform(-0.16, 0.16, len(vals))
        ax.scatter(i + jitter, vals, s=28, color=pcolors[pol], alpha=0.85, zorder=3)
        ax.hlines(vals.mean(), i - 0.26, i + 0.26, color="black", linewidth=1.6, zorder=4)
        n_def = sum(1 for v in vals if v < 0)
        ax.text(i, ax.get_ylim()[1] if False else 2.1, f"Defend 更低 {n_def}/9",
                ha="center", fontsize=9)
    ax.set_xticks(range(3))
    ax.set_xticklabels([plabels[p] for p in policies], fontsize=9)
    ax.set_ylabel("Δ均值：升级 Defend − 升级 Shrug")
    ax.set_title("均值方向随策略翻转（27 层，1000 seeds）", fontsize=10.5)
    ax.set_ylim(-3.6, 2.4)

    ax = axes[1]
    style(ax)
    ax.axhline(1, color="#6b7280", linewidth=1, linestyle="--")
    for i, pol in enumerate(policies):
        rs = [r for r in var if r["policy"] == pol]
        ratios = np.array([float(r["var_ratio"]) for r in rs])
        lo = np.array([float(r["var_ratio_ci_lo"]) for r in rs])
        hi = np.array([float(r["var_ratio_ci_hi"]) for r in rs])
        jitter = np.linspace(-0.2, 0.2, len(rs))
        ax.errorbar(i + jitter, ratios, yerr=[ratios - lo, hi - ratios],
                    fmt="o", capsize=2.5, markersize=5, color=pcolors[pol], alpha=0.85)
        geo = np.exp(np.mean(np.log(ratios)))
        ax.hlines(geo, i - 0.28, i + 0.28, color="black", linewidth=1.6, zorder=4)
        ax.text(i, 2.55, f"几何均值 {geo:.2f}", ha="center", fontsize=9)
    ax.set_yscale("log")
    ax.set_yticks([0.5, 0.75, 1.0, 1.5, 2.0])
    ax.set_yticklabels(["0.5", "0.75", "1.0", "1.5", "2.0"])
    ax.set_xticks(range(3))
    ax.set_xticklabels([plabels[p] for p in policies], fontsize=9)
    ax.set_ylabel("方差比：Defend / Shrug（对数轴）")
    ax.set_title("方差比与 95% Bootstrap CI（<1 表示 Defend 方差更低）", fontsize=10.5)
    ax.set_ylim(0.35, 3.3)

    fig.suptitle("Q5 升级选择：结果依赖玩家策略与统计量（1000 seeds）", fontsize=12.5)
    fig.tight_layout(rect=[0, 0, 1, 0.94])
    for ext in ["png", "svg"]:
        fig.savefig(os.path.join(OUT, f"fig_q5_ai_dependency.{ext}"), bbox_inches="tight")
    plt.close(fig)


def copy_choker():
    for ext in ["png", "svg"]:
        src = os.path.join(ROOT, "figures", "key1000", f"interp_choker_philo.{ext}")
        dst = os.path.join(OUT, f"fig_choker_interp.{ext}")
        shutil.copyfile(src, dst)


if __name__ == "__main__":
    q1_figure()
    q5_figure()
    copy_choker()
    print("wrote", OUT)
