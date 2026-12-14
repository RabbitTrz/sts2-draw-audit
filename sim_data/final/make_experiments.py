import csv
from pathlib import Path

OUT = Path(__file__).resolve().parent
FIELDS = [
    "experiment_id", "question_id", "character_id", "deck_id", "enemy_id",
    "policy", "energy", "draw", "upgrade_variant", "tracked_card", "seeds",
]
POLICIES = ("aggressive", "defensive", "balanced")
ENEMIES = ("nibbit", "shrinker_beetle", "seapunk")
rows = []


def add(question, character, deck, enemy, policy, energy=3, draw=5,
        upgrade="none", tracked="none"):
    rows.append({
        "experiment_id": f"E{len(rows) + 1:04d}",
        "question_id": question,
        "character_id": character,
        "deck_id": deck,
        "enemy_id": enemy,
        "policy": policy,
        "energy": energy,
        "draw": draw,
        "upgrade_variant": upgrade,
        "tracked_card": tracked,
        "seeds": 100,
    })


for deck in ("q1_bash", "q1_twin"):
    for energy in (2, 3, 4):
        for draw in (4, 5, 6):
            for policy in POLICIES:
                add("Q1", "ironclad", deck, "seapunk", policy, energy, draw)

for deck in ("q2_minus", "q2_base", "q2_plus"):
    for policy in POLICIES:
        add("Q2", "silent", deck, "seapunk", policy)

for character, deck in (("ironclad", "ironclad_initial"), ("silent", "silent_initial")):
    for enemy in ENEMIES:
        for policy in POLICIES:
            add("Q3a", character, deck, enemy, policy)

q4 = (
    ("ironclad", "q4_iron_setup", "setup_strike"),
    ("ironclad", "q4_iron_dismantle", "dismantle"),
    ("silent", "q4_silent_anticipate", "anticipate"),
    ("silent", "q4_silent_flechettes", "flechettes"),
)
for character, deck, tracked in q4:
    for enemy in ENEMIES:
        for policy in POLICIES:
            add("Q4", character, deck, enemy, policy, tracked=tracked)

for deck in ("q5_base", "q5_atk", "q5_def"):
    for upgrade in ("defend", "shrug"):
        for enemy in ENEMIES:
            for policy in POLICIES:
                add("Q5", "ironclad", deck, enemy, policy, upgrade=upgrade)

assert len(rows) == 171
assert sum(row["seeds"] for row in rows) == 17100
with (OUT / "experiments.csv").open("w", newline="", encoding="utf-8") as handle:
    writer = csv.DictWriter(handle, fieldnames=FIELDS, lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)

smoke = [rows[0], rows[53], rows[54], rows[62], rows[63], rows[80],
         rows[81], rows[116], rows[117], rows[152], rows[153], rows[170]]
for index, row in enumerate(smoke, 1):
    row = dict(row)
    row["experiment_id"] = f"S{index:03d}"
    row["seeds"] = 2
    smoke[index - 1] = row
with (OUT / "experiments_smoke.csv").open("w", newline="", encoding="utf-8") as handle:
    writer = csv.DictWriter(handle, fieldnames=FIELDS, lineterminator="\n")
    writer.writeheader()
    writer.writerows(smoke)
