using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public partial class Model
{
    public void UpdateTakeProfitsFromEntryPriceChanged()
    {
        if (IsAtrModeActive && TakeProfitMultiplier != 0)
        {
            UpdateTakeProfitFromAtr();

            //the extra TP lines must be updated in terms of pips if the mode is price
            //but if the mode is pips, the extra TP lines must be updated in terms of price
            for (int i = 1; i < TakeProfits.List.Count; i++)
            {
                if (TakeProfits.Mode == TargetMode.Price)
                {
                    // An unset (zero) take-profit stays unset.
                    TakeProfits.List[i].Pips = TakeProfits.List[i].Price == 0
                        ? 0
                        : Math.Abs((TakeProfits.List[i].Price - EntryPrice) / Symbol.PipSize).Round(PipDigits);
                }
                else
                {
                    // The same in the pips mode.
                    TakeProfits.List[i].Price = TakeProfits.List[i].Pips == 0
                        ? 0
                        : TradeType == TradeType.Buy
                            ? EntryPrice + TakeProfits.List[i].Pips * Symbol.PipSize
                            : EntryPrice - TakeProfits.List[i].Pips * Symbol.PipSize;
                }
            }
        }
        else if (TakeProfits.LockedOnStopLoss)
        {
            UpdateTakeProfitPipsLockedOnStopLoss();
        }
        else if (TakeProfits.Mode == TargetMode.Price)
        {
            foreach (var takeProfit in TakeProfits.List)
            {
                takeProfit.Pips = takeProfit.Price == 0
                    ? 0
                    : Math.Abs((takeProfit.Price - EntryPrice) / Symbol.PipSize).Round(PipDigits);
            }
        }
        else
        {
            UpdateTakeProfitPriceFromPips();
        }
    }
    
    public void UpdateTakeProfitsFromTradeTypeChange()
    {
        UpdateTakeProfitPriceFromPips();
    }

    /// <summary>
    /// Effective ("real") take-profit distance for the TP at <paramref name="index"/>, used in every reward /
    /// risk-reward calculation and at order placement. With Spread Adjustment (TP) on, this narrows the displayed TP by
    /// the current spread while the panel keeps showing the base (user-entered or ATR-derived) distance. Applies in both
    /// ATR and non-ATR modes. Returns the displayed pips unchanged when SA is off, when there is no TP, or when narrowing
    /// would make the distance non-positive. Computed live from <see cref="Symbol"/>.Spread so it tracks spread changes.
    /// </summary>
    public double RealTakeProfitPips(int index)
    {
        var pips = TakeProfits.List[index].Pips;

        if (!TakeProfitSpreadAdjusted || pips <= 0)
            return pips;

        var adjusted = Math.Round(pips - Symbol.Spread / Symbol.PipSize, PipDigits);

        return adjusted > 0 ? adjusted : pips;
    }

    /// <summary>
    /// The same for an order with another entry price (PositionSizer.ConvertToPendingAndTrade()).
    /// Zero for an unset take-profit.
    /// </summary>
    public double RealTakeProfitPips(int index, double entryPrice)
    {
        var price = TakeProfits.List[index].Price;

        if (price == 0)
            return 0;

        var pips = Math.Round(Math.Abs(price - entryPrice) / Symbol.PipSize, PipDigits);

        if (!TakeProfitSpreadAdjusted || pips <= 0)
            return pips;

        var adjusted = Math.Round(pips - Symbol.Spread / Symbol.PipSize, PipDigits);

        return adjusted > 0 ? adjusted : pips;
    }

    public void ChangeTakeProfitPips(int id, double pips)
    {
        if (pips == 0)
        {
            TakeProfits.List[id].Pips = 0.0;
            TakeProfits.List[id].Price = 0.0000;
            return;
        }
        
        TakeProfits.List[id].Pips = pips;
        TakeProfits.List[id].Price = TradeType == TradeType.Buy
            ? EntryPrice + pips * Symbol.PipSize
            : EntryPrice - pips * Symbol.PipSize;
    }

    /// <summary>
    /// MQL5 <c>ProcessTPChange</c> (Position Sizer.mqh) when <c>UseCommissionToSetTPDistance</c> is enabled:
    /// <c>tp_distance = (OutputRiskMoney * TPMultiplier + OutputPositionSize * commission * 2)
    /// / (OutputPositionSize * UnitCost_reward / TickSize)</c>,
    /// where <c>OutputRiskMoney = (SL loss + 2 * commission) * position size</c> and <c>commission</c> is one-way per lot.
    /// Here: <c>slBasedPips</c> = <c>StopLoss.Pips * TakeProfits.MultiplierOf(tpIndex)</c>, so <c>TPMultiplier = slBasedPips / StopLoss.Pips</c>.
    /// Falls back to <paramref name="slBasedPips"/> when the parameter is off, commission is zero, or volume is unknown.
    /// cAlgo uses <see cref="StandardCommission"/> (symbol commission) instead of MQL5's editable <c>CommissionPerLot</c>.
    /// </summary>
    public double CalculateTakeProfitPipsWithCommission(double slBasedPips)
    {
        if (slBasedPips == 0 || StopLoss.Pips == 0)
            return slBasedPips;

        if (!InputUseCommissionToSetTpDistance || StandardCommission() <= 0 || TradeSize.Volume == 0)
            return slBasedPips;

        // The pip value of the whole size, not rounded.
        var pipValueOne = Symbol.GetPositionPipValue(TradeSize.Lots, TradeSize.Volume);
        if (pipValueOne <= 0)
            return slBasedPips;

        var tpMultiplier = slBasedPips / StopLoss.Pips;
        var roundTripCommission = 2 * StandardCommission() * TradeSize.Lots;
        // At the rate of the stop-loss where the future rate applies (Model.UseFutureRate).
        var riskMoney = Symbol.AmountRisked(TradeSize.Volume, StopLoss.Pips) * StopLossRateFactor() + roundTripCommission;

        return Math.Round((riskMoney * tpMultiplier + roundTripCommission) / pipValueOne, PipDigits);
    }

    public void SetTakeProfitFromSlDistance(int id, double slBasedPips)
    {
        if (slBasedPips == 0)
        {
            TakeProfits.List[id].Pips = 0.0;
            TakeProfits.List[id].Price = 0.0000;
            return;
        }

        // Rounded to the precision of a distance: a fractional multiplier can give a distance between two ticks.
        var pips = Math.Round(CalculateTakeProfitPipsWithCommission(slBasedPips), PipDigits, MidpointRounding.AwayFromZero);

        if (!(pips > 0))
        {
            TakeProfits.List[id].Pips = 0.0;
            TakeProfits.List[id].Price = 0.0000;
            return;
        }

        TakeProfits.List[id].Pips = pips;
        TakeProfits.List[id].Price = TradeType == TradeType.Buy
            ? EntryPrice + pips * Symbol.PipSize
            : EntryPrice - pips * Symbol.PipSize;
    }

    /// <summary>
    /// Updates the persisted <see cref="TakeProfits.CommissionPipsExtra"/> cache (extra pips at 1× SL). Requires trade size to be set.
    /// </summary>
    public void RefreshCommissionPipsExtra()
    {
        if (!InputUseCommissionToSetTpDistance || StopLoss.Pips == 0 || StandardCommission() <= 0)
        {
            TakeProfits.CommissionPipsExtra = 0;
            return;
        }

        TakeProfits.CommissionPipsExtra = CalculateTakeProfitPipsWithCommission(StopLoss.Pips) - StopLoss.Pips;
    }

    public void UpdateTakeProfitFromAtr()
    {
        if (TakeProfitMultiplier == 0)
            return;

        //Only sets the base ATR distance; Spread Adjustment is applied downstream via RealTakeProfitPips.
        if (TakeProfits.LockedOnStopLoss)
        {
            UpdateTakeProfitPipsLockedOnStopLoss();

            TakeProfits.List[0].Pips = Math.Abs(Math.Round(TakeProfits.List[0].Pips, PipDigits));

            TakeProfits.List[0].Price = TradeType == TradeType.Buy
                ? EntryPrice + TakeProfits.List[0].Pips * Symbol.PipSize
                : EntryPrice - TakeProfits.List[0].Pips * Symbol.PipSize;
        }
        else
        {
            TakeProfits.List[0].Pips = Math.Abs(Math.Round(GetAtrPips() * TakeProfitMultiplier, PipDigits));

            TakeProfits.List[0].Price = TradeType == TradeType.Buy
                ? EntryPrice + TakeProfits.List[0].Pips * Symbol.PipSize
                : EntryPrice - TakeProfits.List[0].Pips * Symbol.PipSize;
        }
    }

    /// <summary>
    /// If Pips are negative, it will be set to positive
    /// </summary>
    public void NormalizeTakeProfitPips()
    {
        foreach (var takeProfit in TakeProfits.List) 
            takeProfit.Pips = Math.Abs(takeProfit.Pips);
        
        UpdateTakeProfitPriceFromPips();
    }

    public void UpdateTakeProfitPrice(int id, double price)
    {
        if (price == 0)
        {
            TakeProfits.List[id].Pips = 0.0;
            TakeProfits.List[id].Price = 0.0000;
            return;
        }
        
        TakeProfits.List[id].Price = price;
        TakeProfits.List[id].Pips = Math.Abs((EntryPrice - price) / Symbol.PipSize).Round(PipDigits);
    }

    public void AddNewTakeProfit(bool prefillAdditionalTpsBasedOnMain)
    //todo adjust here for when TP is locked for the new TP
    {
        var takeProfit = new TakeProfit();
        var pips = TakeProfits.List[0].Pips * (TakeProfits.List.Count + 1);
        
        // Without a main take-profit, there is nothing to prefill from, as in MT5.
        if (prefillAdditionalTpsBasedOnMain && pips > 0)
        {
            takeProfit.Price = TradeType == TradeType.Buy 
                ? EntryPrice + pips * Symbol.PipSize : EntryPrice - pips * Symbol.PipSize;
            takeProfit.Pips = pips;
        }
        else
        {
            takeProfit.Price = 0.0000;
            takeProfit.Pips = 0.0;
        }

        TakeProfits.List.Add(takeProfit);
    }

    public void UpdateTakeProfitPriceFromPips()
    {
        foreach (var takeProfit in TakeProfits.List)
        {
            takeProfit.Price = takeProfit.Pips == 0
                ? 0
                : TradeType == TradeType.Buy
                    ? EntryPrice + takeProfit.Pips * Symbol.PipSize
                    : EntryPrice - takeProfit.Pips * Symbol.PipSize;
        }   
    }

    /// <summary>Sets every take-profit at the stop-loss distance times its multiplier (Lock TP), see TakeProfits.MultiplierOf().</summary>
    public void UpdateTakeProfitPipsLockedOnStopLoss()
    {
        for (var i = 0; i < TakeProfits.List.Count; i++)
            SetTakeProfitFromSlDistance(i, StopLoss.Pips * TakeProfits.MultiplierOf(i));

        RefreshCommissionPipsExtra();
    }
    
    /// <summary>The same for one take-profit: what its TP button does.</summary>
    public void UpdateTakeProfitPipsLockedOnStopLoss(int id)
    {
        SetTakeProfitFromSlDistance(id, StopLoss.Pips * TakeProfits.MultiplierOf(id));
        RefreshCommissionPipsExtra();
    }

    public void SetTakeProfitLockedMultiplier(double value)
    {
        TakeProfits.LockedMultiplier = value;
    }

    /// <summary>
    /// Stores the multiplier of a take-profit (zero-based) as entered on the Main tab, see TakeProfits.SetMultiplier().
    /// The take-profit itself does not move.
    /// </summary>
    public void SetTakeProfitMultiplier(int id, double value)
    {
        TakeProfits.SetMultiplier(id, value);
    }

    public void SyncAtrTakeProfitMultiplierFromLocked()
    {
        if (!IsAtrModeActive || StopLossMultiplier <= 0)
            return;

        TakeProfitMultiplier = Math.Round(StopLossMultiplier * TakeProfits.LockedMultiplier, 2);
    }
    
    public bool IsAnyTakeProfitInvalid()
    {
        for (var index = 0; index < TakeProfits.List.Count; index++)
        {
            if (IsTakeProfitInvalid(index))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a take-profit is on the wrong side of the entry.
    /// An unset (zero) take-profit is not invalid.
    /// </summary>
    public bool IsTakeProfitInvalid(int index)
    {
        return IsTakeProfitInvalid(index, EntryPrice);
    }

    /// <summary>The same for an order with another entry price, see PositionSizer.ConvertToPendingAndTrade().</summary>
    public bool IsTakeProfitInvalid(int index, double entryPrice)
    {
        var price = TakeProfits.List[index].Price;

        if (price == 0)
            return false;

        return TradeType == TradeType.Buy
            ? price <= entryPrice
            : price >= entryPrice;
    }
}