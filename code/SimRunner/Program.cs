using System.Text;
using Sts2Sim.Core.Combat;
using Sts2Sim.Core.Commands;
using Sts2Sim.Core.Content;
using Sts2Sim.Core.Content.Acts;
using Sts2Sim.Core.Entities.Cards;
using Sts2Sim.Core.Entities.Creatures;
using Sts2Sim.Core.Entities.Players;
using Sts2Sim.Core.Entities.Relics;
using Sts2Sim.Core.Models;
using Sts2Sim.Core.Models.Cards;
using Sts2Sim.Core.Models.Powers;
using Sts2Sim.Core.MonsterMoves;
using Sts2Sim.Core.MonsterMoves.Intents;
using Sts2Sim.Core.Runs;
using Sts2Sim.Core.ValueProps;

namespace SimRunner;

public sealed record EnemySpec(string Id, int Hp, string Script);

public sealed record ExperimentSpec(
    int ExpNum,
    string ExpId,
    string Policy,
    int Energy,
    int Draw,
    string DeckId,
    string EnemyId,
    int Seeds);

public sealed record RunResult(
    int ExpNum,
    string ExpId,
    int SeedNum,
    bool Win,
    int HpLoss,
    int Turns,
    int BashDrawTurn,
    int EnergyWasted,
    bool Timeout,
    string Policy,
    int Energy,
    int Draw,
    string DeckId,
    string EnemyId);

public static class SimTuning
{
    public static int Energy = 3;
    public static int Draw = 5;
}

public static class SimCatalog
{
    public static IReadOnlyList<Type> CurrentDeckTypes = Array.Empty<Type>();
    public static EnemySpec CurrentEnemy = new("dummy", 40, "attack:8");

    public static readonly Dictionary<string, Type> CardTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["strike"] = typeof(StrikeIronclad),
        ["defend"] = typeof(DefendIronclad),
        ["bash"] = typeof(Bash),
        ["twin"] = typeof(TwinStrike),
        ["pommel"] = typeof(PommelStrike),
        ["shrug"] = typeof(ShrugItOff),
        ["blood"] = typeof(Bloodletting),
    };
}

public sealed class SimCharacter : CharacterModel
{
    public override int StartingHp => 50;
    public override int StartingGold => 0;
    public override int MaxEnergy => 3;
    public override IReadOnlyList<Type> StartingDeck => SimCatalog.CurrentDeckTypes;
    public override IReadOnlyList<Type> StartingRelics => new[] { typeof(SimTuningRelic) };
}

public sealed class SimTuningRelic : RelicModel
{
    public override RelicRarity Rarity => RelicRarity.Starter;
    public override bool ShouldReceiveCombatHooks => true;

    public override decimal ModifyMaxEnergy(Player player, decimal amount) =>
        ReferenceEquals(player, Owner) ? amount + (SimTuning.Energy - 3) : amount;

    public override decimal ModifyHandDraw(Player player, decimal originalCardCount) =>
        ReferenceEquals(player, Owner) ? originalCardCount + (SimTuning.Draw - 5) : originalCardCount;
}

public sealed class SimScriptMonster : MonsterModel
{
    public override int MinInitialHp => SimCatalog.CurrentEnemy.Hp;
    public override int MaxInitialHp => SimCatalog.CurrentEnemy.Hp;

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        string[] parts = SimCatalog.CurrentEnemy.Script
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length == 0)
        {
            throw new InvalidOperationException($"Enemy '{SimCatalog.CurrentEnemy.Id}' has an empty script.");
        }

        var moves = new List<MoveState>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string[] kv = parts[i].Split(':', StringSplitOptions.TrimEntries);
            if (kv.Length != 2 || !int.TryParse(kv[1], out int amount) || amount < 0)
            {
                throw new InvalidOperationException($"Bad enemy move '{parts[i]}'.");
            }

            string kind = kv[0].ToLowerInvariant();
            MoveState move = kind switch
            {
                "attack" => new MoveState(
                    $"A{amount}_{i}",
                    _ => AttackMove(amount),
                    new SingleAttackIntent(amount)),
                "block" => new MoveState(
                    $"B{amount}_{i}",
                    _ => BlockMove(amount)),
                _ => throw new InvalidOperationException($"Unknown enemy move kind '{kind}'."),
            };
            moves.Add(move);
        }

        for (int i = 0; i < moves.Count; i++)
        {
            moves[i].FollowUpState = moves[(i + 1) % moves.Count];
        }

        return new MonsterMoveStateMachine(
            moves.Cast<MonsterState>().ToArray(),
            moves[0]);
    }

    private async Task AttackMove(int amount)
    {
        await DamageCmd.Attack(amount).FromMonster(this).Execute();
    }

    private async Task BlockMove(int amount)
    {
        await CreatureCmd.GainBlock(Creature.CombatState!, Creature, amount, ValueProp.Move, null, null);
    }
}

public interface IPolicy
{
    CardModel? Choose(Player player, Creature enemy, int turn);
}

internal static class PolicyHelpers
{
    public static List<CardModel> Playable(Player player) =>
        player.PlayerCombatState!.Hand.Cards
            .Where(card => card.CanPlay(out _))
            .ToList();
}

public sealed class RandomPolicy : IPolicy
{
    private readonly Random _rng;

    public RandomPolicy(string seed) => _rng = new Random(StableHash(seed));

    public CardModel? Choose(Player player, Creature enemy, int turn)
    {
        List<CardModel> playable = PolicyHelpers.Playable(player);
        return playable.Count == 0 ? null : playable[_rng.Next(playable.Count)];
    }

    private static int StableHash(string text)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char c in text)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return (int)(hash & 0x7fffffff);
        }
    }
}

public sealed class GreedyPolicy : IPolicy
{
    public CardModel? Choose(Player player, Creature enemy, int turn)
    {
        List<CardModel> playable = PolicyHelpers.Playable(player);
        if (playable.Count == 0)
        {
            return null;
        }

        return playable
            .OrderByDescending(card => Score(card, player, enemy))
            .ThenBy(card => card.GetType().Name, StringComparer.Ordinal)
            .First();
    }

    private static int Score(CardModel card, Player player, Creature enemy)
    {
        if (card is Bash)
        {
            return HasVulnerable(enemy) ? 60 : 100;
        }

        if (card is PommelStrike)
        {
            return 90;
        }

        if (card is ShrugItOff)
        {
            return 80;
        }

        if (card is TwinStrike)
        {
            return 75;
        }

        if (card is StrikeIronclad)
        {
            return 70;
        }

        if (card is DefendIronclad)
        {
            return 50;
        }

        if (card is Bloodletting)
        {
            return player.Creature.CurrentHp > 12 ? 40 : 5;
        }

        return 0;
    }

    internal static bool HasVulnerable(Creature enemy) =>
        enemy.GetPower<VulnerablePower>() is { Amount: > 0 };
}

public sealed class HeuristicPolicy : IPolicy
{
    public CardModel? Choose(Player player, Creature enemy, int turn)
    {
        List<CardModel> playable = PolicyHelpers.Playable(player);
        if (playable.Count == 0)
        {
            return null;
        }

        int incoming = IncomingDamage(enemy, player);
        bool lowHp = player.Creature.CurrentHp <= player.Creature.MaxHp / 2;

        CardModel? blood = playable.OfType<Bloodletting>().FirstOrDefault();
        if (blood is not null && !lowHp && player.PlayerCombatState!.Energy <= 1)
        {
            return blood;
        }

        CardModel? draw = playable.FirstOrDefault(card => card is PommelStrike or ShrugItOff);
        if (draw is not null)
        {
            return draw;
        }

        CardModel? bash = playable.OfType<Bash>().FirstOrDefault();
        if (bash is not null && !GreedyPolicy.HasVulnerable(enemy))
        {
            return bash;
        }

        if (incoming > player.Creature.Block)
        {
            CardModel? block = playable.FirstOrDefault(card => card is DefendIronclad or ShrugItOff);
            if (block is not null)
            {
                return block;
            }
        }

        CardModel? attack = playable
            .Where(card => card is StrikeIronclad or Bash or PommelStrike or TwinStrike)
            .OrderByDescending(card => BashScore(card, enemy))
            .FirstOrDefault();
        if (attack is not null)
        {
            return attack;
        }

        CardModel? defend = playable.OfType<DefendIronclad>().FirstOrDefault();
        if (defend is not null)
        {
            return defend;
        }

        if (blood is not null && !lowHp)
        {
            return blood;
        }

        return playable[0];
    }

    private static int BashScore(CardModel card, Creature enemy)
    {
        if (card is Bash)
        {
            return GreedyPolicy.HasVulnerable(enemy) ? 50 : 100;
        }

        if (card is PommelStrike)
        {
            return 90;
        }

        if (card is TwinStrike)
        {
            return 75;
        }

        return 70;
    }

    private static int IncomingDamage(Creature enemy, Player player)
    {
        MoveState? move = enemy.Monster?.NextMove;
        if (move is null)
        {
            return 0;
        }

        int total = 0;
        foreach (AbstractIntent intent in move.Intents)
        {
            if (intent is AttackIntent attack)
            {
                total += attack.GetTotalDamage(new[] { player.Creature }, enemy);
            }
        }

        return total;
    }
}

public static class PolicyFactory
{
    public static IPolicy Create(string policy, string seed) => policy.Trim().ToLowerInvariant() switch
    {
        "random" => new RandomPolicy(seed),
        "greedy" => new GreedyPolicy(),
        "heuristic" => new HeuristicPolicy(),
        _ => throw new InvalidOperationException($"Unknown policy '{policy}'."),
    };
}

public static class Program
{
    public static async Task Main(string[] args)
    {
        string dataDir = arg(args, "--data", "sim_data");
        string experimentsFile = arg(args, "--experiments", "experiments_smoke.csv");
        string outFile = arg(args, "--out", "results.csv");
        int maxTurns = int.Parse(arg(args, "--max-turns", "50"));

        string enemiesPath = Path.Combine(dataDir, "enemies.csv");
        string decksPath = Path.Combine(dataDir, "decks.csv");
        string experimentsPath = Path.Combine(dataDir, experimentsFile);
        string outPath = Path.Combine(dataDir, outFile);

        Dictionary<string, EnemySpec> enemies = LoadEnemies(enemiesPath);
        Dictionary<string, IReadOnlyList<Type>> decks = LoadDecks(decksPath);
        List<ExperimentSpec> experiments = LoadExperiments(experimentsPath);

        ModelDb.ResetForTests();
        ModelDb.Init(ContentRegistry.AllTypes.Concat(new[]
        {
            typeof(SimCharacter),
            typeof(SimTuningRelic),
            typeof(SimScriptMonster),
        }));

        using var writer = new StreamWriter(outPath, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.WriteLine("exp_num,exp_id,seed_num,win,hp_loss,turns,bash_draw_turn,energy_wasted,timeout,policy,energy,draw,deck_id,enemy_id");

        int totalRuns = experiments.Sum(e => e.Seeds);
        int done = 0;

        foreach (ExperimentSpec experiment in experiments)
        {
            if (!enemies.TryGetValue(experiment.EnemyId, out EnemySpec? enemySpec))
            {
                throw new InvalidOperationException($"Unknown enemy '{experiment.EnemyId}'.");
            }

            if (!decks.TryGetValue(experiment.DeckId, out IReadOnlyList<Type>? deckTypes))
            {
                throw new InvalidOperationException($"Unknown deck '{experiment.DeckId}'.");
            }

            SimTuning.Energy = experiment.Energy;
            SimTuning.Draw = experiment.Draw;
            SimCatalog.CurrentDeckTypes = deckTypes;
            SimCatalog.CurrentEnemy = enemySpec;

            for (int seedNum = 0; seedNum < experiment.Seeds; seedNum++)
            {
                string seed = $"S{seedNum:D5}";
                RunResult result = await RunOneAsync(experiment, seedNum, seed, maxTurns);
                WriteResult(writer, result);
                done++;
            }

            writer.Flush();
            Console.WriteLine($"exp {experiment.ExpNum}/{experiments.Count} ({done}/{totalRuns} runs)");
        }

        Console.WriteLine($"done: {outPath}");
    }

    private static async Task<RunResult> RunOneAsync(
        ExperimentSpec experiment,
        int seedNum,
        string seed,
        int maxTurns)
    {
        var runState = new RunState(seed, new Overgrowth());
        Player player = Player.CreateForNewRun(ModelDb.Character<SimCharacter>(), runState);
        runState.AddPlayer(player);

        var combatState = new CombatState(runState);
        var monster = (SimScriptMonster)ModelDb.Monster<SimScriptMonster>().MutableClone();
        Creature enemy = combatState.AddMonster(monster, CombatSide.Enemy);
        var engine = new CombatEngine(combatState);
        IPolicy policy = PolicyFactory.Create(experiment.Policy, seed);

        await engine.StartCombatAsync();

        int turn = 1;
        int bashDrawTurn = 0;
        int energyWasted = 0;
        CheckBash(player, turn, ref bashDrawTurn);

        while (engine.IsInProgress && turn <= maxTurns)
        {
            while (engine.IsInProgress)
            {
                CardModel? card = policy.Choose(player, enemy, turn);
                if (card is null || !card.CanPlay(out _))
                {
                    break;
                }

                Creature? target = card.TargetType == TargetType.Self ? null : enemy;
                await engine.PlayCardAsync(player, card, target);
                CheckBash(player, turn, ref bashDrawTurn);
            }

            if (!engine.IsInProgress)
            {
                break;
            }

            energyWasted += player.PlayerCombatState!.Energy;
            await engine.EndPlayerTurnAsync();

            if (!engine.IsInProgress)
            {
                break;
            }

            turn++;
            CheckBash(player, turn, ref bashDrawTurn);
        }

        bool timeout = engine.IsInProgress;
        int hpLoss = player.Creature.MaxHp - player.Creature.CurrentHp;

        return new RunResult(
            experiment.ExpNum,
            experiment.ExpId,
            seedNum,
            engine.Won,
            hpLoss,
            turn,
            bashDrawTurn,
            energyWasted,
            timeout,
            experiment.Policy,
            experiment.Energy,
            experiment.Draw,
            experiment.DeckId,
            experiment.EnemyId);
    }

    private static void CheckBash(Player player, int turn, ref int bashDrawTurn)
    {
        if (bashDrawTurn != 0)
        {
            return;
        }

        if (player.PlayerCombatState!.Hand.Cards.Any(card => card is Bash))
        {
            bashDrawTurn = turn;
        }
    }

    private static void WriteResult(StreamWriter writer, RunResult result)
    {
        writer.WriteLine(string.Join(",",
            result.ExpNum,
            result.ExpId,
            result.SeedNum,
            result.Win ? 1 : 0,
            result.HpLoss,
            result.Turns,
            result.BashDrawTurn,
            result.EnergyWasted,
            result.Timeout ? 1 : 0,
            result.Policy,
            result.Energy,
            result.Draw,
            result.DeckId,
            result.EnemyId));
    }

    private static Dictionary<string, EnemySpec> LoadEnemies(string path)
    {
        var result = new Dictionary<string, EnemySpec>(StringComparer.OrdinalIgnoreCase);
        foreach (Dictionary<string, string> row in ReadCsv(path))
        {
            string id = row["id"];
            int hp = int.Parse(row["hp"]);
            result[id] = new EnemySpec(id, hp, row["script"]);
        }

        return result;
    }

    private static Dictionary<string, IReadOnlyList<Type>> LoadDecks(string path)
    {
        var grouped = new Dictionary<string, List<Type>>(StringComparer.OrdinalIgnoreCase);
        foreach (Dictionary<string, string> row in ReadCsv(path))
        {
            string deckId = row["deck_id"];
            string cardId = row["card_id"];
            int count = int.Parse(row["count"]);

            if (!SimCatalog.CardTypes.TryGetValue(cardId, out Type? cardType))
            {
                throw new InvalidOperationException($"Unknown card id '{cardId}'.");
            }

            if (!grouped.TryGetValue(deckId, out List<Type>? types))
            {
                types = new List<Type>();
                grouped[deckId] = types;
            }

            for (int i = 0; i < count; i++)
            {
                types.Add(cardType);
            }
        }

        return grouped.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<Type>)pair.Value,
            StringComparer.OrdinalIgnoreCase);
    }

    private static List<ExperimentSpec> LoadExperiments(string path)
    {
        var result = new List<ExperimentSpec>();
        int n = 0;
        foreach (Dictionary<string, string> row in ReadCsv(path))
        {
            n++;
            result.Add(new ExperimentSpec(
                n,
                row["exp_id"],
                row["policy"],
                int.Parse(row["energy"]),
                int.Parse(row["draw"]),
                row["deck_id"],
                row["enemy_id"],
                int.Parse(row["seeds"])));
        }

        return result;
    }

    private static IEnumerable<Dictionary<string, string>> ReadCsv(string path)
    {
        string[] lines = File.ReadAllLines(path);
        if (lines.Length == 0)
        {
            yield break;
        }

        string[] header = lines[0].Split(',').Select(value => value.Trim()).ToArray();
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            string[] values = line.Split(',');
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < header.Length; j++)
            {
                row[header[j]] = j < values.Length ? values[j].Trim() : string.Empty;
            }

            yield return row;
        }
    }

    private static string arg(string[] args, string name, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return fallback;
    }
}
