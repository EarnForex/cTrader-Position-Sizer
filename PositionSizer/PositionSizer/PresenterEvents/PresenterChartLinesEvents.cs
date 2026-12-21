using System;
using System.Diagnostics;
using cAlgo.API;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public partial class PositionSizer
{
    private void EntryLineMoved(object sender, ChartLineMovedEventArgs e)
    {
        if (Math.Abs(e.Price - Model.EntryPrice) < Symbol.TickSize)
            return;
        
        Model.UpdateEntryPrice(e.Price, EntryPriceUpdateReason.EntryLineMoved);
    }

    private void TargetLineMoved(object sender, TargetLineMovedEventArgs e)
    {
        if (e.TakeProfitId == 0 && Model.TakeProfits.LockedOnStopLoss)
            Model.TakeProfits.LockedOnStopLoss = false;
        
        Model.UpdateTakeProfitPrice(e.TakeProfitId, e.Price);

        if (ShouldSyncAtrTakeProfitMultiplierFromManualEdit())
            SyncAtrTakeProfitMultiplierFromManualEdit(e.TakeProfitId);

        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        ValidateOrTruncateLotSizeCappedOnMargin();

        //Then update the views
        SetupWindowView.Update(Model);
        SetupWindowView.TradingView.TpDistribution.UpdateTpRowValues(Model);
    }
    
    private void StopLossLineMoved(object sender, ChartLineMovedEventArgs e)
    {
        ApplyStopLossPrice(e.Price);
    }

    /// <summary>
    /// Applies a stop-loss price that comes from the chart: a dragged line or the hotkey.
    /// The direction switches when the price is on the other side of the entry, as in MT5.
    /// </summary>
    private void ApplyStopLossPrice(double price)
    {
        var tradeTypeChanged = false;
        
        if (Model.TradeType == TradeType.Buy && price >= Model.EntryPrice)
        {
            Model.TradeType = TradeType.Sell;
            tradeTypeChanged = true;
        }
        else if (Model.TradeType == TradeType.Sell && price <= Model.EntryPrice)
        {
            Model.TradeType = TradeType.Buy;
            tradeTypeChanged = true;
        }

        // A distance that rounds to zero pips cannot be a stop-loss; the distance stays as it is then.
        if (price.Is(Model.EntryPrice, Symbol.TickSize) ||
            Math.Round(Math.Abs(price - Model.EntryPrice) / Symbol.PipSize, Symbol.PipDistanceDigits()) <= 0)
            Model.ChangeStopLossPips(Model.StopLoss.Pips);
        else
            Model.ChangeStopLossPrice(price);
        
        if (Model.TakeProfits.LockedOnStopLoss) 
            Model.UpdateTakeProfitPipsLockedOnStopLoss();
        
        if (tradeTypeChanged)
            Model.UpdateTakeProfitsFromTradeTypeChange();

        SyncAtrStopLossMultiplierFromManualEdit();
        SyncAtrTakeProfitMultiplierFromManualEdit();
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        ValidateOrTruncateLotSizeCappedOnMargin();
        //Then update the views
        SetupWindowView.Update(Model);
    }

    private void StopPriceLineMoved(object sender, ChartLineMovedEventArgs e)
    {
        Model.StopLimitPrice = e.Price;
        Model.SyncStopLimitPipsDistanceFromPrice();
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.Update(Model);
    }

    private void EntryLineRemoved(object sender, EventArgs e)
    {
        //Draw the entry line again
        SetupWindowView.ChartLinesView.DrawEntryLine(Model);
    }

    private void TargetLineRemoved(object sender, TargetLineRemovedEventArgs e)
    {
        SetupWindowView.ChartLinesView.RedrawLine(Model, e.TakeProfitId);
    }

    private void StopLossLineRemoved(object sender, EventArgs e)
    {
        //Draw the stop line again
        SetupWindowView.ChartLinesView.DrawStopLine(Model);
    }
    
    private void StopPriceLineRemoved(object sender, EventArgs e)
    {
        if (Model.OrderType != OrderType.StopLimit)
            return;
        
        //Draw the stop line again, doesn't matter if the text is redrawn
        SetupWindowView.ChartLinesView.DrawStopPriceLinesAndText(Model);
    }
}