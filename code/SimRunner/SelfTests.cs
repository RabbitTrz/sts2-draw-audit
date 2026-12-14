using Sts2Sim.Core.Combat;
using Sts2Sim.Core.Commands;
using Sts2Sim.Core.Content.Acts;
using Sts2Sim.Core.Entities.Cards;
using Sts2Sim.Core.Entities.Creatures;
using Sts2Sim.Core.Entities.Players;
using Sts2Sim.Core.Models;
using Sts2Sim.Core.Models.Cards;
using Sts2Sim.Core.Models.Characters;
using Sts2Sim.Core.Models.Monsters;
using Sts2Sim.Core.Runs;

namespace SimRunner;

internal static class SelfTests
{
    private static int _failures;

    public static async Task<bool> RunAllAsync()
    {
        _failures = 0;
        await Run("01 balanced fresh budget", async () =>
        {
            Fixture f = await Fixture.CreateAsync("ironclad", "balanced", hand:
                ["defend_ironclad", "defend_ironclad", "defend_ironclad", "strike_ironclad", "strike_ironclad"]);
            Equal(11, f.Incoming(), "Seapunk A0 first intent");
            Sequence(["defend_ironclad", "defend_ironclad", "strike_ironclad"], await f.PlayAsync(3));
        });
        await Run("02 balanced spent budget", async () =>
        {
            Fixture f = await Fixture.CreateAsync("ironclad", "balanced", hpLost: 8, hand:
                ["defend_ironclad", "defend_ironclad", "defend_ironclad", "strike_ironclad", "strike_ironclad"]);
            Sequence(["defend_ironclad", "defend_ironclad", "defend_ironclad"], await f.PlayAsync(3));
        });
        await Run("03 lethal attack instead of block", async () =>
        {
            Fixture f = await Fixture.CreateAsync("ironclad", "balanced", enemyHp: 6, hand:
                ["defend_ironclad", "defend_ironclad", "defend_ironclad", "strike_ironclad", "strike_ironclad"]);
            Sequence(["strike_ironclad"], await f.PlayAsync(3));
            Check(f.Engine.Won, "Six enemy HP must be killed by one six-damage Strike.");
        });
        await Run("04 lethal incoming blocks first", async () =>
        {
            Fixture f = await Fixture.CreateAsync("ironclad", "balanced", hpLost: 75, hand:
                ["defend_ironclad", "strike_ironclad", "strike_ironclad"]);
            Sequence(["defend_ironclad", "strike_ironclad", "strike_ironclad"], await f.PlayAsync(3));
        });
        await Run("05 setup ordering", async () =>
        {
            Fixture setup = await Fixture.CreateAsync("ironclad", "aggressive", hand:
                ["setup_strike", "strike_ironclad", "defend_ironclad"]);
            Sequence(["setup_strike", "strike_ironclad"], await setup.PlayAsync(2));

            Fixture anticipate = await Fixture.CreateAsync("silent", "defensive", hand:
                ["anticipate", "defend_silent", "strike_silent"]);
            Sequence(["anticipate"], await anticipate.PlayAsync(1), "Unexpected Anticipate sequence");
        }, "Anticipate setup is checked separately from SetupStrike.");
        await Run("06 Bash before Dismantle", async () =>
        {
            Fixture f = await Fixture.CreateAsync("ironclad", "aggressive", hand:
                ["dismantle", "bash", "strike_ironclad"]);
            Sequence(["bash", "dismantle"], await f.PlayAsync(2));
        });
        await Run("07 Survivor discards safe duplicate", async () =>
        {
            Fixture f = await Fixture.CreateAsync("silent", "balanced", hand:
                ["survivor", "strike_silent", "strike_silent"]);
            Sequence(["survivor"], await f.PlayAsync(1));
            Equal("strike_silent", string.Join(";", f.Audit.DiscardCards), "Survivor discard");
            Check(!f.Audit.ForcedDiscard, "A safe duplicate is not a forced discard.");
        });
        await Run("08 tracked card gate and forced audit", async () =>
        {
            Fixture safe = await Fixture.CreateAsync("silent", "balanced", tracked: "flechettes", hand:
                ["survivor", "flechettes"]);
            CardModel choice = safe.Choose();
            Equal("flechettes", SimCatalog.CardId(choice), "Nonlethal tracked-only gate");
            Check(!safe.Audit.SurvivorPlayed, "Survivor must be skipped when only the tracked card can be discarded.");

            Fixture lethal = await Fixture.CreateAsync("silent", "balanced", tracked: "flechettes", hpLost: 65, hand:
                ["survivor", "flechettes"]);
            Sequence(["survivor"], await lethal.PlayAsync(1));
            Check(lethal.Audit.ForcedDiscard, "Lethal tracked-only discard must be marked forced.");
            Check(lethal.Audit.TrackedCardDiscarded, "Tracked card discard must be auditable.");
        });
        await Run("09 kill skips Survivor", async () =>
        {
            Fixture f = await Fixture.CreateAsync("silent", "balanced", enemyHp: 6, hand:
                ["survivor", "strike_silent"]);
            Sequence(["strike_silent"], await f.PlayAsync(1));
            Check(f.Engine.Won && !f.Audit.SurvivorPlayed, "Kill must take precedence over Survivor.");
        });
        await Run("10 duplicate discard ties are deterministic", async () =>
        {
            string[] hand = ["survivor", "defend_silent", "defend_silent", "strike_silent", "strike_silent"];
            Fixture aggressive = await Fixture.CreateAsync("silent", "aggressive", seed: "DUP", hand: hand);
            Equal("defend_silent", aggressive.DiscardUsingSource(), "Aggressive duplicate tie");
            Fixture defensive = await Fixture.CreateAsync("silent", "defensive", seed: "DUP", hand: hand);
            Equal("strike_silent", defensive.DiscardUsingSource(), "Defensive duplicate tie");
            Fixture repeat = await Fixture.CreateAsync("silent", "defensive", seed: "DUP", hand: hand);
            Equal(defensive.DiscardUsingSource(), repeat.DiscardUsingSource(), "Same-state selection replay");
        });

        await Run("11 no-damage turn always attacks", () =>
        {
            Check(!PolicyMath.BalancedNeedsBlock(0, 40), "Zero projected loss must not block, even far over budget.");
            Check(!PolicyMath.BalancedNeedsBlock(0, 0), "Zero projected loss with fresh budget must not block.");
            Check(PolicyMath.BalancedNeedsBlock(11, 0), "Heavy incoming must block.");
            Check(PolicyMath.BalancedNeedsBlock(1, 8), "Spent budget must still top up block.");
            Check(!PolicyMath.BalancedNeedsBlock(1, 0), "Cheap damage inside budget is acceptable.");
            return Task.CompletedTask;
        });

        Console.WriteLine(_failures == 0
            ? "SELF-TEST PASS: all groups"
            : $"SELF-TEST FAIL: {_failures} group(s) failed");
        return _failures == 0;
    }

    private static async Task Run(string name, Func<Task> test, string? note = null)
    {
        try
        {
            await test();
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception ex)
        {
            _failures++;
            Console.WriteLine($"FAIL {name}: {ex.Message}");
            if (note is not null) Console.WriteLine($"NOTE {note}");
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Equal<T>(T expected, T actual, string label)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{label}: expected {expected}, got {actual}.");
    }

    private static void Sequence(string[] expected, IReadOnlyList<string> actual, string? label = null)
    {
        if (!expected.SequenceEqual(actual, StringComparer.Ordinal))
            throw new InvalidOperationException(
                $"{label ?? "Card sequence"}: expected {string.Join(">", expected)}, got {string.Join(">", actual)}.");
    }

    private sealed class Fixture
    {
        private readonly IPolicy _policy;

        private Fixture(
            Player player,
            Creature enemy,
            CombatEngine engine,
            IPolicy policy,
            PolicyCardSelectionSource selectionSource,
            SelectionAudit audit)
        {
            Player = player;
            Enemy = enemy;
            Engine = engine;
            _policy = policy;
            SelectionSource = selectionSource;
            Audit = audit;
        }

        public Player Player { get; }
        public Creature Enemy { get; }
        public CombatEngine Engine { get; }
        public PolicyCardSelectionSource SelectionSource { get; }
        public SelectionAudit Audit { get; }

        public static async Task<Fixture> CreateAsync(
            string character,
            string policy,
            string[] hand,
            string tracked = "none",
            int hpLost = 0,
            int enemyHp = 48,
            string seed = "AI_ACCEPTANCE")
        {
            var run = new RunState(seed, new Overgrowth());
            CharacterModel model = character == "ironclad"
                ? ModelDb.Character<Ironclad>()
                : ModelDb.Character<Silent>();
            Player player = Player.CreateForNewRun(model, run);
            run.AddPlayer(player);
            var state = new CombatState(run);
            var audit = new SelectionAudit();
            var source = new PolicyCardSelectionSource(policy, tracked, audit);
            state.CardSelectionSource = source;
            var monster = (MonsterModel)ModelDb.Monster<Seapunk>().MutableClone();
            Creature enemy = state.AddMonster(monster, CombatSide.Enemy);
            enemy.SetMaxHpInternal(48);
            enemy.SetCurrentHpInternal(enemyHp);
            var engine = new CombatEngine(state);
            await engine.StartCombatAsync();
            foreach (CardModel card in player.PlayerCombatState!.Hand.Cards.ToList())
                player.PlayerCombatState.Hand.RemoveInternal(card);
            player.Creature.SetCurrentHpInternal(player.Creature.MaxHp - hpLost);
            player.PlayerCombatState.Energy = 3;
            foreach (string id in hand)
            {
                var card = (CardModel)ModelDb.GetById<CardModel>(ModelDb.GetId(SimCatalog.CardTypes[id])).MutableClone();
                card.AssignOwner(player);
                CardPileCmd.Add(card, PileType.Hand);
            }

            IPolicy metadataPolicy = PolicyFactory.Create(policy, tracked, source);
            return new Fixture(player, enemy, engine, metadataPolicy, source, audit);
        }

        public int Incoming() => PolicyMath.IncomingDamage(Player, Enemy);

        public CardModel Choose() => _policy.Choose(Player, Enemy, 1)
            ?? throw new InvalidOperationException("Policy returned no card.");

        public async Task<IReadOnlyList<string>> PlayAsync(int count)
        {
            var played = new List<string>();
            for (int i = 0; i < count && Engine.IsInProgress; i++)
            {
                CardModel card = Choose();
                played.Add(SimCatalog.CardId(card));
                Creature? target = card.TargetType == TargetType.Self ? null : Enemy;
                await Engine.PlayCardAsync(Player, card, target);
                if (Engine.IsEnding) Engine.CheckWinCondition();
            }

            return played;
        }

        public string DiscardUsingSource()
        {
            CardModel survivor = Player.PlayerCombatState!.Hand.Cards.Single(card => card is Survivor);
            CardModel[] candidates = Player.PlayerCombatState.Hand.Cards
                .Where(card => card is not Survivor).ToArray();
            var request = new CardSelectionRequest(Player, candidates, 1, 1, survivor);
            IReadOnlyList<CardModel> selected = SelectionSource.ChooseCardsAsync(request).GetAwaiter().GetResult();
            return SimCatalog.CardId(selected.Single());
        }
    }
}
