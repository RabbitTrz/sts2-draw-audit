using System.Globalization;
using System.Reflection;
using System.Text;
using Sts2Sim.Core.Combat;
using Sts2Sim.Core.Commands;
using Sts2Sim.Core.Content;
using Sts2Sim.Core.Content.Acts;
using Sts2Sim.Core.Entities.Cards;
using Sts2Sim.Core.Entities.Creatures;
using Sts2Sim.Core.Entities.Players;
using Sts2Sim.Core.Entities.Relics;
using Sts2Sim.Core.Hooks;
using Sts2Sim.Core.Models;
using Sts2Sim.Core.Models.Cards;
using Sts2Sim.Core.Models.Characters;
using Sts2Sim.Core.Models.Monsters;
using Sts2Sim.Core.Models.Powers;
using Sts2Sim.Core.Models.Relics;
using Sts2Sim.Core.Runs;

namespace SimRunner;

public sealed record EnemySpec(string Id, int Hp, string Model);

public sealed record ExperimentSpec(
    int ExpNum,
    string ExperimentId,
    string QuestionId,
    string CharacterId,
    string DeckId,
    string EnemyId,
    string Policy,
    int Energy,
    int Draw,
    string UpgradeVariant,
    string TrackedCard,
    int Seeds);

public sealed record CardMeta(
    string CardId,
    int Cost,
    decimal Damage,
    int Hits,
    decimal Block,
    int Draw,
    int Energy,
    int Vulnerable,
    int Weak,
    string Setup,
    string Payoff,
    bool Temporary,
    bool Discard,
    int Priority);

public sealed record RunResult(
    ExperimentSpec Experiment,
    string Seed,
    bool Win,
    int CombatHpLoss,
    int NetHpLoss,
    decimal HpLossPct,
    int Turns,
    bool Death,
    bool Timeout,
    int FirstDrawTurn,
    int FirstPlayTurn,
    int EnergyWasted,
    int FinalHp,
    int MaxHp,
    int EnemyHpRemaining,
    SelectionAudit Selection);

public static class SimCatalog
{
    public static readonly IReadOnlyDictionary<string, Type> CardTypes =
        new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            ["strike_ironclad"] = typeof(StrikeIronclad),
            ["defend_ironclad"] = typeof(DefendIronclad),
            ["bash"] = typeof(Bash),
            ["twin_strike"] = typeof(TwinStrike),
            ["strike_silent"] = typeof(StrikeSilent),
            ["defend_silent"] = typeof(DefendSilent),
            ["neutralize"] = typeof(Neutralize),
            ["survivor"] = typeof(Survivor),
            ["shrug_it_off"] = typeof(ShrugItOff),
            ["setup_strike"] = typeof(SetupStrike),
            ["dismantle"] = typeof(Dismantle),
            ["anticipate"] = typeof(Anticipate),
            ["flechettes"] = typeof(Flechettes),
            ["dash"] = typeof(Dash),
            ["predator"] = typeof(Predator),
            ["leg_sweep"] = typeof(LegSweep),
            ["sucker_punch"] = typeof(SuckerPunch),
            ["cloak_and_dagger"] = typeof(CloakAndDagger),
            ["blade_dance"] = typeof(BladeDance),
            ["shiv"] = typeof(Shiv),
        };

    /// <summary>自定义牌组的固定出牌顺序；对官方牌组与 decks.csv 的卡牌顺序一致，
    /// 因此同一组牌 + 同一 seed 可逐行复现官方结果。</summary>
    public static readonly IReadOnlyList<string> CardOrder =
    [
        "strike_ironclad",
        "defend_ironclad",
        "bash",
        "twin_strike",
        "setup_strike",
        "dismantle",
        "shrug_it_off",
        "strike_silent",
        "defend_silent",
        "neutralize",
        "survivor",
        "anticipate",
        "flechettes",
        "dash",
        "predator",
        "leg_sweep",
        "sucker_punch",
        "cloak_and_dagger",
        "blade_dance",
        "shiv",
    ];

    public static IReadOnlyDictionary<string, CardMeta> Cards { get; private set; } =
        new Dictionary<string, CardMeta>(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyDictionary<Type, CardMeta> CardsByType { get; private set; } =
        new Dictionary<Type, CardMeta>();

    public static void SetCards(IReadOnlyDictionary<string, CardMeta> cards)
    {
        Cards = cards;
        Dictionary<Type, CardMeta> byType =
            cards.Values.ToDictionary(meta => CardTypes[meta.CardId], meta => meta);
        if (cards.TryGetValue("strike_silent", out CardMeta? strikeSilent))
            byType[typeof(DemoStrikeSilent)] = strikeSilent;
        if (cards.TryGetValue("defend_silent", out CardMeta? defendSilent))
            byType[typeof(DemoDefendSilent)] = defendSilent;
        if (cards.TryGetValue("sucker_punch", out CardMeta? suckerPunch))
            byType[typeof(DemoSuckerPunch)] = suckerPunch;
        if (cards.TryGetValue("leg_sweep", out CardMeta? legSweep))
            byType[typeof(DemoLegSweep)] = legSweep;
        CardsByType = byType;
    }

    public static CardMeta Meta(CardModel card) =>
        CardsByType.TryGetValue(card.GetType(), out CardMeta? meta)
            ? meta
            : throw new InvalidOperationException($"Missing AI metadata for {card.GetType().Name}.");

    public static string CardId(CardModel card) => Meta(card).CardId;
}

public sealed class ExperimentTuningRelic : RelicModel
{
    public int EnergyDelta { get; set; }
    public int DrawDelta { get; set; }

    public override RelicRarity Rarity => RelicRarity.Starter;
    public override bool ShouldReceiveCombatHooks => true;

    public override decimal ModifyMaxEnergy(Player player, decimal amount) =>
        ReferenceEquals(player, Owner) ? amount + EnergyDelta : amount;

    public override decimal ModifyHandDraw(Player player, decimal originalCardCount) =>
        ReferenceEquals(player, Owner) ? originalCardCount + DrawDelta : originalCardCount;
}

public static class Program
{
    public const string ResultsHeader =
        "experiment_id,question_id,seed,character_id,deck_id,enemy_id,policy,energy,draw," +
        "upgrade_variant,tracked_card,win,combat_hp_loss,net_hp_loss,hp_loss_pct,turns,death," +
        "timeout,first_draw_turn,first_play_turn,energy_wasted,final_hp,max_hp,enemy_hp_remaining," +
        "survivor_played,discard_card,forced_discard,tracked_card_discarded";

    public static async Task<int> Main(string[] args)
    {
        string dataDir = arg(args, "--data", "sim_data/final");
        string experimentsFile = arg(args, "--experiments", "experiments.csv");
        string outFile = arg(args, "--out", "results.csv");
        int maxTurns = int.Parse(arg(args, "--max-turns", "50"), CultureInfo.InvariantCulture);

        InitializeModelDb();
        Dictionary<string, CardMeta> cards = LoadCards(Path.Combine(dataDir, "cards.csv"));
        SimCatalog.SetCards(cards);

        if (args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
        {
            return await SelfTests.RunAllAsync() ? 0 : 1;
        }

        string experimentsPath = Path.Combine(dataDir, experimentsFile);
        string outPath = Path.GetFullPath(Path.Combine(dataDir, outFile));
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        string runLogPath = Path.Combine(
            Path.GetDirectoryName(outPath)!,
            $"run_log_{Path.GetFileNameWithoutExtension(outPath)}.txt");

        Dictionary<string, EnemySpec> enemies = LoadEnemies(Path.Combine(dataDir, "enemies.csv"));
        Dictionary<string, IReadOnlyList<Type>> decks = LoadDecks(Path.Combine(dataDir, "decks.csv"));
        if (args.Contains("--custom", StringComparer.OrdinalIgnoreCase))
        {
            string customSpec = arg(args, "--custom", "");
            string customOut = arg(args, "--out", "custom_results.csv");
            return await CustomRunner.RunAsync(customSpec, customOut, maxTurns);
        }
        if (args.Contains("--serve", StringComparer.OrdinalIgnoreCase))
        {
            return await DemoServer.RunAsync(args, maxTurns);
        }

        List<ExperimentSpec> experiments = LoadExperiments(experimentsPath);
        DateTimeOffset started = DateTimeOffset.Now;
        int totalRuns = experiments.Sum(e => e.Seeds);
        int done = 0;

        using var writer = new StreamWriter(outPath, false, new UTF8Encoding(false));
        using var runLog = new StreamWriter(runLogPath, false, new UTF8Encoding(false));
        runLog.WriteLine($"command=dotnet run -c Release --project code/SimRunner -- {string.Join(" ", args)}");
        runLog.WriteLine($"started={started:O}");
        runLog.WriteLine($"experiments={experimentsPath}");
        runLog.WriteLine($"results={outPath}");
        runLog.WriteLine($"planned_rows={totalRuns}");
        runLog.WriteLine($"max_turns={maxTurns}");

        try
        {
            writer.WriteLine(ResultsHeader);
            foreach (ExperimentSpec experiment in experiments)
            {
                ValidateExperiment(experiment, enemies, decks);
                for (int seedNum = 0; seedNum < experiment.Seeds; seedNum++)
                {
                    string seed = $"S{seedNum:D5}";
                    try
                    {
                        RunResult result = await RunOneAsync(experiment, seed, maxTurns);
                        WriteResult(writer, result);
                        done++;
                    }
                    catch (Exception ex)
                    {
                        runLog.WriteLine($"error={experiment.ExperimentId}/{seed}: {ex}");
                        runLog.Flush();
                        throw;
                    }
                }

                writer.Flush();
                runLog.WriteLine($"completed={experiment.ExperimentId};rows={experiment.Seeds};total={done}");
                runLog.Flush();
                Console.WriteLine($"exp {experiment.ExpNum}/{experiments.Count} ({done}/{totalRuns} runs)");
            }

            runLog.WriteLine($"completed_rows={done}");
            runLog.WriteLine("exceptions=0");
            runLog.WriteLine("skipped=0");
        }
        catch
        {
            runLog.WriteLine($"failed_after_rows={done}");
            throw;
        }
        finally
        {
            runLog.WriteLine($"ended={DateTimeOffset.Now:O}");
        }

        Console.WriteLine($"done: {outPath}");
        return 0;
    }

    internal static void InitializeModelDb()
    {
        ModelDb.ResetForTests();
        ModelDb.Init(ContentRegistry.AllTypes.Concat(new[]
        {
            typeof(ExperimentTuningRelic),
            typeof(DemoCardLimitRelic),
            typeof(DemoCostOverrideRelic),
            typeof(DemoStrikeSilent),
            typeof(DemoDefendSilent),
            typeof(DemoSuckerPunch),
            typeof(DemoLegSweep),
        }));
    }

    internal static async Task<RunResult> RunOneAsync(
        ExperimentSpec experiment,
        string seed,
        int maxTurns,
        DemoConfig? demo = null)
    {
        var runState = new RunState(seed, new Overgrowth());
        CharacterModel character = experiment.CharacterId.ToLowerInvariant() switch
        {
            "ironclad" => ModelDb.Character<Ironclad>(),
            "silent" => ModelDb.Character<Silent>(),
            _ => throw new InvalidOperationException($"Unknown character '{experiment.CharacterId}'."),
        };
        Player player = Player.CreateForNewRun(character, runState);
        runState.AddPlayer(player);
        if (demo?.DeckCounts is not null)
        {
            ReplaceCustomDeck(player, demo.DeckCounts, demo.Upgrades, demo.CardOverrides);
        }
        else
        {
            ReplaceDeck(player, experiment.DeckId, experiment.UpgradeVariant);
            if (demo?.CardOverrides is { Count: > 0 })
            {
                ApplyCardOverrides(player, demo.CardOverrides);
            }
        }

        DemoModifiers modifiers = demo?.Modifiers ?? new DemoModifiers();
        AddTuningRelic(
            player,
            experiment.Energy - 3 + modifiers.EnergyDelta,
            experiment.Draw - 5 + modifiers.DrawDelta);
        if (modifiers.MaxCardsPerTurn > 0)
        {
            AddCardLimitRelic(player, modifiers.MaxCardsPerTurn);
        }

        if (demo?.CardOverrides is { Count: > 0 } cardOverrides)
        {
            var costOverrides = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach ((string cardId, DemoCardOverride overrideValue) in cardOverrides)
            {
                if (overrideValue.Cost is int cost) costOverrides[cardId] = cost;
            }

            if (costOverrides.Count > 0)
            {
                AddCostOverrideRelic(player, costOverrides);
            }
        }

        var combatState = new CombatState(runState);
        var selection = new SelectionAudit();
        var selectionSource = new PolicyCardSelectionSource(
            experiment.Policy,
            experiment.TrackedCard,
            selection);
        combatState.CardSelectionSource = selectionSource;
        IPolicy policy = PolicyFactory.Create(experiment.Policy, experiment.TrackedCard, selectionSource);
        Creature enemy = AddEnemy(combatState, experiment.EnemyId, demo?.EnemyHp);
        var engine = new CombatEngine(combatState);

        await engine.StartCombatAsync();
        if (demo is not null)
        {
            await ApplyDemoStartEffectsAsync(combatState, player, enemy, modifiers);
        }

        int turn = 1;
        int firstDrawTurn = -1;
        int firstPlayTurn = -1;
        int energyWasted = 0;
        CheckTrackedDraw(player, experiment.TrackedCard, turn, ref firstDrawTurn);

        while (engine.IsInProgress && turn <= maxTurns)
        {
            while (engine.IsInProgress)
            {
                CardModel? card = policy.Choose(player, enemy, turn);
                if (card is null || !card.CanPlay(out _))
                {
                    selectionSource.CancelForcedDiscard();
                    break;
                }

                bool isSurvivor = card is Survivor;
                Creature? target = card.TargetType == TargetType.Self ? null : enemy;
                await engine.PlayCardAsync(player, card, target);
                if (engine.IsEnding)
                {
                    engine.CheckWinCondition();
                }

                if (isSurvivor)
                {
                    selection.SurvivorPlayed = true;
                }

                if (firstPlayTurn < 0 && IsTracked(card, experiment.TrackedCard))
                {
                    firstPlayTurn = turn;
                }

                selectionSource.CancelForcedDiscard();
                CheckTrackedDraw(player, experiment.TrackedCard, turn, ref firstDrawTurn);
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
            CheckTrackedDraw(player, experiment.TrackedCard, turn, ref firstDrawTurn);
        }

        bool timeout = engine.IsInProgress;
        int finalHp = player.Creature.CurrentHp;
        int maxHp = player.Creature.MaxHp;
        int combatHpLoss = maxHp - finalHp;
        if (engine.Won)
        {
            await Hook.AfterCombatVictory(combatState);
        }

        int netHpLoss = engine.Won && player.Character is Ironclad
            ? Math.Max(0, combatHpLoss - 6)
            : combatHpLoss;
        int completedTurn = timeout ? maxTurns : turn;

        return new RunResult(
            experiment,
            seed,
            engine.Won,
            combatHpLoss,
            netHpLoss,
            maxHp == 0 ? 0m : (decimal)combatHpLoss / maxHp,
            completedTurn,
            player.Creature.IsDead,
            timeout,
            firstDrawTurn,
            firstPlayTurn,
            energyWasted,
            finalHp,
            maxHp,
            enemy.CurrentHp,
            selection);
    }

    internal static Creature AddEnemy(CombatState combatState, string enemyId, int? hpOverride = null)
    {
        EnemySpec spec = combatState == null
            ? throw new ArgumentNullException(nameof(combatState))
            : CurrentEnemies.TryGetValue(enemyId, out EnemySpec? value)
                ? value
                : throw new InvalidOperationException($"Unknown enemy '{enemyId}'.");

        MonsterModel model;
        switch (spec.Model.ToLowerInvariant())
        {
            case "nibbit":
                var nibbit = (Nibbit)ModelDb.Monster<Nibbit>().MutableClone();
                nibbit.IsAlone = true;
                nibbit.IsFront = true;
                model = nibbit;
                break;
            case "shrinkerbeetle":
                model = (MonsterModel)ModelDb.Monster<ShrinkerBeetle>().MutableClone();
                break;
            case "seapunk":
                model = (MonsterModel)ModelDb.Monster<Seapunk>().MutableClone();
                break;
            case "byrdonis":
                model = (MonsterModel)ModelDb.Monster<Byrdonis>().MutableClone();
                break;
            case "skulkingcolony":
                model = (MonsterModel)ModelDb.Monster<SkulkingColony>().MutableClone();
                break;
            default:
                throw new InvalidOperationException($"Unsupported enemy model '{spec.Model}'.");
        }

        Creature enemy = combatState.AddMonster(model, CombatSide.Enemy);
        int hp = hpOverride ?? spec.Hp;
        enemy.SetMaxHpInternal(hp);
        enemy.SetCurrentHpInternal(hp);
        return enemy;
    }

    internal static Dictionary<string, EnemySpec> CurrentEnemies = new(StringComparer.OrdinalIgnoreCase);

    private static void ReplaceDeck(Player player, string deckId, string upgradeVariant)
    {
        if (!CurrentDecks.TryGetValue(deckId, out IReadOnlyList<Type>? deck))
        {
            throw new InvalidOperationException($"Unknown deck '{deckId}'.");
        }

        foreach (CardModel card in player.Deck.Cards.ToList())
        {
            player.Deck.RemoveInternal(card);
        }

        foreach (Type cardType in deck)
        {
            var card = (CardModel)ModelDb.GetById<CardModel>(ModelDb.GetId(cardType)).MutableClone();
            card.AssignOwner(player);
            player.Deck.AddInternal(card);
        }

        Type? upgradeType = upgradeVariant.ToLowerInvariant() switch
        {
            "none" => null,
            "defend" => typeof(DefendIronclad),
            "shrug" => typeof(ShrugItOff),
            _ => throw new InvalidOperationException($"Unknown upgrade variant '{upgradeVariant}'."),
        };
        if (upgradeType is not null)
        {
            CardModel card = player.Deck.Cards.FirstOrDefault(card => card.GetType() == upgradeType)
                ?? throw new InvalidOperationException($"Deck '{deckId}' has no {upgradeType.Name} to upgrade.");
            card.Upgrade();
            if (player.Deck.Cards.Count(card => card.IsUpgraded) != 1)
            {
                throw new InvalidOperationException("Q5 requires exactly one upgraded card.");
            }
        }
        else if (player.Deck.Cards.Any(card => card.IsUpgraded))
        {
            throw new InvalidOperationException("Unexpected upgraded cards are not allowed in this experiment.");
        }
    }

    private static void AddTuningRelic(Player player, int energyDelta, int drawDelta)
    {
        var tuning = (ExperimentTuningRelic)ModelDb.Relic<ExperimentTuningRelic>().MutableClone();
        tuning.EnergyDelta = energyDelta;
        tuning.DrawDelta = drawDelta;
        tuning.AssignOwner(player);
        player.AddRelicInternal(tuning);
    }

    private static readonly Dictionary<(Type Type, string Field), FieldInfo> DemoFieldCache = new();

    private static FieldInfo DemoField(Type type, string fieldName)
    {
        (Type, string) key = (type, fieldName);
        if (DemoFieldCache.TryGetValue(key, out FieldInfo? field)) return field;
        field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new InvalidOperationException(
                $"Card {type.Name} has no editable field '{fieldName}' for live demo overrides.");
        DemoFieldCache[key] = field;
        return field;
    }

    private static void SetCardField(CardModel card, string fieldName, object value)
    {
        FieldInfo field = DemoField(card.GetType(), fieldName);
        object converted;
        if (field.FieldType == typeof(int))
        {
            converted = Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }
        else
        {
            converted = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        }

        field.SetValue(card, converted);
    }

    private static Type DemoCardType(string cardId, DemoCardOverride? cardOverride)
    {
        if (cardOverride is not null)
        {
            if (string.Equals(cardId, "strike_silent", StringComparison.OrdinalIgnoreCase) &&
                cardOverride.Damage is not null)
                return typeof(DemoStrikeSilent);
            if (string.Equals(cardId, "defend_silent", StringComparison.OrdinalIgnoreCase) &&
                cardOverride.Block is not null)
                return typeof(DemoDefendSilent);
            if (string.Equals(cardId, "sucker_punch", StringComparison.OrdinalIgnoreCase) &&
                cardOverride.Damage is not null)
                return typeof(DemoSuckerPunch);
            if (string.Equals(cardId, "leg_sweep", StringComparison.OrdinalIgnoreCase) &&
                cardOverride.Block is not null)
                return typeof(DemoLegSweep);
        }

        return SimCatalog.CardTypes[cardId];
    }

    private static void ApplyCardOverrideToCard(CardModel card, DemoCardOverride? cardOverride)
    {
        if (cardOverride is null) return;

        if (card is DemoStrikeSilent demoStrike)
        {
            if (cardOverride.Damage is decimal demoDamage) demoStrike.DamageValue = demoDamage;
            return;
        }

        if (card is DemoDefendSilent demoDefend)
        {
            if (cardOverride.Block is decimal demoBlock) demoDefend.BlockValue = demoBlock;
            return;
        }

        if (card is DemoSuckerPunch demoPunch)
        {
            if (cardOverride.Damage is decimal punchDamage) demoPunch.DamageValue = punchDamage;
            return;
        }

        if (card is DemoLegSweep demoLegSweep)
        {
            if (cardOverride.Block is decimal sweepBlock) demoLegSweep.BlockValue = sweepBlock;
            return;
        }

        if (card is StrikeSilent or DefendSilent or SuckerPunch or LegSweep)
        {
            throw new InvalidOperationException(
                "This card override requires the custom deck path.");
        }

        if (cardOverride.Damage is decimal damage) SetCardField(card, "_damage", damage);
        if (cardOverride.Block is decimal block) SetCardField(card, "_block", block);
        if (cardOverride.Draw is int draw) SetCardField(card, "_cards", draw);
    }

    private static void ReplaceCustomDeck(
        Player player,
        IReadOnlyDictionary<string, int> deckCounts,
        IReadOnlyDictionary<string, int>? upgrades,
        IReadOnlyDictionary<string, DemoCardOverride>? overrides)
    {
        foreach (CardModel existing in player.Deck.Cards.ToList())
        {
            player.Deck.RemoveInternal(existing);
        }

        foreach (string cardId in SimCatalog.CardOrder)
        {
            if (!deckCounts.TryGetValue(cardId, out int count) || count <= 0) continue;
            DemoCardOverride? cardOverride = null;
            overrides?.TryGetValue(cardId, out cardOverride);
            int upgradedCount = 0;
            upgrades?.TryGetValue(cardId, out upgradedCount);
            upgradedCount = Math.Clamp(upgradedCount, 0, count);
            Type cardType = DemoCardType(cardId, cardOverride);
            for (int i = 0; i < count; i++)
            {
                var card = (CardModel)ModelDb.GetById<CardModel>(ModelDb.GetId(cardType)).MutableClone();
                card.AssignOwner(player);
                ApplyCardOverrideToCard(card, cardOverride);
                if (i < upgradedCount)
                {
                    card.Upgrade();
                }

                player.Deck.AddInternal(card);
            }
        }
    }

    private static void ApplyCardOverrides(
        Player player,
        IReadOnlyDictionary<string, DemoCardOverride> overrides)
    {
        foreach (CardModel card in player.Deck.Cards)
        {
            string cardId = SimCatalog.CardId(card);
            if (overrides.TryGetValue(cardId, out DemoCardOverride? cardOverride))
            {
                ApplyCardOverrideToCard(card, cardOverride);
            }
        }
    }

    private static void AddCardLimitRelic(Player player, int maxCardsPerTurn)
    {
        var relic = (DemoCardLimitRelic)ModelDb.Relic<DemoCardLimitRelic>().MutableClone();
        relic.MaxCardsPerTurn = maxCardsPerTurn;
        relic.AssignOwner(player);
        player.AddRelicInternal(relic);
    }

    private static void AddCostOverrideRelic(
        Player player,
        IReadOnlyDictionary<string, int> cardCosts)
    {
        var relic = (DemoCostOverrideRelic)ModelDb.Relic<DemoCostOverrideRelic>().MutableClone();
        relic.CardCosts = new Dictionary<string, int>(cardCosts, StringComparer.OrdinalIgnoreCase);
        relic.AssignOwner(player);
        player.AddRelicInternal(relic);
    }

    private static async Task ApplyDemoStartEffectsAsync(
        CombatState combatState,
        Player player,
        Creature enemy,
        DemoModifiers modifiers)
    {
        if (modifiers.Strength != 0)
        {
            await PowerCmd.Apply<StrengthPower>(
                combatState, player.Creature, modifiers.Strength, null, null);
        }

        if (modifiers.Dexterity != 0)
        {
            await PowerCmd.Apply<DexterityPower>(
                combatState, player.Creature, modifiers.Dexterity, null, null);
        }

        if (modifiers.EnemyStrength != 0)
        {
            // Direct runner adds monsters without room/creature-added hooks, so enemy
            // Strength from a modifier is applied manually here.
            await PowerCmd.Apply<StrengthPower>(
                combatState, enemy, modifiers.EnemyStrength, null, null);
        }
    }

    private static void CheckTrackedDraw(
        Player player,
        string trackedCard,
        int turn,
        ref int firstDrawTurn)
    {
        if (firstDrawTurn < 0 && player.PlayerCombatState!.Hand.Cards.Any(card => IsTracked(card, trackedCard)))
        {
            firstDrawTurn = turn;
        }
    }

    private static bool IsTracked(CardModel card, string trackedCard) =>
        !string.Equals(trackedCard, "none", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(SimCatalog.CardId(card), trackedCard, StringComparison.OrdinalIgnoreCase);

    private static void WriteResult(StreamWriter writer, RunResult result)
    {
        ExperimentSpec e = result.Experiment;
        string[] values =
        [
            e.ExperimentId, e.QuestionId, result.Seed, e.CharacterId, e.DeckId, e.EnemyId,
            e.Policy, I(e.Energy), I(e.Draw), e.UpgradeVariant, e.TrackedCard,
            I(result.Win), I(result.CombatHpLoss), I(result.NetHpLoss),
            result.HpLossPct.ToString("0.######", CultureInfo.InvariantCulture),
            I(result.Turns), I(result.Death), I(result.Timeout), I(result.FirstDrawTurn),
            I(result.FirstPlayTurn), I(result.EnergyWasted), I(result.FinalHp), I(result.MaxHp),
            I(result.EnemyHpRemaining), I(result.Selection.SurvivorPlayed),
            string.Join(";", result.Selection.DiscardCards),
            I(result.Selection.ForcedDiscard), I(result.Selection.TrackedCardDiscarded),
        ];
        writer.WriteLine(string.Join(',', values));
    }

    private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string I(bool value) => value ? "1" : "0";

    private static Dictionary<string, CardMeta> LoadCards(string path)
    {
        var result = new Dictionary<string, CardMeta>(StringComparer.OrdinalIgnoreCase);
        foreach (Dictionary<string, string> row in ReadCsv(path))
        {
            string id = row["card_id"];
            if (!SimCatalog.CardTypes.ContainsKey(id))
            {
                throw new InvalidOperationException($"Unknown card id '{id}'.");
            }

            result.Add(id, new CardMeta(
                id,
                ParseInt(row, "cost"),
                ParseDecimal(row, "damage"),
                ParseInt(row, "hits"),
                ParseDecimal(row, "block"),
                ParseInt(row, "draw"),
                ParseInt(row, "energy"),
                ParseInt(row, "vulnerable"),
                ParseInt(row, "weak"),
                row["setup"],
                row["payoff"],
                ParseFlag(row, "temporary"),
                ParseFlag(row, "discard"),
                ParseInt(row, "priority")));
        }

        foreach (string id in SimCatalog.CardTypes.Keys)
        {
            if (!result.ContainsKey(id))
            {
                throw new InvalidOperationException($"cards.csv is missing '{id}'.");
            }
        }

        return result;
    }

    private static Dictionary<string, EnemySpec> LoadEnemies(string path)
    {
        var result = new Dictionary<string, EnemySpec>(StringComparer.OrdinalIgnoreCase);
        foreach (Dictionary<string, string> row in ReadCsv(path))
        {
            string id = row["id"];
            result.Add(id, new EnemySpec(id, ParseInt(row, "hp"), row["model"]));
        }

        CurrentEnemies = result;
        return result;
    }

    private static Dictionary<string, IReadOnlyList<Type>> LoadDecks(string path)
    {
        var grouped = new Dictionary<string, List<Type>>(StringComparer.OrdinalIgnoreCase);
        foreach (Dictionary<string, string> row in ReadCsv(path))
        {
            string deckId = row["deck_id"];
            string cardId = row["card_id"];
            int count = ParseInt(row, "count");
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

        CurrentDecks = grouped.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<Type>)pair.Value,
            StringComparer.OrdinalIgnoreCase);
        return CurrentDecks;
    }

    internal static Dictionary<string, IReadOnlyList<Type>> CurrentDecks =
        new Dictionary<string, IReadOnlyList<Type>>(StringComparer.OrdinalIgnoreCase);

    private static List<ExperimentSpec> LoadExperiments(string path)
    {
        var result = new List<ExperimentSpec>();
        foreach (Dictionary<string, string> row in ReadCsv(path))
        {
            result.Add(new ExperimentSpec(
                result.Count + 1,
                row["experiment_id"],
                row["question_id"],
                row["character_id"],
                row["deck_id"],
                row["enemy_id"],
                row["policy"].ToLowerInvariant(),
                ParseInt(row, "energy"),
                ParseInt(row, "draw"),
                row["upgrade_variant"],
                row["tracked_card"],
                ParseInt(row, "seeds")));
        }

        return result;
    }

    private static void ValidateExperiment(
        ExperimentSpec e,
        IReadOnlyDictionary<string, EnemySpec> enemies,
        IReadOnlyDictionary<string, IReadOnlyList<Type>> decks)
    {
        if (!enemies.ContainsKey(e.EnemyId)) throw new InvalidOperationException($"Unknown enemy '{e.EnemyId}'.");
        if (!decks.ContainsKey(e.DeckId)) throw new InvalidOperationException($"Unknown deck '{e.DeckId}'.");
        if (e.Seeds < 1) throw new InvalidOperationException($"{e.ExperimentId}: seeds must be positive.");
        if (e.QuestionId is not ("Q1" or "Q2" or "Q3a" or "Q4" or "Q5"))
            throw new InvalidOperationException($"{e.ExperimentId}: invalid question '{e.QuestionId}'.");
        if (e.Policy is not ("aggressive" or "defensive" or "balanced"))
            throw new InvalidOperationException($"{e.ExperimentId}: invalid policy '{e.Policy}'.");
        if (e.QuestionId == "Q5" && e.UpgradeVariant is not ("defend" or "shrug"))
            throw new InvalidOperationException($"{e.ExperimentId}: Q5 requires defend/shrug upgrade.");
        if (e.QuestionId != "Q5" && e.UpgradeVariant != "none")
            throw new InvalidOperationException($"{e.ExperimentId}: only Q5 accepts upgrades.");
        if (e.QuestionId == "Q4" && e.TrackedCard == "none")
            throw new InvalidOperationException($"{e.ExperimentId}: Q4 requires a tracked card.");
        if (e.QuestionId != "Q4" && e.TrackedCard != "none")
            throw new InvalidOperationException($"{e.ExperimentId}: only Q4 accepts tracked cards.");
        if (e.QuestionId == "Q4" && !decks[e.DeckId].Any(type =>
                string.Equals(SimCatalog.CardsByType[type].CardId, e.TrackedCard, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"{e.ExperimentId}: tracked card is absent from deck.");
    }

    internal static IEnumerable<Dictionary<string, string>> ReadCsv(string path)
    {
        string[] lines = File.ReadAllLines(path);
        if (lines.Length == 0) throw new InvalidOperationException($"Empty CSV: {path}");
        string[] header = lines[0].Split(',').Select(value => value.Trim()).ToArray();
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith('#')) throw new InvalidOperationException($"CSV comments are forbidden: {path}:{i + 1}");
            string[] values = line.Split(',');
            if (values.Length != header.Length)
                throw new InvalidOperationException($"CSV column mismatch: {path}:{i + 1}");
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < header.Length; j++) row[header[j]] = values[j].Trim();
            yield return row;
        }
    }

    private static int ParseInt(Dictionary<string, string> row, string key) =>
        int.Parse(row[key], NumberStyles.Integer, CultureInfo.InvariantCulture);

    private static decimal ParseDecimal(Dictionary<string, string> row, string key) =>
        decimal.Parse(row[key], NumberStyles.Number, CultureInfo.InvariantCulture);

    private static bool ParseFlag(Dictionary<string, string> row, string key) => row[key] switch
    {
        "0" => false,
        "1" => true,
        _ => throw new InvalidOperationException($"{key} must be 0/1 for {row["card_id"]}."),
    };

    private static string arg(string[] args, string name, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        }

        return fallback;
    }
}
