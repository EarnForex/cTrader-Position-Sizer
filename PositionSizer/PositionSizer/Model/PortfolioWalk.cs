using System;
using System.Collections.Generic;

namespace cAlgo.Robots;

/// <summary>
/// Portfolio risk, reward, and margin of one symbol, as in MT5 since 3.17 (PortfolioRisk.mqh, PortfolioMargin.mqh).
/// Open positions and pending orders are walked along all price paths.
/// The lowest (highest) profit on any path is the maximum loss (reward); the highest margin is the maximum margin.
/// Works for hedging and netting accounts.
/// The spread is taken as constant; margin shortage and slippage are ignored; symbols are walked one by one.
/// A stop-limit order is fed as a pending order.
/// </summary>
public static class PortfolioWalk
{
    /// <summary>The maximum number of nodes walked for one symbol and mode, as in MT5 (PR_MAX_ITERATIONS).</summary>
    public const int MaxIterations = 100000;

    /// <summary>
    /// The longest price path walked, in levels (not in MT5).
    /// The walk is recursive, so a longer path could run out of stack.
    /// </summary>
    public const int MaxDepth = 1000;

    // The mode of a walk.
    public const int Risk = 0;
    public const int Reward = 1;
    // The highest margin on any path; walked like Risk.
    public const int Margin = 2;

    // How a hedging account totals the margins of the buy and sell sides of a symbol (Account.TotalMarginCalculationType).
    public const int MarginSum = 0;
    public const int MarginMax = 1;
    public const int MarginNet = 2;

    // The direction of an order.
    public const int Buy = 0;
    public const int Sell = 1;

    // An open position or an order that waits for its price.
    public const int Instant = 0;
    public const int Pending = 1;

    // A node of the remaining orders: a pending order or an exit (stop-loss or take-profit) of an open position.
    private const int StatusPending = 0;
    private const int StatusExit = 1;

    // Special values of the lowest (highest) profit found so far (MT5: PR_UNLIMITED, PR_UNDEFINED).
    private const double Unlimited = -double.MaxValue;
    private const double Undefined = double.MaxValue;

    /// <summary>
    /// The first ticket of the planned trade's orders (MT5: PR_PLANNED_TICKET).
    /// Far above any other, so that they are processed last at the same price.
    /// </summary>
    public const long PlannedTicket = 4611686018427387904;

    /// <summary>The symbol and account data that the walk needs, and its results (MT5: PR_SymbolContext).</summary>
    public sealed class Context
    {
        // The smallest price step. Prices closer than half of it are equal.
        public double Point;
        // The number of decimal places of the price.
        public int Digits;
        // Ask minus Bid, in price.
        public double Spread;
        // Account currency per 1.0 of price per unit of volume, at the current price.
        public double UnitCost;
        // The current Bid: the start of the walk.
        public double CurrentRate;
        // The account currency is the base currency of the symbol: a profit is converted at the price at which it is made.
        public bool FutureRate;
        // A hedging account. Otherwise a netting one.
        public bool Hedging;
        // Risk or Reward. Set by Run().
        public int Mode;
        // The lowest (Risk) or highest (Reward) profit found so far, Undefined or Unlimited.
        public double MinProfit;
        // The number of nodes walked, the current depth, and whether the walk was given up (MaxIterations or MaxDepth).
        public int Iterations;
        public int Depth;
        public bool Overflow;
        // The margin walk: whether it is on (set by Run()), how the two sides are totaled, and the highest margin found so far.
        public bool WithMargin;
        public int MarginTotal;
        public double MaxMargin;
    }

    /// <summary>
    /// A position, a pending order, or an order of the planned trade as the caller feeds it.
    /// Real levels; an unset stop-loss or take-profit is zero. Volumes in units.
    /// </summary>
    public sealed class Order
    {
        public long Ticket;
        public int Entry;
        public int Type;
        public double Price;
        public double Volume;
        public double Sl;
        public double Tp;
        // The margin walk: the margin of the position or of the order when filled, in the account currency.
        public double Margin;
    }

    /// <summary>
    /// An open position or a node of the remaining orders (MT5: CStatusObject, CRemainingOrderObject).
    /// All levels are in Bid terms.
    /// Origin: the ticket of the position that an exit belongs to.
    /// </summary>
    private sealed class Node
    {
        public long Ticket;
        public double Price;
        public double Volume;
        public int Type;
        public double Sl;
        public double Tp;
        public int Status;
        public long Origin;
        public double Margin;
    }

    /// <summary>A place on a price path: what is open, what remains, and the price (MT5: COrderIterator).</summary>
    private sealed class State
    {
        // Netting account: the one position, or null.
        public Node Position;
        // Hedging account: the open positions.
        public List<Node> Positions;
        // The remaining orders: pending orders and exits. Sorted, see AddNode().
        public List<Node> Orders;
        public double CurrentPrice;
        public double Unrealized;
        public double Realized;
        public bool SkipAbove;
        public bool SkipBelow;
        public double OpAbove;
        public double OpBelow;
    }

    /// <summary>
    /// Walks the price paths of one symbol's orders (MT5: PR_ProcessSymbol(), PM_ProcessSymbol()).
    /// Returns the maximum loss (Risk, positive), the maximum profit (Reward), or the highest margin (Margin), in the account currency.
    /// double.PositiveInfinity means no limit.
    /// When ctx.Overflow is set, the walk was given up and the result is useless.
    /// </summary>
    public static double Run(Context ctx, List<Order> orders, int mode)
    {
        ctx.WithMargin = mode == Margin;
        // The margin walk goes the ways of the risk walk.
        ctx.Mode = ctx.WithMargin ? Risk : mode;
        ctx.MaxMargin = 0;
        ctx.MinProfit = Undefined;
        ctx.Iterations = 0;
        ctx.Depth = 0;
        ctx.Overflow = false;

        var s = new State();
        s.Position = null;
        s.Positions = new List<Node>();
        s.Orders = new List<Node>();
        s.CurrentPrice = ctx.CurrentRate;
        s.Unrealized = 0;
        s.Realized = 0;
        s.SkipAbove = false;
        s.SkipBelow = false;
        s.OpAbove = Undefined;
        s.OpBelow = Undefined;

        for (var i = 0; i < orders.Count; i++)
            AddOrder(ctx, s, orders[i]);

        Iterate(ctx, s, Undefined);

        if (ctx.Overflow)
            return 0;

        if (ctx.WithMargin)
            return ctx.MaxMargin;

        if (ctx.MinProfit == Unlimited || ctx.MinProfit == Undefined)
            return double.PositiveInfinity;

        return mode == Risk ? -ctx.MinProfit : ctx.MinProfit;
    }

    /// <summary>
    /// The sum of every order's own worst (Risk) or best (Reward) case, or of all margins (Margin).
    /// A fallback for symbols with too many orders for the walk (MT5: PR_SimpleSymbol(), PM_SimpleSymbol()).
    /// Hedges are not seen, so the risk and the margin are upper bounds.
    /// </summary>
    public static double Simple(Context ctx, List<Order> orders, int mode)
    {
        if (mode == Margin)
        {
            var margins = 0.0;

            for (var m = 0; m < orders.Count; m++)
                margins += orders[m].Margin;

            return margins;
        }

        var result = 0.0;

        for (var i = 0; i < orders.Count; i++)
        {
            var order = orders[i];
            var level = mode == Risk ? order.Sl : order.Tp;

            if (level == 0)
            {
                // Upwards, the loss of a sell and the profit of a buy have no limit.
                // Downwards, there is no limit either when the account currency is the base currency of the symbol.
                if ((order.Type == Sell && mode == Risk) || (order.Type == Buy && mode == Reward) || ctx.FutureRate)
                    return double.PositiveInfinity;

                result += ToMoney(ctx, order.Volume * order.Price, order.Price);
            }
            else
            {
                var units = order.Type == Buy ? level - order.Price : order.Price - level;

                if (mode == Risk)
                    units = -units;

                result += ToMoney(ctx, order.Volume * units, level);
            }
        }

        return result;
    }

    /// <summary>Price times volume in the account currency; atPrice is the price at which the profit is made (MT5: PR_ToMoney()).</summary>
    private static double ToMoney(Context ctx, double units, double atPrice)
    {
        if (!ctx.FutureRate || atPrice <= 0)
            return units * ctx.UnitCost;

        return units * ctx.UnitCost * ctx.CurrentRate / atPrice;
    }

    /// <summary>MT5: NormalizeDouble().</summary>
    private static double Normalize(double value, int digits)
    {
        return Math.Round(value, digits, MidpointRounding.AwayFromZero);
    }

    private static Node NewNode(long ticket, double price, double volume, int type, double sl, double tp, int status, long origin)
    {
        var node = new Node();
        node.Ticket = ticket;
        node.Price = price;
        node.Volume = volume;
        node.Type = type;
        node.Sl = sl;
        node.Tp = tp;
        node.Status = status;
        node.Origin = origin;
        return node;
    }

    /// <summary>
    /// Inserts a node into a list sorted by price (highest first), then by ticket (lowest first).
    /// As in MT5 (COrderMap::Add()), a node not higher than any other goes to the end.
    /// </summary>
    private static void AddNode(List<Node> list, Node node)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].Price < node.Price)
            {
                var at = i;

                while (at > 0 && list[at - 1].Price == node.Price && list[at - 1].Ticket > node.Ticket)
                    at--;

                list.Insert(at, node);
                return;
            }
        }

        list.Add(node);
    }

    /// <summary>The index of the first node at a price, or -1 (MT5: COrderMap::GetFirstNodeAtPrice()).</summary>
    private static int FirstIndexAtPrice(Context ctx, List<Node> list, double price)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (Math.Abs(list[i].Price - price) < ctx.Point / 2)
                return i;

            if (list[i].Price < price)
                return -1;
        }

        return -1;
    }

    /// <summary>Hedging account: the open position with a ticket, or null (MT5: COrderMap::GetNodeByTicket()).</summary>
    private static Node FindPosition(State s, long ticket)
    {
        for (var i = 0; i < s.Positions.Count; i++)
        {
            if (s.Positions[i].Ticket == ticket)
                return s.Positions[i];
        }

        return null;
    }

    /// <summary>The position that an exit node belongs to.</summary>
    private static Node OwnerOf(Context ctx, State s, Node exit)
    {
        if (ctx.Hedging)
            return FindPosition(s, exit.Origin);

        return s.Position;
    }

    /// <summary>
    /// Adds an order to the start of the walk (MT5: PR_AddOrder()).
    /// Levels triggered by the Ask are moved down by the spread, so that all levels are in Bid terms.
    /// An open position goes straight to what is open.
    /// </summary>
    private static void AddOrder(Context ctx, State s, Order order)
    {
        var sl = order.Sl;
        var tp = order.Tp;

        if (order.Type == Sell)
        {
            if (sl != 0)
                sl = Normalize(sl - ctx.Spread, ctx.Digits);

            if (tp != 0)
                tp = Normalize(tp - ctx.Spread, ctx.Digits);
        }

        var trigger = order.Type == Buy ? Normalize(order.Price - ctx.Spread, ctx.Digits) : order.Price;
        var node = NewNode(order.Ticket, trigger, order.Volume, order.Type, sl, tp, StatusPending, 0);
        node.Margin = order.Margin;

        if (order.Entry == Instant)
            AddExecuted(ctx, s, node);
        else
            AddNode(s.Orders, node);
    }

    /// <summary>The state for a branch of the walk (MT5: COrderIterator::NewChild()).</summary>
    private static State Child(State s)
    {
        var child = new State();
        child.Position = null;

        if (s.Position != null)
        {
            child.Position = NewNode(0, s.Position.Price, s.Position.Volume, s.Position.Type, s.Position.Sl, s.Position.Tp, StatusPending, 0);
            child.Position.Margin = s.Position.Margin;
        }

        child.Positions = new List<Node>(s.Positions);
        child.Orders = new List<Node>(s.Orders);
        child.CurrentPrice = s.CurrentPrice;
        child.Unrealized = s.Unrealized;
        child.Realized = s.Realized;
        child.SkipAbove = false;
        child.SkipBelow = false;
        child.OpAbove = Undefined;
        child.OpBelow = Undefined;
        return child;
    }

    /// <summary>
    /// The walk (MT5: COrderIterator::Iterate()).
    /// Moves the price to a level, processes its orders, notes the profit, and goes on to the next levels above and below.
    /// </summary>
    private static void Iterate(Context ctx, State s, double orderPrice)
    {
        if (ctx.Overflow)
            return;

        ctx.Iterations++;

        if (ctx.Iterations > MaxIterations || ctx.Depth >= MaxDepth)
        {
            ctx.Overflow = true;
            return;
        }

        // One level deeper until the end of this function; there is no return in between.
        ctx.Depth++;

        if (orderPrice != Undefined)
            ProcessOrder(ctx, s, orderPrice);

        Evaluate(ctx, s);

        s.OpAbove = FindPriceAbove(s);
        s.OpBelow = FindPriceBelow(s);

        var skip = false;
        s.SkipBelow = false;
        // s.SkipAbove is set by the caller.

        if (s.OpAbove != Undefined && s.OpBelow != Undefined)
        {
            // "Simple" orders at the two levels: no need to come back up after going down.
            skip = CheckSimplicity(ctx, s);

            // The price is between the stop-loss and take-profit of positions: only the worse (better) way is walked.
            if (!skip && !s.SkipAbove)
                CheckPairedOrders(ctx, s);
        }

        if (!s.SkipAbove)
        {
            if (s.OpAbove != Undefined)
                Iterate(ctx, Child(s), s.OpAbove);
            else
                MaxUp(ctx, s);
        }

        if (s.OpBelow != Undefined)
        {
            if (!s.SkipBelow)
            {
                var below = Child(s);

                // Hedging accounts only: on a netting one, the order of merging matters, so both ways are walked.
                if (ctx.Hedging)
                    below.SkipAbove = skip;

                Iterate(ctx, below, s.OpBelow);
            }
        }
        else if (ctx.MinProfit != Unlimited)
        {
            // Nothing below.
            MaxDown(ctx, s);
        }

        ctx.Depth--;
    }

    /// <summary>Whether the orders at the next levels above and below are simple (MT5: COrderIterator::CheckSimplicity()).</summary>
    private static bool CheckSimplicity(Context ctx, State s)
    {
        var half = ctx.Point / 2;
        // 0 - none, 1 - buy, 2 - sell, 3 - both.
        var typesFound = 0;

        for (var i = FirstIndexAtPrice(ctx, s.Orders, s.OpAbove); i >= 0 && i < s.Orders.Count && Math.Abs(s.Orders[i].Price - s.OpAbove) < half; i++)
        {
            var above = s.Orders[i];

            if (above.Status == StatusExit)
            {
                var owner = OwnerOf(ctx, s, above);

                if (owner == null)
                    return false;

                // The other exit of the position is at the level below: not simple.
                if (Math.Abs(owner.Tp - s.OpBelow) < half || Math.Abs(owner.Sl - s.OpBelow) < half)
                    return false;
            }
            else
            {
                if (above.Type == Buy)
                {
                    if (typesFound == 0)
                        typesFound = 1;
                    else if (typesFound == 2)
                        typesFound = 3;
                }
                else
                {
                    if (typesFound == 0)
                        typesFound = 2;
                    else if (typesFound == 1)
                        typesFound = 3;
                }

                if (above.Sl != 0 && above.Sl <= s.OpAbove && above.Sl >= s.OpBelow)
                    return false;

                if (above.Tp != 0 && above.Tp <= s.OpAbove && above.Tp >= s.OpBelow)
                    return false;
            }
        }

        for (var j = FirstIndexAtPrice(ctx, s.Orders, s.OpBelow); j >= 0 && j < s.Orders.Count && Math.Abs(s.Orders[j].Price - s.OpBelow) < half; j++)
        {
            var below = s.Orders[j];

            if (below.Status != StatusPending)
                continue;

            if (!ctx.Hedging)
            {
                if (typesFound == 3)
                    return false;

                if (below.Type == Buy && typesFound == 2)
                    return false;

                if (below.Type == Sell && typesFound == 1)
                    return false;
            }

            if (below.Sl != 0 && below.Sl <= s.OpAbove && below.Sl >= s.OpBelow)
                return false;

            if (below.Tp != 0 && below.Tp <= s.OpAbove && below.Tp >= s.OpBelow)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Skips one of two ways when the levels above and below hold only the paired exits of the same positions (MT5: COrderIterator::CheckPairedOrders()).
    /// Sets s.SkipAbove or s.SkipBelow, or neither.
    /// </summary>
    private static void CheckPairedOrders(Context ctx, State s)
    {
        var half = ctx.Point / 2;
        var paired = false;
        var profitAbove = 0.0;
        var profitBelow = 0.0;

        s.SkipAbove = false;
        s.SkipBelow = false;

        for (var i = FirstIndexAtPrice(ctx, s.Orders, s.OpAbove); i >= 0 && i < s.Orders.Count && Math.Abs(s.Orders[i].Price - s.OpAbove) < half; i++)
        {
            var above = s.Orders[i];

            // A pending order: not this case.
            if (above.Status != StatusExit)
                return;

            var ownerAbove = OwnerOf(ctx, s, above);

            if (ownerAbove == null)
                return;

            // An exit without its counterpart at the level below: not this case.
            if (!(Math.Abs(ownerAbove.Tp - s.OpBelow) < half || Math.Abs(ownerAbove.Sl - s.OpBelow) < half))
                return;

            paired = true;
            profitAbove += ProfitAt(ctx, ownerAbove, ownerAbove.Volume, s.OpAbove);
        }

        if (!paired)
            return;

        for (var j = FirstIndexAtPrice(ctx, s.Orders, s.OpBelow); j >= 0 && j < s.Orders.Count && Math.Abs(s.Orders[j].Price - s.OpBelow) < half; j++)
        {
            var below = s.Orders[j];

            if (below.Status != StatusExit)
                return;

            var ownerBelow = OwnerOf(ctx, s, below);

            if (ownerBelow == null)
                return;

            if (!(Math.Abs(ownerBelow.Tp - s.OpAbove) < half || Math.Abs(ownerBelow.Sl - s.OpAbove) < half))
                return;

            profitBelow += ProfitAt(ctx, ownerBelow, ownerBelow.Volume, s.OpBelow);
        }

        if (ctx.Mode == Risk)
        {
            if (profitAbove <= profitBelow)
                s.SkipBelow = true;
            else
                s.SkipAbove = true;
        }
        else
        {
            if (profitAbove > profitBelow)
                s.SkipBelow = true;
            else
                s.SkipAbove = true;
        }
    }

    /// <summary>The lowest remaining level not below the current price, or Undefined (MT5: COrderIterator::FindPriceAbove()).</summary>
    private static double FindPriceAbove(State s)
    {
        var price = Undefined;

        for (var i = 0; i < s.Orders.Count; i++)
        {
            if (s.Orders[i].Price < s.CurrentPrice)
                break;

            price = s.Orders[i].Price;
        }

        return price;
    }

    /// <summary>The highest remaining level below the current price, or Undefined (MT5: COrderIterator::FindPriceBelow()).</summary>
    private static double FindPriceBelow(State s)
    {
        for (var i = 0; i < s.Orders.Count; i++)
        {
            if (s.Orders[i].Price < s.CurrentPrice)
                return s.Orders[i].Price;
        }

        return Undefined;
    }

    /// <summary>
    /// Processes everything at a level and moves the price there (MT5: COrderIterator::ProcessOrder()).
    /// Exits first, then pending orders, older ones first.
    /// </summary>
    private static void ProcessOrder(Context ctx, State s, double price)
    {
        var half = ctx.Point / 2;
        var processed = true;

        while (processed)
        {
            processed = false;

            // Netting account: the stop-loss or take-profit of the position first.
            if (!ctx.Hedging && s.Position != null && (Math.Abs(s.Position.Sl - price) < half || Math.Abs(s.Position.Tp - price) < half))
            {
                for (var k = FirstIndexAtPrice(ctx, s.Orders, price); k >= 0 && k < s.Orders.Count && Math.Abs(s.Orders[k].Price - price) < half; k++)
                {
                    if (s.Orders[k].Status == StatusExit)
                    {
                        var exit = s.Orders[k];
                        ClosePosition(ctx, s, exit);
                        RemoveNode(s.Orders, exit);
                        processed = true;
                        break;
                    }
                }
            }

            // Then everything else at this price.
            var i = FirstIndexAtPrice(ctx, s.Orders, price);

            while (i >= 0 && i < s.Orders.Count && Math.Abs(s.Orders[i].Price - price) < half)
            {
                var order = s.Orders[i];

                if (order.Status == StatusExit)
                {
                    // Hedging account: the position of this exit is closed.
                    // Netting account: an exit found here is stale and only removed, unless the order just filled put its own exit at this price.
                    // MT5 removes that exit too and loses it.
                    if (ctx.Hedging || (s.Position != null && (Math.Abs(s.Position.Sl - price) < half || Math.Abs(s.Position.Tp - price) < half)))
                        ClosePosition(ctx, s, order);
                }
                else
                {
                    AddExecuted(ctx, s, order);
                }

                // Processing may have inserted or removed nodes.
                var at = s.Orders.IndexOf(order);

                if (at < 0)
                {
                    // It is gone already.
                    i = FirstIndexAtPrice(ctx, s.Orders, price);
                    processed = true;
                    continue;
                }

                s.Orders.RemoveAt(at);
                processed = true;
                // Continue with the node that followed it or, if it was the last, with the one before it.
                i = at < s.Orders.Count ? at : s.Orders.Count - 1;
            }
        }

        s.CurrentPrice = price;
    }

    private static void RemoveNode(List<Node> list, Node node)
    {
        var at = list.IndexOf(node);

        if (at >= 0)
            list.RemoveAt(at);
    }

    /// <summary>
    /// The profit of a volume of a position closed or valued at a price in Bid terms.
    /// A sell is closed at the Ask.
    /// </summary>
    private static double ProfitAt(Context ctx, Node position, double volume, double price)
    {
        if (position.Type == Buy)
            return ToMoney(ctx, volume * (price - position.Price), price);

        return ToMoney(ctx, volume * (position.Price - price - ctx.Spread), price + ctx.Spread);
    }

    /// <summary>Notes the profit at this place: open positions at the current price plus realized profit (MT5: COrderIterator::CalculateUnrealizedProfit()).</summary>
    private static void Evaluate(Context ctx, State s)
    {
        var unrealized = 0.0;

        if (!ctx.Hedging)
        {
            if (s.Position != null)
                unrealized += ProfitAt(ctx, s.Position, s.Position.Volume, s.CurrentPrice);
        }
        else
        {
            for (var i = 0; i < s.Positions.Count; i++)
                unrealized += ProfitAt(ctx, s.Positions[i], s.Positions[i].Volume, s.CurrentPrice);
        }

        s.Unrealized = unrealized;
        Note(ctx, unrealized + s.Realized);

        if (ctx.WithMargin)
            NoteMargin(ctx, s);
    }

    /// <summary>
    /// The margin walk: notes the margin of what is open at this place (MT5: CMarginIterator::Evaluate()).
    /// Uses cTrader's rules: a netting account has the margin of its one position; a hedging account totals the two sides.
    /// Pending orders reserve nothing.
    /// </summary>
    private static void NoteMargin(Context ctx, State s)
    {
        var margin = 0.0;

        if (!ctx.Hedging)
        {
            if (s.Position != null)
                margin = s.Position.Margin;
        }
        else
        {
            var buyMargin = 0.0;
            var sellMargin = 0.0;

            for (var i = 0; i < s.Positions.Count; i++)
            {
                if (s.Positions[i].Type == Buy)
                    buyMargin += s.Positions[i].Margin;
                else
                    sellMargin += s.Positions[i].Margin;
            }

            if (ctx.MarginTotal == MarginMax)
                margin = Math.Max(buyMargin, sellMargin);
            else if (ctx.MarginTotal == MarginNet)
                margin = Math.Abs(buyMargin - sellMargin);
            else
                margin = buyMargin + sellMargin;
        }

        if (margin > ctx.MaxMargin)
            ctx.MaxMargin = margin;
    }

    /// <summary>Notes a profit: a new lowest (Risk) or highest (Reward) one.</summary>
    private static void Note(Context ctx, double profit)
    {
        if (ctx.Mode == Risk)
        {
            if (profit < ctx.MinProfit)
                ctx.MinProfit = profit;
        }
        else if ((ctx.MinProfit == Undefined || profit > ctx.MinProfit) && ctx.MinProfit != Unlimited)
        {
            ctx.MinProfit = profit;
        }
    }

    /// <summary>The net bought volume of what is open; negative when more is sold.</summary>
    private static double NetBuyVolume(Context ctx, State s)
    {
        var volume = 0.0;

        if (!ctx.Hedging)
        {
            if (s.Position != null)
                volume = s.Position.Type == Buy ? s.Position.Volume : -s.Position.Volume;
        }
        else
        {
            for (var i = 0; i < s.Positions.Count; i++)
                volume += s.Positions[i].Type == Buy ? s.Positions[i].Volume : -s.Positions[i].Volume;
        }

        return volume;
    }

    /// <summary>
    /// The price rises without end (MT5: COrderIterator::CalculateMaxUp()).
    /// An uncovered sell volume loses without limit (Risk); an uncovered buy volume gains without limit (Reward).
    /// </summary>
    private static void MaxUp(Context ctx, State s)
    {
        // The margin walk: nothing changes beyond the last order.
        if (ctx.WithMargin)
            return;

        var buyVolume = NetBuyVolume(ctx, s);

        if (ctx.Mode == Risk)
        {
            if (buyVolume >= 0)
                return;
        }
        else
        {
            if (buyVolume <= 0)
                return;
        }

        s.Unrealized = Unlimited;
        ctx.MinProfit = Unlimited;
    }

    /// <summary>
    /// The price falls to zero (MT5: COrderIterator::CalculateMaxDown()).
    /// An uncovered buy volume loses its whole value (Risk); an uncovered sell volume gains it (Reward).
    /// </summary>
    private static void MaxDown(Context ctx, State s)
    {
        if (ctx.WithMargin)
            return;

        var buyVolume = NetBuyVolume(ctx, s);

        if (ctx.Mode == Risk)
        {
            if (buyVolume <= 0)
                return;
        }
        else
        {
            if (buyVolume >= 0)
                return;
        }

        // No limit when the account currency is the base currency of the symbol.
        if (ctx.FutureRate)
        {
            s.Unrealized = Unlimited;
            ctx.MinProfit = Unlimited;
            return;
        }

        Note(ctx, s.Unrealized + s.Realized - ToMoney(ctx, buyVolume * s.CurrentPrice, s.CurrentPrice));
    }

    /// <summary>Adds the stop-loss and take-profit of a newly opened position to the remaining orders (MT5: COrderIterator::AddSLTPtoRO()).</summary>
    private static void AddExits(State s, double sl, double tp, long origin)
    {
        if (sl != 0)
            AddNode(s.Orders, NewNode(0, sl, 0, Buy, 0, 0, StatusExit, origin));

        if (tp != 0)
            AddNode(s.Orders, NewNode(0, tp, 0, Buy, 0, 0, StatusExit, origin));
    }

    /// <summary>Netting account: removes the first exit node at a price from the remaining orders.</summary>
    private static void RemoveExit(Context ctx, State s, double price)
    {
        if (price == 0)
            return;

        for (var i = FirstIndexAtPrice(ctx, s.Orders, price); i >= 0 && i < s.Orders.Count && Math.Abs(s.Orders[i].Price - price) < ctx.Point / 2; i++)
        {
            if (s.Orders[i].Status == StatusExit)
            {
                s.Orders.RemoveAt(i);
                return;
            }
        }
    }

    /// <summary>
    /// Fills a pending order or feeds an open position (MT5: COrderIterator::AddExecutedOrderToStatus()).
    /// Hedging account: a new position with its exits.
    /// Netting account: it merges into the position.
    /// Same direction: the order's exits replace the position's, and the price is averaged.
    /// Opposite direction: the smaller volume is closed; a larger order reverses the position.
    /// The margin follows the volume in the same way.
    /// </summary>
    private static void AddExecuted(Context ctx, State s, Node order)
    {
        var half = ctx.Point / 2;
        var open = order.Type == Buy ? order.Price + ctx.Spread : order.Price;

        if (ctx.Hedging)
        {
            var opened = NewNode(order.Ticket, open, order.Volume, order.Type, order.Sl, order.Tp, StatusPending, 0);
            opened.Margin = order.Margin;
            AddNode(s.Positions, opened);
            AddExits(s, order.Sl, order.Tp, order.Ticket);
            return;
        }

        var position = s.Position;

        if (position == null)
        {
            s.Position = NewNode(0, open, order.Volume, order.Type, order.Sl, order.Tp, StatusPending, 0);
            s.Position.Margin = order.Margin;
            AddExits(s, order.Sl, order.Tp, order.Ticket);
            return;
        }

        if (position.Type == order.Type)
        {
            if (Math.Abs(position.Sl - order.Sl) > half)
            {
                RemoveExit(ctx, s, position.Sl);
                position.Sl = order.Sl;
                AddExits(s, position.Sl, 0, 0);
            }

            if (Math.Abs(position.Tp - order.Tp) > half)
            {
                RemoveExit(ctx, s, position.Tp);
                position.Tp = order.Tp;
                AddExits(s, 0, position.Tp, 0);
            }

            position.Price = (position.Volume * position.Price + order.Volume * open) / (position.Volume + order.Volume);
            position.Volume = position.Volume + order.Volume;
            position.Margin = position.Margin + order.Margin;
            return;
        }

        // Against the position: closed at the price of the order.
        s.Realized += ProfitAt(ctx, position, Math.Min(order.Volume, position.Volume), order.Price);

        if (Math.Abs(order.Volume - position.Volume) < 0.00000001)
        {
            RemoveExit(ctx, s, position.Sl);
            RemoveExit(ctx, s, position.Tp);
            s.Position = null;
        }
        else if (order.Volume < position.Volume)
        {
            position.Margin = position.Margin * (position.Volume - order.Volume) / position.Volume;
            position.Volume = position.Volume - order.Volume;
        }
        else
        {
            RemoveExit(ctx, s, position.Sl);
            RemoveExit(ctx, s, position.Tp);
            position.Type = order.Type;
            position.Margin = order.Margin * (order.Volume - position.Volume) / order.Volume;
            position.Volume = order.Volume - position.Volume;
            position.Sl = order.Sl;
            position.Tp = order.Tp;
            AddExits(s, order.Sl, order.Tp, order.Ticket);
            position.Price = open;
        }
    }

    /// <summary>
    /// A stop-loss or take-profit is hit (MT5: COrderIterator::RemoveOrderFromStatus()).
    /// Its position is closed, and the other exit is removed from the remaining orders.
    /// </summary>
    private static void ClosePosition(Context ctx, State s, Node exit)
    {
        var half = ctx.Point / 2;

        if (!ctx.Hedging)
        {
            if (s.Position == null)
                return;

            if (s.Position.Sl != 0 && s.Position.Tp != 0)
                RemoveExit(ctx, s, Math.Abs(s.Position.Sl - exit.Price) > half ? s.Position.Sl : s.Position.Tp);

            s.Realized += ProfitAt(ctx, s.Position, s.Position.Volume, exit.Price);
            s.Position = null;
            return;
        }

        var position = FindPosition(s, exit.Origin);

        if (position == null)
            return;

        if (position.Sl != 0 && position.Tp != 0)
        {
            // The other exit is the stop-loss, unless this is the stop-loss.
            var second = Math.Abs(position.Tp - exit.Price) > half ? position.Tp : position.Sl;

            for (var i = FirstIndexAtPrice(ctx, s.Orders, second); i >= 0 && i < s.Orders.Count && Math.Abs(s.Orders[i].Price - second) < half; i++)
            {
                if (s.Orders[i].Status == StatusExit && s.Orders[i].Origin == position.Ticket)
                {
                    s.Orders.RemoveAt(i);
                    break;
                }
            }
        }

        s.Realized += ProfitAt(ctx, position, position.Volume, exit.Price);
        RemoveNode(s.Positions, position);
    }
}