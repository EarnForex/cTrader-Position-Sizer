using System;
using System.Collections.Generic;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public partial class Model
{
    #region ForMarginView

    public double PositionMargin { get; set; }
    public double FutureUsedMargin { get; set; }
    public double FutureFreeMargin { get; set; }
    public double MaxPositionSizeByMargin { get; set; }
    
    public double CustomLeverage { get; set; }

    /// <summary>
    /// The leverage that the planned position really gets, for the "(Symbol = 1:N)" label of the Margin tab.
    /// Zero while it is not known.
    /// </summary>
    public double SymbolLeverage { get; set; }

    public MarginUtilizationBase MarginUtilizationBase { get; set; }
    public double MubStartingBalance { get; set; }
    public double MarginUtilizedCurrent { get; set; }
    public double MarginUtilizedPosition { get; set; }
    public double MarginUtilizedFuture { get; set; }
    public double MarginUtilizedCurrentSymbol { get; set; }
    public double MarginUtilizationBaseValue { get; set; }

    #endregion

    // The margin of the portfolio (CalculatePortfolioMargin()).
    // Fields and methods, not properties, because the properties of the model are saved with the settings.

    // The last result of UpdatePortfolioMargin(), in the account currency: without and with the planned trade.
    private double _portfolioMargin;
    private double _potentialPortfolioMargin;
    // How long that calculation took (ms) and when it ended (Environment.TickCount64), see UpdatePortfolioMarginPaced().
    private double _portfolioMarginLastMs;
    private long _portfolioMarginLastAt;
    // The planned trade's own margin, with the custom leverage, and the volume it is for.
    private double _plannedOwnMargin;
    private double _plannedOwnMarginVolume;
    // cTrader's margin estimate for a unit of volume, by symbol and direction, see UnitMarginOf().
    private Dictionary<string, UnitMargin> _unitMargins;
    // The symbols already logged as having no margin estimate.
    private HashSet<string> _symbolsWithoutMarginEstimate;
    // Whether the account's margin total rule has been logged.
    private bool _marginTotalRuleLogged;

    // How long a unit margin estimate is kept before cTrader is asked again, in milliseconds.
    private const int UnitMarginKeptMilliseconds = 5000;

    /// <summary>The margin of one unit of volume in a new position of one direction, and the price it was estimated at.</summary>
    private sealed class UnitMargin
    {
        public double PerUnit;
        public double RefPrice;
        public long ReadAt;
    }
    
    /// <summary>
    /// Updates the margin figures of the planned position and the maximum position size.
    /// The asset converter is not used: cTrader cannot always convert between the account currency and the symbol's base currency.
    /// </summary>
    public void UpdateMarginValues(IAssetConverter assetConverter, RoundingMode roundingMode)
    {
        var multiplier = MarginMultiplier();
        // cTrader's estimate for the planned size, asked for once because the call can be slow.
        var estimatedMargin = Symbol.GetEstimatedMargin(TradeType, TradeSize.Volume);

        // What the planned trade adds to the used margin, see AddedMargin().
        PositionMargin = AddedMargin(estimatedMargin * multiplier);
        // The planned trade's own margin, for the portfolio margin.
        _plannedOwnMargin = estimatedMargin * multiplier;
        _plannedOwnMarginVolume = TradeSize.Volume;
        FutureUsedMargin = Account.Margin + PositionMargin;
        FutureFreeMargin = Account.FreeMargin - PositionMargin;

        UpdateSymbolLeverage(estimatedMargin);

        // The largest size, rounded down to the volume step, whose margin fits into the free margin, as in MT5.
        // The fallback is free margin times leverage.
        var maxVolume = EstimateMaxVolumeByMargin() ?? EstimateMaxVolumeByLeverage();

        // With nothing to calculate from, the last figure stays.
        if (maxVolume != null)
            MaxPositionSizeByMargin = Symbol.VolumeInUnitsToQuantity(maxVolume.Value);
        
        TradeSize.IsLotsValueInvalid = TradeSize.Lots > MaxPositionSizeByMargin;

        UpdateMarginUtilization();
    }

    /// <summary>A custom leverage rescales the margin, which cTrader estimates for the account's own leverage.</summary>
    private double MarginMultiplier()
    {
        return CustomLeverage == 0 ? 1 : Account.PreciseLeverage / CustomLeverage;
    }

    /// <summary>The margin of the symbol's open positions on the side of the planned trade and on the opposite side.</summary>
    private void GetSideMargins(out double sameSide, out double oppositeSide)
    {
        sameSide = 0;
        oppositeSide = 0;

        foreach (var position in Positions)
        {
            if (position.SymbolName != Symbol.Name)
                continue;

            if (position.TradeType == TradeType)
                sameSide += position.Margin;
            else
                oppositeSide += position.Margin;
        }
    }

    /// <summary>
    /// The margin of a symbol from the margins of its two sides, by the account's rule (Account.TotalMarginCalculationType).
    /// Sum: both sides are added up.
    /// Max: only the larger side counts.
    /// Net: only the difference between the sides counts.
    /// </summary>
    private double TotalSideMargins(double oneSide, double otherSide)
    {
        switch (Account.TotalMarginCalculationType)
        {
            case TotalMarginCalculationType.Max:
                return Math.Max(oneSide, otherSide);
            case TotalMarginCalculationType.Net:
                return Math.Abs(oneSide - otherSide);
            default:
                return oneSide + otherSide;
        }
    }

    /// <summary>
    /// What a planned trade adds to the used margin, given its own margin.
    /// Negative when the trade takes margin off (Net).
    /// </summary>
    private double AddedMargin(double ownMargin)
    {
        GetSideMargins(out var sameSide, out var oppositeSide);

        return TotalSideMargins(sameSide + ownMargin, oppositeSide) - TotalSideMargins(sameSide, oppositeSide);
    }

    /// <summary>The margin that a planned trade may have before it starts to add to the used margin (Max and Net rules).</summary>
    private double HedgedMarginAllowance()
    {
        GetSideMargins(out var sameSide, out var oppositeSide);
        var excess = Math.Max(0, oppositeSide - sameSide);

        switch (Account.TotalMarginCalculationType)
        {
            case TotalMarginCalculationType.Max:
                return excess;
            case TotalMarginCalculationType.Net:
                return 2 * excess;
            default:
                return 0;
        }
    }

    /// <summary>
    /// The leverage really in use: the value of the planned position divided by cTrader's margin estimate.
    /// Same as CalculateSymbolLeverage() in MT5.
    /// </summary>
    /// <param name="plannedMargin">cTrader's margin estimate for the planned size.</param>
    private void UpdateSymbolLeverage(double plannedMargin)
    {
        // The planned size, or the minimum volume while there is no size yet.
        var volume = TradeSize.Volume > 0 ? TradeSize.Volume : Symbol.VolumeInUnitsMin;
        var margin = TradeSize.Volume > 0 ? plannedMargin : Symbol.GetEstimatedMargin(TradeType, volume);
        // The value of the position at the market price.
        var leverage = volume * UnitValueInAccountCurrency() / margin;

        // Kept as it was when there is nothing to calculate from.
        if (margin > 0 && leverage > 0 && !double.IsInfinity(leverage))
            SymbolLeverage = leverage;
    }

    /// <summary>The value of one unit of volume in the account currency at the market price, without an asset conversion.</summary>
    private double UnitValueInAccountCurrency()
    {
        var price = TradeType == TradeType.Buy ? Symbol.Ask : Symbol.Bid;

        return price * Symbol.PipValue / Symbol.PipSize;
    }

    /// <summary>
    /// The largest volume by the free margin and the leverage (the custom one when set).
    /// A fallback for <see cref="EstimateMaxVolumeByMargin"/>.
    /// Null when there is no price or pip value.
    /// </summary>
    private double? EstimateMaxVolumeByLeverage()
    {
        var unitValue = UnitValueInAccountCurrency();

        if (!(unitValue > 0) || double.IsInfinity(unitValue))
            return null;

        var leverage = CustomLeverage == 0 ? Account.PreciseLeverage : CustomLeverage;

        return AdjustMaxVolume(FloorToVolumeStep((Account.FreeMargin + HedgedMarginAllowance()) * leverage / unitValue));
    }

    /// <summary>
    /// The largest volume in units whose own margin fits into the free margin plus the <see cref="HedgedMarginAllowance"/>.
    /// Rounded down to the volume step and adjusted to the broker's limits (see <see cref="AdjustMaxVolume"/>).
    /// Null when cTrader gives no usable margin estimate.
    /// </summary>
    private double? EstimateMaxVolumeByMargin()
    {
        var freeMargin = Account.FreeMargin;

        if (!(freeMargin > 0))
            return AdjustMaxVolume(0);

        // The room for the trade's own margin.
        var marginRoom = freeMargin + HedgedMarginAllowance();
        var multiplier = MarginMultiplier();
        var minVolume = Symbol.VolumeInUnitsMin;
        var step = Symbol.VolumeInUnitsStep;
        // One lot gives a precise margin figure; the minimum volume is used when it is bigger.
        var referenceVolume = Math.Max(minVolume, Symbol.LotSize);

        if (!(referenceVolume > 0))
            return null;

        var referenceMargin = Symbol.GetEstimatedMargin(TradeType, referenceVolume) * multiplier;

        if (!(referenceMargin > 0) || double.IsInfinity(referenceMargin))
            return null;

        // The margin is not always proportional to the volume (leverage tiers, rounding).
        // The answer is narrowed down between the largest volume known to fit and the smallest known not to.
        double fits = 0, fitsMargin = 0;
        double above = double.PositiveInfinity, aboveMargin = double.PositiveInfinity;
        var previousWidth = double.PositiveInfinity;
        var volume = FloorToVolumeStep(marginRoom / referenceMargin * referenceVolume);

        for (var i = 0; i < 12; i++)
        {
            if (volume < minVolume)
                volume = minVolume;

            if (volume >= above)
                volume = FloorToVolumeStep(above - step);

            // Nothing new to try.
            if (volume <= fits || volume < minVolume)
                break;

            var margin = Symbol.GetEstimatedMargin(TradeType, volume) * multiplier;

            // No estimate for this volume.
            if (!(margin > 0) || double.IsInfinity(margin))
                return null;

            if (margin <= marginRoom)
            {
                fits = volume;
                fitsMargin = margin;
            }
            else
            {
                above = volume;
                aboveMargin = margin;
            }

            if (double.IsInfinity(above))
            {
                // Everything tried so far fits: try more, in proportion.
                volume = FloorToVolumeStep(fits * marginRoom / fitsMargin);
                continue;
            }

            // Between the two: linear interpolation, or the middle when the last try did not help much.
            var width = above - fits;

            volume = width > previousWidth / 2
                ? FloorToVolumeStep(fits + width / 2)
                : FloorToVolumeStep(fits + (marginRoom - fitsMargin) * width / (aboveMargin - fitsMargin));
            previousWidth = width;
        }

        return AdjustMaxVolume(fits);
    }

    /// <summary>
    /// Keeps the maximum position size within the broker's minimum and maximum, as AdjustPositionSizeByMinMaxStep() in MT5.
    /// "Calculate Unadjusted Position Size" switches the adjustment off.
    /// </summary>
    private double AdjustMaxVolume(double volume)
    {
        if (InputCalculateUnadjustedPositionSize)
            return volume;

        if (volume < Symbol.VolumeInUnitsMin)
            return Symbol.VolumeInUnitsMin;

        if (volume > Symbol.VolumeInUnitsMax && !InputSurpassBrokerMaxPositionSizeWithMultipleTrades)
            return Symbol.VolumeInUnitsMax;

        return volume;
    }

    /// <summary>
    /// "Cap Position Size Based On Available Margin" for sizes calculated from risk.
    /// Only the calculated size is capped, as in MT5.
    /// </summary>
    private void CapLotsByMargin()
    {
        if (!InputCapPositionSizeBasedOnAvailableMargin)
            return;

        var maxVolume = EstimateMaxVolumeByMargin();

        // Without a margin estimate, there is nothing to cap with.
        if (maxVolume == null)
            return;

        MaxPositionSizeByMargin = Symbol.VolumeInUnitsToQuantity(maxVolume.Value);

        if (TradeSize.Lots > MaxPositionSizeByMargin)
            TradeSize.Lots = MaxPositionSizeByMargin;
    }

    /// <summary>
    /// Rounds a volume in units down to the symbol's volume step.
    /// Unlike Symbol.NormalizeVolumeInUnits(), it does not raise a small volume to the broker's minimum.
    /// </summary>
    private double FloorToVolumeStep(double volume)
    {
        if (!(volume > 0) || double.IsInfinity(volume))
            return 0;

        return BotTools.RoundToVolumeStep(volume, Symbol.VolumeInUnitsStep, RoundingMode.Down);
    }

    /// <summary>
    /// Updates the margin utilization base and the three percentages of the Margin tab.
    /// Same as MT5 since 3.17 (CalculateMarginUtilization(), CalculatePortfolioMargin()).
    /// </summary>
    public void UpdateMarginUtilization()
    {
        var muBase = MarginUtilizationBase switch
        {
            MarginUtilizationBase.StartingBalance => MubStartingBalance,
            MarginUtilizationBase.FreeMargin => Account.FreeMargin,
            _ => Account.Balance
        };

        MarginUtilizationBaseValue = muBase;
        // No longer used; kept so that the saved state keeps its shape.
        MarginUtilizedCurrentSymbol = 0;

        if (muBase == 0)
        {
            MarginUtilizedCurrent = 0;
            MarginUtilizedPosition = 0;
            MarginUtilizedFuture = 0;
            return;
        }

        MarginUtilizedCurrent = _portfolioMargin / muBase * 100;
        MarginUtilizedPosition = PlannedPositionMargin() / muBase * 100;
        MarginUtilizedFuture = _potentialPortfolioMargin / muBase * 100;
    }

    /// <summary>
    /// Calculates the portfolio margin for the Margin tab, see CalculatePortfolioMargin().
    /// Called by the presenter when the figures are shown.
    /// </summary>
    public void UpdatePortfolioMargin()
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var margins = CalculatePortfolioMargin(false, null);

        _portfolioMargin = margins[0];
        _potentialPortfolioMargin = margins[1];
        _portfolioMarginLastMs = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        _portfolioMarginLastAt = Environment.TickCount64;

        UpdateMarginUtilization();
    }

    /// <summary>The same for the timer: after a slow calculation, the next one waits.</summary>
    public void UpdatePortfolioMarginPaced()
    {
        if (_portfolioMarginLastMs > PortfolioSlowMilliseconds)
        {
            var rest = Math.Min(_portfolioMarginLastMs * PortfolioRestFactor, PortfolioLongestRestMilliseconds);

            if (Environment.TickCount64 - _portfolioMarginLastAt < rest)
                return;
        }

        UpdatePortfolioMargin();
    }

    /// <summary>The margin of the current portfolio in the account currency, as last calculated.</summary>
    public double GetPortfolioMargin()
    {
        return _portfolioMargin;
    }

    /// <summary>The margin of the portfolio with the planned trade in the account currency, as last calculated.</summary>
    public double GetPotentialPortfolioMargin()
    {
        return _potentialPortfolioMargin;
    }

    /// <summary>
    /// The portfolio margin for the margin limits of the Trading tab (PositionSizer.PassesMarginLimits()).
    /// Same as MT5 since 3.17.
    /// </summary>
    /// <param name="chartSymbolOnly">The per-symbol limit: only positions and pending orders of the chart symbol.</param>
    /// <returns>Two amounts in the account currency: the margin of the current portfolio and the margin with the trade.</returns>
    public double[] GetTradeLimitMargin(bool chartSymbolOnly, bool isInstant, double entryPrice, double realStopLossPips, double[] partVolumes, bool isConverted)
    {
        return CalculatePortfolioMargin(chartSymbolOnly, PlannedWalkOrders(isInstant, entryPrice, realStopLossPips, partVolumes, isConverted));
    }

    /// <summary>
    /// The margin of the portfolio, as in MT5 since 3.17 (PortfolioMargin.mqh, PM_CalculatePortfolio()).
    /// The filtered positions and pending orders of each symbol are walked along the price paths (PortfolioWalk).
    /// The highest margin of a symbol on any path is its margin; the symbols are added up.
    /// Filters: "Include Orders", "Include Symbols", and "Include".
    /// The margin rules are those of cTrader: a pending order reserves nothing until filled, and a position has its Position.Margin.
    /// </summary>
    private double[] CalculatePortfolioMargin(bool chartSymbolOnly, List<PortfolioWalk.Order> tradeOrders)
    {
        // Logged once: the account type and its margin total rule.
        if (!_marginTotalRuleLogged)
        {
            _marginTotalRuleLogged = true;
            _resources.Print(string.Format(Tr.CT_LOG_MARGIN_ACCOUNT_RULE, Account.AccountType, Account.TotalMarginCalculationType));
        }

        var books = new Dictionary<string, SymbolBook>();
        var chartSymbolName = Symbol.Name;
        // Numbered as they are fed, as in CalculatePortfolio().
        long ticket = 0;

        // Positions first: on a netting account, pending orders merge into the position.
        if (IncludeOrdersMode != IncludeOrdersMode.PendingOnly)
        {
            foreach (var position in Positions)
            {
                if (chartSymbolOnly && position.SymbolName != chartSymbolName)
                    continue;

                // The "Ignore Orders Without..." checkboxes do not apply to the margin.
                if (!IsInPortfolio(position.TradeType, position.SymbolName, true, true))
                    continue;

                if (!books.TryGetValue(position.SymbolName, out var positionBook))
                {
                    positionBook = NewSymbolBook(position.Symbol);
                    books.Add(position.SymbolName, positionBook);
                }

                ticket++;

                var walkPosition = NewWalkOrder(ticket, PortfolioWalk.Instant, position.TradeType, position.EntryPrice, position.VolumeInUnits,
                    position.StopLoss.HasValue ? position.StopLoss.Value : 0,
                    position.TakeProfit.HasValue ? position.TakeProfit.Value : 0,
                    positionBook.Digits);

                walkPosition.Margin = UsableMargin(position.Margin);
                positionBook.Orders.Add(walkPosition);
            }
        }

        if (IncludeOrdersMode != IncludeOrdersMode.PositionsOnly)
        {
            foreach (var order in PendingOrders)
            {
                if (chartSymbolOnly && order.SymbolName != chartSymbolName)
                    continue;

                if (!IsInPortfolio(order.TradeType, order.SymbolName, true, true))
                    continue;

                if (!books.TryGetValue(order.SymbolName, out var orderBook))
                {
                    orderBook = NewSymbolBook(order.Symbol);
                    books.Add(order.SymbolName, orderBook);
                }

                // The levels as in CalculatePortfolio(), see PendingOrderLevel().
                var orderIsBuy = order.TradeType == TradeType.Buy;
                var orderIsAbsolute = order.ProtectionType == ProtectionType.Absolute;
                var orderStopLoss = PendingOrderLevel(orderIsAbsolute, !orderIsBuy, order.TargetPrice, order.StopLoss, order.StopLossPips, orderBook.PipSize);
                var orderTakeProfit = PendingOrderLevel(orderIsAbsolute, orderIsBuy, order.TargetPrice, order.TakeProfit, order.TakeProfitPips, orderBook.PipSize);

                ticket++;

                var walkOrder = NewWalkOrder(ticket, PortfolioWalk.Pending, order.TradeType, order.TargetPrice, order.VolumeInUnits,
                    orderStopLoss, orderTakeProfit, orderBook.Digits);

                walkOrder.Margin = PendingOrderMargin(orderBook.Info, order.SymbolName, order.TradeType, order.VolumeInUnits, order.TargetPrice);
                orderBook.Orders.Add(walkOrder);
            }
        }

        // Symbols count as independent, so their highest margins add up.
        // The chart symbol is kept apart because the planned trade is added to it.
        var totalRule = MarginTotalRule();
        double othersMargin = 0;
        double chartMargin = 0;
        SymbolBook chartBook = null;

        foreach (var pair in books)
        {
            var context = WalkContext(pair.Key, pair.Value.Info);
            double symbolMargin;

            if (context != null)
            {
                context.MarginTotal = totalRule;
                symbolMargin = WalkSymbol(pair.Key, context, pair.Value.Orders, PortfolioWalk.Margin);
            }
            else
            {
                // No usable prices, so no walk: the current margin of the symbol's positions.
                symbolMargin = PositionsMarginWithoutWalk(pair.Value.Orders);
            }

            if (pair.Key == chartSymbolName)
            {
                chartMargin = symbolMargin;
                chartBook = pair.Value;
            }
            else
            {
                othersMargin += symbolMargin;
            }
        }

        var margins = new double[2];

        margins[0] = othersMargin + chartMargin;
        margins[1] = margins[0];

        var plannedOrders = tradeOrders ?? PlannedWalkOrders();

        if (plannedOrders.Count > 0)
        {
            var plannedContext = WalkContext(chartSymbolName, Symbol);

            if (plannedContext != null)
            {
                plannedContext.MarginTotal = totalRule;
                SetPlannedMargins(plannedOrders);

                // The orders of the planned trade come last and have the highest numbers.
                var chartOrders = new List<PortfolioWalk.Order>();

                if (chartBook != null)
                    chartOrders.AddRange(chartBook.Orders);

                chartOrders.AddRange(plannedOrders);
                margins[1] = othersMargin + WalkSymbol(chartSymbolName, plannedContext, chartOrders, PortfolioWalk.Margin);
            }
        }

        return margins;
    }

    /// <summary>The account's margin total rule for the walk, see TotalSideMargins().</summary>
    private int MarginTotalRule()
    {
        switch (Account.TotalMarginCalculationType)
        {
            case TotalMarginCalculationType.Max:
                return PortfolioWalk.MarginMax;
            case TotalMarginCalculationType.Net:
                return PortfolioWalk.MarginNet;
            default:
                return PortfolioWalk.MarginSum;
        }
    }

    /// <summary>
    /// The margin of a symbol's positions when it has no usable prices for the walk.
    /// Its pending orders are left out.
    /// </summary>
    private double PositionsMarginWithoutWalk(List<PortfolioWalk.Order> walkOrders)
    {
        double buyMargin = 0;
        double sellMargin = 0;

        foreach (var walkOrder in walkOrders)
        {
            if (walkOrder.Entry != PortfolioWalk.Instant)
                continue;

            if (walkOrder.Type == PortfolioWalk.Buy)
                buyMargin += walkOrder.Margin;
            else
                sellMargin += walkOrder.Margin;
        }

        return TotalSideMargins(buyMargin, sellMargin);
    }

    /// <summary>A margin as cTrader gives it, or zero when it is not a usable amount.</summary>
    private static double UsableMargin(double margin)
    {
        return margin > 0 && !double.IsInfinity(margin) ? margin : 0;
    }

    /// <summary>
    /// The factor for the margin of a position opened at a price other than the one the margin was estimated at.
    /// The margin follows the price, except when the account currency is the base currency of the symbol (IsAtFutureRate()).
    /// </summary>
    private double MarginPriceFactor(Symbol symbol, double price, double estimatedAt)
    {
        if (symbol == null || !(price > 0) || !(estimatedAt > 0) || IsAtFutureRate(symbol))
            return 1;

        return price / estimatedAt;
    }

    /// <summary>
    /// cTrader's margin estimate for one unit of volume in a new position of one direction, at the current price.
    /// Kept for UnitMarginKeptMilliseconds.
    /// Zero when cTrader has no estimate.
    /// </summary>
    private UnitMargin UnitMarginOf(Symbol symbol, string symbolName, TradeType tradeType)
    {
        _unitMargins ??= new Dictionary<string, UnitMargin>();

        var key = symbolName + (tradeType == TradeType.Buy ? "|B" : "|S");
        var now = Environment.TickCount64;

        if (_unitMargins.TryGetValue(key, out var known) && now - known.ReadAt < UnitMarginKeptMilliseconds)
            return known;

        var unitMargin = new UnitMargin();

        unitMargin.ReadAt = now;

        try
        {
            if (symbol != null)
            {
                var referenceVolume = Math.Max(symbol.VolumeInUnitsMin, symbol.LotSize);

                unitMargin.RefPrice = tradeType == TradeType.Buy ? symbol.Ask : symbol.Bid;

                if (referenceVolume > 0)
                    unitMargin.PerUnit = UsableMargin(symbol.GetEstimatedMargin(tradeType, referenceVolume) / referenceVolume);
            }
        }
        catch (Exception)
        {
            // cTrader cannot always work out an amount for a symbol.
            unitMargin.PerUnit = 0;
        }

        if (!(unitMargin.PerUnit > 0))
        {
            _symbolsWithoutMarginEstimate ??= new HashSet<string>();

            if (_symbolsWithoutMarginEstimate.Add(symbolName))
                _resources.Print(string.Format(Tr.CT_LOG_MARGIN_NO_ESTIMATE, symbolName));
        }
        else
        {
            _symbolsWithoutMarginEstimate?.Remove(symbolName);
        }

        _unitMargins[key] = unitMargin;
        return unitMargin;
    }

    /// <summary>The margin that a pending order gets when it is filled, in the account currency.</summary>
    private double PendingOrderMargin(Symbol symbol, string symbolName, TradeType tradeType, double volume, double price)
    {
        var unitMargin = UnitMarginOf(symbol, symbolName, tradeType);

        return UsableMargin(unitMargin.PerUnit * volume * MarginPriceFactor(symbol, price, unitMargin.RefPrice));
    }

    /// <summary>Gives each order of the planned trade its part, by volume, of the trade's own margin.</summary>
    private void SetPlannedMargins(List<PortfolioWalk.Order> plannedOrders)
    {
        var perUnit = _plannedOwnMarginVolume > 0 ? UsableMargin(_plannedOwnMargin / _plannedOwnMarginVolume) : 0;

        foreach (var plannedOrder in plannedOrders)
        {
            var margin = perUnit * plannedOrder.Volume;

            if (plannedOrder.Entry == PortfolioWalk.Pending)
                margin *= MarginPriceFactor(Symbol, plannedOrder.Price, plannedOrder.Type == PortfolioWalk.Buy ? Symbol.Ask : Symbol.Bid);

            plannedOrder.Margin = UsableMargin(margin);
        }
    }

    /// <summary>
    /// The margin of the planned position alone, for the "Planned Position" row of the Margin tab and the max margin fuse.
    /// Same as PlannedPositionMargin() in MT5: a pending order counts as if filled now, unless "Include Orders" is "Open".
    /// </summary>
    public double PlannedPositionMargin()
    {
        if (OrderType != OrderType.Instant && IncludeOrdersMode == IncludeOrdersMode.PositionsOnly)
            return 0;

        return PositionMargin;
    }
}
