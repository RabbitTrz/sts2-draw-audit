using Sts2Sim.Core.Combat;
using Sts2Sim.Core.Entities.Cards;
using Sts2Sim.Core.Entities.Creatures;
using Sts2Sim.Core.Entities.Players;
using Sts2Sim.Core.Hooks;
using Sts2Sim.Core.Models;
using Sts2Sim.Core.Models.Cards;
using Sts2Sim.Core.Models.Powers;
using Sts2Sim.Core.MonsterMoves;
using Sts2Sim.Core.MonsterMoves.Intents;
using Sts2Sim.Core.ValueProps;

namespace SimRunner;

public interface IPolicy
{
    CardModel? Choose(Player player, Creature enemy, int turn);
}

public sealed class SelectionAudit
{
    public bool SurvivorPlayed { get; set; }
    public List<string> DiscardCards { get; } = new();
    public bool ForcedDiscard { get; set; }
    public bool TrackedCardDiscarded { get; set; }
    internal bool ForceNextDiscard { get; set; }
}

public static class PolicyMath
{
    public static List<CardModel> Playable(Player player) =>
        player.PlayerCombatState!.Hand.Cards.Where(card => card.CanPlay(out _)).ToList();

    public static int IncomingDamage(Player player, Creature enemy)
    {
        MoveState? move = enemy.Monster?.NextMove;
        if (move is null || enemy.CombatState is null) return 0;
        int total = 0;
        foreach (AttackIntent attack in move.Intents.OfType<AttackIntent>())
        {
            decimal baseDamage = attack.GetSingleDamage(new[] { player.Creature }, enemy);
            decimal modified = Hook.ModifyDamage(
                enemy.CombatState,
                player.Creature,
                enemy,
                baseDamage,
                ValueProp.Move,
                null,
                null,
                out _);
            total += Math.Max(0, (int)modified) * attack.Repeats;
        }

        return total;
    }

    public static int ProjectedLoss(Player player, Creature enemy) =>
        Math.Max(0, IncomingDamage(player, enemy) - player.Creature.Block);

    /// <summary>Balanced 的格挡触发条件：本回合掉血超 3，或本场预算将被突破且本回合确实会掉血。
    /// projected == 0 时必须输出，否则 lostSoFar 一旦超过 8 就会永久格挡、永远不还手。</summary>
    public static bool BalancedNeedsBlock(int projected, int lostSoFar) =>
        projected > 3 || (projected > 0 && lostSoFar + projected > 8);

    public static (decimal Damage, decimal Block, int Draw) BaseValues(CardModel card)
    {
        CardMeta meta = SimCatalog.Meta(card);
        decimal damage = meta.Damage;
        decimal block = meta.Block;
        int draw = meta.Draw;
        if (card is ICardChoiceBaseValueProvider provider && provider.CardChoiceBaseValues is { } values)
        {
            damage = (decimal)values.Damage;
            block = (decimal)values.Block;
            draw = (int)values.Cards;
        }

        return (damage, block, draw);
    }

    public static int EstimatedDamage(CardModel card, Player player, Creature enemy)
    {
        CardMeta meta = SimCatalog.Meta(card);
        (decimal damage, _, _) = BaseValues(card);
        if (damage <= 0 || card.CombatState is null) return 0;
        int hits = meta.Hits;
        if (meta.Payoff == "vulnerable_double" && enemy.HasPower<VulnerablePower>()) hits *= 2;
        if (meta.Payoff == "skill_count")
            hits = player.PlayerCombatState!.Hand.Cards.Count(other => other.Type == CardType.Skill);
        if (hits <= 0) return 0;

        decimal modified = Hook.ModifyDamage(
            card.CombatState,
            enemy,
            player.Creature,
            damage,
            ValueProp.Move,
            card,
            null,
            out _);
        int hitDamage = Math.Max(0, (int)modified);
        int remainingBlock = enemy.Block;
        int total = 0;
        for (int i = 0; i < hits; i++)
        {
            total += Math.Max(0, hitDamage - remainingBlock);
            remainingBlock = Math.Max(0, remainingBlock - hitDamage);
        }

        return total;
    }

    public static int EstimatedBlock(CardModel card, Player player)
    {
        (_, decimal block, _) = BaseValues(card);
        if (block <= 0 || card.CombatState is null) return 0;
        return Math.Max(0, (int)Hook.ModifyBlock(
            card.CombatState,
            player.Creature,
            block,
            ValueProp.Move,
            card,
            null,
            out _));
    }

    public static bool CanKill(Player player, Creature enemy)
    {
        if (enemy.CurrentHp <= 0) return true;
        List<(int Cost, int Damage)> attacks = Playable(player)
            .Where(card => SimCatalog.Meta(card).Damage > 0)
            .Select(card => (card.EnergyCost, EstimatedDamage(card, player, enemy)))
            .Where(card => card.EnergyCost >= 0)
            .ToList();
        int energy = player.PlayerCombatState!.Energy;
        var best = new int[energy + 1];
        foreach ((int cost, int damage) in attacks)
        {
            for (int e = energy; e >= cost; e--)
                best[e] = Math.Max(best[e], best[e - cost] + damage);
        }

        return best[energy] >= enemy.CurrentHp;
    }
}

public sealed class MetadataPolicy : IPolicy
{
    private readonly string _name;
    private readonly string _trackedCard;
    private readonly PolicyCardSelectionSource _selection;

    public MetadataPolicy(string name, string trackedCard, PolicyCardSelectionSource selection)
    {
        _name = name;
        _trackedCard = trackedCard;
        _selection = selection;
    }

    public CardModel? Choose(Player player, Creature enemy, int turn)
    {
        List<CardModel> playable = PolicyMath.Playable(player);
        if (playable.Count == 0) return null;
        bool canKill = PolicyMath.CanKill(player, enemy);
        int incoming = PolicyMath.IncomingDamage(player, enemy);
        int projected = Math.Max(0, incoming - player.Creature.Block);
        int lostSoFar = player.Creature.MaxHp - player.Creature.CurrentHp;
        bool lethal = projected >= player.Creature.CurrentHp;

        if (canKill)
            return ChooseAttack(player, enemy, playable) ?? ChooseBlock(player, enemy, playable, canKill, false);

        if (lethal)
            return ChooseBlock(player, enemy, playable, false, lethal)
                   ?? ChooseAttack(player, enemy, playable);

        return _name switch
        {
            "aggressive" => ChooseAggressive(player, enemy, playable, canKill, lethal),
            "defensive" => ChooseDefensive(player, enemy, playable, canKill, lethal, projected),
            "balanced" => ChooseBalanced(
                player, enemy, playable, canKill, lethal, projected, lostSoFar),
            _ => throw new InvalidOperationException($"Unknown policy '{_name}'."),
        };
    }

    private CardModel? ChooseAggressive(
        Player player, Creature enemy, List<CardModel> playable, bool canKill, bool lethal)
    {
        return ChooseAttack(player, enemy, playable)
               ?? ChooseBlock(player, enemy, playable, canKill, lethal);
    }

    private CardModel? ChooseDefensive(
        Player player,
        Creature enemy,
        List<CardModel> playable,
        bool canKill,
        bool lethal,
        int projected)
    {
        if (projected > 0)
            return ChooseBlock(player, enemy, playable, canKill, lethal)
                   ?? ChooseAttack(player, enemy, playable);
        return ChooseAttack(player, enemy, playable)
               ?? ChooseBlock(player, enemy, playable, canKill, lethal);
    }

    private CardModel? ChooseBalanced(
        Player player,
        Creature enemy,
        List<CardModel> playable,
        bool canKill,
        bool lethal,
        int projected,
        int lostSoFar)
    {
        bool overBudget = PolicyMath.BalancedNeedsBlock(projected, lostSoFar);
        if (overBudget)
            return ChooseBlock(player, enemy, playable, canKill, lethal)
                   ?? ChooseAttack(player, enemy, playable);
        return ChooseAttack(player, enemy, playable)
               ?? ChooseBlock(player, enemy, playable, canKill, lethal);
    }

    private CardModel? ChooseAttack(Player player, Creature enemy, IEnumerable<CardModel> cards)
    {
        List<CardModel> playable = cards.ToList();
        CardModel? setup = ChooseSetup(player, enemy, playable, forBlock: false);
        if (setup is not null) return setup;

        List<CardModel> attacks = playable.Where(card => SimCatalog.Meta(card).Damage > 0).ToList();
        if (attacks.Count == 0) return null;
        List<CardModel> readyPayoffs = attacks.Where(card => PayoffReady(player, enemy, card)).ToList();
        if (readyPayoffs.Count > 0) attacks = readyPayoffs;
        return attacks
            .OrderByDescending(card => PolicyMath.EstimatedDamage(card, player, enemy))
            .ThenByDescending(card => PolicyMath.EstimatedBlock(card, player))
            .ThenBy(SimCatalog.CardId, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private CardModel? ChooseBlock(
        Player player,
        Creature enemy,
        IEnumerable<CardModel> cards,
        bool canKill,
        bool lethal)
    {
        List<CardModel> playable = cards.ToList();
        CardModel? setup = ChooseSetup(player, enemy, playable, forBlock: true);
        if (setup is not null) return setup;
        return playable
            .Where(card => PolicyMath.BaseValues(card).Block > 0)
            .Where(card => card is not Survivor || AllowSurvivor(player, enemy, canKill, lethal))
            .OrderByDescending(card => PolicyMath.EstimatedBlock(card, player))
            .ThenByDescending(card => PolicyMath.EstimatedDamage(card, player, enemy))
            .ThenBy(SimCatalog.CardId, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static CardModel? ChooseSetup(
        Player player,
        Creature enemy,
        IEnumerable<CardModel> cards,
        bool forBlock)
    {
        List<CardModel> playable = cards.ToList();
        return playable
            .Where(card =>
            {
                CardMeta meta = SimCatalog.Meta(card);
                return meta.Setup switch
                {
                    "temporary_strength" => !forBlock && playable.Any(other =>
                        !ReferenceEquals(other, card) && SimCatalog.Meta(other).Damage > 0),
                    "vulnerable" => !forBlock && !enemy.HasPower<VulnerablePower>() && playable.Any(other =>
                        SimCatalog.Meta(other).Payoff == "vulnerable_double"),
                    "weak" => PolicyMath.IncomingDamage(player, enemy) > 0,
                    "temporary_dexterity" => forBlock && playable.Any(other =>
                        !ReferenceEquals(other, card) && SimCatalog.Meta(other).Block > 0),
                    "generate_shiv" => !forBlock,
                    _ => false,
                };
            })
            .OrderByDescending(card => SimCatalog.Meta(card).Priority)
            .ThenBy(SimCatalog.CardId, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static bool PayoffReady(Player player, Creature enemy, CardModel card) =>
        SimCatalog.Meta(card).Payoff switch
        {
            "vulnerable_double" => enemy.HasPower<VulnerablePower>(),
            "skill_count" => player.PlayerCombatState!.Hand.Cards.Count(other => other.Type == CardType.Skill) >= 3,
            _ => false,
        };

    private bool AllowSurvivor(Player player, Creature enemy, bool canKill, bool lethal)
    {
        if (canKill) return false;
        int projected = PolicyMath.ProjectedLoss(player, enemy);
        int lost = player.Creature.MaxHp - player.Creature.CurrentHp;
        bool hasAttack = PolicyMath.Playable(player).Any(card =>
            card is not Survivor && SimCatalog.Meta(card).Damage > 0);
        bool needBlock = _name switch
        {
            "aggressive" => lethal || !hasAttack,
            "defensive" => projected > 0,
            "balanced" => PolicyMath.BalancedNeedsBlock(projected, lost) || lethal,
            _ => false,
        };
        bool safeDiscard = player.PlayerCombatState!.Hand.Cards.Any(card =>
            card is not Survivor && PolicyCardSelectionSource.IsSafeDiscard(card, _trackedCard));
        if (needBlock && safeDiscard) return true;
        bool otherDefense = PolicyMath.Playable(player).Any(card =>
            card is not Survivor && SimCatalog.Meta(card).Block > 0);
        if (needBlock && lethal && !otherDefense)
        {
            _selection.ExpectForcedDiscard();
            return true;
        }

        return !needBlock && safeDiscard && !hasAttack;
    }
}

public static class PolicyFactory
{
    public static IPolicy Create(string policy, string trackedCard, PolicyCardSelectionSource selection) =>
        policy.Trim().ToLowerInvariant() switch
        {
            "aggressive" or "defensive" or "balanced" =>
                new MetadataPolicy(policy.Trim().ToLowerInvariant(), trackedCard, selection),
            _ => throw new InvalidOperationException($"Unknown policy '{policy}'."),
        };
}

public sealed class PolicyCardSelectionSource : ICardSelectionDecisionSource, IAutomaticCardSelectionObserver
{
    private readonly string _policy;
    private readonly string _trackedCard;
    private readonly SelectionAudit _audit;

    public PolicyCardSelectionSource(string policy, string trackedCard, SelectionAudit audit)
    {
        _policy = policy.ToLowerInvariant();
        _trackedCard = trackedCard;
        _audit = audit;
    }

    public Task<IReadOnlyList<CardModel>> ChooseCardsAsync(CardSelectionRequest request)
    {
        IReadOnlyList<CardModel> selected;
        if (request.Source is Survivor)
        {
            selected = OrderedDiscards(request).Take(request.MaxCount).ToArray();
        }
        else if (request.IsBundleSelection)
        {
            selected = request.Candidates
                .Select((card, index) => (card, index))
                .OrderBy(pair => SimCatalog.CardId(pair.card), StringComparer.Ordinal)
                .ThenBy(pair => pair.index)
                .Take(request.MinCount)
                .Select(pair => pair.card)
                .ToArray();
        }
        else
        {
            selected = request.Candidates
                .Select((card, index) => (card, index))
                .OrderBy(pair => SimCatalog.CardId(pair.card), StringComparer.Ordinal)
                .ThenBy(pair => pair.index)
                .Take(request.MinCount)
                .Select(pair => pair.card)
                .ToArray();
        }

        Record(request, selected);
        return Task.FromResult(selected);
    }

    public void ObserveAutomaticSelection(CardSelectionRequest request, IReadOnlyList<CardModel> selected) =>
        Record(request, selected);

    internal void ExpectForcedDiscard() => _audit.ForceNextDiscard = true;
    internal void CancelForcedDiscard() => _audit.ForceNextDiscard = false;

    private IOrderedEnumerable<CardModel> OrderedDiscards(CardSelectionRequest request)
    {
        Dictionary<CardModel, int> indices = request.Candidates
            .Select((card, index) => (card, index))
            .ToDictionary(pair => pair.card, pair => pair.index);
        return request.Candidates.OrderBy(card => KeepScore(request, card))
            .ThenBy(TieRank)
            .ThenBy(SimCatalog.CardId, StringComparer.Ordinal)
            .ThenBy(card => indices[card]);
    }

    private int TieRank(CardModel card)
    {
        CardMeta meta = SimCatalog.Meta(card);
        return _policy switch
        {
            "aggressive" when meta.Block > 0 => 0,
            "aggressive" when meta.Damage > 0 => 1,
            "defensive" when meta.Damage > 0 => 0,
            "defensive" when meta.Block > 0 => 1,
            _ => 2,
        };
    }

    private int KeepScore(CardSelectionRequest request, CardModel card)
    {
        CardMeta meta = SimCatalog.Meta(card);
        IReadOnlyList<CardModel> hand = request.Player.PlayerCombatState!.Hand.Cards;
        int score = 0;
        if (IsTracked(card)) score += 1000;
        if (IsComboProtected(hand, card)) score += 100;
        bool basic = meta.CardId.StartsWith("strike_", StringComparison.Ordinal) ||
                     meta.CardId.StartsWith("defend_", StringComparison.Ordinal);
        if (basic)
        {
            int copies = hand.Count(other => SimCatalog.CardId(other) == meta.CardId);
            score += 20 - 10 * Math.Max(0, copies - 1);
        }
        else if (meta.Draw > 0 && meta.Block > 0) score += 60;
        else if (meta.Cost == 0 && meta.Weak > 0) score += 50;
        else if (meta.Setup != "none" || meta.Payoff != "none" || meta.Vulnerable > 0) score += 40;
        else score += 30;

        if (card is Bash && hand.Any(other => other is Dismantle)) score += 30;
        if (card is Dismantle && (hand.Any(other => other is Bash) ||
                                  request.Player.Creature.CombatState?.Enemies.Any(enemy =>
                                      enemy.HasPower<VulnerablePower>()) == true)) score += 30;
        if (card is SetupStrike && hand.Any(other => !ReferenceEquals(other, card) && SimCatalog.Meta(other).Damage > 0))
            score += 30;
        if (card is Anticipate && hand.Any(other => SimCatalog.Meta(other).Block > 0)) score += 30;
        if (card is Flechettes && hand.Count(other => other.Type == CardType.Skill) >= 3) score += 30;

        if (_policy == "aggressive") score += meta.Damage > 0 ? 20 : meta.Block > 0 ? -20 : 0;
        if (_policy == "defensive") score += meta.Block > 0 ? 20 : meta.Damage > 0 ? -20 : 0;
        Creature? enemy = request.Player.Creature.CombatState?.Enemies.FirstOrDefault(enemy => enemy.IsAlive);
        if (enemy is not null)
        {
            int incoming = PolicyMath.IncomingDamage(request.Player, enemy);
            int projected = Math.Max(0, incoming - request.Player.Creature.Block);
            if (_policy == "balanced")
            {
                int lost = request.Player.Creature.MaxHp - request.Player.Creature.CurrentHp;
                if (PolicyMath.BalancedNeedsBlock(projected, lost))
                    score += meta.Block > 0 ? 30 : meta.Damage > 0 ? -20 : 0;
                if (PolicyMath.CanKill(request.Player, enemy))
                    score += meta.Damage > 0 ? 30 : meta.Block > 0 ? -20 : 0;
            }

            if (incoming == 0 && meta.Block > 0) score -= 20;
        }

        return score;
    }

    private void Record(CardSelectionRequest request, IReadOnlyList<CardModel> selected)
    {
        if (request.Source is not Survivor) return;
        _audit.SurvivorPlayed = true;
        foreach (CardModel card in selected)
        {
            _audit.DiscardCards.Add(SimCatalog.CardId(card));
            if (IsTracked(card)) _audit.TrackedCardDiscarded = true;
        }

        if (_audit.ForceNextDiscard && selected.Count > 0) _audit.ForcedDiscard = true;
    }

    private bool IsTracked(CardModel card) =>
        _trackedCard != "none" && string.Equals(
            SimCatalog.CardId(card), _trackedCard, StringComparison.OrdinalIgnoreCase);

    private static bool IsComboProtected(IReadOnlyList<CardModel> hand, CardModel card) => card switch
    {
        Bash => hand.Any(other => other is Dismantle),
        Dismantle => hand.Any(other => other is Bash),
        SetupStrike => hand.Any(other => !ReferenceEquals(other, card) && SimCatalog.Meta(other).Damage > 0),
        Anticipate => hand.Any(other => SimCatalog.Meta(other).Block > 0),
        Flechettes => hand.Count(other => other.Type == CardType.Skill) >= 3,
        _ => false,
    };

    internal static bool IsSafeDiscard(CardModel card, string trackedCard)
    {
        string id = SimCatalog.CardId(card);
        bool tracked = trackedCard != "none" && string.Equals(id, trackedCard, StringComparison.OrdinalIgnoreCase);
        bool basic = id.StartsWith("strike_", StringComparison.Ordinal) ||
                     id.StartsWith("defend_", StringComparison.Ordinal);
        return basic && !tracked;
    }
}
