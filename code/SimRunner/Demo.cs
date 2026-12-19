using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Sts2Sim.Core.Commands;
using Sts2Sim.Core.Entities.Cards;
using Sts2Sim.Core.Entities.Players;
using Sts2Sim.Core.Entities.Relics;
using Sts2Sim.Core.Models;
using Sts2Sim.Core.Models.Cards;
using Sts2Sim.Core.Models.Powers;
using Sts2Sim.Core.ValueProps;

namespace SimRunner;

/// <summary>Live demo 的叠加修正器；与正式实验无关。可组合多个修正器（前端聚合后传入）。</summary>
public sealed record DemoModifiers(
    int EnergyDelta = 0,
    int DrawDelta = 0,
    int Strength = 0,
    int Dexterity = 0,
    int EnemyStrength = 0,
    int MaxCardsPerTurn = 0);

public sealed class DemoCardOverride
{
    public decimal? Damage { get; set; }
    public decimal? Block { get; set; }
    public int? Draw { get; set; }
    public int? Cost { get; set; }
}

/// <summary>Live demo 的可选修改项；正式实验传 null，行为与 2026-12-14 官方结果一致。</summary>
public sealed record DemoConfig(
    IReadOnlyDictionary<string, int>? DeckCounts = null,
    IReadOnlyDictionary<string, int>? Upgrades = null,
    int? EnemyHp = null,
    DemoModifiers? Modifiers = null,
    IReadOnlyDictionary<string, DemoCardOverride>? CardOverrides = null);

/// <summary>自定义演示遗物：限制每回合最多开始 N 张牌的出牌（类似 Velvet Choker 的代价侧）。</summary>
public sealed class DemoCardLimitRelic : RelicModel
{
    public int MaxCardsPerTurn { get; set; } = 6;

    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool ShouldReceiveCombatHooks => true;

    public override bool ShouldPlay(CardModel card, bool isAutoPlay) =>
        card.Owner != Owner ||
        (Owner.PlayerCombatState?.CardPlaysStartedThisTurn ?? 0) < MaxCardsPerTurn;
}

/// <summary>自定义演示遗物：按卡牌 id 覆盖能量费用（用于费用覆写与天鹅绒项圈对比）。</summary>
public sealed class DemoCostOverrideRelic : RelicModel
{
    public Dictionary<string, int> CardCosts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool ShouldReceiveCombatHooks => true;

    public override bool TryModifyEnergyCostInCombat(
        CardModel card,
        decimal originalCost,
        out decimal modifiedCost)
    {
        string cardId = SimCatalog.CardId(card);
        if (CardCosts.TryGetValue(cardId, out int cost))
        {
            modifiedCost = cost;
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }
}

/// <summary>可注入数值的 Sucker Punch（原类数值来自计算属性）。</summary>
public sealed class DemoSuckerPunch : CardModel, ICardDamageVariableProvider, ICardChoiceBaseValueProvider
{
    public decimal DamageValue { get; set; } = 8m;
    public decimal WeakValue { get; set; } = 1m;

    public override CardType Type => CardType.Attack;
    public override CardRarity Rarity => CardRarity.Common;
    public override TargetType TargetType => TargetType.AnyEnemy;
    protected override int CanonicalEnergyCost => 1;
    public CardChoiceBaseValues? CardChoiceBaseValues => new(Damage: (double)DamageValue);

    public bool TryGetThrashDamageVariable(out decimal amount)
    {
        amount = DamageValue;
        return true;
    }

    protected override async Task OnPlay(CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DamageValue).FromCard(this, cardPlay).Targeting(cardPlay.Target).Execute();
        await PowerCmd.Apply<WeakPower>(CombatState!, cardPlay.Target, WeakValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DamageValue += 2m;
        WeakValue += 1m;
    }
}

/// <summary>可注入数值的 Leg Sweep（原类数值来自计算属性）。</summary>
public sealed class DemoLegSweep : CardModel, ICardChoiceBaseValueProvider
{
    public decimal BlockValue { get; set; } = 11m;
    public decimal WeakValue { get; set; } = 2m;

    public override CardType Type => CardType.Skill;
    public override CardRarity Rarity => CardRarity.Uncommon;
    public override TargetType TargetType => TargetType.AnyEnemy;
    protected override int CanonicalEnergyCost => 2;
    public override bool GainsBlock => true;
    public CardChoiceBaseValues? CardChoiceBaseValues => new(Block: (double)BlockValue);

    protected override async Task OnPlay(CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.GainBlock(CombatState!, Owner.Creature, BlockValue, ValueProp.Move, this, cardPlay);
        await PowerCmd.Apply<WeakPower>(CombatState!, cardPlay.Target, WeakValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        BlockValue += 3m;
        WeakValue += 1m;
    }
}

/// <summary>可注入伤害数值的 Silent 基础 Strike（原类由只读 GeneratedCardSpec 驱动）。</summary>
public sealed class DemoStrikeSilent : GeneratedCardModel
{
    public decimal DamageValue { get; set; } = 6m;

    protected override GeneratedCardSpec Spec => new(
        1, 0, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy,
        false, false, false, Array.Empty<CardKeyword>(),
        DamageValue, 1, 0m, 0, 0, 0,
        0m, 0m, 0m, 0m, 0m,
        3m, 0m, 0, 0,
        0m, 0m, false, null, null);

    protected override IReadOnlyCollection<CardTag> CanonicalTags => new[] { CardTag.Strike };
}

/// <summary>可注入格挡数值的 Silent 基础 Defend。</summary>
public sealed class DemoDefendSilent : GeneratedCardModel
{
    public decimal BlockValue { get; set; } = 5m;

    protected override GeneratedCardSpec Spec => new(
        1, 0, CardType.Skill, CardRarity.Basic, TargetType.Self,
        false, false, false, Array.Empty<CardKeyword>(),
        0m, 1, BlockValue, 0, 0, 0,
        0m, 0m, 0m, 0m, 0m,
        0m, 3m, 0, 0,
        0m, 0m, false, null, null);

    protected override IReadOnlyCollection<CardTag> CanonicalTags => new[] { CardTag.Defend };
}

public sealed class DemoRequest
{
    public string? CharacterId { get; set; }
    public Dictionary<string, int>? Deck { get; set; }
    public Dictionary<string, int>? Upgrades { get; set; }
    public string? EnemyId { get; set; }
    public int? EnemyHp { get; set; }
    public string? Policy { get; set; }
    public int? Energy { get; set; }
    public int? Draw { get; set; }
    public List<DemoModifier>? Modifiers { get; set; }
    public Dictionary<string, DemoCardOverride>? CardOverrides { get; set; }
    public string? TrackedCard { get; set; }
    public int? Seeds { get; set; }
}

public sealed class DemoModifier
{
    public string Type { get; set; } = "";
    public int Amount { get; set; }
}

public sealed record DemoScenarioState(
    string CharacterId,
    IReadOnlyDictionary<string, int> Deck,
    IReadOnlyDictionary<string, int> Upgrades,
    string EnemyId,
    int EnemyHp,
    string Policy,
    int Energy,
    int Draw,
    int EffectiveEnergy,
    int EffectiveDraw,
    DemoModifiers Modifiers,
    IReadOnlyDictionary<string, DemoCardOverride> CardOverrides,
    string TrackedCard,
    int Seeds);

public sealed record DemoSummary(
    int Seeds,
    double HpMean,
    double HpStd,
    double HpQ95,
    double HpMedian,
    int HpMin,
    int HpMax,
    double NetHpMean,
    double NetHpQ95,
    double WinRate,
    double TurnsMean,
    double TurnsQ95,
    int Deaths,
    int Timeouts);

public sealed record DemoOfficialBaseline(
    string DeckId,
    string EnemyId,
    string Policy,
    int Energy,
    int Draw,
    int Seeds,
    double HpMean,
    double HpQ95,
    double HpMeanCiLo,
    double HpMeanCiHi,
    double HpQ95CiLo,
    double HpQ95CiHi,
    double TurnsMean);

public sealed record DemoSimResponse(
    DemoScenarioState Scenario,
    DemoSummary Summary,
    int[] HpLosses,
    int[] NetHpLosses,
    int[] Turns,
    int[] FirstDrawTurns,
    int[] FirstPlayTurns,
    double ElapsedMs,
    bool Cached,
    DemoOfficialBaseline? OfficialBaseline);

public sealed record DemoCardInfo(
    string Id,
    string Label,
    string Type,
    int Cost,
    decimal Damage,
    int Hits,
    decimal Block,
    int Draw,
    bool EditableDamage,
    bool EditableBlock,
    bool EditableDraw,
    bool EditableCost,
    bool Deckable);

public sealed record DemoDeckTemplate(
    string Id,
    string Label,
    string CharacterId,
    IReadOnlyDictionary<string, int> Deck,
    IReadOnlyDictionary<string, int> Upgrades);

public sealed record DemoEnemyInfo(string Id, string Label, int Hp);

public sealed record DemoLimits(
    int EnergyMin,
    int EnergyMax,
    int DrawMin,
    int DrawMax,
    int SeedsMin,
    int SeedsMax,
    int EnemyHpMin,
    int EnemyHpMax,
    decimal DamageMin,
    decimal DamageMax,
    decimal BlockMin,
    decimal BlockMax,
    int DrawOverrideMin,
    int DrawOverrideMax,
    int CostMin,
    int CostMax,
    int MaxCardsMin,
    int MaxCardsMax,
    int DeckSizeMin,
    int DeckSizeMax,
    int CardCountMax);

public sealed record DemoDefaultScenario(
    string CharacterId,
    IReadOnlyDictionary<string, int> Deck,
    string EnemyId,
    int EnemyHp,
    string Policy,
    int Energy,
    int Draw,
    int Seeds);

public sealed record DemoScenarioPreset(
    string Id,
    string Label,
    string Group,
    string Description,
    string CharacterId,
    IReadOnlyDictionary<string, int> Deck,
    IReadOnlyDictionary<string, int> Upgrades,
    string EnemyId,
    int EnemyHp,
    string Policy,
    int Energy,
    int Draw,
    IReadOnlyList<DemoModifier> Modifiers,
    IReadOnlyDictionary<string, DemoCardOverride> CardOverrides,
    string TrackedCard,
    int Seeds);

public sealed record DemoMeta(
    string DataVersion,
    int MaxTurns,
    IReadOnlyList<string> Characters,
    IReadOnlyList<DemoCardInfo> Cards,
    IReadOnlyList<DemoDeckTemplate> DeckTemplates,
    IReadOnlyList<DemoEnemyInfo> Enemies,
    IReadOnlyList<string> Policies,
    DemoLimits Limits,
    DemoDefaultScenario DefaultScenario,
    IReadOnlyList<DemoScenarioPreset> ScenarioTemplates,
    DemoOfficialBaseline? OfficialBaseline);

public static class DemoServer
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
    };

    private static readonly ConcurrentDictionary<string, DemoSimResponse> Cache = new();
    private static readonly SemaphoreSlim SimLock = new(1, 1);
    private static DemoOfficialBaseline? _officialBaseline;
    private static Dictionary<string, CardMeta> _baseCards = new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<string, int> _defaultDeck = new(StringComparer.OrdinalIgnoreCase);
    private static int _maxTurns = 50;
    private const string DataVersion = "v0.114.0";

    private const string DefaultCharacter = "ironclad";
    private const string DefaultDeckId = "q1_bash";
    private const string DefaultEnemy = "seapunk";
    private const string DefaultPolicy = "balanced";
    private const int DefaultEnergy = 3;
    private const int DefaultDraw = 5;
    private const int DefaultSeeds = 100;

    private const int EnergyMin = 1;
    private const int EnergyMax = 6;
    private const int EffectiveEnergyMax = 8;
    private const int DrawMin = 1;
    private const int DrawMax = 8;
    private const int EffectiveDrawMax = 10;
    private const int SeedsMin = 10;
    private const int SeedsMax = 500;
    private const int EnemyHpMin = 10;
    private const int EnemyHpMax = 200;
    private const decimal DamageMin = 0m;
    private const decimal DamageMax = 30m;
    private const decimal BlockMin = 0m;
    private const decimal BlockMax = 30m;
    private const int DrawOverrideMin = 0;
    private const int DrawOverrideMax = 5;
    private const int CostMin = 0;
    private const int CostMax = 5;
    private const int MaxCardsMin = 1;
    private const int MaxCardsMax = 10;
    private const int DeckSizeMin = 1;
    private const int DeckSizeMax = 30;
    private const int CardCountMax = 15;

    private static readonly string[] ValidCharacters = ["ironclad", "silent"];
    private static readonly string[] ValidPolicies = ["aggressive", "defensive", "balanced"];

    private static readonly HashSet<string> EditableDamage = new(StringComparer.OrdinalIgnoreCase)
    {
        "strike_ironclad", "strike_silent", "bash", "twin_strike",
        "neutralize", "setup_strike", "dismantle", "flechettes",
        "dash", "predator", "sucker_punch",
    };

    private static readonly HashSet<string> EditableBlock = new(StringComparer.OrdinalIgnoreCase)
    {
        "defend_ironclad", "defend_silent", "survivor", "shrug_it_off",
        "dash", "leg_sweep",
    };

    private static readonly HashSet<string> EditableDraw = new(StringComparer.OrdinalIgnoreCase)
    {
        "shrug_it_off",
    };

    private static readonly Dictionary<string, string> CardLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["strike_ironclad"] = "Strike (Ironclad)",
        ["defend_ironclad"] = "Defend (Ironclad)",
        ["bash"] = "Bash",
        ["twin_strike"] = "Twin Strike",
        ["strike_silent"] = "Strike (Silent)",
        ["defend_silent"] = "Defend (Silent)",
        ["neutralize"] = "Neutralize",
        ["survivor"] = "Survivor",
        ["shrug_it_off"] = "Shrug It Off",
        ["setup_strike"] = "Setup Strike",
        ["dismantle"] = "Dismantle",
        ["anticipate"] = "Anticipate",
        ["flechettes"] = "Flechettes",
        ["dash"] = "Dash（冲刺）",
        ["predator"] = "Predator（猎杀者）",
        ["leg_sweep"] = "Leg Sweep（扫腿）",
        ["sucker_punch"] = "Sucker Punch（先制打击）",
        ["cloak_and_dagger"] = "Cloak and Dagger（斗篷与匕首）",
        ["blade_dance"] = "Blade Dance（刀刃之舞）",
        ["shiv"] = "Shiv（小刀）",
    };

    private static readonly HashSet<string> AttackCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "strike_ironclad", "strike_silent", "bash", "twin_strike",
        "neutralize", "setup_strike", "dismantle", "flechettes",
        "dash", "predator", "sucker_punch", "shiv",
    };

    private static readonly (string Id, string Label)[] TemplateCatalog =
    [
        ("q1_bash", "Ironclad 初始（Bash）"),
        ("q1_twin", "Ironclad Twin Strike 对照"),
        ("silent_initial", "Silent 初始"),
        ("q2_minus", "Silent 少一对打防"),
        ("q2_plus", "Silent 多一对打防"),
        ("q4_iron_setup", "Ironclad + Setup Strike"),
        ("q4_iron_dismantle", "Ironclad + Dismantle"),
        ("q4_silent_anticipate", "Silent + Anticipate"),
        ("q4_silent_flechettes", "Silent + Flechettes"),
        ("q5_base", "Ironclad 5 打 4 防 + Shrug"),
        ("q5_atk", "Ironclad 6 打 3 防 + Shrug"),
        ("q5_def", "Ironclad 4 打 5 防 + Shrug"),
    ];

    private static readonly (string Id, string Label)[] EnemyCatalog =
    [
        ("nibbit", "Nibbit"),
        ("shrinker_beetle", "Shrinker Beetle"),
        ("seapunk", "Seapunk"),
        ("byrdonis", "异鸟（Byrdonis）"),
        ("coral", "珊瑚（Skulking Colony）"),
    ];

    public static async Task<int> RunAsync(string[] args, int maxTurns)
    {
        _maxTurns = maxTurns;
        _baseCards = SimCatalog.Cards.ToDictionary(
            pair => pair.Key,
            pair => pair.Value,
            StringComparer.OrdinalIgnoreCase);
        _defaultDeck = BuildDeckCounts(DefaultDeckId);
        string webDir = ResolveWebDir(arg(args, "--web", "code/live-demo"));
        string resultsPath = arg(args, "--results", "results/summary.csv");
        _officialBaseline = TryLoadOfficialBaseline(resultsPath);
        int port = int.Parse(arg(args, "--port", "5173"), CultureInfo.InvariantCulture);
        bool openBrowser = args.Contains("--open", StringComparer.OrdinalIgnoreCase);

        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://localhost:{port}");
        WebApplication app = builder.Build();

        var provider = new PhysicalFileProvider(webDir);
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = provider });

        app.MapGet("/api/meta", () => Results.Json(BuildMeta(), JsonOpts));

        app.MapPost("/api/simulate", async (HttpContext context) =>
        {
            DemoRequest? request;
            try
            {
                request = await JsonSerializer.DeserializeAsync<DemoRequest>(
                    context.Request.Body, JsonOpts);
            }
            catch (JsonException ex)
            {
                return Results.Json(new { error = $"Invalid JSON: {ex.Message}" }, JsonOpts, statusCode: 400);
            }

            if (request is null)
            {
                return Results.Json(new { error = "Empty request body." }, JsonOpts, statusCode: 400);
            }

            try
            {
                DemoSimResponse response = await SimulateAsync(request);
                return Results.Json(response, JsonOpts);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(new { error = ex.Message }, JsonOpts, statusCode: 400);
            }
            catch (Exception ex)
            {
                return Results.Json(new { error = ex.Message }, JsonOpts, statusCode: 500);
            }
        });

        Console.WriteLine($"Live demo: http://localhost:{port}");
        Console.WriteLine($"Web root: {webDir}");
        if (_officialBaseline is not null)
        {
            Console.WriteLine(
                $"Official baseline: hp_mean={_officialBaseline.HpMean:0.000}, " +
                $"q95={_officialBaseline.HpQ95:0.###}, turns={_officialBaseline.TurnsMean:0.000}");
        }

        if (openBrowser)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(600);
                try
                {
                    Process.Start(new ProcessStartInfo($"http://localhost:{port}")
                    {
                        UseShellExecute = true,
                    });
                }
                catch
                {
                    // The printed URL is enough if the browser cannot be launched.
                }
            });
        }

        // Warm JIT and precompute the official baseline so the page opens with a cached baseline.
        _ = Task.Run(async () =>
        {
            try
            {
                await SimulateAsync(DefaultRequest());
            }
            catch
            {
                // Best-effort only; a failed prewarm must not affect the server.
            }
        });

        await app.RunAsync();
        return 0;
    }

    private static DemoRequest DefaultRequest() => new()
    {
        CharacterId = DefaultCharacter,
        Deck = new Dictionary<string, int>(_defaultDeck, StringComparer.OrdinalIgnoreCase),
        EnemyId = DefaultEnemy,
        EnemyHp = null,
        Policy = DefaultPolicy,
        Energy = DefaultEnergy,
        Draw = DefaultDraw,
        Modifiers = new List<DemoModifier>(),
        CardOverrides = new Dictionary<string, DemoCardOverride>(StringComparer.OrdinalIgnoreCase),
        Seeds = DefaultSeeds,
    };

    private static DemoMeta BuildMeta()
    {
        var cards = new List<DemoCardInfo>();
        foreach (string cardId in SimCatalog.CardOrder)
        {
            CardMeta meta = _baseCards[cardId];
            cards.Add(new DemoCardInfo(
                cardId,
                CardLabels.TryGetValue(cardId, out string? label) ? label : cardId,
                AttackCards.Contains(cardId) ? "Attack" : "Skill",
                meta.Cost,
                meta.Damage,
                meta.Hits,
                meta.Block,
                meta.Draw,
                EditableDamage.Contains(cardId),
                EditableBlock.Contains(cardId),
                EditableDraw.Contains(cardId),
                EditableCost: true,
                Deckable: !string.Equals(cardId, "shiv", StringComparison.OrdinalIgnoreCase)));
        }

        var templates = new List<DemoDeckTemplate>();
        foreach ((string id, string label) in TemplateCatalog)
        {
            if (!Program.CurrentDecks.ContainsKey(id)) continue;
            Dictionary<string, int> counts = BuildDeckCounts(id);
            templates.Add(new DemoDeckTemplate(
                id, label, InferCharacter(counts), counts,
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)));
        }

        Dictionary<string, int> silentBase = BuildDeckCounts("silent_initial");
        Dictionary<string, int> deckA = OrderDeck(silentBase, new Dictionary<string, int>
        {
            ["dash"] = 1,
            ["predator"] = 1,
            ["leg_sweep"] = 1,
        });
        Dictionary<string, int> deckB = OrderDeck(silentBase, new Dictionary<string, int>
        {
            ["sucker_punch"] = 1,
            ["cloak_and_dagger"] = 1,
            ["blade_dance"] = 1,
        });
        var deckBUpgrades = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["cloak_and_dagger"] = 1,
            ["blade_dance"] = 1,
        };
        templates.Add(new DemoDeckTemplate(
            "silent_choker_a",
            "Silent 卡组1：+冲刺/猎杀者/扫腿",
            "silent",
            deckA,
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)));
        templates.Add(new DemoDeckTemplate(
            "silent_choker_b",
            "Silent 卡组2：+先制打击/斗篷与匕首+/刀刃之舞+",
            "silent",
            deckB,
            deckBUpgrades));

        var enemies = new List<DemoEnemyInfo>();
        foreach ((string id, string label) in EnemyCatalog)
        {
            if (!Program.CurrentEnemies.TryGetValue(id, out EnemySpec? spec)) continue;
            enemies.Add(new DemoEnemyInfo(id, label, spec.Hp));
        }

        int defaultEnemyHp = Program.CurrentEnemies[DefaultEnemy].Hp;
        var limits = new DemoLimits(
            EnergyMin, EnergyMax,
            DrawMin, DrawMax,
            SeedsMin, SeedsMax,
            EnemyHpMin, EnemyHpMax,
            DamageMin, DamageMax,
            BlockMin, BlockMax,
            DrawOverrideMin, DrawOverrideMax,
            CostMin, CostMax,
            MaxCardsMin, MaxCardsMax,
            DeckSizeMin, DeckSizeMax, CardCountMax);
        var defaultScenario = new DemoDefaultScenario(
            DefaultCharacter,
            new Dictionary<string, int>(_defaultDeck, StringComparer.OrdinalIgnoreCase),
            DefaultEnemy,
            defaultEnemyHp,
            DefaultPolicy,
            DefaultEnergy,
            DefaultDraw,
            DefaultSeeds);
        return new DemoMeta(
            DataVersion,
            _maxTurns,
            ValidCharacters.ToArray(),
            cards,
            templates,
            enemies,
            ValidPolicies.ToArray(),
            limits,
            defaultScenario,
            BuildScenarioTemplates(silentBase, deckA, deckB, deckBUpgrades),
            _officialBaseline);
    }

    private static Dictionary<string, int> OrderDeck(
        Dictionary<string, int> baseDeck,
        Dictionary<string, int> additions)
    {
        var combined = new Dictionary<string, int>(baseDeck, StringComparer.OrdinalIgnoreCase);
        foreach ((string cardId, int count) in additions)
        {
            combined[cardId] = combined.TryGetValue(cardId, out int existing) ? existing + count : count;
        }

        var ordered = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string cardId in SimCatalog.CardOrder)
        {
            if (combined.TryGetValue(cardId, out int count) && count > 0) ordered[cardId] = count;
        }

        return ordered;
    }

    private static DemoScenarioPreset MakePreset(
        string id,
        string label,
        string group,
        string description,
        string characterId,
        Dictionary<string, int> deck,
        Dictionary<string, int>? upgrades,
        string enemyId,
        int? enemyHp,
        string policy,
        int energy,
        int draw,
        IEnumerable<DemoModifier>? modifiers = null,
        Dictionary<string, DemoCardOverride>? overrides = null,
        string trackedCard = "none",
        int seeds = DefaultSeeds)
    {
        int hp = enemyHp ?? Program.CurrentEnemies[enemyId].Hp;
        return new DemoScenarioPreset(
            id,
            label,
            group,
            description,
            characterId,
            new Dictionary<string, int>(deck, StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, int>(upgrades ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase),
            enemyId,
            hp,
            policy,
            energy,
            draw,
            (modifiers ?? Enumerable.Empty<DemoModifier>()).ToList(),
            overrides ?? new Dictionary<string, DemoCardOverride>(StringComparer.OrdinalIgnoreCase),
            trackedCard,
            seeds);
    }

    private static IReadOnlyList<DemoScenarioPreset> BuildScenarioTemplates(
        Dictionary<string, int> silentBase,
        Dictionary<string, int> deckA,
        Dictionary<string, int> deckB,
        Dictionary<string, int> deckBUpgrades)
    {
        var presets = new List<DemoScenarioPreset>();
        var iron = new Dictionary<string, int>(_defaultDeck, StringComparer.OrdinalIgnoreCase);
        var emptyUpgrades = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        DemoModifier[] Energy1 = [new DemoModifier { Type = "energy", Amount = 1 }];
        DemoModifier[] Choker = [new DemoModifier { Type = "energy", Amount = 1 }, new DemoModifier { Type = "max_cards", Amount = 6 }];
        DemoModifier[] Fasting = [new DemoModifier { Type = "energy", Amount = -1 }, new DemoModifier { Type = "strength", Amount = 3 }, new DemoModifier { Type = "dexterity", Amount = 3 }];
        DemoModifier[] FastingPlus = [new DemoModifier { Type = "energy", Amount = -1 }, new DemoModifier { Type = "strength", Amount = 4 }, new DemoModifier { Type = "dexterity", Amount = 4 }];

        presets.Add(MakePreset("baseline", "Baseline（官方 Q1 E0015）", "之前用例",
            "3 能量 / 抽 5 · Ironclad 初始 · Seapunk · balanced", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 3, 5));
        presets.Add(MakePreset("free_energy", "Free +1 Energy", "之前用例",
            "4 能量 / 抽 5（+1 能量基准）", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 3, 5, Energy1));
        presets.Add(MakePreset("philosophers_stone", "Philosopher's Stone", "之前用例",
            "+1 能量，敌人 +1 力量", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 3, 5,
            [new DemoModifier { Type = "energy", Amount = 1 }, new DemoModifier { Type = "enemy_strength", Amount = 1 }]));
        presets.Add(MakePreset("velvet_choker_old", "Velvet Choker（旧牌组）", "之前用例",
            "+1 能量，每回合最多 6 张（Ironclad 初始）", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 3, 5, Choker));
        presets.Add(MakePreset("fasting", "Fasting", "之前用例",
            "−1 能量，+3 力量 +3 敏捷", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 3, 5, Fasting));
        presets.Add(MakePreset("fasting_plus", "Fasting+", "之前用例",
            "−1 能量，+4 力量 +4 敏捷", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 3, 5, FastingPlus));
        presets.Add(MakePreset("energy_2", "2 Energy（Q1 悬崖）", "之前用例",
            "2 能量 / 抽 5", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 2, 5));
        presets.Add(MakePreset("strike_4", "Strike 伤害 4", "之前用例",
            "StrikeIronclad.damage 6 → 4", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 3, 5, null,
            new Dictionary<string, DemoCardOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["strike_ironclad"] = new DemoCardOverride { Damage = 4m },
            }));
        presets.Add(MakePreset("strike_10", "Strike 伤害 10", "之前用例",
            "StrikeIronclad.damage 6 → 10", "ironclad", iron, emptyUpgrades,
            "seapunk", 48, "balanced", 3, 5, null,
            new Dictionary<string, DemoCardOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["strike_ironclad"] = new DemoCardOverride { Damage = 10m },
            }));

        // Velvet Choker comparisons on strong Silent decks and elite enemies.
        presets.Add(MakePreset("silent_byrdonis", "Silent 初始 vs 异鸟", "天鹅绒项圈对比实验",
            "Silent 初始，3 能量 / 抽 5，无修正器", "silent", silentBase, emptyUpgrades,
            "byrdonis", 90, "balanced", 3, 5));
        presets.Add(MakePreset("silent_coral", "Silent 初始 vs 珊瑚", "天鹅绒项圈对比实验",
            "Silent 初始，3 能量 / 抽 5，无修正器", "silent", silentBase, emptyUpgrades,
            "coral", 80, "balanced", 3, 5));
        presets.Add(MakePreset("deck_a_free_byrdonis", "卡组1 + Free +1 vs 异鸟", "天鹅绒项圈对比实验",
            "卡组1（冲刺/猎杀者/扫腿）+1 能量", "silent", deckA, emptyUpgrades,
            "byrdonis", 90, "balanced", 3, 5, Energy1));
        presets.Add(MakePreset("deck_a_choker_byrdonis", "卡组1 + Choker vs 异鸟", "天鹅绒项圈对比实验",
            "卡组1 +1 能量 + 每回合最多 6 张", "silent", deckA, emptyUpgrades,
            "byrdonis", 90, "balanced", 3, 5, Choker));
        presets.Add(MakePreset("deck_a_free_coral", "卡组1 + Free +1 vs 珊瑚", "天鹅绒项圈对比实验",
            "卡组1（冲刺/猎杀者/扫腿）+1 能量", "silent", deckA, emptyUpgrades,
            "coral", 80, "balanced", 3, 5, Energy1));
        presets.Add(MakePreset("deck_a_choker_coral", "卡组1 + Choker vs 珊瑚", "天鹅绒项圈对比实验",
            "卡组1 +1 能量 + 每回合最多 6 张", "silent", deckA, emptyUpgrades,
            "coral", 80, "balanced", 3, 5, Choker));
        presets.Add(MakePreset("deck_b_free_byrdonis", "卡组2 + Free +1 vs 异鸟", "天鹅绒项圈对比实验",
            "卡组2（先制打击/斗篷与匕首+/刀刃之舞+）+1 能量", "silent", deckB, deckBUpgrades,
            "byrdonis", 90, "balanced", 3, 5, Energy1));
        presets.Add(MakePreset("deck_b_choker_byrdonis", "卡组2 + Choker vs 异鸟", "天鹅绒项圈对比实验",
            "卡组2 +1 能量 + 每回合最多 6 张", "silent", deckB, deckBUpgrades,
            "byrdonis", 90, "balanced", 3, 5, Choker));
        presets.Add(MakePreset("deck_b_free_coral", "卡组2 + Free +1 vs 珊瑚", "天鹅绒项圈对比实验",
            "卡组2（先制打击/斗篷与匕首+/刀刃之舞+）+1 能量", "silent", deckB, deckBUpgrades,
            "coral", 80, "balanced", 3, 5, Energy1));
        presets.Add(MakePreset("deck_b_choker_coral", "卡组2 + Choker vs 珊瑚", "天鹅绒项圈对比实验",
            "卡组2 +1 能量 + 每回合最多 6 张", "silent", deckB, deckBUpgrades,
            "coral", 80, "balanced", 3, 5, Choker));

        return presets;
    }

    private static Dictionary<string, int> BuildDeckCounts(string deckId)
    {
        if (!Program.CurrentDecks.TryGetValue(deckId, out IReadOnlyList<Type>? types))
            throw new InvalidOperationException($"Unknown deck template '{deckId}'.");
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (Type type in types)
        {
            CardMeta meta = SimCatalog.CardsByType[type];
            counts[meta.CardId] = counts.TryGetValue(meta.CardId, out int count) ? count + 1 : 1;
        }

        var ordered = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string cardId in SimCatalog.CardOrder)
        {
            if (counts.TryGetValue(cardId, out int count)) ordered[cardId] = count;
        }

        return ordered;
    }

    private static string InferCharacter(IReadOnlyDictionary<string, int> deck)
    {
        bool hasSilent = deck.Keys.Any(id =>
            id.Contains("silent", StringComparison.OrdinalIgnoreCase) ||
            id is "neutralize" or "survivor" or "anticipate" or "flechettes");
        bool hasIronclad = deck.Keys.Any(id =>
            id.Contains("ironclad", StringComparison.OrdinalIgnoreCase) ||
            id is "bash" or "twin_strike" or "shrug_it_off" or "setup_strike" or "dismantle");
        return hasSilent && !hasIronclad ? "silent" : "ironclad";
    }

    private sealed record NormalizedDemo(
        string CharacterId,
        Dictionary<string, int> Deck,
        Dictionary<string, int> Upgrades,
        string EnemyId,
        int EnemyHp,
        string Policy,
        int Energy,
        int Draw,
        int EffectiveEnergy,
        int EffectiveDraw,
        DemoModifiers Modifiers,
        Dictionary<string, DemoCardOverride> CardOverrides,
        string TrackedCard,
        int Seeds,
        string Key)
    {
        public DemoScenarioState ToState() => new(
            CharacterId,
            Deck,
            Upgrades,
            EnemyId,
            EnemyHp,
            Policy,
            Energy,
            Draw,
            EffectiveEnergy,
            EffectiveDraw,
            Modifiers,
            CardOverrides,
            TrackedCard,
            Seeds);
    }

    private static NormalizedDemo Normalize(DemoRequest request)
    {
        string character = (request.CharacterId ?? DefaultCharacter).Trim().ToLowerInvariant();
        if (!ValidCharacters.Contains(character))
            throw new InvalidOperationException($"Unknown character '{request.CharacterId}'.");

        var deck = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (request.Deck is null)
        {
            foreach ((string id, int count) in _defaultDeck) deck[id] = count;
        }
        else
        {
            foreach ((string rawId, int count) in request.Deck)
            {
                string id = rawId.Trim().ToLowerInvariant();
                if (!_baseCards.ContainsKey(id))
                    throw new InvalidOperationException($"Unknown card id '{rawId}' in deck.");
                if (count < 0 || count > CardCountMax)
                    throw new InvalidOperationException(
                        $"Card count for '{id}' must be between 0 and {CardCountMax}.");
                if (count > 0)
                    deck[id] = deck.TryGetValue(id, out int existing) ? existing + count : count;
            }
        }

        int deckSize = deck.Values.Sum();
        if (deckSize < DeckSizeMin || deckSize > DeckSizeMax)
            throw new InvalidOperationException(
                $"Deck size must be between {DeckSizeMin} and {DeckSizeMax} (got {deckSize}).");
        var orderedDeck = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string cardId in SimCatalog.CardOrder)
        {
            if (deck.TryGetValue(cardId, out int count)) orderedDeck[cardId] = count;
        }

        var upgrades = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (request.Upgrades is not null)
        {
            foreach ((string rawId, int count) in request.Upgrades)
            {
                if (count == 0) continue;
                string id = rawId.Trim().ToLowerInvariant();
                if (!_baseCards.ContainsKey(id))
                    throw new InvalidOperationException($"Unknown card id '{rawId}' in upgrades.");
                if (!orderedDeck.TryGetValue(id, out int inDeck) || inDeck <= 0)
                    throw new InvalidOperationException(
                        $"Cannot upgrade card '{id}' because it is not in the deck.");
                if (count < 0 || count > inDeck)
                    throw new InvalidOperationException(
                        $"Upgrade count for '{id}' must be between 0 and its deck count ({inDeck}).");
                upgrades[id] = count;
            }
        }

        var orderedUpgrades = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string cardId in SimCatalog.CardOrder)
        {
            if (upgrades.TryGetValue(cardId, out int count)) orderedUpgrades[cardId] = count;
        }

        string trackedCard = (request.TrackedCard ?? "none").Trim().ToLowerInvariant();
        if (trackedCard.Length == 0) trackedCard = "none";
        if (trackedCard != "none")
        {
            if (!_baseCards.ContainsKey(trackedCard))
                throw new InvalidOperationException($"Unknown tracked card '{request.TrackedCard}'.");
            if (!orderedDeck.TryGetValue(trackedCard, out int trackedCount) || trackedCount <= 0)
                throw new InvalidOperationException(
                    $"Tracked card '{trackedCard}' must be present in the deck.");
        }

        string enemyId = (request.EnemyId ?? DefaultEnemy).Trim().ToLowerInvariant();
        if (!Program.CurrentEnemies.TryGetValue(enemyId, out EnemySpec? enemySpec))
            throw new InvalidOperationException($"Unknown enemy '{request.EnemyId}'.");
        int enemyHp = request.EnemyHp ?? enemySpec.Hp;
        if (enemyHp < EnemyHpMin || enemyHp > EnemyHpMax)
            throw new InvalidOperationException(
                $"enemyHp must be between {EnemyHpMin} and {EnemyHpMax}.");

        string policy = (request.Policy ?? DefaultPolicy).Trim().ToLowerInvariant();
        if (!ValidPolicies.Contains(policy))
            throw new InvalidOperationException($"Unknown policy '{request.Policy}'.");

        int energy = request.Energy ?? DefaultEnergy;
        if (energy < EnergyMin || energy > EnergyMax)
            throw new InvalidOperationException($"energy must be between {EnergyMin} and {EnergyMax}.");
        int draw = request.Draw ?? DefaultDraw;
        if (draw < DrawMin || draw > DrawMax)
            throw new InvalidOperationException($"draw must be between {DrawMin} and {DrawMax}.");
        int seeds = request.Seeds ?? DefaultSeeds;
        if (seeds < SeedsMin || seeds > SeedsMax)
            throw new InvalidOperationException($"seeds must be between {SeedsMin} and {SeedsMax}.");

        DemoModifiers modifiers = NormalizeModifiers(request.Modifiers);
        int effectiveEnergy = energy + modifiers.EnergyDelta;
        if (effectiveEnergy < 1 || effectiveEnergy > EffectiveEnergyMax)
            throw new InvalidOperationException(
                $"Effective energy (base + modifiers) must be between 1 and {EffectiveEnergyMax} (got {effectiveEnergy}).");
        int effectiveDraw = draw + modifiers.DrawDelta;
        if (effectiveDraw < 1 || effectiveDraw > EffectiveDrawMax)
            throw new InvalidOperationException(
                $"Effective draw (base + modifiers) must be between 1 and {EffectiveDrawMax} (got {effectiveDraw}).");

        Dictionary<string, DemoCardOverride> overrides = NormalizeOverrides(request.CardOverrides);
        string key = CanonicalKey(
            character, orderedDeck, orderedUpgrades, enemyId, enemyHp, policy, energy, draw,
            effectiveEnergy, effectiveDraw, modifiers, overrides, trackedCard, seeds);
        return new NormalizedDemo(
            character, orderedDeck, orderedUpgrades, enemyId, enemyHp, policy, energy, draw,
            effectiveEnergy, effectiveDraw, modifiers, overrides, trackedCard, seeds, key);
    }

    private static DemoModifiers NormalizeModifiers(List<DemoModifier>? raw)
    {
        int energyDelta = 0;
        int drawDelta = 0;
        int strength = 0;
        int dexterity = 0;
        int enemyStrength = 0;
        int? maxCards = null;
        foreach (DemoModifier? modifier in raw ?? Enumerable.Empty<DemoModifier>())
        {
            if (modifier is null) continue;
            string type = (modifier.Type ?? "")
                .Trim()
                .ToLowerInvariant()
                .Replace('-', '_')
                .Replace(' ', '_');
            if (type.Length == 0) continue;
            int amount = modifier.Amount;
            switch (type)
            {
                case "energy":
                    if (amount < -3 || amount > 5)
                        throw new InvalidOperationException("energy modifier must be between -3 and 5.");
                    energyDelta += amount;
                    break;
                case "draw":
                    if (amount < -3 || amount > 5)
                        throw new InvalidOperationException("draw modifier must be between -3 and 5.");
                    drawDelta += amount;
                    break;
                case "strength":
                case "player_strength":
                    if (amount < -5 || amount > 10)
                        throw new InvalidOperationException("strength modifier must be between -5 and 10.");
                    strength += amount;
                    break;
                case "dexterity":
                case "player_dexterity":
                    if (amount < -5 || amount > 10)
                        throw new InvalidOperationException("dexterity modifier must be between -5 and 10.");
                    dexterity += amount;
                    break;
                case "enemy_strength":
                    if (amount < -5 || amount > 10)
                        throw new InvalidOperationException("enemy_strength modifier must be between -5 and 10.");
                    enemyStrength += amount;
                    break;
                case "max_cards":
                case "max_cards_per_turn":
                    if (amount < MaxCardsMin || amount > MaxCardsMax)
                        throw new InvalidOperationException(
                            $"max_cards modifier must be between {MaxCardsMin} and {MaxCardsMax}.");
                    maxCards = maxCards is null ? amount : Math.Min(maxCards.Value, amount);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown modifier type '{modifier.Type}'.");
            }
        }

        if (strength < -5 || strength > 10)
            throw new InvalidOperationException("Aggregated strength modifier must be between -5 and 10.");
        if (dexterity < -5 || dexterity > 10)
            throw new InvalidOperationException("Aggregated dexterity modifier must be between -5 and 10.");
        if (enemyStrength < -5 || enemyStrength > 10)
            throw new InvalidOperationException("Aggregated enemy_strength modifier must be between -5 and 10.");
        return new DemoModifiers(
            energyDelta, drawDelta, strength, dexterity, enemyStrength, maxCards ?? 0);
    }

    private static Dictionary<string, DemoCardOverride> NormalizeOverrides(
        Dictionary<string, DemoCardOverride>? raw)
    {
        var result = new Dictionary<string, DemoCardOverride>(StringComparer.OrdinalIgnoreCase);
        if (raw is null) return result;
        foreach ((string rawId, DemoCardOverride? value) in raw)
        {
            if (value is null) continue;
            string id = rawId.Trim().ToLowerInvariant();
            if (!_baseCards.TryGetValue(id, out CardMeta? baseMeta))
                throw new InvalidOperationException($"Unknown card id '{rawId}' in cardOverrides.");

            decimal? damage = null;
            decimal? block = null;
            int? draw = null;
            int? cost = null;
            if (value.Damage is decimal rawDamage)
            {
                if (!EditableDamage.Contains(id))
                    throw new InvalidOperationException($"Card '{id}' does not support a damage override.");
                if (rawDamage < DamageMin || rawDamage > DamageMax)
                    throw new InvalidOperationException(
                        $"Damage override for '{id}' must be between {DamageMin} and {DamageMax}.");
                decimal rounded = Math.Round(rawDamage, 2, MidpointRounding.AwayFromZero);
                if (rounded != baseMeta.Damage) damage = rounded;
            }

            if (value.Block is decimal rawBlock)
            {
                if (!EditableBlock.Contains(id))
                    throw new InvalidOperationException($"Card '{id}' does not support a block override.");
                if (rawBlock < BlockMin || rawBlock > BlockMax)
                    throw new InvalidOperationException(
                        $"Block override for '{id}' must be between {BlockMin} and {BlockMax}.");
                decimal rounded = Math.Round(rawBlock, 2, MidpointRounding.AwayFromZero);
                if (rounded != baseMeta.Block) block = rounded;
            }

            if (value.Draw is int rawDraw)
            {
                if (!EditableDraw.Contains(id))
                    throw new InvalidOperationException($"Card '{id}' does not support a draw override.");
                if (rawDraw < DrawOverrideMin || rawDraw > DrawOverrideMax)
                    throw new InvalidOperationException(
                        $"Draw override for '{id}' must be between {DrawOverrideMin} and {DrawOverrideMax}.");
                if (rawDraw != baseMeta.Draw) draw = rawDraw;
            }

            if (value.Cost is int rawCost)
            {
                if (rawCost < CostMin || rawCost > CostMax)
                    throw new InvalidOperationException(
                        $"Cost override for '{id}' must be between {CostMin} and {CostMax}.");
                if (rawCost != baseMeta.Cost) cost = rawCost;
            }

            if (damage is not null || block is not null || draw is not null || cost is not null)
            {
                result[id] = new DemoCardOverride
                {
                    Damage = damage,
                    Block = block,
                    Draw = draw,
                    Cost = cost,
                };
            }
        }

        return result;
    }

    private static string CanonicalKey(
        string character,
        Dictionary<string, int> deck,
        Dictionary<string, int> upgrades,
        string enemyId,
        int enemyHp,
        string policy,
        int energy,
        int draw,
        int effectiveEnergy,
        int effectiveDraw,
        DemoModifiers modifiers,
        Dictionary<string, DemoCardOverride> overrides,
        string trackedCard,
        int seeds)
    {
        var keyModel = new
        {
            c = character,
            d = deck.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new object[] { pair.Key, pair.Value }).ToArray(),
            u = upgrades.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new object[] { pair.Key, pair.Value }).ToArray(),
            e = enemyId,
            h = enemyHp,
            p = policy,
            en = energy,
            dr = draw,
            m = new[]
            {
                modifiers.EnergyDelta, modifiers.DrawDelta, modifiers.Strength,
                modifiers.Dexterity, modifiers.EnemyStrength, modifiers.MaxCardsPerTurn,
            },
            o = overrides.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new
                {
                    id = pair.Key,
                    d = pair.Value.Damage,
                    b = pair.Value.Block,
                    dr = pair.Value.Draw,
                    co = pair.Value.Cost,
                })
                .ToArray(),
            t = trackedCard,
            s = seeds,
        };
        return JsonSerializer.Serialize(keyModel, JsonOpts);
    }

    private static async Task<DemoSimResponse> SimulateAsync(DemoRequest request)
    {
        NormalizedDemo normalized = Normalize(request);
        if (Cache.TryGetValue(normalized.Key, out DemoSimResponse? cached))
        {
            return cached with { Cached = true, ElapsedMs = 0 };
        }

        await SimLock.WaitAsync();
        try
        {
            if (Cache.TryGetValue(normalized.Key, out cached))
            {
                return cached with { Cached = true, ElapsedMs = 0 };
            }

            Dictionary<string, CardMeta>? modifiedCards = null;
            if (normalized.CardOverrides.Count > 0)
            {
                modifiedCards = _baseCards.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value,
                    StringComparer.OrdinalIgnoreCase);
                foreach ((string id, DemoCardOverride overrideValue) in normalized.CardOverrides)
                {
                    CardMeta baseMeta = modifiedCards[id];
                    modifiedCards[id] = baseMeta with
                    {
                        Damage = overrideValue.Damage ?? baseMeta.Damage,
                        Block = overrideValue.Block ?? baseMeta.Block,
                        Draw = overrideValue.Draw ?? baseMeta.Draw,
                        Cost = overrideValue.Cost ?? baseMeta.Cost,
                    };
                }

                SimCatalog.SetCards(modifiedCards);
            }

            try
            {
                var spec = new ExperimentSpec(
                    0,
                    "live_demo",
                    "Q1",
                    normalized.CharacterId,
                    "custom",
                    normalized.EnemyId,
                    normalized.Policy,
                    normalized.Energy,
                    normalized.Draw,
                    "none",
                    normalized.TrackedCard,
                    normalized.Seeds);
                var demo = new DemoConfig(
                    normalized.Deck,
                    normalized.Upgrades,
                    normalized.EnemyHp,
                    normalized.Modifiers,
                    normalized.CardOverrides);

                var stopwatch = Stopwatch.StartNew();
                var hpLosses = new int[normalized.Seeds];
                var netHpLosses = new int[normalized.Seeds];
                var turns = new int[normalized.Seeds];
                var firstDrawTurns = new int[normalized.Seeds];
                var firstPlayTurns = new int[normalized.Seeds];
                int wins = 0;
                int deaths = 0;
                int timeouts = 0;
                for (int seedNum = 0; seedNum < normalized.Seeds; seedNum++)
                {
                    string seed = $"S{seedNum:D5}";
                    RunResult result = await Program.RunOneAsync(spec, seed, _maxTurns, demo);
                    hpLosses[seedNum] = result.CombatHpLoss;
                    netHpLosses[seedNum] = result.NetHpLoss;
                    turns[seedNum] = result.Turns;
                    firstDrawTurns[seedNum] = result.FirstDrawTurn;
                    firstPlayTurns[seedNum] = result.FirstPlayTurn;
                    if (result.Win) wins++;
                    if (result.Death) deaths++;
                    if (result.Timeout) timeouts++;
                }

                stopwatch.Stop();
                DemoSummary summary = Summarize(
                    hpLosses, netHpLosses, turns, wins, deaths, timeouts);
                var response = new DemoSimResponse(
                    normalized.ToState(),
                    summary,
                    hpLosses,
                    netHpLosses,
                    turns,
                    firstDrawTurns,
                    firstPlayTurns,
                    Math.Round(stopwatch.Elapsed.TotalMilliseconds, 1),
                    Cached: false,
                    _officialBaseline);
                Cache[normalized.Key] = response;
                return response;
            }
            finally
            {
                if (modifiedCards is not null)
                {
                    SimCatalog.SetCards(_baseCards);
                }
            }
        }
        finally
        {
            SimLock.Release();
        }
    }

    private static DemoSummary Summarize(
        int[] hpLosses,
        int[] netHpLosses,
        int[] turns,
        int wins,
        int deaths,
        int timeouts)
    {
        int n = hpLosses.Length;
        double mean = hpLosses.Average();
        double variance = n > 1
            ? hpLosses.Sum(value => (value - mean) * (value - mean)) / (n - 1)
            : 0d;
        int[] sorted = hpLosses.OrderBy(value => value).ToArray();
        int[] sortedNet = netHpLosses.OrderBy(value => value).ToArray();
        int[] sortedTurns = turns.OrderBy(value => value).ToArray();
        double median = n % 2 == 1
            ? sorted[n / 2]
            : (sorted[n / 2 - 1] + sorted[n / 2]) / 2d;
        return new DemoSummary(
            n,
            Math.Round(mean, 4),
            Math.Round(Math.Sqrt(variance), 4),
            Math.Round(Quantile(sorted, 0.95), 4),
            median,
            sorted[0],
            sorted[^1],
            Math.Round(netHpLosses.Average(), 4),
            Math.Round(Quantile(sortedNet, 0.95), 4),
            Math.Round((double)wins / n, 4),
            Math.Round(turns.Average(), 4),
            Math.Round(Quantile(sortedTurns, 0.95), 4),
            deaths,
            timeouts);
    }

    private static double Quantile(int[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        double position = p * (sorted.Length - 1);
        int lower = (int)Math.Floor(position);
        int upper = (int)Math.Ceiling(position);
        double fraction = position - lower;
        return sorted[lower] + (sorted[upper] - sorted[lower]) * fraction;
    }

    private static DemoOfficialBaseline? TryLoadOfficialBaseline(string path)
    {
        string? resolved = ResolveFile(path, "results/summary.csv");
        if (resolved is null) return null;
        try
        {
            foreach (Dictionary<string, string> row in Program.ReadCsv(resolved))
            {
                if (!string.Equals(row["deck_id"], DefaultDeckId, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(row["enemy_id"], DefaultEnemy, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(row["policy"], DefaultPolicy, StringComparison.OrdinalIgnoreCase)) continue;
                if (row["energy"] != DefaultEnergy.ToString(CultureInfo.InvariantCulture)) continue;
                if (row["draw"] != DefaultDraw.ToString(CultureInfo.InvariantCulture)) continue;
                if (!string.Equals(row["upgrade_variant"], "none", StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(row["tracked_card"], "none", StringComparison.OrdinalIgnoreCase)) continue;
                return new DemoOfficialBaseline(
                    row["deck_id"],
                    row["enemy_id"],
                    row["policy"],
                    DefaultEnergy,
                    DefaultDraw,
                    int.Parse(row["n"], CultureInfo.InvariantCulture),
                    D(row["hp_mean"]),
                    D(row["hp_q95"]),
                    D(row["hp_mean_ci_lo"]),
                    D(row["hp_mean_ci_hi"]),
                    D(row["hp_q95_ci_lo"]),
                    D(row["hp_q95_ci_hi"]),
                    D(row["turns_mean"]));
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static double D(string value) =>
        double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static string ResolveWebDir(string configured)
    {
        string? resolved = ResolveDirectory(configured, "code/live-demo");
        return resolved ?? throw new InvalidOperationException(
            $"Live demo web directory not found: {configured} (run from the repository root)");
    }

    private static string? ResolveDirectory(string configured, string fallbackRelative)
    {
        string full = Path.GetFullPath(configured);
        if (Directory.Exists(full)) return full;
        return FindUpward(fallbackRelative, directory: true);
    }

    private static string? ResolveFile(string configured, string fallbackRelative)
    {
        string full = Path.GetFullPath(configured);
        if (File.Exists(full)) return full;
        return FindUpward(fallbackRelative, directory: false);
    }

    private static string? FindUpward(string relative, bool directory)
    {
        string cwd = Directory.GetCurrentDirectory();
        for (int depth = 0; depth < 6; depth++)
        {
            string candidate = Path.Combine(cwd, relative);
            if (directory ? Directory.Exists(candidate) : File.Exists(candidate))
                return Path.GetFullPath(candidate);
            DirectoryInfo? parent = Directory.GetParent(cwd);
            if (parent is null) break;
            cwd = parent.FullName;
        }

        return null;
    }

    private static string arg(string[] args, string name, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        }

        return fallback;
    }
}
