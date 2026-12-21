using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots;
using cAlgo.Robots.Tools;
using static PositionSizer.Tools.VolumeTools;

namespace cAlgo.Robots;

public partial class Model
{
    //For Bugs and issues, please refer to MT5 function CalculateRiskAndPositionSize
    //to compare the logic
    
    /// <summary>
    /// The "future rate" of MT5 (FutureRateAdjustment()).
    /// When the account currency is the base currency of the symbol (USDJPY on a USD account), a loss or profit is converted at the exit price.
    /// With false, every amount is at the current price.
    /// Not a const, to avoid an unreachable code warning.
    /// </summary>
    private static readonly bool UseFutureRate = true;

    // Whether the account currency is the base currency of a symbol, by symbol name.
    // A private field, so it is not saved with the settings.
    private System.Collections.Generic.Dictionary<string, bool> _baseCurrencySymbols;

    /// <summary>
    /// Whether the future rate applies to a symbol.
    /// The account currency must be its base currency, and the pip value must agree (within 2%).
    /// </summary>
    private bool IsAtFutureRate(Symbol symbol)
    {
        if (!UseFutureRate || symbol == null)
            return false;

        var symbolName = symbol.Name;

        if (string.IsNullOrEmpty(symbolName))
            return false;

        _baseCurrencySymbols ??= new System.Collections.Generic.Dictionary<string, bool>();

        if (!_baseCurrencySymbols.TryGetValue(symbolName, out var isBaseCurrency))
        {
            var baseAsset = symbol.BaseAsset;
            var quoteAsset = symbol.QuoteAsset;
            var accountAsset = Account.Asset;

            // Not known yet: asked again next time.
            if (baseAsset == null || quoteAsset == null || accountAsset == null)
                return false;

            isBaseCurrency = baseAsset.Name == accountAsset.Name && quoteAsset.Name != accountAsset.Name;
            _baseCurrencySymbols[symbolName] = isBaseCurrency;
        }

        if (!isBaseCurrency)
            return false;

        var bid = symbol.Bid;
        var pipSize = symbol.PipSize;
        var pipValue = symbol.PipValue;

        if (!(bid > 0) || !(pipSize > 0) || !(pipValue > 0))
            return false;

        var ratio = pipValue / pipSize * bid;

        return ratio > 0.98 && ratio < 1.02;
    }

    /// <summary>
    /// The factor for an amount made at the given price of the chart symbol: the current Bid divided by that price.
    /// One when the future rate does not apply.
    /// </summary>
    private double FutureRateFactor(double exitPrice)
    {
        // A symbol at the future rate has a Bid above zero, see IsAtFutureRate().
        if (!(exitPrice > 0) || !IsAtFutureRate(Symbol))
            return 1;

        return Symbol.Bid / exitPrice;
    }

    /// <summary>The factor for a loss at the real stop-loss level of the planned trade; one without a stop-loss or an entry.</summary>
    public double StopLossRateFactor()
    {
        var pips = RealStopLossPips;

        if (!(pips > 0) || !(EntryPrice > 0))
            return 1;

        return FutureRateFactor(TradeType == TradeType.Buy
            ? EntryPrice - pips * Symbol.PipSize
            : EntryPrice + pips * Symbol.PipSize);
    }

    /// <summary>The factor for a profit at the real level of a take-profit; one for an unset take-profit.</summary>
    private double TakeProfitRateFactor(int index)
    {
        var pips = RealTakeProfitPips(index);

        if (!(pips > 0) || !(EntryPrice > 0))
            return 1;

        return FutureRateFactor(TradeType == TradeType.Buy
            ? EntryPrice + pips * Symbol.PipSize
            : EntryPrice - pips * Symbol.PipSize);
    }

    public void UpdateWithTradeSizeLots(double lots)
    {
        // A typed-in size is brought into the broker's limits and onto the volume step, as in MT5.
        TradeSize.Lots = AdjustLots(lots);
        TradeSize.LastRiskValueChanged = LastRiskValueChanged.LotSize;
        TradeSize.RiskInCurrency = Symbol.AmountRisked(TradeSize.Volume, RealStopLossPips) * StopLossRateFactor() + CommissionFromVolume();
        TradeSize.RiskPercentage = TradeSize.RiskInCurrency / AccountSize.Value * 100.0;
        TradeSize.RewardInCurrency = GrossRewardInCurrency();
        TradeSize.RewardRiskRatio = RewardToRisk(TradeSize.RewardInCurrency, TradeSize.RiskInCurrency);

        TradeSize.IsLotsValueInvalid = TradeSize.Lots > MaxPositionSizeByMargin;
        
        TradeSize.RiskInCurrencyResult = TradeSize.RiskInCurrency;
        TradeSize.RiskPercentageResult = TradeSize.RiskPercentage;
        // The Result reward is that of the take-profit parts as they will be traded.
        TradeSize.RewardCurrencyResult = IsAnyTakeProfitNotSet()
            ? 0
            : RewardOfTakeProfitParts(InputRoundingPositionSizeAndPotentialReward) - CommissionFromVolume();
        TradeSize.RewardRiskRatioResult = RewardToRisk(TradeSize.RewardCurrencyResult, TradeSize.RiskInCurrencyResult);
    }

    public void UpdateWithRiskInCurrency(double moneyRisk, RoundingMode roundingMode)
    {
        TradeSize.RiskInCurrency = moneyRisk;
        TradeSize.LastRiskValueChanged = LastRiskValueChanged.RiskCurrency;
        TradeSize.RiskPercentage = TradeSize.RiskInCurrency / AccountSize.Value * 100.0;
        // Include commission in per-unit risk when sizing by money risk
        var perUnitRisk = RealStopLossPips * Symbol.PipValue * StopLossRateFactor() + CommissionPerUnitVolume();
        var volumeUnits = TradeSize.RiskInCurrency / perUnitRisk;
        var volumeUnitsFinal = NormalizeCalculatedVolume(volumeUnits, roundingMode);
        TradeSize.Lots = Symbol.VolumeInUnitsToQuantity(volumeUnitsFinal);
        
        // Gross reward (before commission); the Result reward below nets out one round-trip commission.
        TradeSize.RewardInCurrency = GrossRewardInCurrency();
        TradeSize.RewardRiskRatio = RewardToRisk(TradeSize.RewardInCurrency, TradeSize.RiskInCurrency);
        
        // From here on, it is about the size that will be traded, which the margin cap can reduce.
        CapLotsByMargin();
        TradeSize.IsLotsValueInvalid = TradeSize.Lots > MaxPositionSizeByMargin;
        
        // Results should reflect actuals including commission
        TradeSize.RiskInCurrencyResult = Symbol.AmountRisked(TradeSize.Volume, RealStopLossPips) * StopLossRateFactor() + CommissionFromVolume();
        TradeSize.RiskPercentageResult = TradeSize.RiskInCurrencyResult / AccountSize.Value * 100.0;
        TradeSize.RewardCurrencyResult = IsAnyTakeProfitNotSet() ? 0 : RewardOfTakeProfitParts(roundingMode) - CommissionFromVolume();
        TradeSize.RewardRiskRatioResult = RewardToRisk(TradeSize.RewardCurrencyResult, TradeSize.RiskInCurrencyResult);
    }

    public void UpdateWithRiskPercentage(double riskPercentage, RoundingMode roundingMode)
    {
        TradeSize.RiskPercentage = riskPercentage;
        TradeSize.LastRiskValueChanged = LastRiskValueChanged.RiskPercentage;
        // Include commission in per-unit risk when sizing by risk %
        var moneyRiskTarget = AccountSize.Value * TradeSize.RiskPercentage / 100.0;
        var perUnitRisk = RealStopLossPips * Symbol.PipValue * StopLossRateFactor() + CommissionPerUnitVolume();
        var volumeUnits = moneyRiskTarget / perUnitRisk;
        var volumeUnitsFinal = NormalizeCalculatedVolume(volumeUnits, roundingMode);
        TradeSize.Lots = Symbol.VolumeInUnitsToQuantity(volumeUnitsFinal);
        TradeSize.RiskInCurrency = moneyRiskTarget;
        // Gross reward (before commission); the Result reward below nets out one round-trip commission.
        TradeSize.RewardInCurrency = GrossRewardInCurrency();
        TradeSize.RewardRiskRatio = RewardToRisk(TradeSize.RewardInCurrency, TradeSize.RiskInCurrency);
        
        // From here on, it is about the size that will be traded, which the margin cap can reduce.
        CapLotsByMargin();
        TradeSize.IsLotsValueInvalid = TradeSize.Lots > MaxPositionSizeByMargin;
        
        // Results should reflect actuals including commission
        TradeSize.RiskInCurrencyResult = Symbol.AmountRisked(TradeSize.Volume, RealStopLossPips) * StopLossRateFactor() + CommissionFromVolume();
        TradeSize.RiskPercentageResult = TradeSize.RiskInCurrencyResult / AccountSize.Value * 100.0;
        TradeSize.RewardCurrencyResult = IsAnyTakeProfitNotSet() ? 0 : RewardOfTakeProfitParts(roundingMode) - CommissionFromVolume();
        TradeSize.RewardRiskRatioResult = RewardToRisk(TradeSize.RewardCurrencyResult, TradeSize.RiskInCurrencyResult);
    }

    public void SetRiskDefaults(RoundingMode roundingMode)
    {
        UpdateWithRiskPercentage(1.0, roundingMode);
    }

    /// <summary>The size calculated from risk, in units, as it can be traded.</summary>
    private double NormalizeCalculatedVolume(double volumeUnits, RoundingMode roundingMode)
    {
        // "Calculate Unadjusted Position Size": the size stays as calculated.
        if (InputCalculateUnadjustedPositionSize)
            return volumeUnits;

        // cTrader brings the size onto the volume step and into the broker's limits.
        if (!InputSurpassBrokerMaxPositionSizeWithMultipleTrades)
            return Symbol.NormalizeVolumeInUnits(volumeUnits, roundingMode);

        // "Surpass Broker Max Position Size With Multiple Trades": the size may exceed the broker's maximum, as in MT5.
        return AdjustVolume(volumeUnits, roundingMode);
    }

    /// <summary>
    /// A volume in units as it can be traded, as AdjustPositionSizeByMinMaxStep() in MT5.
    /// A multiple of the volume step, within the broker's minimum and maximum.
    /// "Surpass Broker Max Position Size With Multiple Trades" lifts the maximum.
    /// </summary>
    private double AdjustVolume(double volume, RoundingMode roundingMode)
    {
        var adjusted = BotTools.RoundToVolumeStep(volume, Symbol.VolumeInUnitsStep, roundingMode);

        if (adjusted < Symbol.VolumeInUnitsMin)
            return Symbol.VolumeInUnitsMin;

        if (adjusted > Symbol.VolumeInUnitsMax && !InputSurpassBrokerMaxPositionSizeWithMultipleTrades)
            return Symbol.VolumeInUnitsMax;

        return adjusted;
    }

    /// <summary>
    /// The same for a typed-in size in lots.
    /// Always rounded down to the volume step, as in MT5.
    /// "Calculate Unadjusted Position Size" leaves the size as it is.
    /// </summary>
    private double AdjustLots(double lots)
    {
        if (InputCalculateUnadjustedPositionSize || double.IsNaN(lots) || double.IsInfinity(lots))
            return lots;

        return Symbol.VolumeInUnitsToQuantity(
            AdjustVolume(Symbol.QuantityToVolumeInUnits(lots), RoundingMode.Down));
    }

    public void UpdateTradeSizeValues(RoundingMode roundingMode)
    {
        switch (TradeSize.LastRiskValueChanged)
        {
            case LastRiskValueChanged.RiskPercentage:
                UpdateWithRiskPercentage(TradeSize.RiskPercentage, roundingMode);
                break;
            case LastRiskValueChanged.RiskCurrency:
                UpdateWithRiskInCurrency(TradeSize.RiskInCurrency, roundingMode);
                break;
            case LastRiskValueChanged.LotSize:
                UpdateWithTradeSizeLots(TradeSize.Lots);
                break;
            default:
                SetRiskDefaults(roundingMode);
                break;
        }
    }

    /// <summary>
    /// Whether a part of the trade will be opened without a take-profit.
    /// The reward and the reward/risk ratio are not calculated then.
    /// A take-profit with a zero share does not count.
    /// </summary>
    public bool IsAnyTakeProfitNotSet()
    {
        for (var index = 0; index < TakeProfits.List.Count; index++)
        {
            var takeProfit = TakeProfits.List[index];

            if (takeProfit.Pips == 0 && (index == 0 || takeProfit.Distribution > 0))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Gross reward (before commission) of the current trade size across all take-profit levels: the input-side reward.
    /// The size is divided among the take-profits by their shares, relative to the sum of the shares.
    /// For the "Result" reward, see <see cref="RewardOfTakeProfitParts"/>.
    /// Uses <see cref="RealTakeProfitPips"/> so it tracks the spread-adjusted TP that will actually be placed.
    /// Must NOT include commission: only the "Result" reward nets out one round-trip commission.
    /// Where the future rate applies (UseFutureRate), this reward is at the rate of the stop-loss, as in MT5.
    /// </summary>
    private double GrossRewardInCurrency()
    {
        if (IsAnyTakeProfitNotSet())
            return 0.0;

        var sharesSum = TakeProfits.List.Sum(tp => tp.Distribution);

        if (!(sharesSum > 0))
            return 0.0;

        var rateFactor = StopLossRateFactor();

        return TakeProfits.List
            .Select((tp, i) => Symbol.AmountRisked(TradeSize.Volume * tp.Distribution / sharesSum, RealTakeProfitPips(i)) * rateFactor)
            .Sum();
    }

    /// <summary>Gross reward (before commission) of the take-profit parts as they will be traded, see <see cref="TakeProfitPartVolumes"/>.</summary>
    private double RewardOfTakeProfitParts(RoundingMode roundingMode)
    {
        var partVolumes = TakeProfitPartVolumes(roundingMode);

        return TakeProfits.List
            .Select((tp, i) => Symbol.AmountRisked(partVolumes[i], RealTakeProfitPips(i)) * TakeProfitRateFactor(i))
            .Sum();
    }

    /// <summary>The volume of every take-profit part in units, split as when the trade is sent.</summary>
    private double[] TakeProfitPartVolumes(RoundingMode roundingMode)
    {
        var totalVolume = BotTools.RoundToVolumeStep(TradeSize.Volume, Symbol.VolumeInUnitsStep, roundingMode);
        var partVolumes = BotTools.SplitVolumeByShares(
            totalVolume,
            TakeProfits.List.Select(x => x.Distribution).ToArray(),
            Symbol.VolumeInUnitsStep,
            Symbol.VolumeInUnitsMin);

        // One order cannot exceed the broker's maximum.
        if (!InputSurpassBrokerMaxPositionSizeWithMultipleTrades)
        {
            for (var i = 0; i < partVolumes.Length; i++)
                partVolumes[i] = Math.Min(partVolumes[i], Symbol.VolumeInUnitsMax);
        }

        return partVolumes;
    }

    /// <summary>The same with the rounding mode of the input parameter.</summary>
    public double[] TakeProfitPartVolumes()
    {
        return TakeProfitPartVolumes(InputRoundingPositionSizeAndPotentialReward);
    }

    /// <summary>Reward to risk for the Main tab. Zero when there is no reward.</summary>
    private static double RewardToRisk(double reward, double risk)
    {
        return reward == 0 ? 0 : reward / risk;
    }

    private double CommissionPerUnitVolume()
    {
        // round-trip commission per unit volume in account currency
        // uses StandardCommission() per lot, then divides by lot size and doubles (entry + exit)
        return Symbol.LotSize == 0 
            ? 2.0 * StandardCommission() / InputFallbackLotSize
            : 2.0 * StandardCommission() / Symbol.LotSize;
    }
}