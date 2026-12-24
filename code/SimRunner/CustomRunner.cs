using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimRunner;

/// <summary>
/// Runs custom scenarios (custom decks/upgrades/modifiers, arbitrary seed counts)
/// through the same RunOneAsync path as the live demo. Used for the 1000-seed
/// key experiments and the Choker / Philosopher's Stone interpolation experiment.
/// </summary>
public static class CustomRunner
{
    public sealed class Scenario
    {
        [JsonPropertyName("scenario_id")] public string ScenarioId { get; set; } = "";
        [JsonPropertyName("group")] public string Group { get; set; } = "";
        [JsonPropertyName("arm")] public string Arm { get; set; } = "";
        [JsonPropertyName("character_id")] public string CharacterId { get; set; } = "silent";
        [JsonPropertyName("deck_id")] public string? DeckId { get; set; }
        [JsonPropertyName("deck")] public Dictionary<string, int>? Deck { get; set; }
        [JsonPropertyName("upgrades")] public Dictionary<string, int>? Upgrades { get; set; }
        [JsonPropertyName("enemy_id")] public string EnemyId { get; set; } = "byrdonis";
        [JsonPropertyName("enemy_hp")] public int? EnemyHp { get; set; }
        [JsonPropertyName("policy")] public string Policy { get; set; } = "balanced";
        [JsonPropertyName("energy")] public int Energy { get; set; } = 3;
        [JsonPropertyName("draw")] public int Draw { get; set; } = 5;
        [JsonPropertyName("modifiers")] public List<DemoModifier>? Modifiers { get; set; }
        [JsonPropertyName("seeds")] public int Seeds { get; set; } = 1000;
        [JsonPropertyName("seed_start")] public int SeedStart { get; set; } = 0;
    }

    private const string Header =
        "group,scenario_id,arm,seed,character_id,deck_id,enemy_id,enemy_hp,policy," +
        "input_energy,input_draw,effective_energy,effective_draw,upgrades,modifiers,win," +
        "combat_hp_loss,net_hp_loss,hp_loss_pct,turns,death,timeout,energy_wasted," +
        "final_hp,max_hp,enemy_hp_remaining,first_draw_turn,first_play_turn";

    public static async Task<int> RunAsync(string specPath, string outPath, int maxTurns)
    {
        string json = File.ReadAllText(specPath, Encoding.UTF8);
        List<Scenario>? scenarios = JsonSerializer.Deserialize<List<Scenario>>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (scenarios is null || scenarios.Count == 0)
            throw new InvalidOperationException($"No scenarios in {specPath}.");

        string fullOut = Path.GetFullPath(outPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullOut)!);
        DateTimeOffset started = DateTimeOffset.Now;
        int totalRuns = scenarios.Sum(s => s.Seeds);
        int done = 0;

        using var writer = new StreamWriter(fullOut, false, new UTF8Encoding(false));
        writer.WriteLine(Header);
        foreach (Scenario scenario in scenarios)
        {
            if (scenario.Seeds < 1)
                throw new InvalidOperationException($"{scenario.ScenarioId}: seeds must be positive.");
            if (scenario.Policy is not ("aggressive" or "defensive" or "balanced"))
                throw new InvalidOperationException($"{scenario.ScenarioId}: invalid policy '{scenario.Policy}'.");
            if (!Program.CurrentEnemies.ContainsKey(scenario.EnemyId))
                throw new InvalidOperationException($"{scenario.ScenarioId}: unknown enemy '{scenario.EnemyId}'.");

            DemoModifiers modifiers = ToModifiers(scenario.Modifiers);
            Dictionary<string, int>? deck = scenario.Deck is null
                ? null
                : new Dictionary<string, int>(scenario.Deck, StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int>? upgrades = scenario.Upgrades is null
                ? null
                : new Dictionary<string, int>(scenario.Upgrades, StringComparer.OrdinalIgnoreCase);
            var demo = new DemoConfig(deck, upgrades, scenario.EnemyHp, modifiers, null);
            var spec = new ExperimentSpec(
                0,
                scenario.ScenarioId,
                "CUSTOM",
                scenario.CharacterId,
                scenario.DeckId ?? scenario.ScenarioId,
                scenario.EnemyId,
                scenario.Policy.ToLowerInvariant(),
                scenario.Energy,
                scenario.Draw,
                "none",
                "none",
                scenario.Seeds);

            for (int i = 0; i < scenario.Seeds; i++)
            {
                int seedNum = scenario.SeedStart + i;
                string seed = $"S{seedNum:D5}";
                RunResult result = await Program.RunOneAsync(spec, seed, maxTurns, demo);
                WriteRow(writer, scenario, result, modifiers, upgrades, seed);
                done++;
            }

            writer.Flush();
            Console.WriteLine(
                $"custom {scenario.ScenarioId}: {scenario.Seeds} rows ({done}/{totalRuns})");
        }

        writer.Flush();
        Console.WriteLine(
            $"done: {fullOut} ({totalRuns} rows, {(DateTimeOffset.Now - started).TotalSeconds:0.0}s)");
        return 0;
    }

    private static DemoModifiers ToModifiers(List<DemoModifier>? raw)
    {
        int energy = 0, draw = 0, strength = 0, dexterity = 0, enemyStrength = 0, maxCards = 0;
        foreach (DemoModifier? modifier in raw ?? Enumerable.Empty<DemoModifier>())
        {
            if (modifier is null) continue;
            string type = (modifier.Type ?? "")
                .Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
            int amount = modifier.Amount;
            switch (type)
            {
                case "energy": energy += amount; break;
                case "draw": draw += amount; break;
                case "strength":
                case "player_strength": strength += amount; break;
                case "dexterity":
                case "player_dexterity": dexterity += amount; break;
                case "enemy_strength": enemyStrength += amount; break;
                case "max_cards":
                case "max_cards_per_turn": maxCards = maxCards == 0 ? amount : Math.Min(maxCards, amount); break;
                default: throw new InvalidOperationException($"Unknown modifier type '{modifier.Type}'.");
            }
        }

        return new DemoModifiers(energy, draw, strength, dexterity, enemyStrength, maxCards);
    }

    private static void WriteRow(
        StreamWriter writer,
        Scenario scenario,
        RunResult result,
        DemoModifiers modifiers,
        Dictionary<string, int>? upgrades,
        string seed)
    {
        string modifierText = string.Join(";", new[]
        {
            modifiers.EnergyDelta != 0 ? $"energy={modifiers.EnergyDelta}" : null,
            modifiers.DrawDelta != 0 ? $"draw={modifiers.DrawDelta}" : null,
            modifiers.Strength != 0 ? $"strength={modifiers.Strength}" : null,
            modifiers.Dexterity != 0 ? $"dexterity={modifiers.Dexterity}" : null,
            modifiers.EnemyStrength != 0 ? $"enemy_strength={modifiers.EnemyStrength}" : null,
            modifiers.MaxCardsPerTurn != 0 ? $"max_cards={modifiers.MaxCardsPerTurn}" : null,
        }.Where(s => s is not null));
        string upgradeText = upgrades is null
            ? ""
            : string.Join(";", upgrades.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => $"{kv.Key}={kv.Value}"));
        string[] values =
        [
            scenario.Group, scenario.ScenarioId, scenario.Arm, seed,
            scenario.CharacterId, scenario.DeckId ?? scenario.ScenarioId,
            scenario.EnemyId, scenario.EnemyHp?.ToString(CultureInfo.InvariantCulture) ?? "",
            scenario.Policy, I(scenario.Energy), I(scenario.Draw),
            I(scenario.Energy + modifiers.EnergyDelta), I(scenario.Draw + modifiers.DrawDelta),
            Escape(upgradeText), Escape(modifierText),
            I(result.Win), I(result.CombatHpLoss), I(result.NetHpLoss),
            result.HpLossPct.ToString("0.######", CultureInfo.InvariantCulture),
            I(result.Turns), I(result.Death), I(result.Timeout), I(result.EnergyWasted),
            I(result.FinalHp), I(result.MaxHp), I(result.EnemyHpRemaining),
            I(result.FirstDrawTurn), I(result.FirstPlayTurn),
        ];
        writer.WriteLine(string.Join(',', values));
    }

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;

    private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string I(bool value) => value ? "1" : "0";
}
