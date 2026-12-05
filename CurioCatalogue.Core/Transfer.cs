using System;
using System.Collections.Generic;
using System.Linq;
using ExhaustiveMatching;

namespace CurioCatalogue.Core;

/// <summary>A container slot holding an item. <paramref name="Index"/> is the caller's own slot number.</summary>
/// <param name="Stack">Which stacks the game would merge: stacks of one key with different numbers never share a slot
/// (the key ignores attributes the game does not, e.g. durability). The same for all stacks of a key when they all merge.</param>
public sealed record SourceSlot(int Index, ItemKey Key, int Count, int Stack = 0);

/// <summary>A player inventory slot; <paramref name="Key"/> is null when the slot is empty. <paramref name="Stack"/> as in
/// <see cref="SourceSlot"/>.</summary>
public sealed record TargetSlot(int Index, ItemKey? Key, int Count, int Stack = 0);

/// <summary>Move <paramref name="Amount"/> items from source slot to target slot.</summary>
public sealed record Move(int Source, int Target, int Amount);

[Closed(typeof(TransferPlan.Ready), typeof(TransferPlan.Missing), typeof(TransferPlan.NoRoom))]
public abstract record TransferPlan
{
    /// <summary>Everything is there and fits; carry out the moves in order.</summary>
    public sealed record Ready(IReadOnlyList<Move> Moves) : TransferPlan;

    /// <summary>The container lacks these items; each entry's count is how many are missing.</summary>
    public sealed record Missing(IReadOnlyList<Entry> Lacking) : TransferPlan;

    /// <summary>The player's inventory lacks room; <paramref name="SlotsShort"/> more free slots would do.</summary>
    public sealed record NoRoom(int SlotsShort) : TransferPlan;
}

/// <summary>A line of <see cref="Transfer.PlanWhatFits(IEnumerable{IReadOnlyList{Entry}}, IReadOnlyList{SourceSlot}, IReadOnlyList{TargetSlot}, Func{int, SourceSlot, int})"/>
/// that is taken: its index among the lines given, and the item chosen for it.</summary>
public sealed record TakenLine(int Line, Entry Entry);

/// <summary>What fitted: the moves to carry out, the lines they take, and the lines left behind for lack of room (their indices).
/// A line with nothing to take (its items not in the container, or each taken by an earlier line) is in neither.</summary>
public sealed record PartialPlan(IReadOnlyList<Move> Moves, IReadOnlyList<TakenLine> Taken, IReadOnlyList<int> Left);

/// <summary>
/// Plans posting an invoice (domain.md, Posting an invoice) as a list of moves from container slots to player slots, so that the
/// caller can check the whole transaction before changing anything. The game's rules come in as two functions.
/// </summary>
public static class Transfer
{
    /// <param name="lines">The invoice lines; the same item on several lines is summed.</param>
    /// <param name="capacity">How many of the source's item the player slot can hold in total; 0 when it may not hold it
    /// at all (bags with storage flags). Asked only of a slot that is empty or holds the same item of the same merge class
    /// (<see cref="TargetSlot.Stack"/>), so whether the game would merge is not its question.</param>
    /// <param name="maxStack">How many of this item fit in an ordinary slot; only for estimating the slots short.</param>
    public static TransferPlan Plan(
        IEnumerable<Entry> lines,
        IReadOnlyList<SourceSlot> sources,
        IReadOnlyList<TargetSlot> targets,
        Func<int, SourceSlot, int> capacity,
        Func<ItemKey, int> maxStack)
    {
        var needed = Multiset.Sum(lines);

        // 1. Where to take from: partial (smallest) stacks first, then slot order, so full stacks stay in the container.
        var takes = new List<(SourceSlot From, int Amount)>();
        var lacking = new List<Entry>();
        foreach (var line in needed)
        {
            int left = line.Count;
            foreach (var source in sources.Where(s => s.Key == line.Key).OrderBy(s => s.Count).ThenBy(s => s.Index))
            {
                // Stryker disable once Statement : a take of 0 places nothing
                if (left == 0) break;
                int amount = Math.Min(left, source.Count);
                takes.Add((source, amount));
                left -= amount;
            }
            if (left > 0) lacking.Add(line.WithCount(left));
        }
        if (lacking.Count > 0) return new TransferPlan.Missing(lacking);

        // 2. Where to put: top up stacks of the same item first, then empty slots that may hold it.
        var content = targets.ToDictionary(t => t.Index, t => new Held(t.Key, t.Stack, t.Count));
        var order = targets.Select(t => t.Index).ToList();
        var moves = new List<Move>();
        var unplaced = new Dictionary<ItemKey, int>();

        foreach (var (from, amount) in takes)
        {
            int left = Place(from, amount, content, order, capacity, moves);
            if (left > 0) unplaced[from.Key] = unplaced.GetValueOrDefault(from.Key) + left;
        }

        if (unplaced.Count > 0)
        {
            int slotsShort = unplaced.Sum(u => (u.Value + Math.Max(1, maxStack(u.Key)) - 1) / Math.Max(1, maxStack(u.Key)));
            return new TransferPlan.NoRoom(slotsShort);
        }
        return new TransferPlan.Ready(moves);
    }

    /// <summary>As <see cref="PlanWhatFits(IEnumerable{IReadOnlyList{Entry}}, IReadOnlyList{SourceSlot}, IReadOnlyList{TargetSlot}, Func{int, SourceSlot, int})"/>
    /// with one item per line.</summary>
    public static PartialPlan PlanWhatFits(
        IEnumerable<Entry> lines,
        IReadOnlyList<SourceSlot> sources,
        IReadOnlyList<TargetSlot> targets,
        Func<int, SourceSlot, int> capacity) =>
        PlanWhatFits(lines.Select(line => (IReadOnlyList<Entry>)[line]), sources, targets, capacity);

    /// <summary>
    /// Plans as many whole lines as fit, in the given order (domain.md, Albums and collections: what does not fit stays behind).
    /// A line is taken whole or not at all; a line that does not fit is skipped and later lines may still fit.
    /// <para>The one rule that chooses the item for a line wanting any of several (a member of several items, of an album or a
    /// want list): the first of its options, in their order, that the container has, that no earlier line took, and that fits
    /// (A5 of the collections core's code review: an item that does not fit no longer keeps out one that would). An item goes to
    /// one line at most, so its key names the line it was taken for.</para>
    /// Sources and room are chosen as in <see cref="Plan"/>.
    /// </summary>
    /// <param name="lines">The lines in the order to take them; each its options in the order to try them.</param>
    public static PartialPlan PlanWhatFits(
        IEnumerable<IReadOnlyList<Entry>> lines,
        IReadOnlyList<SourceSlot> sources,
        IReadOnlyList<TargetSlot> targets,
        Func<int, SourceSlot, int> capacity)
    {
        var content = targets.ToDictionary(t => t.Index, t => new Held(t.Key, t.Stack, t.Count));
        var order = targets.Select(t => t.Index).ToList();
        var moves = new List<Move>();
        var taken = new List<TakenLine>();
        var left = new List<int>();
        var used = new HashSet<ItemKey>();

        int index = -1;
        foreach (var options in lines)
        {
            index++;
            bool offered = false;
            foreach (var line in options)
            {
                if (used.Contains(line.Key)) continue;
                var takes = new List<(SourceSlot From, int Amount)>();
                int needed = line.Count;
                foreach (var source in sources.Where(s => s.Key == line.Key).OrderBy(s => s.Count).ThenBy(s => s.Index))
                {
                    // Stryker disable once Statement : a take of 0 places nothing
                    if (needed == 0) break;
                    int amount = Math.Min(needed, source.Count);
                    takes.Add((source, amount));
                    needed -= amount;
                }
                if (needed > 0) continue;
                offered = true;

                // Try the option on a copy of the inventory; keep it only when all of it fits.
                var tryContent = new Dictionary<int, Held>(content);
                var tryMoves = new List<Move>();
                if (!takes.All(t => Place(t.From, t.Amount, tryContent, order, capacity, tryMoves) == 0)) continue;
                content = tryContent;
                moves.AddRange(tryMoves);
                used.Add(line.Key);
                taken.Add(new TakenLine(index, line));
                break;
            }
            // In the container, yet no option fitted: left for lack of room.
            if (offered && (taken.Count == 0 || taken[^1].Line != index)) left.Add(index);
        }
        return new PartialPlan(moves, taken, left);
    }

    /// <summary>
    /// Puts <paramref name="amount"/> items from a source into the player's slots: tops up stacks the game would merge
    /// it with first, then empty slots that may hold it. Updates <paramref name="content"/> and returns how many did not fit.
    /// </summary>
    /// <summary>What a player slot holds while planning.</summary>
    private readonly record struct Held(ItemKey? Key, int Stack, int Count);

    private static int Place(SourceSlot from, int amount, Dictionary<int, Held> content,
        IReadOnlyList<int> order, Func<int, SourceSlot, int> capacity, List<Move> moves)
    {
        int left = amount;
        foreach (bool topUp in new[] { true, false })
        {
            foreach (int target in order)
            {
                if (left == 0) break;
                var held = content[target];
                if (topUp ? held.Key != from.Key || held.Stack != from.Stack : held.Key != null) continue;
                int room = capacity(target, from) - held.Count;
                if (room <= 0) continue;
                int put = Math.Min(left, room);
                content[target] = new Held(from.Key, from.Stack, held.Count + put);
                moves.Add(new Move(from.Index, target, put));
                left -= put;
            }
        }
        return left;
    }
}
