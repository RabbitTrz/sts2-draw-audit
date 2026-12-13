"""Generate experiment grids for SimRunner.

Usage: python make_experiments.py
"""
from __future__ import annotations

import csv
import itertools
from pathlib import Path

HERE = Path(__file__).resolve().parent


def write_grid(path: Path, policies, energies, draws, decks, enemies, seeds: int) -> None:
    rows = []
    n = 0
    for policy, energy, draw, deck, enemy in itertools.product(
        policies, energies, draws, decks, enemies
    ):
        n += 1
        rows.append(
            {
                "exp_id": f"E{n:04d}",
                "policy": policy,
                "energy": energy,
                "draw": draw,
                "deck_id": deck,
                "enemy_id": enemy,
                "seeds": seeds,
            }
        )

    with path.open("w", encoding="utf-8", newline="") as f:
        writer = csv.DictWriter(
            f,
            fieldnames=["exp_id", "policy", "energy", "draw", "deck_id", "enemy_id", "seeds"],
        )
        writer.writeheader()
        writer.writerows(rows)
    print(f"{path.name}: {len(rows)} experiments, {len(rows) * seeds} runs")


if __name__ == "__main__":
    write_grid(
        HERE / "experiments_smoke.csv",
        policies=["greedy", "heuristic"],
        energies=[2, 4],
        draws=[4, 6],
        decks=["d15", "d25"],
        enemies=["dummy", "burst"],
        seeds=20,
    )
    write_grid(
        HERE / "experiments_full.csv",
        policies=["random", "greedy", "heuristic"],
        energies=[2, 3, 4],
        draws=[4, 5, 6],
        decks=["d15", "d20", "d25"],
        enemies=["dummy", "burst", "tank"],
        seeds=50,
    )
