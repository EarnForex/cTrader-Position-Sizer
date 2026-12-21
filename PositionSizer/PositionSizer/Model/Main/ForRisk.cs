using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public partial class Model
{
    #region ForRiskView
    
    public IncludeOrdersMode IncludeOrdersMode { get; set; }
    public bool IgnoreOrdersWithoutStopLoss { get; set; }
    public bool IgnoreOrdersWithoutTakeProfit { get; set; }
    public IncludeSymbolsMode IncludeSymbolsMode { get; set; }
    public IncludeDirectionsMode IncludeDirectionsMode { get; set; }
    public Portfolio CurrentPortfolio { get; set; }
    public Portfolio PotentialPortfolio { get; set; }
    
    // The portfolio walk.
    // Its fields and classes are private, so nothing of it is saved with the settings.

    // A portfolio calculation that takes longer than this (ms) is slow.
    // After a slow one, ticks and the timer get the next calculation only after PortfolioRestFactor times its duration.
    // The wait is at most PortfolioLongestRestMilliseconds, see UpdateReadOnlyValuesPaced().
    private const double PortfolioSlowMilliseconds = 10;
    private const double PortfolioRestFactor = 50;
    private const double PortfolioLongestRestMilliseconds = 30000;
    // How many order sets too large for the walk are remembered, as in MT5 (PR_OVERFLOW_MEMORY).
    private const int PortfolioOverflowMemory = 16;
    // How long (ms) after an overflow another set of as many orders of that symbol is not walked, see WalkSymbol().
    private const int PortfolioOverflowRetryMilliseconds = 10000;

    // The order sets known to be too large for the walk, see WalkSymbol().
    private List<string> _portfolioOverflowKeys;
    // When a symbol's orders were last too many for the walk (Environment.TickCount64), see WalkGroup().
    private Dictionary<string, long> _portfolioOverflowGroups;
    // The symbols already logged as having no usable prices, see WalkContext().
    private HashSet<string> _portfolioSymbolsWithoutPrices;
    // How long the last portfolio calculation took (ms) and when it ended (Environment.TickCount64).
    private double _portfolioLastMs;
    private long _portfolioLastAt;
    // For the log, see TakePortfolioWalkReport(): the calculations since the last report.
    private int _portfolioCalculations;
    private double _portfolioMs;
    private double _portfolioLongestMs;
    private int _portfolioWalks;
    private long _portfolioNodes;
    private int _portfolioLargestWalk;
    private int _portfolioSums;

    /// <summary>The result of CalculatePortfolio(), in the account currency. double.PositiveInfinity means no limit.</summary>
    private sealed class PortfolioFigures
    {
        public double Risk;
        public double Reward;
        public double PotentialRisk;
        public double PotentialReward;
    }

    /// <summary>The orders of one symbol that take part in a portfolio calculation.</summary>
    private sealed class SymbolBook
    {
        public Symbol Info;
        public int Digits;
        public double PipSize;
        public List<PortfolioWalk.Order> Orders;
        // The commission data for the symbol's pending orders, see ReadCommission().
        public bool CommissionRead;
        public double CommissionPerLot;
        public double CommissionPerUnitAtPriceOne;
    }

    /// <summary>
    /// Updates the figures of the Risk tab.
    /// The portfolio risk and reward come from the walk along the price paths, as in MT5, see CalculatePortfolio().
    /// </summary>
    public void UpdateReadOnlyValues()
    {
        var figures = CalculatePortfolio(true);
        var lots = GetUpdatedRiskLots();

        CurrentPortfolio.RiskCurrency = figures.Risk;
        CurrentPortfolio.RiskPercentage = ((CurrentPortfolio.RiskCurrency / AccountSize.Value) * 100.0).Round();
        CurrentPortfolio.Lots = lots;

        CurrentPortfolio.RewardCurrency = figures.Reward;
        CurrentPortfolio.RewardPercentage = CurrentPortfolio.RewardCurrency == 0 ? 0 : ((CurrentPortfolio.RewardCurrency / AccountSize.Value) * 100.0).Round();
        CurrentPortfolio.RewardRiskRatio = CurrentPortfolio.RewardCurrency == 0 || CurrentPortfolio.RiskCurrency == 0 ? double.NaN : (CurrentPortfolio.RewardCurrency / CurrentPortfolio.RiskCurrency).Round();

        PotentialPortfolio.RiskCurrency = figures.PotentialRisk;
        PotentialPortfolio.RiskPercentage = ((PotentialPortfolio.RiskCurrency / AccountSize.Value) * 100.0).Round();
        PotentialPortfolio.Lots = lots + TradeSize.Lots;

        PotentialPortfolio.RewardCurrency = figures.PotentialReward;
        PotentialPortfolio.RewardPercentage = PotentialPortfolio.RewardCurrency == 0 ? 0 : BotTools.PercentageIncrease(AccountSize.Value, AccountSize.Value + PotentialPortfolio.RewardCurrency).Round();
        PotentialPortfolio.RewardRiskRatio = PotentialPortfolio.RewardCurrency == 0 || PotentialPortfolio.RiskCurrency == 0 ?  double.NaN : (PotentialPortfolio.RewardCurrency / PotentialPortfolio.RiskCurrency).Round();

        //this was used to debug the model when updated
        //ModelUpdated?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The same for the repeating callers: ticks while the Risk tab is open and the timer in the Balance - CPR mode.
    /// After a slow calculation, they wait before the next one; everything else calculates at once.
    /// </summary>
    public void UpdateReadOnlyValuesPaced()
    {
        if (_portfolioLastMs > PortfolioSlowMilliseconds)
        {
            var rest = Math.Min(_portfolioLastMs * PortfolioRestFactor, PortfolioLongestRestMilliseconds);

            if (Environment.TickCount64 - _portfolioLastAt < rest)
                return;
        }

        UpdateReadOnlyValues();
    }

    /// <summary>
    /// For the workload log (LogWorkload): the cost of the portfolio calculations since the last call.
    /// A method, not a property, because the properties of the model are saved with the settings.
    /// </summary>
    public string TakePortfolioWalkReport()
    {
        var report = $"{_portfolioCalculations} calculations in {_portfolioMs:F1} ms, the longest of them {_portfolioLongestMs:F1} ms; "
                     + $"{_portfolioWalks} walks with {_portfolioNodes} nodes in all, {_portfolioLargestWalk} in the largest; "
                     + $"{_portfolioSums} sums in place of a walk";

        _portfolioCalculations = 0;
        _portfolioMs = 0;
        _portfolioLongestMs = 0;
        _portfolioWalks = 0;
        _portfolioNodes = 0;
        _portfolioLargestWalk = 0;
        _portfolioSums = 0;

        return report;
    }

    /// <summary>
    /// For the log (LogPortfolioInputs): what the portfolio of the Risk tab is calculated from.
    /// Lines are separated by '\n'.
    /// A method, not a property, because the properties of the model are saved with the settings.
    /// </summary>
    public string DescribePortfolio()
    {
        var notes = new StringBuilder();
        var accountKind = Account.AccountType == AccountType.Netted ? "netted" : "hedged";

        notes.Append($"Portfolio risk, what it is calculated from ({accountKind} account; filters: {IncludeOrdersMode}, {IncludeSymbolsMode}, {IncludeDirectionsMode}, ignore without SL {IgnoreOrdersWithoutStopLoss}, without TP {IgnoreOrdersWithoutTakeProfit}):\n");
        CalculatePortfolio(true, notes);

        return notes.ToString();
    }

    // For DescribePortfolio(): formats a value that may be missing, unset (zero), or unlimited.
    private static string NoteValue(double? value)
    {
        return value.HasValue ? value.Value.ToString() : "none";
    }

    private static string NoteLevel(double level)
    {
        return level > 0 ? level.ToString() : "none";
    }

    private static string NoteMoney(double amount)
    {
        return double.IsInfinity(amount) ? "unlimited" : amount.ToString("F2");
    }

    /// <summary>
    /// The risk and reward of the portfolio, as in MT5 since 3.17 (PR_CalculatePortfolio()).
    /// The filtered positions and pending orders of each symbol are walked along the price paths (PortfolioWalk).
    /// The worst (best) cases of the symbols are added up.
    /// The potential portfolio includes the planned trade, fed as it is going to be sent.
    /// Commission and accrued swaps still to be charged are added to the risk and taken off the reward.
    /// </summary>
    private PortfolioFigures CalculatePortfolio(bool withPlanned, StringBuilder notes = null)
    {
        return CalculatePortfolio(withPlanned, notes, false, null, 0);
    }

    /// <summary>The same, with the options that the risk limits of the Trading tab need (GetTradeLimitRisk()).</summary>
    /// <param name="withPlanned">Also the potential portfolio.</param>
    /// <param name="notes">For DescribePortfolio(), or null.</param>
    /// <param name="chartSymbolOnly">Only positions and pending orders of the chart symbol.</param>
    /// <param name="tradeOrders">The trade about to be sent, as orders for the walk; null for the planned trade of the panel.</param>
    /// <param name="tradeCommission">With tradeOrders: the round-trip commission of that trade.</param>
    private PortfolioFigures CalculatePortfolio(bool withPlanned, StringBuilder notes, bool chartSymbolOnly, List<PortfolioWalk.Order> tradeOrders, double tradeCommission)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var books = new Dictionary<string, SymbolBook>();
        var chartSymbolName = Symbol.Name;
        // Orders are numbered as they are fed: a position and a pending order can have the same Id in cTrader.
        // At one price, the walk processes the lower number first.
        long ticket = 0;
        // What is still to be charged: the commission and the accrued swaps (negative when charged).
        double commission = 0;
        double swaps = 0;

        // Positions first: on a netting account, pending orders merge into the position.
        if (IncludeOrdersMode != IncludeOrdersMode.PendingOnly)
        {
            foreach (var position in Positions)
            {
                var positionHasStopLoss = position.StopLoss.HasValue;
                var positionHasTakeProfit = position.TakeProfit.HasValue;

                // The per-symbol limit of the Trading tab: the chart symbol alone.
                if (chartSymbolOnly && position.SymbolName != chartSymbolName)
                    continue;

                if (!IsInPortfolio(position.TradeType, position.SymbolName, positionHasStopLoss, positionHasTakeProfit))
                    continue;

                if (!books.TryGetValue(position.SymbolName, out var positionBook))
                {
                    positionBook = NewSymbolBook(position.Symbol);
                    books.Add(position.SymbolName, positionBook);
                }

                ticket++;
                positionBook.Orders.Add(NewWalkOrder(ticket, PortfolioWalk.Instant, position.TradeType, position.EntryPrice, position.VolumeInUnits,
                    positionHasStopLoss ? position.StopLoss.Value : 0,
                    positionHasTakeProfit ? position.TakeProfit.Value : 0,
                    positionBook.Digits));

                // Both deals: Position.Commissions is the commission of one of them.
                commission += Math.Abs(position.Commissions * 2);

                var positionSwap = position.Swap;

                if (!double.IsNaN(positionSwap) && !double.IsInfinity(positionSwap))
                    swaps += positionSwap;

                if (notes != null)
                    notes.Append($"  position {position.SymbolName} {position.TradeType} {position.VolumeInUnits} at {position.EntryPrice}, SL {NoteValue(position.StopLoss)}, TP {NoteValue(position.TakeProfit)}; commission {position.Commissions}, swap {positionSwap}\n");
            }
        }

        if (IncludeOrdersMode != IncludeOrdersMode.PositionsOnly)
        {
            foreach (var order in PendingOrders)
            {
                // A pending order's level is a distance in pips or a price, see PendingOrderLevel().
                var orderHasStopLoss = order.StopLossPips.HasValue || order.StopLoss.HasValue;
                var orderHasTakeProfit = order.TakeProfitPips.HasValue || order.TakeProfit.HasValue;

                if (chartSymbolOnly && order.SymbolName != chartSymbolName)
                    continue;

                if (!IsInPortfolio(order.TradeType, order.SymbolName, orderHasStopLoss, orderHasTakeProfit))
                    continue;

                if (!books.TryGetValue(order.SymbolName, out var orderBook))
                {
                    orderBook = NewSymbolBook(order.Symbol);
                    books.Add(order.SymbolName, orderBook);
                }

                // Every pending order of cTrader, including stop-limit, is triggered at its target price.
                var orderIsBuy = order.TradeType == TradeType.Buy;
                var orderIsAbsolute = order.ProtectionType == ProtectionType.Absolute;
                var orderStopLoss = PendingOrderLevel(orderIsAbsolute, !orderIsBuy, order.TargetPrice, order.StopLoss, order.StopLossPips, orderBook.PipSize);
                var orderTakeProfit = PendingOrderLevel(orderIsAbsolute, orderIsBuy, order.TargetPrice, order.TakeProfit, order.TakeProfitPips, orderBook.PipSize);

                ticket++;
                orderBook.Orders.Add(NewWalkOrder(ticket, PortfolioWalk.Pending, order.TradeType, order.TargetPrice, order.VolumeInUnits,
                    orderStopLoss, orderTakeProfit, orderBook.Digits));

                // Both deals of the order are still to be paid for.
                var orderCommission = 2 * PendingOrderCommission(orderBook, order.VolumeInUnits, order.TargetPrice);

                commission += orderCommission;

                if (notes != null)
                    notes.Append($"  pending {order.SymbolName} {order.TradeType} {order.VolumeInUnits} at {order.TargetPrice}, SL {NoteLevel(orderStopLoss)} (cTrader: {order.ProtectionType}, price {NoteValue(order.StopLoss)}, pips {NoteValue(order.StopLossPips)}), TP {NoteLevel(orderTakeProfit)} (cTrader: price {NoteValue(order.TakeProfit)}, pips {NoteValue(order.TakeProfitPips)}); commission of both deals {orderCommission}\n");
            }
        }

        // Symbols count as independent, so their worst (best) cases add up.
        // The chart symbol is kept apart because the planned trade is added to it.
        double othersRisk = 0;
        double othersReward = 0;
        double chartRisk = 0;
        double chartReward = 0;
        SymbolBook chartBook = null;

        foreach (var pair in books)
        {
            var context = WalkContext(pair.Key, pair.Value.Info);

            // No usable prices: nothing from this symbol, as in MT5.
            if (context == null)
            {
                if (notes != null)
                    notes.Append($"  {pair.Key}: no usable prices, its orders are left out\n");

                continue;
            }

            var symbolRisk = WalkSymbol(pair.Key, context, pair.Value.Orders, PortfolioWalk.Risk);
            var symbolReward = WalkSymbol(pair.Key, context, pair.Value.Orders, PortfolioWalk.Reward);

            if (notes != null)
                notes.Append($"  {pair.Key}: bid {context.CurrentRate}, spread {context.Spread}, value of a pip of one unit {pair.Value.Info.PipValue}, at the rate of the exit: {(context.FutureRate ? "yes" : "no")}; risk {NoteMoney(symbolRisk)}, reward {NoteMoney(symbolReward)}\n");

            if (pair.Key == chartSymbolName)
            {
                chartRisk = symbolRisk;
                chartReward = symbolReward;
                chartBook = pair.Value;
            }
            else
            {
                othersRisk += symbolRisk;
                othersReward += symbolReward;
            }
        }

        // As in MT5: loss += commission - swaps, reward -= commission - swaps.
        var figures = new PortfolioFigures();
        figures.Risk = othersRisk + chartRisk + commission - swaps;
        figures.Reward = othersReward + chartReward - commission + swaps;
        figures.PotentialRisk = figures.Risk;
        figures.PotentialReward = figures.Reward;

        if (notes != null)
            notes.Append($"  commission still to be charged {commission}, swaps accrued {swaps}: risk {NoteMoney(figures.Risk)}, reward {NoteMoney(figures.Reward)}\n");

        if (withPlanned)
        {
            var plannedOrders = tradeOrders ?? PlannedWalkOrders();

            if (plannedOrders.Count > 0)
            {
                var plannedContext = WalkContext(chartSymbolName, Symbol);

                if (plannedContext != null)
                {
                    // The orders of the planned trade come last and have the highest numbers.
                    var chartOrders = new List<PortfolioWalk.Order>();

                    if (chartBook != null)
                        chartOrders.AddRange(chartBook.Orders);

                    chartOrders.AddRange(plannedOrders);

                    // The round-trip commission of the planned trade is part of its risk and comes off its reward.
                    var plannedCommission = tradeOrders != null ? tradeCommission : CommissionFromVolume();

                    figures.PotentialRisk = othersRisk + WalkSymbol(chartSymbolName, plannedContext, chartOrders, PortfolioWalk.Risk) + commission - swaps + plannedCommission;
                    figures.PotentialReward = othersReward + WalkSymbol(chartSymbolName, plannedContext, chartOrders, PortfolioWalk.Reward) - commission + swaps - plannedCommission;

                    if (notes != null)
                    {
                        foreach (var plannedOrder in plannedOrders)
                            notes.Append($"  planned {(plannedOrder.Type == PortfolioWalk.Buy ? "Buy" : "Sell")} {plannedOrder.Volume} at {plannedOrder.Price}{(plannedOrder.Entry == PortfolioWalk.Pending ? " (pending)" : "")}, SL {NoteLevel(plannedOrder.Sl)}, TP {NoteLevel(plannedOrder.Tp)}\n");

                        notes.Append($"  with the planned trade, round-trip commission {plannedCommission}: risk {NoteMoney(figures.PotentialRisk)}, reward {NoteMoney(figures.PotentialReward)}\n");
                    }
                }
            }
        }

        var elapsed = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        _portfolioLastMs = elapsed;
        _portfolioLastAt = Environment.TickCount64;
        _portfolioCalculations++;
        _portfolioMs += elapsed;

        if (elapsed > _portfolioLongestMs)
            _portfolioLongestMs = elapsed;

        return figures;
    }

    /// <summary>
    /// Whether the filters of the Risk tab let a position or a pending order into the portfolio.
    /// Same as MT5 (PR_PositionIncluded(), PR_PendingIncluded()).
    /// </summary>
    private bool IsInPortfolio(TradeType tradeType, string symbolName, bool hasStopLoss, bool hasTakeProfit)
    {
        var isChartSymbol = symbolName == Symbol.Name;

        if (IncludeSymbolsMode == IncludeSymbolsMode.CurrentOnly && !isChartSymbol)
            return false;

        if (IncludeSymbolsMode == IncludeSymbolsMode.OthersOnly && isChartSymbol)
            return false;

        if (IncludeDirectionsMode == IncludeDirectionsMode.LongOnly && tradeType != TradeType.Buy)
            return false;

        if (IncludeDirectionsMode == IncludeDirectionsMode.ShortOnly && tradeType != TradeType.Sell)
            return false;

        if (IgnoreOrdersWithoutStopLoss && !hasStopLoss)
            return false;

        if (IgnoreOrdersWithoutTakeProfit && !hasTakeProfit)
            return false;

        return true;
    }

    /// <summary>
    /// The stop-loss or take-profit of a pending order as a price; zero when the order has none.
    /// A relative level (PendingOrder.ProtectionType) is a distance in pips from the target price; an absolute one is a price.
    /// </summary>
    /// <param name="isAbsolute">The order has absolute levels.</param>
    /// <param name="isAbove">The level is above the entry: the take-profit of a buy or the stop-loss of a sell.</param>
    private static double PendingOrderLevel(bool isAbsolute, bool isAbove, double targetPrice, double? price, double? pips, double pipSize)
    {
        var hasPrice = price.HasValue && price.Value > 0;
        var hasPips = pips.HasValue && pips.Value > 0 && pipSize > 0;

        // The price of an absolute level, or of a relative one when cTrader gives no distance.
        if (hasPrice && (isAbsolute || !hasPips))
            return price.Value;

        if (!hasPips)
            return 0;

        return isAbove ? targetPrice + pips.Value * pipSize : targetPrice - pips.Value * pipSize;
    }

    /// <summary>The commission of one deal of a pending order at its target price, in the account currency.</summary>
    private double PendingOrderCommission(SymbolBook book, double volume, double price)
    {
        if (!book.CommissionRead)
            ReadCommission(book);

        if (book.CommissionPerLot == 0 && book.CommissionPerUnitAtPriceOne == 0)
            return 0;

        var commission = book.CommissionPerLot * book.Info.VolumeInUnitsToQuantity(volume)
                         + book.CommissionPerUnitAtPriceOne * volume * price;

        return commission > 0 && !double.IsInfinity(commission) ? commission : 0;
    }

    /// <summary>
    /// Reads what the commission of the symbol's pending orders is calculated from.
    /// Follows the rules of StandardCommission(), without its asset conversions.
    /// </summary>
    private void ReadCommission(SymbolBook book)
    {
        book.CommissionRead = true;
        book.CommissionPerLot = 0;
        book.CommissionPerUnitAtPriceOne = 0;

        var symbol = book.Info;

        if (symbol == null)
            return;

        var rate = symbol.Commission;

        if (rate == 0 || double.IsNaN(rate))
            return;

        var pipValue = symbol.PipValue;
        var quoteValue = book.PipSize > 0 && pipValue > 0 && !double.IsInfinity(pipValue) ? pipValue / book.PipSize : 0;
        var type = symbol.CommissionType;

        if (type == SymbolCommissionType.UsdPerMillionUsdVolume)
        {
            // USD per million USD traded: millionths of the traded value.
            book.CommissionPerUnitAtPriceOne = rate / 1_000_000.0 * quoteValue;
        }
        else if (type == SymbolCommissionType.PercentageOfTradingVolume)
        {
            // cTrader gives the rate scaled by 10^5 (17500 is 0.175%); a rate below 1 is taken as percent.
            book.CommissionPerUnitAtPriceOne = (rate >= 1 ? rate / 100_000.0 : rate) / 100.0 * quoteValue;
        }
        else if (type == SymbolCommissionType.QuoteCurrencyPerOneLot)
        {
            book.CommissionPerLot = rate * quoteValue;
        }
        else if (type == SymbolCommissionType.UsdPerOneLot)
        {
            try
            {
                var accountAsset = Account.Asset;

                book.CommissionPerLot = accountAsset.Name == "USD" ? rate : Assets.GetAsset("USD").Convert(accountAsset, rate);
            }
            catch (Exception)
            {
                // cTrader cannot always convert between two currencies; the commission is left out then.
                book.CommissionPerLot = 0;
            }
        }
    }

    private SymbolBook NewSymbolBook(Symbol symbol)
    {
        var book = new SymbolBook();
        book.Info = symbol;
        book.Digits = symbol != null ? symbol.Digits : 0;
        book.PipSize = symbol != null ? symbol.PipSize : 0;
        book.Orders = new List<PortfolioWalk.Order>();
        return book;
    }

    /// <summary>
    /// An order for the walk, with its levels put on the price grid of its symbol.
    /// An unset level is zero.
    /// </summary>
    private PortfolioWalk.Order NewWalkOrder(long ticket, int entry, TradeType tradeType, double price, double volume, double stopLoss, double takeProfit, int digits)
    {
        var walkOrder = new PortfolioWalk.Order();
        walkOrder.Ticket = ticket;
        walkOrder.Entry = entry;
        walkOrder.Type = tradeType == TradeType.Buy ? PortfolioWalk.Buy : PortfolioWalk.Sell;
        walkOrder.Price = entry == PortfolioWalk.Pending ? RoundToPriceGrid(price, digits) : price;
        walkOrder.Volume = volume;
        walkOrder.Sl = stopLoss > 0 ? RoundToPriceGrid(stopLoss, digits) : 0;
        walkOrder.Tp = takeProfit > 0 ? RoundToPriceGrid(takeProfit, digits) : 0;
        return walkOrder;
    }

    private static double RoundToPriceGrid(double price, int digits)
    {
        return Math.Round(price, digits, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// The planned trade as it is going to be sent (PositionSizer.SendOrdersOfTrade()): one order per take-profit.
    /// Uses the entry of the panel and the real (spread-adjusted) distances.
    /// </summary>
    private List<PortfolioWalk.Order> PlannedWalkOrders()
    {
        return PlannedWalkOrders(OrderType == OrderType.Instant, EntryPrice, RealStopLossPips, TakeProfitPartVolumes(), false);
    }

    /// <summary>The same for a trade about to be sent (GetTradeLimitRisk()), with its own entry, stop-loss distance, and part volumes.</summary>
    private List<PortfolioWalk.Order> PlannedWalkOrders(bool isInstant, double entry, double realStopLossPips, double[] partVolumes, bool isConverted)
    {
        var plannedOrders = new List<PortfolioWalk.Order>();
        var isBuy = TradeType == TradeType.Buy;

        if (!(entry > 0) || partVolumes == null)
            return plannedOrders;

        var pipSize = Symbol.PipSize;
        var digits = Symbol.Digits;
        var stopLossDistance = realStopLossPips * pipSize;
        var stopLoss = stopLossDistance > 0 ? (isBuy ? entry - stopLossDistance : entry + stopLossDistance) : 0;

        for (var i = 0; i < partVolumes.Length && i < TakeProfits.List.Count; i++)
        {
            // No order for a part below the broker's minimum volume.
            if (!(partVolumes[i] > 0))
                continue;

            var takeProfitIsInvalid = isConverted ? IsTakeProfitInvalid(i, entry) : IsTakeProfitInvalid(i);
            var takeProfitPips = isConverted ? RealTakeProfitPips(i, entry) : RealTakeProfitPips(i);
            var takeProfitDistance = TakeProfits.List[i].Pips == 0 || takeProfitIsInvalid ? 0 : takeProfitPips * pipSize;
            var takeProfit = takeProfitDistance > 0 ? (isBuy ? entry + takeProfitDistance : entry - takeProfitDistance) : 0;

            plannedOrders.Add(NewWalkOrder(PortfolioWalk.PlannedTicket + plannedOrders.Count, isInstant ? PortfolioWalk.Instant : PortfolioWalk.Pending,
                TradeType, entry, partVolumes[i], stopLoss, takeProfit, digits));
        }

        return plannedOrders;
    }

    /// <summary>
    /// The symbol and account data for the walk.
    /// Null when the symbol has no usable prices.
    /// </summary>
    private PortfolioWalk.Context WalkContext(string symbolName, Symbol symbol)
    {
        var bid = symbol != null ? symbol.Bid : double.NaN;
        var ask = symbol != null ? symbol.Ask : double.NaN;
        var tickSize = symbol != null ? symbol.TickSize : double.NaN;
        var pipSize = symbol != null ? symbol.PipSize : double.NaN;
        var pipValue = symbol != null ? symbol.PipValue : double.NaN;

        if (!(bid > 0) || !(ask > 0) || !(tickSize > 0) || !(pipSize > 0) || !(pipValue > 0) || double.IsInfinity(pipValue))
        {
            _portfolioSymbolsWithoutPrices ??= new HashSet<string>();

            if (_portfolioSymbolsWithoutPrices.Add(symbolName))
                _resources.Print(string.Format(Tr.CT_LOG_RISK_NO_PRICES, symbolName, bid, ask, tickSize, pipSize, pipValue));

            return null;
        }

        _portfolioSymbolsWithoutPrices?.Remove(symbolName);

        var digits = symbol.Digits;
        var context = new PortfolioWalk.Context();
        context.Point = tickSize;
        context.Digits = digits;
        context.Spread = Math.Max(0, RoundToPriceGrid(ask - bid, digits));
        // Account currency per 1.0 of price per unit of volume: pip value divided by pip size.
        context.UnitCost = pipValue / pipSize;
        context.CurrentRate = RoundToPriceGrid(bid, digits);
        // When the account currency is the symbol's base currency, a profit is converted at the price at which it is made.
        // See UseFutureRate (TradeSizeMethods.cs).
        context.FutureRate = IsAtFutureRate(symbol);
        context.Hedging = Account.AccountType != AccountType.Netted;
        return context;
    }

    /// <summary>
    /// The risk or reward of one symbol's orders, in the account currency (MT5: PR_ProcessSymbol()).
    /// Falls back on the sum of every order's own case when the orders are too many for the walk.
    /// Such an order set is remembered and is not walked again until it changes.
    /// </summary>
    private double WalkSymbol(string symbolName, PortfolioWalk.Context context, List<PortfolioWalk.Order> walkOrders, int mode)
    {
        if (walkOrders.Count == 0)
            return 0;

        string key = null;
        string group = null;

        if (_portfolioOverflowKeys != null && _portfolioOverflowKeys.Count > 0)
        {
            key = WalkKey(symbolName, walkOrders, mode);
            group = WalkGroup(symbolName, walkOrders, mode);

            var isKnown = _portfolioOverflowKeys.Contains(key);

            if (!isKnown && _portfolioOverflowGroups != null && _portfolioOverflowGroups.TryGetValue(group, out var overflowAt))
                isKnown = Environment.TickCount64 - overflowAt < PortfolioOverflowRetryMilliseconds;

            if (isKnown)
            {
                _portfolioSums++;
                return PortfolioWalk.Simple(context, walkOrders, mode);
            }
        }

        var result = PortfolioWalk.Run(context, walkOrders, mode);

        _portfolioWalks++;
        _portfolioNodes += context.Iterations;

        if (context.Iterations > _portfolioLargestWalk)
            _portfolioLargestWalk = context.Iterations;

        if (!context.Overflow)
            return result;

        key ??= WalkKey(symbolName, walkOrders, mode);
        group ??= WalkGroup(symbolName, walkOrders, mode);
        _portfolioOverflowKeys ??= new List<string>();
        _portfolioOverflowGroups ??= new Dictionary<string, long>();

        if (_portfolioOverflowKeys.Count >= PortfolioOverflowMemory)
            _portfolioOverflowKeys.RemoveAt(0);

        _portfolioOverflowKeys.Add(key);

        // One log line per symbol, mode, and number of orders.
        if (!_portfolioOverflowGroups.ContainsKey(group))
        {
            var what = mode == PortfolioWalk.Risk
                ? Tr.CT_LOG_WORD_RISK
                : mode == PortfolioWalk.Reward ? Tr.CT_LOG_WORD_REWARD : Tr.CT_LOG_WORD_MARGIN;

            _resources.Print(string.Format(Tr.CT_LOG_PORTFOLIO_TOO_MANY, what, symbolName, PortfolioWalk.MaxIterations, PortfolioWalk.MaxDepth));
        }

        // Keeps the dictionary from growing without end.
        if (_portfolioOverflowGroups.Count >= 64)
            _portfolioOverflowGroups.Clear();

        _portfolioOverflowGroups[group] = Environment.TickCount64;

        _portfolioSums++;
        return PortfolioWalk.Simple(context, walkOrders, mode);
    }

    /// <summary>The key of a symbol's orders when only their number counts: symbol, mode, count, and whether the planned trade is among them.</summary>
    private static string WalkGroup(string symbolName, List<PortfolioWalk.Order> walkOrders, int mode)
    {
        var withPlanned = walkOrders[walkOrders.Count - 1].Ticket >= PortfolioWalk.PlannedTicket;

        return symbolName + "|" + mode + "|" + walkOrders.Count + (withPlanned ? "|P" : "");
    }

    /// <summary>
    /// The key of an order set that is too large for the walk.
    /// As in MT5, the planned trade is in it without its volumes and, for an Instant order, without its entry.
    /// </summary>
    private static string WalkKey(string symbolName, List<PortfolioWalk.Order> walkOrders, int mode)
    {
        var key = new StringBuilder(symbolName);

        key.Append('|').Append(mode).Append('|');

        foreach (var walkOrder in walkOrders)
        {
            if (walkOrder.Ticket >= PortfolioWalk.PlannedTicket)
            {
                key.Append('P').Append(walkOrder.Type);

                if (walkOrder.Entry == PortfolioWalk.Pending)
                    key.Append(':').Append(walkOrder.Price);
            }
            else
            {
                key.Append(walkOrder.Entry).Append(':').Append(walkOrder.Type).Append(':').Append(walkOrder.Price).Append(':').Append(walkOrder.Volume);
            }

            key.Append(':').Append(walkOrder.Sl).Append(':').Append(walkOrder.Tp).Append(';');
        }

        return key.ToString();
    }

    public double GetUpdatedRiskLots()
    {
        double lots = 0;

        //All or Positions will count these, but if it's pending only, it will not count them
        if (IncludeOrdersMode != IncludeOrdersMode.PendingOnly)
        {
            foreach (var position in Positions)
            {
                if (IncludeSymbolsMode == IncludeSymbolsMode.CurrentOnly && position.Symbol != Symbol)
                    continue;
            
                if (IncludeSymbolsMode == IncludeSymbolsMode.OthersOnly && position.Symbol == Symbol)
                    continue;
                
                if (IncludeDirectionsMode == IncludeDirectionsMode.LongOnly && position.TradeType != TradeType.Buy)
                    continue;
                
                if (IncludeDirectionsMode == IncludeDirectionsMode.ShortOnly && position.TradeType != TradeType.Sell)
                    continue;

                if (IgnoreOrdersWithoutStopLoss && !position.StopLoss.HasValue)
                    continue;

                if (IgnoreOrdersWithoutTakeProfit && !position.TakeProfit.HasValue)
                    continue;

                lots += position.Quantity;
            }   
        }
        
        //Same as above, but for pending orders
        if (IncludeOrdersMode != IncludeOrdersMode.PositionsOnly)
        {
            foreach (var order in PendingOrders)
            {
                if (IncludeSymbolsMode == IncludeSymbolsMode.CurrentOnly && order.Symbol != Symbol)
                    continue;
                
                if (IncludeSymbolsMode == IncludeSymbolsMode.OthersOnly && order.Symbol == Symbol)
                    continue;
                
                if (IncludeDirectionsMode == IncludeDirectionsMode.LongOnly && order.TradeType != TradeType.Buy)
                    continue;
                
                if (IncludeDirectionsMode == IncludeDirectionsMode.ShortOnly && order.TradeType != TradeType.Sell)
                    continue;

                // A pending order's level is a distance in pips or a price, as in CalculatePortfolio().
                if (IgnoreOrdersWithoutStopLoss && !order.StopLossPips.HasValue && !order.StopLoss.HasValue)
                    continue;

                if (IgnoreOrdersWithoutTakeProfit && !order.TakeProfitPips.HasValue && !order.TakeProfit.HasValue)
                    continue;

                lots += order.Quantity;
            }
        }

        return lots;
    }

    /// <summary>The risk of the current portfolio in the account currency, for the Balance - CPR mode.</summary>
    public double GetUpdatedRiskCurrency()
    {
        return CalculatePortfolio(false).Risk;
    }

    /// <summary>
    /// The portfolio risk for the risk limits of the Trading tab (PositionSizer.PassesRiskLimits()).
    /// Same as MT5 since 3.17.
    /// </summary>
    /// <param name="chartSymbolOnly">The per-symbol limit: only positions and pending orders of the chart symbol.</param>
    /// <returns>Two amounts in the account currency: the risk of the current portfolio and the risk with the trade.</returns>
    public double[] GetTradeLimitRisk(bool chartSymbolOnly, bool isInstant, double entryPrice, double realStopLossPips, double[] partVolumes, bool isConverted)
    {
        var tradeOrders = PlannedWalkOrders(isInstant, entryPrice, realStopLossPips, partVolumes, isConverted);
        double tradeVolume = 0;

        foreach (var tradeOrder in tradeOrders)
            tradeVolume += tradeOrder.Volume;

        // The round-trip commission of the trade's total volume.
        var tradeCommission = tradeVolume > 0 ? 2 * StandardCommission() * Symbol.VolumeInUnitsToQuantity(tradeVolume) : 0;
        var figures = CalculatePortfolio(true, null, chartSymbolOnly, tradeOrders, tradeCommission);

        return new[] { figures.Risk, figures.PotentialRisk };
    }

    /// <summary>The reward of the current portfolio in the account currency.</summary>
    public double GetUpdatedRewardCurrency()
    {
        return CalculatePortfolio(false).Reward;
    }

    // public override string ToString()
    // {
    //     var sb = new StringBuilder();
    //     
    //     sb.AppendLine($"Count Pending Orders: {CountPendingOrders}");
    //     sb.AppendLine($"Ignore Orders Without Stop Loss: {IgnoreOrdersWithoutStopLoss}");
    //     sb.AppendLine($"Ignore Orders Without Take Profit: {IgnoreOrdersWithoutTakeProfit}");
    //     sb.AppendLine($"Ignore Orders In Other Symbols: {IgnoreOrdersInOtherSymbols}");
    //     
    //     sb.AppendLine("Current Portfolio:");
    //     sb.AppendLine(CurrentPortfolio.ToString());
    //     sb.AppendLine();
    //     sb.AppendLine("Potential Portfolio:");
    //     sb.AppendLine(PotentialPortfolio.ToString());
    //     
    //     return sb.ToString();
    //
    // }

    #endregion
}