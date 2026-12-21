using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using cAlgo.API;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public partial class PositionSizer 
{
    private void TrySendTrade()
    {
        TrySendTradeWith(null);
    }

    // Trade check messages are built from translated pieces, as in MT5 (DoTrade).

    /// <summary>"Not taking a trade - " plus the reason.</summary>
    private static string NotTakingATrade(string reason)
    {
        return Tr.MESSAGE_NOT_TAKING_A_TRADE + " - " + reason;
    }

    /// <summary>The message for when even the smallest trade does not fit.</summary>
    private static string CannotTakeSmallerTrade(string reason)
    {
        return NotTakingATrade(reason) + " " + Tr.MESSAGE_CANNOT_TAKE_SMALLER_TRADE;
    }

    /// <summary>The message that offers a smaller trade.</summary>
    private string TakingSmallerTrade(string reason, double newVolume)
    {
        return Tr.MESSAGE_TAKING_SMALLER_TRADE + " - " + reason + " " + Tr.MESSAGE_NEW_POSITION_SIZE + " = "
               + FormatLots(Symbol.VolumeInUnitsToQuantity(newVolume)) + ".";
    }

    /// <summary>
    /// Checks and sends the trade of the panel.
    /// With an order given, sends the pending order that an Instant order was converted to.
    /// </summary>
    private void TrySendTradeWith(ConvertedOrder converted)
    {
        // All checks come first, then the confirmation, then the orders.
        if (!Model.TakeProfits.DistributionAddsUp)
        {
            var msg = Tr.MESSAGE_INCORRECT_VOLUME_SUM;
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Fuses and limits apply only while their group is shown on the Trading tab.
        // This checkbox is always shown.
        if (Model.DisableTradingWhenLinesAreHidden && Model.HideLines)
        {
            var msg = NotTakingATrade(Tr.MESSAGE_NTAT_LINES);
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // A spread equal to the limit is accepted.
        if (InputShowTradingFusesOnTradingTab && Model.MaxSpreadPips != 0)
        {
            // Two decimal places, or more when a tick is smaller.
            var spreadDigits = Math.Max(2, Symbol.PipDistanceDigits());
            var spreadPips = Math.Round(Symbol.Spread / Symbol.PipSize, spreadDigits);
            var spreadText = spreadPips.ToString("F" + spreadDigits);

            if (spreadPips > Model.MaxSpreadPips)
            {
                var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_SPREAD} ({spreadText}) > {Tr.MESSAGE_MAXIMUM_SPREAD} ({Model.MaxSpreadPips}).");
                Print(msg);
                MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Print(string.Format(Tr.CT_LOG_SPREAD_ACCEPTABLE, spreadText));
        }

        // The order type, entry, and stop-loss of the panel or of the converted order.
        var orderType = converted == null ? Model.OrderType : OrderType.Pending;
        var entryPrice = converted == null ? Model.EntryPrice : converted.EntryPrice;
        var realStopLossPips = converted == null ? Model.RealStopLossPips : converted.RealStopLossPips;

        // The stop-loss and take-profit distances are the effective (spread-adjusted) ones.
        var sl = Model.DoNotApplyStopLoss
            ? null
            : (double?)realStopLossPips;

        var slPips = converted == null ? Model.StopLoss.Pips : converted.StopLossPips;

        // An Instant order that fails a distance fuse can be converted to a pending order, once.
        var canConvertToPending = InputConvertToPendingIfEntrySlDistanceFails
                                  && converted == null
                                  && Model.OrderType == OrderType.Instant;

        // The distance fuses apply even with "Do not apply stop loss".
        if (InputShowTradingFusesOnTradingTab && Model.MaxEntryStopLossDistancePips != 0 && slPips > Model.MaxEntryStopLossDistancePips)
        {
            if (canConvertToPending)
            {
                ConvertToPendingAndTrade(Model.MaxEntryStopLossDistancePips, true);
                return;
            }

            var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_ENTRY_SL_DISTANCE} ({slPips}) > {Tr.LABEL_MAX_ENTRY_SL_DISTANCE} ({Model.MaxEntryStopLossDistancePips}).");
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (InputShowTradingFusesOnTradingTab && Model.MinEntryStopLossDistancePips != 0 && slPips < Model.MinEntryStopLossDistancePips)
        {
            if (canConvertToPending)
            {
                ConvertToPendingAndTrade(Model.MinEntryStopLossDistancePips, false);
                return;
            }

            var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_ENTRY_SL_DISTANCE} ({slPips}) < {Tr.LABEL_MIN_ENTRY_SL_DISTANCE} ({Model.MinEntryStopLossDistancePips}).");
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Refresh the margin figures for the checks below.
        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);

        var plannedTotalVolume = converted == null ? Model.TradeSize.Volume : converted.Volume;

        if (plannedTotalVolume <= 0)
        {
            var msg = Tr.MESSAGE_WRONG_POSITION_SIZE_VALUE;
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Fuses for the planned trade, then the Trading tab limits.
        // Each one refuses the trade or offers a smaller size.
        if (!PassesRiskFuse(sl, ref plannedTotalVolume))
            return;

        if (!PassesMarginFuse(ref plannedTotalVolume))
            return;

        if (!PassesRiskLimits(orderType, entryPrice, realStopLossPips, converted != null, ref plannedTotalVolume))
            return;

        if (!PassesMarginLimits(orderType, entryPrice, realStopLossPips, converted != null, ref plannedTotalVolume))
            return;

        if (!SubtractExistingVolume(ref plannedTotalVolume))
            return;

        if (!PassesVolumeLimits(ref plannedTotalVolume))
            return;

        // Round to the volume step (matters only with "Calculate Unadjusted Position Size").
        plannedTotalVolume = RoundToVolumeStep(plannedTotalVolume, InputRoundingPositionSizeAndPotentialReward);

        if (plannedTotalVolume < Symbol.VolumeInUnitsMin)
        {
            var msg = $"{Tr.LABEL_POSITION_SIZE} {FormatLots(Symbol.VolumeInUnitsToQuantity(plannedTotalVolume))} < {Tr.MESSAGE_BROKER_MINIMUM}";
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var partVolumes = SplitVolumeByTakeProfitShares(plannedTotalVolume);

        // One order cannot exceed the broker's maximum.
        if (!InputSurpassBrokerMaxPositionSizeWithMultipleTrades)
        {
            for (var index = 0; index < partVolumes.Length; index++)
            {
                if (partVolumes[index] <= Symbol.VolumeInUnitsMax)
                    continue;

                Print(string.Format(Tr.CT_LOG_TP_VOLUME_ABOVE_MAXIMUM, index + 1, partVolumes[index].ToString("F2"), Symbol.VolumeInUnitsMax));
                partVolumes[index] = Symbol.VolumeInUnitsMax;
            }
        }

        // The order volumes of every take-profit.
        var orderVolumes = partVolumes.Select(x => SplitByBrokerMaximum(x)).ToArray();
        var plannedOrders = orderVolumes.Sum(x => x.Length);

        if (plannedOrders == 0)
        {
            var msg = $"{Tr.LABEL_POSITION_SIZE} ({Tr.MESSAGE_MULTIPLE}) < {Tr.MESSAGE_BROKER_MINIMUM}";
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!PassesTradeCountLimits(plannedOrders))
            return;

        if (Model.AskForConfirmation)
        {
            var question = new StringBuilder();
            //--
            // A converted order: the confirmation starts with the conversion notice.
            if (converted != null)
                question.AppendLine(converted.Notice);

            question.AppendLine(Tr.MESSAGE_EXECUTE_TRADE);
            var confirmedVolume = orderVolumes.Sum(x => x.Sum());

            // For a converted order, the confirmation shows the pending order.
            question.AppendLine(converted == null
                ? Model.Trade(Symbol, Symbol.VolumeInUnitsToQuantity(confirmedVolume), plannedOrders)
                : Model.Trade(
                    Symbol,
                    Symbol.VolumeInUnitsToQuantity(confirmedVolume),
                    plannedOrders,
                    orderType,
                    entryPrice,
                    PlannedTradeRisk(confirmedVolume, realStopLossPips)));

            var result = MessageBox.Show(
                question.ToString(),
                Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
                return;
        }

        // One time-based suffix for all orders of the trade.
        var comment = Model.AutoSuffix ? Model.Comment + GetCommentSuffix() : Model.Comment;
        // Counted from now, after the confirmation.
        var expiry = GetExpiry(orderType);

        // Orders are tracked until their results are known, see TrackOrder().
        _isSendingTrade = true;

        try
        {
            SendOrdersOfTrade(orderVolumes, orderType, entryPrice, converted != null, sl, comment, expiry);
        }
        finally
        {
            _isSendingTrade = false;
        }

        ProcessSentOrders();

        // A converted order: show the conversion notice after the orders are sent.
        if (converted != null)
            MessageBox.Show(converted.Notice, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>Sends the orders of a trade: for every take-profit, the orders its volume was split into.</summary>
    private void SendOrdersOfTrade(double[][] orderVolumes, OrderType orderType, double entryPrice, bool isConverted, double? sl, string comment, DateTime? expiry)
    {
        for (var index = 0; index < orderVolumes.Length; index++)
        {
            if (Model.TakeProfits.List[index].Distribution == 0)
            {
                Print(string.Format(Tr.CT_LOG_TP_DISTRIBUTION_ZERO, index + 1));
                continue;
            }

            if (orderVolumes[index].Length == 0)
            {
                Print(string.Format(Tr.CT_LOG_TP_BELOW_MINIMUM, index + 1, Symbol.VolumeInUnitsMin));
                continue;
            }

            // An unset or invalid take-profit: this part is opened without a take-profit.
            var takeProfitIsInvalid = Model.IsTakeProfitInvalid(index, entryPrice);

            if (takeProfitIsInvalid && !Model.DoNotApplyTakeProfit)
                Print(string.Format(Tr.CT_LOG_TP_WRONG_SIDE, index + 1));

            var tp = Model.DoNotApplyTakeProfit || takeProfitIsInvalid || Model.TakeProfits.List[index].Pips == 0
                ? null
                : (double?)(isConverted ? Model.RealTakeProfitPips(index, entryPrice) : Model.RealTakeProfitPips(index));

            foreach (var vol in orderVolumes[index])
            {
                Print(string.Format(Tr.CT_LOG_VOLUME_TO_TRADE, vol.ToString("F2"), FormatLots(Symbol.VolumeInUnitsToQuantity(vol))));
                SendTrades(orderType, entryPrice, vol, sl, tp, isConverted, comment, expiry);
            }
        }
    }

    /// <summary>The pending order that an Instant order becomes when it fails a distance fuse.</summary>
    private sealed class ConvertedOrder
    {
        public double EntryPrice;
        /// <summary>From the new entry to the stop-loss level, in pips.</summary>
        public double StopLossPips;
        /// <summary>The same with the stop-loss spread adjustment.</summary>
        public double RealStopLossPips;
        /// <summary>The position size for that distance, in units.</summary>
        public double Volume;
        /// <summary>The conversion notice for the log and the messages.</summary>
        public string Notice;
    }

    /// <summary>
    /// Converts an Instant order that failed the Max or Min Entry/SL distance fuse to a pending order, as in MT5.
    /// The entry moves to the fuse distance from the stop-loss; the SL and TP levels stay.
    /// The position size is recalculated to keep the risk.
    /// </summary>
    private void ConvertToPendingAndTrade(double distancePips, bool isMaxFuse)
    {
        var isBuy = Model.TradeType == TradeType.Buy;
        var stopLossPrice = Model.StopLoss.Price;
        var fuseText = isMaxFuse ? Tr.MESSAGE_NTAT_MAXIMUM_ENTRY_SL_DISTANCE_EXCEEDED : Tr.MESSAGE_NTAT_MINIMUM_ENTRY_SL_DISTANCE_NOT_REACHED;

        var newEntry = isBuy
            ? stopLossPrice + distancePips * Symbol.PipSize
            : stopLossPrice - distancePips * Symbol.PipSize;

        if (Symbol.TickSize > 0)
        {
            newEntry = Math.Round(newEntry / Symbol.TickSize) * Symbol.TickSize;

            // If rounding to the tick size pushed the entry across the fuse limit, move it one tick back.
            var distanceInTicks = distancePips * Symbol.PipSize / Symbol.TickSize;
            var entryInTicks = Math.Round(Math.Abs(newEntry - stopLossPrice) / Symbol.TickSize);
            var oneTickAwayFromStopLoss = isBuy ? Symbol.TickSize : -Symbol.TickSize;

            if (isMaxFuse && entryInTicks > distanceInTicks + 1e-6)
                newEntry -= oneTickAwayFromStopLoss;
            else if (!isMaxFuse && entryInTicks < distanceInTicks - 1e-6)
                newEntry += oneTickAwayFromStopLoss;
        }

        newEntry = Math.Round(newEntry, Symbol.Digits);

        var entryText = newEntry.ToString("F" + Symbol.Digits);

        if (newEntry <= 0)
        {
            var msg = $"{Tr.MESSAGE_NOT_TAKING_A_TRADE} ({fuseText}) - {Tr.MESSAGE_NTAT_CONVERTED_PENDING_ORDER_ENTRY_INVALID} ({entryText}).";
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var pipDigits = Symbol.PipDistanceDigits();
        var newStopLossPips = Math.Round(Math.Abs(newEntry - stopLossPrice) / Symbol.PipSize, pipDigits);
        // With the stop-loss spread adjustment, as in Model.RealStopLossPips.
        var newRealStopLossPips = Model.StopLossSpreadAdjusted
            ? Math.Round(newStopLossPips + Symbol.Spread / Symbol.PipSize, pipDigits)
            : newStopLossPips;

        // The size for the new distance: money risk divided by the risk of one lot with its commission.
        // Rounded down to the volume step.
        var lotVolume = Symbol.LotSize == 0 ? InputFallbackLotSize : Symbol.LotSize;
        var riskPerLot = newRealStopLossPips * Symbol.PipValue * lotVolume * Model.StopLossRateFactor() + 2 * Model.StandardCommission();
        var targetRisk = Model.TradeSize.RiskInCurrency;
        var newVolume = riskPerLot > 0 && targetRisk > 0
            ? RoundToVolumeStep(lotVolume * targetRisk / riskPerLot, RoundingMode.Down)
            : 0;

        if (double.IsNaN(newVolume) || double.IsInfinity(newVolume))
            newVolume = 0;

        var sizeText = FormatLots(Symbol.VolumeInUnitsToQuantity(newVolume));

        if (newVolume < Symbol.VolumeInUnitsMin)
        {
            var msg = $"{Tr.MESSAGE_NOT_TAKING_A_TRADE} ({fuseText}): {Tr.MESSAGE_NTAT_NEW_POSITION_VOLUME} ({sizeText}) < {Tr.MESSAGE_BROKER_MINIMUM}";
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var notice = $"{fuseText} - {Tr.MESSAGE_NTAT_REPLACING_MARKET_PENDING} ({Tr.LABEL_ENTRY} = {entryText}). {Tr.MESSAGE_NTAT_POSITION_SIZE_RECALCULATED}: {FormatLots(Model.TradeSize.Lots)} -> {sizeText}.";
        Print(notice);

        // TrySendTradeWith() shows the notice.
        TrySendTradeWith(new ConvertedOrder
        {
            EntryPrice = newEntry,
            StopLossPips = newStopLossPips,
            RealStopLossPips = newRealStopLossPips,
            Volume = newVolume,
            Notice = notice
        });
    }

    /// <summary>Max risk % fuse for the planned trade. Returns false to refuse the trade.</summary>
    private bool PassesRiskFuse(double? sl, ref double plannedTotalVolume)
    {
        if (!InputShowTradingFusesOnTradingTab || Model.MaxRiskPercentage <= 0)
            return true;

        // At the stop-loss rate where the future rate applies.
        var potentialRisk = sl.HasValue
            ? Symbol.AmountRisked(plannedTotalVolume, sl.Value) * Model.StopLossRateFactor()
            : Symbol.AmountRisked(plannedTotalVolume, Symbol.Bid / Symbol.PipSize);
        // The round-trip commission is part of the risk.
        potentialRisk += PlannedTradeCommission(plannedTotalVolume);
        var potentialRiskPct = potentialRisk / Model.AccountSize.Value * 100;

        if (potentialRiskPct <= Model.MaxRiskPercentage)
            return true;

        //Without an SL the risk is unbounded, so it cannot be sized down by risk - keep blocking.
        if (!InputAllowSmallerTradesWhenTradingLimitsAreExceeded || !sl.HasValue)
        {
            var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_CURRENT_RISK} ({potentialRiskPct:F2}%) > {Tr.MESSAGE_NTAT_MAX_RISK} ({Model.MaxRiskPercentage:F2}%).");
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var maxRiskAmount = Model.MaxRiskPercentage / 100 * Model.AccountSize.Value;
        var newVolume = ScaleVolumeToRisk(plannedTotalVolume, potentialRisk, maxRiskAmount);

        if (newVolume < Symbol.VolumeInUnitsMin)
        {
            var minVolMsg = CannotTakeSmallerTrade($"{Tr.MESSAGE_NTAT_CURRENT_RISK} ({potentialRiskPct:F2}%) > {Tr.MESSAGE_NTAT_MAX_RISK} ({Model.MaxRiskPercentage:F2}%).");
            MessageBox.Show(minVolMsg, Tr.MESSAGE_ERROR, MessageBoxButton.OK);
            return false;
        }

        var result = MessageBox.Show(
            TakingSmallerTrade($"{Tr.MESSAGE_NTAT_CURRENT_RISK} ({potentialRiskPct:F2}%) > {Tr.MESSAGE_NTAT_MAX_RISK} ({Model.MaxRiskPercentage:F2}%).", newVolume),
            Tr.CT_CAPTION_CONFIRMATION,
            MessageBoxButton.OKCancel);

        if (result != MessageBoxResult.OK)
            return false;

        plannedTotalVolume = newVolume;
        return true;
    }

    /// <summary>Max margin % fuse for the planned trade. Returns false to refuse the trade.</summary>
    private bool PassesMarginFuse(ref double plannedTotalVolume)
    {
        // Applies only while the additional margin settings and the fuses are shown.
        // Pending and stop-limit orders count as if executed now.
        if (!InputShowTradingFusesOnTradingTab || !InputShowAdditionalMarginSettings || Model.MaxMarginPercentage <= 0)
            return true;

        // Scaled to the volume, which the risk fuse may have reduced.
        var plannedMarginPct = PlannedMarginUtilization(plannedTotalVolume);

        if (plannedMarginPct <= Model.MaxMarginPercentage)
            return true;

        if (!InputAllowSmallerTradesWhenTradingLimitsAreExceeded)
        {
            var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_MU} ({plannedMarginPct:F2}%) > {Tr.MESSAGE_NTAT_MAX_MU} ({Model.MaxMarginPercentage:F2}%).");
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var newVolume = RoundToVolumeStep(plannedTotalVolume * Model.MaxMarginPercentage / plannedMarginPct, RoundingMode.Down);

        if (newVolume < Symbol.VolumeInUnitsMin)
        {
            var minVolMsg = CannotTakeSmallerTrade($"{Tr.MESSAGE_NTAT_MU} ({plannedMarginPct:F2}%) > {Tr.MESSAGE_NTAT_MAX_MU} ({Model.MaxMarginPercentage:F2}%).");
            MessageBox.Show(minVolMsg, Tr.MESSAGE_ERROR, MessageBoxButton.OK);
            return false;
        }

        var result = MessageBox.Show(
            TakingSmallerTrade($"{Tr.MESSAGE_NTAT_MU} ({plannedMarginPct:F2}%) > {Tr.MESSAGE_NTAT_MAX_MU} ({Model.MaxMarginPercentage:F2}%).", newVolume),
            Tr.CT_CAPTION_CONFIRMATION,
            MessageBoxButton.OKCancel);

        if (result != MessageBoxResult.OK)
            return false;

        plannedTotalVolume = newVolume;
        return true;
    }

    /// <summary>
    /// Max risk %, total and per symbol (Trading tab), for the whole trade.
    /// Uses the portfolio risk of the Risk tab with its filters, see Model.GetTradeLimitRisk().
    /// A trade that reduces the portfolio risk is let through.
    /// Returns false to refuse the trade.
    /// </summary>
    private bool PassesRiskLimits(OrderType orderType, double entryPrice, double realStopLossPips, bool isConverted, ref double plannedTotalVolume)
    {
        if (!InputShowMaxParametersOnTradingTab)
            return true;

        var isInstant = orderType == OrderType.Instant;

        if (Model.MaxRiskPctTotal != 0 && !PassesRiskLimit(false, Model.MaxRiskPctTotal, isInstant, entryPrice, realStopLossPips, isConverted, ref plannedTotalVolume))
            return false;

        // With the size the total limit may have left.
        if (Model.MaxRiskPctPerSymbol != 0 && !PassesRiskLimit(true, Model.MaxRiskPctPerSymbol, isInstant, entryPrice, realStopLossPips, isConverted, ref plannedTotalVolume))
            return false;

        return true;
    }

    /// <summary>One limit of PassesRiskLimits(): the whole portfolio or the chart symbol.</summary>
    private bool PassesRiskLimit(bool perSymbol, double limitPct, bool isInstant, double entryPrice, double realStopLossPips, bool isConverted, ref double plannedTotalVolume)
    {
        var accountSize = Model.AccountSize.Value;
        var risk = Model.GetTradeLimitRisk(perSymbol, isInstant, entryPrice, realStopLossPips, PlannedPartVolumes(plannedTotalVolume), isConverted);
        var currentRisk = risk[0];
        var potentialRisk = risk[1];

        // An unlimited risk (e.g., a sell without a stop-loss) is never within a limit.
        if (double.IsNaN(potentialRisk) || double.IsInfinity(potentialRisk))
        {
            var msg = perSymbol
                ? NotTakingATrade(Tr.MESSAGE_INFINITE_PER_SYMBOL_POTENTIAL_RISK + ".")
                : NotTakingATrade(Tr.MESSAGE_INFINITE_TOTAL_POTENTIAL_RISK + ".");
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var potentialRiskPct = accountSize > 0 ? potentialRisk / accountSize * 100 : double.PositiveInfinity;

        // A risk equal to the limit is accepted.
        if (potentialRiskPct <= limitPct)
            return true;

        // The reason for the messages below.
        var reason = perSymbol
            ? $"{Tr.MESSAGE_PER_SYMBOL_POTENTIAL_RISK} ({potentialRiskPct:F2}%) > {Tr.MESSAGE_MAXIMUM_PER_SYMBOL_RISK} ({limitPct}%)."
            : $"{Tr.MESSAGE_TOTAL_POTENTIAL_RISK} ({potentialRiskPct:F2}%) > {Tr.MESSAGE_MAXIMUM_TOTAL_RISK} ({limitPct}%).";

        if (!InputAllowSmallerTradesWhenTradingLimitsAreExceeded)
        {
            var msg = NotTakingATrade(reason);
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        // The largest size that keeps the risk within the limit.
        // None when the portfolio is already above it.
        var limitMoney = limitPct / 100 * accountSize;
        double newVolume = 0;

        if (accountSize > 0 && !double.IsNaN(currentRisk) && !double.IsInfinity(currentRisk) && currentRisk <= limitMoney)
            newVolume = LargestVolumeWithinRiskLimit(perSymbol, limitMoney, isInstant, entryPrice, realStopLossPips, isConverted, plannedTotalVolume);

        if (newVolume < Symbol.VolumeInUnitsMin)
        {
            var minVolMsg = CannotTakeSmallerTrade(reason);
            Print(minVolMsg);
            MessageBox.Show(minVolMsg, Tr.MESSAGE_ERROR, MessageBoxButton.OK);
            return false;
        }

        var question = TakingSmallerTrade(reason, newVolume);

        if (MessageBox.Show(question, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OKCancel) != MessageBoxResult.OK)
            return false;

        plannedTotalVolume = newVolume;
        return true;
    }

    /// <summary>
    /// The largest volume (in volume steps, below the planned one) that keeps the portfolio risk within a limit.
    /// Found by bisection, as in MT5 (PR_FindMaxVolume()).
    /// Zero when no volume fits.
    /// </summary>
    private double LargestVolumeWithinRiskLimit(bool perSymbol, double limitMoney, bool isInstant, double entryPrice, double realStopLossPips, bool isConverted, double plannedTotalVolume)
    {
        var step = Symbol.VolumeInUnitsStep;

        if (!(step > 0))
            return 0;

        // In volume steps: the largest known to fit and the smallest known not to.
        long fits = 0;
        var doesNotFit = (long)Math.Round(plannedTotalVolume / step);

        while (doesNotFit - fits > 1)
        {
            var middle = (fits + doesNotFit) / 2;
            var volume = RoundToVolumeStep(middle * step, RoundingMode.Down);
            var potentialRisk = Model.GetTradeLimitRisk(perSymbol, isInstant, entryPrice, realStopLossPips, PlannedPartVolumes(volume), isConverted)[1];

            if (!double.IsNaN(potentialRisk) && !double.IsInfinity(potentialRisk) && potentialRisk <= limitMoney)
                fits = middle;
            else
                doesNotFit = middle;
        }

        return RoundToVolumeStep(fits * step, RoundingMode.Down);
    }

    /// <summary>The take-profit part volumes that TrySendTradeWith() makes of a total volume.</summary>
    private double[] PlannedPartVolumes(double totalVolume)
    {
        var partVolumes = SplitVolumeByTakeProfitShares(RoundToVolumeStep(totalVolume, InputRoundingPositionSizeAndPotentialReward));

        if (!InputSurpassBrokerMaxPositionSizeWithMultipleTrades)
        {
            for (var index = 0; index < partVolumes.Length; index++)
                partVolumes[index] = Math.Min(partVolumes[index], Symbol.VolumeInUnitsMax);
        }

        return partVolumes;
    }

    /// <summary>
    /// Max margin utilization, total and per symbol (Trading tab), for the whole trade.
    /// Uses the portfolio margin of the Margin tab with its filters, see Model.GetTradeLimitMargin().
    /// Returns false to refuse the trade.
    /// </summary>
    private bool PassesMarginLimits(OrderType orderType, double entryPrice, double realStopLossPips, bool isConverted, ref double plannedTotalVolume)
    {
        // The limits belong to the additional margin settings.
        // Pending and stop-limit orders count too.
        if (!InputShowMaxParametersOnTradingTab || !InputShowAdditionalMarginSettings)
            return true;

        var isInstant = orderType == OrderType.Instant;

        if (Model.MaxMarginPctTotal > 0 && !PassesMarginLimit(false, Model.MaxMarginPctTotal, isInstant, entryPrice, realStopLossPips, isConverted, ref plannedTotalVolume))
            return false;

        // With the size the total limit may have left.
        if (Model.MaxMarginPctPerSymbol > 0 && !PassesMarginLimit(true, Model.MaxMarginPctPerSymbol, isInstant, entryPrice, realStopLossPips, isConverted, ref plannedTotalVolume))
            return false;

        return true;
    }

    /// <summary>One limit of PassesMarginLimits(): the whole portfolio or the chart symbol.</summary>
    private bool PassesMarginLimit(bool perSymbol, double limitPct, bool isInstant, double entryPrice, double realStopLossPips, bool isConverted, ref double plannedTotalVolume)
    {
        // The margin utilization base of the Margin tab.
        var muBase = Model.MarginUtilizationBaseValue;
        var margins = Model.GetTradeLimitMargin(perSymbol, isInstant, entryPrice, realStopLossPips, PlannedPartVolumes(plannedTotalVolume), isConverted);
        var currentMargin = margins[0];
        var potentialMargin = margins[1];
        // Without a base there is no utilization.
        var potentialMarginPct = muBase != 0 ? potentialMargin / muBase * 100 : 0;

        if (potentialMarginPct <= limitPct)
            return true;

        // The reason for the messages below.
        var reason = perSymbol
            ? $"{Tr.MESSAGE_PER_SYMBOL_MARGIN_UTILIZATION} ({potentialMarginPct:F2}%) > {Tr.MESSAGE_MAXIMUM_PER_SYMBOL_MARGIN_UTILIZATION} ({limitPct:F2}%)."
            : $"{Tr.MESSAGE_TOTAL_MARGIN_UTILIZATION} ({potentialMarginPct:F2}%) > {Tr.MESSAGE_MAXIMUM_TOTAL_MARGIN_UTILIZATION} ({limitPct:F2}%).";

        if (!InputAllowSmallerTradesWhenTradingLimitsAreExceeded)
        {
            var msg = NotTakingATrade(reason);
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        // The largest size that keeps the margin within the limit.
        // None when the portfolio is already above it.
        var limitMoney = limitPct / 100 * muBase;
        double newVolume = 0;

        if (muBase > 0 && currentMargin <= limitMoney)
            newVolume = LargestVolumeWithinMarginLimit(perSymbol, limitMoney, isInstant, entryPrice, realStopLossPips, isConverted, plannedTotalVolume);

        if (newVolume < Symbol.VolumeInUnitsMin)
        {
            var minVolMsg = CannotTakeSmallerTrade(reason);
            Print(minVolMsg);
            MessageBox.Show(minVolMsg, Tr.MESSAGE_ERROR, MessageBoxButton.OK);
            return false;
        }

        var question = TakingSmallerTrade(reason, newVolume);

        if (MessageBox.Show(question, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OKCancel) != MessageBoxResult.OK)
            return false;

        plannedTotalVolume = newVolume;
        return true;
    }

    /// <summary>
    /// The largest volume (in volume steps, below the planned one) that keeps the portfolio margin within a limit.
    /// Found by bisection, as in MT5 (PM_FindMaxVolume()).
    /// Zero when no volume fits.
    /// </summary>
    private double LargestVolumeWithinMarginLimit(bool perSymbol, double limitMoney, bool isInstant, double entryPrice, double realStopLossPips, bool isConverted, double plannedTotalVolume)
    {
        var step = Symbol.VolumeInUnitsStep;

        if (!(step > 0))
            return 0;

        // In volume steps: the largest known to fit and the smallest known not to.
        long fits = 0;
        var doesNotFit = (long)Math.Round(plannedTotalVolume / step);

        while (doesNotFit - fits > 1)
        {
            var middle = (fits + doesNotFit) / 2;
            var volume = RoundToVolumeStep(middle * step, RoundingMode.Down);
            var potentialMargin = Model.GetTradeLimitMargin(perSymbol, isInstant, entryPrice, realStopLossPips, PlannedPartVolumes(volume), isConverted)[1];

            if (potentialMargin <= limitMoney)
                fits = middle;
            else
                doesNotFit = middle;
        }

        return RoundToVolumeStep(fits * step, RoundingMode.Down);
    }

    /// <summary>
    /// "Subtract open positions volume" / "Subtract pending orders volume".
    /// Subtracts the symbol's existing same-direction volume from the position size.
    /// Returns false when nothing is left to trade.
    /// </summary>
    private bool SubtractExistingVolume(ref double plannedTotalVolume)
    {
        if (!Model.SubtractOpenPositionsVolume && !Model.SubtractPendingOrdersVolume)
            return true;

        double existingVolume = 0;

        if (Model.SubtractPendingOrdersVolume)
        {
            // All pending order types count, including stop-limit.
            existingVolume += PendingOrdersByLabel
                .Where(x => x.SymbolName == SymbolName && x.TradeType == Model.TradeType)
                .Sum(x => x.VolumeInUnits);
        }

        if (Model.SubtractOpenPositionsVolume)
        {
            existingVolume += PositionsByLabel
                .Where(x => x.SymbolName == SymbolName && x.TradeType == Model.TradeType)
                .Sum(x => x.VolumeInUnits);
        }

        var foundExisting = Model.TradeType == TradeType.Buy
            ? Tr.MESSAGE_FOUND_EXISTING_BUY_VOLUME
            : Tr.MESSAGE_FOUND_EXISTING_SELL_VOLUME;
        Print(string.Format(Tr.CT_LOG_VOLUME_AND_QUANTITY, foundExisting, existingVolume.ToString("F2"), FormatLots(Symbol.VolumeInUnitsToQuantity(existingVolume))));

        plannedTotalVolume -= existingVolume;
        Print(string.Format(Tr.CT_LOG_VOLUME_AND_QUANTITY, Tr.MESSAGE_ADJUSTED_POSITION_SIZE, plannedTotalVolume.ToString("F2"), FormatLots(Symbol.VolumeInUnitsToQuantity(plannedTotalVolume))));

        if (plannedTotalVolume <= 0)
        {
            var msg = Tr.MESSAGE_ADJUSTED_POSITION_SIZE_LESS_THAN_ZERO;
            Print(msg);
            MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (plannedTotalVolume < Symbol.VolumeInUnitsMin)
        {
            var minVolMsg = $"{Tr.MESSAGE_ADJUSTED_POSITION_SIZE} {FormatLots(Symbol.VolumeInUnitsToQuantity(plannedTotalVolume))} < {Tr.MESSAGE_BROKER_MINIMUM}";
            Print(minVolMsg);
            MessageBox.Show(minVolMsg, Tr.MESSAGE_ERROR, MessageBoxButton.OK);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Max volume, total and per symbol (Trading tab), for the whole trade.
    /// Pending orders count as well as open positions.
    /// Returns false to refuse the trade.
    /// </summary>
    private bool PassesVolumeLimits(ref double plannedTotalVolume)
    {
        if (!InputShowMaxParametersOnTradingTab)
            return true;

        // A tolerance for sums of decimal fractions (0.1 + 0.2 vs. 0.3).
        const double tolerance = 1e-9;

        if (Model.MaxLotsTotal != 0)
        {
            var existingLots = PositionsByLabel.Sum(x => x.Quantity) + PendingOrdersByLabel.Sum(x => x.Quantity);
            var totalLots = existingLots + Symbol.VolumeInUnitsToQuantity(plannedTotalVolume);

            if (existingLots >= Model.MaxLotsTotal - tolerance)
            {
                var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_TOTAL_VOLUME} ({FormatLots(existingLots)}) >= {Tr.MESSAGE_NTAT_MAXIMUM_TOTAL_VOLUME} ({FormatLots(Model.MaxLotsTotal)}).");
                Print(msg);
                MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (totalLots > Model.MaxLotsTotal + tolerance)
            {
                // The reason for the messages below.
                var reason = $"{Tr.MESSAGE_NTAT_TOTAL_VOLUME} ({FormatLots(existingLots)}) + {Tr.MESSAGE_NTAT_NEW_POSITION_VOLUME} ({FormatLots(Symbol.VolumeInUnitsToQuantity(plannedTotalVolume))}) > {Tr.MESSAGE_NTAT_MAXIMUM_TOTAL_VOLUME} ({FormatLots(Model.MaxLotsTotal)}).";

                if (!InputAllowSmallerTradesWhenTradingLimitsAreExceeded)
                {
                    var msg = NotTakingATrade(reason);
                    Print(msg);
                    MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }

                var newVolume = RoundToVolumeStep(Symbol.QuantityToVolumeInUnits(Model.MaxLotsTotal - existingLots), RoundingMode.Down);

                if (newVolume < Symbol.VolumeInUnitsMin)
                {
                    var minVolMsg = CannotTakeSmallerTrade(reason);
                    MessageBox.Show(messageBoxText: minVolMsg,
                        caption: Tr.MESSAGE_ERROR,
                        button: MessageBoxButton.OK);
                    return false;
                }

                var msgBoxResult = MessageBox.Show(messageBoxText: TakingSmallerTrade(reason, newVolume),
                    caption: Tr.CT_CAPTION_CONFIRMATION,
                    button: MessageBoxButton.OKCancel);

                if (msgBoxResult != MessageBoxResult.OK)
                    return false;

                plannedTotalVolume = newVolume;
            }
        }

        if (Model.MaxLotsPerSymbol != 0)
        {
            var existingLotsPerCurrentSymbol = PositionsByLabel.Where(x => x.SymbolName == SymbolName).Sum(x => x.Quantity) +
                                               PendingOrdersByLabel.Where(x => x.SymbolName == SymbolName).Sum(x => x.Quantity);
            var totalLotsPerCurrentSymbol = existingLotsPerCurrentSymbol + Symbol.VolumeInUnitsToQuantity(plannedTotalVolume);

            if (existingLotsPerCurrentSymbol >= Model.MaxLotsPerSymbol - tolerance)
            {
                var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_PER_SYMBOL_VOLUME} ({FormatLots(existingLotsPerCurrentSymbol)}) >= {Tr.MESSAGE_NTAT_MAXIMUM_PER_SYMBOL_VOLUME} ({FormatLots(Model.MaxLotsPerSymbol)}).");
                Print(msg);
                MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (totalLotsPerCurrentSymbol > Model.MaxLotsPerSymbol + tolerance)
            {
                // The reason for the messages below.
                var reason = $"{Tr.MESSAGE_NTAT_PER_SYMBOL_VOLUME} ({FormatLots(existingLotsPerCurrentSymbol)}) + {Tr.MESSAGE_NTAT_NEW_POSITION_VOLUME} ({FormatLots(Symbol.VolumeInUnitsToQuantity(plannedTotalVolume))}) > {Tr.MESSAGE_NTAT_MAXIMUM_PER_SYMBOL_VOLUME} ({FormatLots(Model.MaxLotsPerSymbol)}).";

                if (!InputAllowSmallerTradesWhenTradingLimitsAreExceeded)
                {
                    var msg = NotTakingATrade(reason);
                    Print(msg);
                    MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }

                var newVolume = RoundToVolumeStep(Symbol.QuantityToVolumeInUnits(Model.MaxLotsPerSymbol - existingLotsPerCurrentSymbol), RoundingMode.Down);

                if (newVolume < Symbol.VolumeInUnitsMin)
                {
                    var minVolMsg = CannotTakeSmallerTrade(reason);
                    MessageBox.Show(messageBoxText: minVolMsg,
                        caption: Tr.MESSAGE_ERROR,
                        button: MessageBoxButton.OK);
                    return false;
                }

                var msgBoxResult = MessageBox.Show(
                    messageBoxText: TakingSmallerTrade(reason, newVolume),
                    caption: Tr.CT_CAPTION_CONFIRMATION,
                    button: MessageBoxButton.OKCancel);

                if (msgBoxResult != MessageBoxResult.OK)
                    return false;

                plannedTotalVolume = newVolume;
            }
        }

        return true;
    }

    /// <summary>
    /// Max number of trades, total and per symbol (Trading tab).
    /// Counts open positions, pending orders, and the orders of this trade.
    /// Returns false to refuse the trade.
    /// </summary>
    private bool PassesTradeCountLimits(int plannedOrders)
    {
        if (!InputShowMaxParametersOnTradingTab)
            return true;

        if (Model.MaxNumberOfTradesTotal != 0)
        {
            var totalTrades = PositionsByLabel.Count() + PendingOrdersByLabel.Count();

            if (totalTrades + plannedOrders > Model.MaxNumberOfTradesTotal)
            {
                var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_TOTAL_NUMBER} ({totalTrades}) + {Tr.MESSAGE_NUMBER_OF_TRADES_IN_EXECUTION} ({plannedOrders}) > {Tr.MESSAGE_MAXIMUM_TOTAL_NUMBER_OF_TRADES_ALLOWED} ({Model.MaxNumberOfTradesTotal}).");
                Print(msg);
                MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        if (Model.MaxNumberOfTradesPerSymbol != 0)
        {
            var totalTradesPerCurrentSymbol = PositionsByLabel.Count(x => x.SymbolName == SymbolName) +
                                              PendingOrdersByLabel.Count(x => x.SymbolName == SymbolName);

            if (totalTradesPerCurrentSymbol + plannedOrders > Model.MaxNumberOfTradesPerSymbol)
            {
                var msg = NotTakingATrade($"{Tr.MESSAGE_NTAT_PER_SYMBOL_NUMBER} ({totalTradesPerCurrentSymbol}) + {Tr.MESSAGE_NUMBER_OF_TRADES_IN_EXECUTION} ({plannedOrders}) > {Tr.MESSAGE_MAXIMUM_PER_SYMBOL_NUMBER_OF_TRADES_ALLOWED} ({Model.MaxNumberOfTradesPerSymbol}).");
                Print(msg);
                MessageBox.Show(msg, Tr.CT_CAPTION_CONFIRMATION, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Splits one take-profit part into orders that do not exceed the broker's maximum.
    /// A remainder below the broker's minimum is left out.
    /// </summary>
    private double[] SplitByBrokerMaximum(double volume)
    {
        if (volume <= 0)
            return new double[0];

        var maxVolume = Symbol.VolumeInUnitsMax;

        if (!InputSurpassBrokerMaxPositionSizeWithMultipleTrades || maxVolume <= 0 || volume <= maxVolume)
            return new[] { volume };

        //step 1: Check how many times we can trade the max volume + the remainder
        var tradeHowManyTimes = (int)Math.Floor(volume / maxVolume + 1e-9);
        var remainder = Math.Round(volume - tradeHowManyTimes * maxVolume, 8);
        var tradeRemainder = remainder >= Symbol.VolumeInUnitsMin;
        var volumes = new double[tradeHowManyTimes + (tradeRemainder ? 1 : 0)];

        //step 2: Trade the max volume
        for (var i = 0; i < tradeHowManyTimes; i++)
            volumes[i] = maxVolume;

        // step 3: Trade the remainder if it is big enough to be an order
        if (tradeRemainder)
            volumes[tradeHowManyTimes] = remainder;
        else if (remainder > 0)
            Print(string.Format(Tr.CT_LOG_REST_BELOW_MINIMUM, remainder, Symbol.VolumeInUnitsMin));

        return volumes;
    }

    /// <summary>Splits the total volume among the take-profits by their shares, see BotTools.SplitVolumeByShares().</summary>
    private double[] SplitVolumeByTakeProfitShares(double totalVolume)
    {
        return BotTools.SplitVolumeByShares(
            totalVolume,
            Model.TakeProfits.List.Select(x => x.Distribution).ToArray(),
            Symbol.VolumeInUnitsStep,
            Symbol.VolumeInUnitsMin);
    }

    /// <summary>Formats lots with the decimal places of the volume step.</summary>
    private string FormatLots(double lots)
    {
        return lots.ToString("F" + Model.LotsDigits());
    }

    /// <summary>Rounds a volume in units to the symbol's volume step, see BotTools.RoundToVolumeStep().</summary>
    private double RoundToVolumeStep(double volume, RoundingMode roundingMode)
    {
        return BotTools.RoundToVolumeStep(volume, Symbol.VolumeInUnitsStep, roundingMode);
    }

    /// <summary>
    /// Scales a volume down so that its risk equals the target (risk is proportional to volume).
    /// Rounded down to the volume step; zero when nothing fits.
    /// </summary>
    private double ScaleVolumeToRisk(double volume, double currentRisk, double targetRisk)
    {
        if (!(targetRisk > 0) || !(currentRisk > 0) || double.IsInfinity(targetRisk) || double.IsInfinity(currentRisk))
            return 0;

        return RoundToVolumeStep(Math.Min(volume, volume * targetRisk / currentRisk), RoundingMode.Down);
    }

    /// <summary>Risk of the planned trade at the given volume, in the account currency, with the round-trip commission.</summary>
    private double PlannedTradeRisk(double volume, double realStopLossPips)
    {
        if (Model.StopLoss.Pips == 0)
        {
            return Model.TradeType == TradeType.Buy
                ? Symbol.AmountRisked(volume, Symbol.Ask / Symbol.PipSize) + PlannedTradeCommission(volume)
                : double.PositiveInfinity;
        }

        return Symbol.AmountRisked(volume, realStopLossPips) * Model.StopLossRateFactor() + PlannedTradeCommission(volume);
    }

    /// <summary>Round-trip commission of the planned trade at the given volume, in the account currency.</summary>
    private double PlannedTradeCommission(double volume)
    {
        return 2 * Model.StandardCommission() * Symbol.VolumeInUnitsToQuantity(volume);
    }

    /// <summary>Margin utilization of the planned trade alone at the given volume, in % of the utilization base.</summary>
    private double PlannedMarginUtilization(double volume)
    {
        return Model.TradeSize.Volume > 0
            ? Model.MarginUtilizedPosition * volume / Model.TradeSize.Volume
            : 0;
    }

    private DateTime? GetExpiry(OrderType orderType)
    {
        return orderType != OrderType.Instant && Model.ExpirationSeconds != 0
            ? Server.Time.AddSeconds(Model.ExpirationSeconds)
            : (DateTime?)null;
    }

    /// <summary>Local time in seconds since 1970, so that every trade gets its own suffix.</summary>
    private string GetCommentSuffix()
    {
        return ((long)(DateTime.Now - new DateTime(1970, 1, 1)).TotalSeconds).ToString();
    }

    /// <summary>The stop-loss or take-profit level at a distance in pips from the panel's entry; null without a distance.</summary>
    private double? LevelOfOrder(double entryPrice, double? pips, bool isTakeProfit)
    {
        return LevelAtDistance(Model.TradeType, entryPrice, pips, isTakeProfit);
    }

    /// <summary>The level at a distance in pips from an entry, on the side the target needs; null without a distance.</summary>
    private double? LevelAtDistance(TradeType tradeType, double entryPrice, double? pips, bool isTakeProfit)
    {
        if (!pips.HasValue || !(pips.Value > 0))
            return null;

        var isAbove = (tradeType == TradeType.Buy) == isTakeProfit;
        var level = isAbove
            ? entryPrice + pips.Value * Symbol.PipSize
            : entryPrice - pips.Value * Symbol.PipSize;

        return level > 0 ? Math.Round(level, Symbol.Digits) : (double?)null;
    }

    private void SendTrades(OrderType orderType, double entryPrice, double volume, double? sl, double? tp, bool isConverted, string comment, DateTime? expiry)
    {
        volume = Symbol.NormalizeVolumeInUnits(volume, InputRoundingPositionSizeAndPotentialReward);

        // A stop-loss or take-profit kept as a level (TargetMode.Price) is sent as that level, whatever the fill price.
        // One kept as a distance (TargetMode.Pips) is counted from the fill price.
        // A converted order uses the levels of the panel.
        var stopLossIsDistance = !isConverted && Model.StopLoss.Mode == TargetMode.Pips;
        var takeProfitIsDistance = !isConverted && Model.TakeProfits.Mode == TargetMode.Pips;
        var stopLossLevel = stopLossIsDistance ? null : LevelOfOrder(entryPrice, sl, false);
        var takeProfitLevel = takeProfitIsDistance ? null : LevelOfOrder(entryPrice, tp, true);
        var stopLossDistance = stopLossIsDistance && sl.HasValue && sl.Value > 0 ? sl : null;
        var takeProfitDistance = takeProfitIsDistance && tp.HasValue && tp.Value > 0 ? tp : null;

        // A pending or stop-limit order uses distances (ProtectionType.Relative) only when all its targets are kept as distances.
        // Otherwise it uses levels (ProtectionType.Absolute).
        var pendingWithDistances = (stopLossDistance.HasValue || takeProfitDistance.HasValue) && !stopLossLevel.HasValue && !takeProfitLevel.HasValue;
        var pendingProtection = pendingWithDistances ? ProtectionType.Relative : ProtectionType.Absolute;
        var pendingStopLoss = pendingWithDistances ? stopLossDistance : LevelOfOrder(entryPrice, sl, false);
        var pendingTakeProfit = pendingWithDistances ? takeProfitDistance : LevelOfOrder(entryPrice, tp, true);

        // Every sent order is handed to TrackOrder().
        switch (orderType)
        {
            case OrderType.Instant:
                // cTrader accepts only distances with a market order.
                // After the fill, a target kept as a level is moved to that level, see SetTargetsOfSentOrder().
                // With "Apply SL-TP After all trades executed", the order is sent without targets, which are set after the fill.
                var setTargetsAfterExecution = InputApplySlTpAfterAllTradesExecuted;
                double? orderStopLoss = setTargetsAfterExecution ? null : sl;
                double? orderTakeProfit = setTargetsAfterExecution ? null : tp;

                if (Model.MaxSlippagePips == 0)
                {
                    if (InputUseAsyncOrders)
                        TrackOrder(ExecuteMarketOrderAsync(Model.TradeType, SymbolName, volume, Model.Label, orderStopLoss, orderTakeProfit, comment), stopLossLevel, takeProfitLevel, stopLossDistance, takeProfitDistance, setTargetsAfterExecution);
                    else
                        TrackOrder(ExecuteMarketOrder(Model.TradeType, SymbolName, volume, Model.Label, orderStopLoss, orderTakeProfit, comment), stopLossLevel, takeProfitLevel, stopLossDistance, takeProfitDistance, setTargetsAfterExecution);
                }
                else
                {
                    // MaxSlippagePips is already in pips, as the market range parameter requires.
                    var marketRangePips = Model.MaxSlippagePips;
                    var basePrice = Model.TradeType == TradeType.Buy ? Symbol.Ask : Symbol.Bid;

                    if (InputUseAsyncOrders)
                        TrackOrder(ExecuteMarketRangeOrderAsync(Model.TradeType, SymbolName, volume, marketRangePips, basePrice, Model.Label, orderStopLoss, orderTakeProfit, comment), stopLossLevel, takeProfitLevel, stopLossDistance, takeProfitDistance, setTargetsAfterExecution);
                    else
                        TrackOrder(ExecuteMarketRangeOrder(Model.TradeType, SymbolName, volume, marketRangePips, basePrice, Model.Label, orderStopLoss, orderTakeProfit, comment), stopLossLevel, takeProfitLevel, stopLossDistance, takeProfitDistance, setTargetsAfterExecution);
                }

                break;
            case OrderType.Pending:
                // A buy at or above the ask and a sell below the bid are stop orders; the others are limit orders.
                var isStopOrder = Model.TradeType == TradeType.Buy
                    ? entryPrice >= Symbol.Ask
                    : entryPrice < Symbol.Bid;

                if (isStopOrder)
                {
                    if (InputUseAsyncOrders)
                    {
                        TrackOrder(PlaceStopOrderAsync(
                            tradeType: Model.TradeType,
                            symbolName: SymbolName,
                            volume: volume,
                            targetPrice: entryPrice,
                            label: Model.Label,
                            stopLoss: pendingStopLoss,
                            takeProfit: pendingTakeProfit,
                            protectionType: pendingProtection,
                            expiration: expiry,
                            comment: comment,
                            hasTrailingStop: false,
                            stopLossTriggerMethod: StopTriggerMethod.Trade, //default
                            stopOrderTriggerMethod: InputStopOrderTriggerMethod,
                            callback: null));
                    }
                    else
                    {
                        TrackOrder(PlaceStopOrder(
                            tradeType: Model.TradeType,
                            symbolName: SymbolName,
                            volume: volume,
                            targetPrice: entryPrice,
                            label: Model.Label,
                            stopLoss: pendingStopLoss,
                            takeProfit: pendingTakeProfit,
                            protectionType: pendingProtection,
                            expiration: expiry,
                            comment: comment,
                            hasTrailingStop: false,
                            stopLossTriggerMethod: StopTriggerMethod.Trade,
                            stopOrderTriggerMethod: InputStopOrderTriggerMethod));
                    }
                }
                else
                {
                    if (InputUseAsyncOrders)
                    {
                        TrackOrder(PlaceLimitOrderAsync(
                            tradeType: Model.TradeType,
                            symbolName: SymbolName,
                            volume: volume,
                            targetPrice: entryPrice,
                            label: Model.Label,
                            stopLoss: pendingStopLoss,
                            takeProfit: pendingTakeProfit,
                            protectionType: pendingProtection,
                            expiration: expiry,
                            comment: comment));
                    }
                    else
                    {
                        TrackOrder(PlaceLimitOrder(
                            tradeType: Model.TradeType,
                            symbolName: SymbolName,
                            volume: volume,
                            targetPrice: entryPrice,
                            label: Model.Label,
                            stopLoss: pendingStopLoss,
                            takeProfit: pendingTakeProfit,
                            protectionType: pendingProtection,
                            expiration: expiry,
                            comment: comment));
                    }
                }

                break;
            case OrderType.StopLimit:
                var stopLimitRangePips = Model.StopLimitPips();

                if (InputUseAsyncOrders)
                {
                    TrackOrder(PlaceStopLimitOrderAsync(
                        tradeType: Model.TradeType,
                        symbolName: SymbolName,
                        volume: volume,
                        targetPrice: entryPrice,
                        stopLimitRangePips: stopLimitRangePips,
                        label: Model.Label,
                        stopLoss: pendingStopLoss,
                        takeProfit: pendingTakeProfit,
                        protectionType: pendingProtection,
                        expiration: expiry,
                        comment: comment,
                        hasTrailingStop: false,
                        stopLossTriggerMethod: StopTriggerMethod.Trade,
                        stopOrderTriggerMethod: InputStopOrderTriggerMethod,
                        callback: null));
                }
                else
                {
                    TrackOrder(PlaceStopLimitOrder(
                        tradeType: Model.TradeType,
                        symbolName: SymbolName,
                        volume: volume,
                        targetPrice: entryPrice,
                        stopLimitRangePips: stopLimitRangePips,
                        label: Model.Label,
                        stopLoss: pendingStopLoss,
                        takeProfit: pendingTakeProfit,
                        protectionType: pendingProtection,
                        expiration: expiry,
                        comment: comment,
                        hasTrailingStop: false,
                        stopLossTriggerMethod: StopTriggerMethod.Trade,
                        stopOrderTriggerMethod: InputStopOrderTriggerMethod));
                }

                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    /// <summary>One sent order of a trade, tracked until its result is known and its targets are set.</summary>
    private sealed class SentOrder
    {
        /// <summary>The operation of an asynchronous order. Null for a synchronous one.</summary>
        public TradeOperation Operation;
        /// <summary>The result of the order, once known.</summary>
        public TradeResult Result;
        /// <summary>The direction of the order.</summary>
        public TradeType TradeType;
        /// <summary>An Instant order: the panel's levels for the position's stop-loss and take-profit; null for none.</summary>
        public double? StopLossLevel;
        public double? TakeProfitLevel;
        /// <summary>An Instant order: the distance in pips from the position's entry for a target kept as a distance; null otherwise.</summary>
        public double? StopLossPips;
        public double? TakeProfitPips;
        /// <summary>The order was sent without targets ("Apply SL-TP After all trades executed").</summary>
        public bool SetTargetsAfterExecution;
        /// <summary>Asynchronous orders: the running modification and the number of attempts.</summary>
        public TradeOperation Modification;
        public int Attempts;
        /// <summary>Nothing more to wait for.</summary>
        public bool IsDone;
        /// <summary>The order was not executed or placed.</summary>
        public bool HasFailed;
        /// <summary>The order was executed, but its targets could not be set.</summary>
        public bool TargetsHaveFailed;
    }

    // The number of attempts to set the stop-loss and take-profit, as in MT5 (ApplySLTPToOrder()).
    private const int SetTargetsAttempts = 10;
    // The number of attempts to move them to the levels of the panel.
    private const int MoveTargetsAttempts = 3;

    // Sent orders whose outcome has not been summed up yet, see ProcessSentOrders().
    private readonly List<SentOrder> _sentOrders = new();
    // True while the orders of a trade are being sent.
    private bool _isSendingTrade;
    // Guards ProcessSentOrders() against re-entry.
    private bool _isProcessingSentOrders;

    private void TrackOrder(TradeResult result)
    {
        TrackOrder(result, null, null, null, null, false);
    }

    private void TrackOrder(TradeOperation operation)
    {
        TrackOrder(operation, null, null, null, null, false);
    }

    /// <summary>
    /// Tracks an order sent synchronously.
    /// With setTargetsAfterExecution, its targets are set right away; everything else waits for ProcessSentOrders().
    /// </summary>
    private void TrackOrder(TradeResult result, double? stopLossLevel, double? takeProfitLevel, double? stopLossPips, double? takeProfitPips, bool setTargetsAfterExecution)
    {
        var order = new SentOrder
        {
            Result = result,
            TradeType = Model.TradeType,
            StopLossLevel = stopLossLevel,
            TakeProfitLevel = takeProfitLevel,
            StopLossPips = stopLossPips,
            TakeProfitPips = takeProfitPips,
            SetTargetsAfterExecution = setTargetsAfterExecution
        };

        _sentOrders.Add(order);

        if (setTargetsAfterExecution || !_isSendingTrade)
            ProcessSentOrder(order);
    }

    /// <summary>Tracks an order sent asynchronously; the timer checks it until its result arrives.</summary>
    private void TrackOrder(TradeOperation operation, double? stopLossLevel, double? takeProfitLevel, double? stopLossPips, double? takeProfitPips, bool setTargetsAfterExecution)
    {
        _sentOrders.Add(new SentOrder
        {
            Operation = operation,
            TradeType = Model.TradeType,
            StopLossLevel = stopLossLevel,
            TakeProfitLevel = takeProfitLevel,
            StopLossPips = stopLossPips,
            TakeProfitPips = takeProfitPips,
            SetTargetsAfterExecution = setTargetsAfterExecution
        });
    }

    /// <summary>
    /// Follows the sent orders and sums up the trade when the last one is done.
    /// Plays one sound per trade and reports a stop-loss or take-profit that could not be set.
    /// </summary>
    private void ProcessSentOrders()
    {
        if (_isSendingTrade || _isProcessingSentOrders || _sentOrders.Count == 0)
            return;

        _isProcessingSentOrders = true;

        try
        {
            // A copy, because orders may be added during the loop.
            foreach (var order in _sentOrders.ToArray())
            {
                if (!order.IsDone)
                    ProcessSentOrder(order);
            }
        }
        finally
        {
            _isProcessingSentOrders = false;
        }

        if (_sentOrders.Any(x => !x.IsDone))
            return;

        var hasFailure = _sentOrders.Any(x => x.HasFailed || x.TargetsHaveFailed);
        var hasSuccess = _sentOrders.Any(x => !x.HasFailed);
        var targetsHaveFailed = _sentOrders.Any(x => x.TargetsHaveFailed);

        // Cleared before the message box: the timer may run while it is open.
        _sentOrders.Clear();

        PlayTradeSound(hasSuccess && !hasFailure);

        if (!targetsHaveFailed)
            return;

        // Same text as in MT5.
        var msg = Tr.MESSAGE_FAILED_TO_PLACE_SL_TP;
        Print(msg);
        MessageBox.Show(msg, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void ProcessSentOrder(SentOrder order)
    {
        if (order.Result == null)
        {
            // An asynchronous order that is still executing.
            if (order.Operation != null && order.Operation.IsExecuting)
                return;

            order.Result = order.Operation?.TradeResult;
        }

        if (order.Result == null || !order.Result.IsSuccessful)
        {
            order.HasFailed = true;
            order.IsDone = true;
            return;
        }

        // A pending order carries its levels.
        // A position opened by an Instant order gets the panel's levels now.
        if (order.Result.Position == null)
        {
            order.IsDone = true;
            return;
        }

        SetTargetsOfSentOrder(order);
    }

    /// <summary>
    /// Sets the stop-loss and take-profit of a position opened by an Instant order where the panel has them.
    /// A target kept as a level is moved to that level if the fill put it elsewhere (up to 3 attempts).
    /// A target kept as a distance is checked against the position's entry (not on netting accounts).
    /// With "Apply SL-TP After all trades executed", the targets are set here (up to 10 attempts, as in MT5).
    /// Asynchronous positions get one modification at a time; the timer calls this again.
    /// </summary>
    private void SetTargetsOfSentOrder(SentOrder order)
    {
        var position = order.Result.Position;

        // Netting account: the order reduced or closed an opposite position, so there is nothing to set.
        if (position.TradeType != order.TradeType)
        {
            order.IsDone = true;
            return;
        }

        // The wanted levels. Null: nothing to set for that side.
        var checksDistances = order.SetTargetsAfterExecution || !IsNettedAccount;
        var wantedStopLoss = order.StopLossLevel
                             ?? (checksDistances ? LevelAtDistance(position.TradeType, position.EntryPrice, order.StopLossPips, false) : null);
        var wantedTakeProfit = order.TakeProfitLevel
                               ?? (checksDistances ? LevelAtDistance(position.TradeType, position.EntryPrice, order.TakeProfitPips, true) : null);

        // Nothing to set.
        if (wantedStopLoss == null && wantedTakeProfit == null)
        {
            order.IsDone = true;
            return;
        }

        // A side with nothing to set stays as it is.
        var newStopLoss = wantedStopLoss ?? position.StopLoss;
        var newTakeProfit = wantedTakeProfit ?? position.TakeProfit;
        var attempts = order.SetTargetsAfterExecution ? SetTargetsAttempts : MoveTargetsAttempts;

        // The first look at a position opened with distances.
        if (!order.SetTargetsAfterExecution && order.Attempts == 0 && order.Modification == null)
        {
            if (IsAtLevel(position.StopLoss, wantedStopLoss, order.StopLossLevel == null)
                && IsAtLevel(position.TakeProfit, wantedTakeProfit, order.TakeProfitLevel == null))
            {
                order.IsDone = true;
                return;
            }

            Print(string.Format(Tr.CT_LOG_TARGETS_MOVED, position.Id, LevelText(position.EntryPrice), LevelText(position.StopLoss), LevelText(position.TakeProfit), LevelText(newStopLoss), LevelText(newTakeProfit)));
        }

        if (order.Operation == null)
        {
            for (var attempt = 1; attempt <= attempts; attempt++)
            {
                var syncResult = ModifyPosition(
                    position: position,
                    stopLoss: newStopLoss,
                    takeProfit: newTakeProfit,
                    protectionType: ProtectionType.Absolute);

                if (syncResult.IsSuccessful)
                {
                    order.IsDone = true;
                    return;
                }

                Print(string.Format(Tr.CT_LOG_TARGETS_FAILED, position.Id, syncResult.Error, attempt, attempts));
            }

            GiveUpTargetsOfSentOrder(order);
            return;
        }

        if (order.Modification != null)
        {
            if (order.Modification.IsExecuting)
                return;

            var asyncResult = order.Modification.TradeResult;
            order.Modification = null;

            if (asyncResult != null && asyncResult.IsSuccessful)
            {
                order.IsDone = true;
                return;
            }

            Print(string.Format(Tr.CT_LOG_TARGETS_FAILED, position.Id, asyncResult?.Error, order.Attempts, attempts));

            if (order.Attempts >= attempts)
            {
                GiveUpTargetsOfSentOrder(order);
                return;
            }
        }

        order.Attempts++;
        order.Modification = ModifyPositionAsync(
            position: position,
            stopLoss: newStopLoss,
            takeProfit: newTakeProfit,
            protectionType: ProtectionType.Absolute,
            callback: null);
    }

    /// <summary>
    /// Gives up on setting the stop-loss and take-profit of a position.
    /// A position opened without them counts as a failed trade; one opened with distances keeps what the fill gave it.
    /// </summary>
    private void GiveUpTargetsOfSentOrder(SentOrder order)
    {
        var position = order.Result.Position;

        if (order.SetTargetsAfterExecution)
            order.TargetsHaveFailed = true;
        else
            Print(string.Format(Tr.CT_LOG_TARGETS_STAY, position.Id, LevelText(position.StopLoss), LevelText(position.TakeProfit)));

        order.IsDone = true;
    }

    /// <summary>
    /// Whether a position's stop-loss or take-profit is where the panel has it.
    /// Tolerance: half a tick for a level, a tick and a half for a distance.
    /// </summary>
    private bool IsAtLevel(double? actual, double? wanted, bool isDistance)
    {
        if (!wanted.HasValue)
            return true;

        return actual.HasValue && Math.Abs(actual.Value - wanted.Value) < Symbol.TickSize * (isDistance ? 1.5 : 0.5);
    }

    /// <summary>Formats a level for the log; "none" when there is none.</summary>
    private string LevelText(double? level)
    {
        return level.HasValue ? level.Value.ToString("F" + Symbol.Digits) : "none";
    }

    /// <summary>Plays cTrader's built-in notification sound at the end of a trade, unless "Disable Trading Sounds" is on.</summary>
    private void PlayTradeSound(bool success)
    {
        if (InputDisableTradingSounds)
            return;

        // An exception here would stop the robot.
        try
        {
            Notifications.PlaySound(success ? SoundType.PositiveNotification : SoundType.NegativeNotification);
        }
        catch (Exception e)
        {
            Print(string.Format(Tr.CT_LOG_SOUND_FAILED, e.Message));
        }
    }
}