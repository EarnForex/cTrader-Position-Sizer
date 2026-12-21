using System;
using cAlgo.API;

namespace cAlgo.Robots;

public partial class PositionSizer
{
    private void MainViewOnTradeTypeChanged(object sender, TradeTypeChangedEventArgs e)
    {
        Model.TradeType = e.TradeType;
        //The sl-tp pips don't change, but the sl-tp price does
        var sign = Model.TradeType == TradeType.Buy ? 1 : -1;

        Model.UpdateStopLossFromTradeTypeChange();
        Model.UpdateTakeProfitsFromTradeTypeChange();

        if (Model.OrderType == OrderType.StopLimit)
        {
            var distance = Math.Abs(Model.StopLimitPrice - Model.EntryPrice);
            Model.StopLimitPrice = Model.EntryPrice + sign * distance;
        }
                
        SetupWindowView.Update(Model);
    }
    
    private void MainViewOnTargetPriceChanged(object sender, TargetPriceChangedEventArgs e)
    {
        Model.UpdateEntryPrice(e.TargetPrice, EntryPriceUpdateReason.TargetPriceChanged);
    }
    
    private void MainViewOnStopLossFieldValueChanged(object sender, StopLossPriceChangedEventArgs e)
    {
        if (Model.StopLoss.Mode == TargetMode.Price)
            Model.ChangeStopLossPrice(e.NewValue);
        else
            Model.ChangeStopLossPips(e.NewValue);

        SyncAtrStopLossMultiplierFromManualEdit();

        if (Model.TakeProfits.LockedOnStopLoss)
        {
            Model.UpdateTakeProfitPipsLockedOnStopLoss();
            SyncAtrTakeProfitMultiplierIfNeeded();
        }
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);
                
        SetupWindowView.Update(Model);
    }
    
    private void MainViewOnTakeProfitPriceChanged(object sender, TakeProfitPriceChangedEventArgs e)
    {
        //Print($"Setting TP to {e.TakeProfitValue:F5} from id {e.TakeProfitId}");

        if (Model.TakeProfits.LockedOnStopLoss && e.TakeProfitId == 0)
            Model.TakeProfits.LockedOnStopLoss = false;

        if (Model.TakeProfits.Mode == TargetMode.Pips)
            Model.ChangeTakeProfitPips(e.TakeProfitId, e.TakeProfitValue);
        else
            Model.UpdateTakeProfitPrice(e.TakeProfitId, e.TakeProfitValue);

        if (InputShowAtrOptions && e.TakeProfitId == 0)
        {
            if (e.TakeProfitValue == 0)
                Model.TakeProfitMultiplier = 0;
            else
                SyncAtrTakeProfitMultiplierFromManualEdit();
        }
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        
        ValidateOrTruncateLotSizeCappedOnMargin();
                
        SetupWindowView.Update(Model);
    }

    private void MainViewOnOrderTypeChanged(object sender, OrderTypeChangedEventArgs e)
    {
        ChangeOrderTypeTo(e.OrderType);
        
        if (Model.OrderType == OrderType.Instant)
            Model.UpdateEntryPrice(Model.TradeType == TradeType.Buy ? Ask : Bid, EntryPriceUpdateReason.TickUpdate);
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnHideLinesClicked(object sender, HideLinesClickedEventArgs e)
    {
        if (e.IsHidden)
        {
            Model.HideLines = true;
            SetupWindowView.ChartLinesView.HideLines();
        }
        else
        {
            Model.HideLines = false;
            SetupWindowView.ChartLinesView.UpdateLines(Model);
            SetupWindowView.ChartLinesView.ShowLines();
        }

        // The breakeven lines and their labels go with the lines of the panel, as in MT5.
        BreakEven.UpdateTriggers();
    }

    private void MainViewOnAccountSizeModeChanged(object sender, AccountValueTypeChangedEventArgs e)
    {
        Model.UpdateAccountSizeMode(e.AccountSizeMode, Model.CurrentPortfolio.RiskCurrency, InputRoundingPositionSizeAndPotentialReward);
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        
        ValidateOrTruncateLotSizeCappedOnMargin();

        SetupWindowView.Update(Model);
    }

    private void MainViewOnAccountValueChanged(object sender, AccountValueChangedEventArgs e)
    {
        Model.UpdateAccountSizeValue(e.AccountValue, InputRoundingPositionSizeAndPotentialReward);
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnRiskPercentageChanged(object sender, RiskPercentageChangedEventArgs e)
    {
        Model.UpdateWithRiskPercentage(e.RiskPercentage, InputRoundingPositionSizeAndPotentialReward);
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);

        SetupWindowView.Update(Model);
    }

    private void MainViewOnRiskCashValueChanged(object sender, RiskCashValueChangedEventArgs e)
    {
        Model.UpdateWithRiskInCurrency(e.RiskCash, InputRoundingPositionSizeAndPotentialReward);

        ValidateOrTruncateLotSizeCappedOnMargin();
        
        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnPositionSizeValueChanged(object sender, PositionSizeValueChangedEventArgs e)
    {
        Model.UpdateWithTradeSizeLots(InputCapPositionSizeBasedOnAvailableMargin 
            ? Math.Min(e.PositionSize, Model.MaxPositionSizeByMargin) 
            : e.PositionSize);

        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnPositionMaxSizeClicked(object sender, EventArgs e)
    {
        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);
        Model.UpdateWithTradeSizeLots(Model.MaxPositionSizeByMargin);
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnTakeProfitLevelAdded(object sender, TakeProfitLevelAddedEventArgs e)
    {
        Model.AddNewTakeProfit(InputPrefillAdditionalTpsBasedOnMain);

        // With Lock TP, the new take-profit goes at once to the stop-loss distance times its multiplier.
        if (Model.TakeProfits.LockedOnStopLoss)
            Model.UpdateTakeProfitPipsLockedOnStopLoss(Model.TakeProfits.List.Count - 1);
        
        ProcessVolumeDistribution();
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnTakeProfitLevelRemoved(object sender, TakeProfitLevelRemovedEventArgs e)
    {
        Model.TakeProfits.List.RemoveAt(Model.TakeProfits.List.Count - 1);
        
        ProcessVolumeDistribution();
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.Update(Model);
    }
    
    
    /// <summary>
    /// When locked on SL is false
    /// Nothing really happens
    /// 
    /// When Locked On SL is true
    /// - All TP's are adjusted to their respective multipliers according to the SL
    ///
    /// - Below are Not really enforced inside this method, but just good to take into account
    /// - Every take-profit is closed while the lock is on: no line can be dragged, and the fields of the Main tab are read-only.
    /// - When SL line is moved, all lines are moved as well
    /// - When TP[0] is moved, this update must be blocked (or the line could be made non-interactive)
    /// - The fields of the take-profits must be set to read only
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void MainViewOnTpLockChanged(object sender, TpLockChangedEventArgs e)
    {
        Model.TakeProfits.LockedOnStopLoss = e.IsLocked;

        if (Model.TakeProfits.LockedOnStopLoss)
        {
            Model.UpdateTakeProfitPipsLockedOnStopLoss();
            SyncAtrTakeProfitMultiplierIfNeeded();
            Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
            
            ValidateOrTruncateLotSizeCappedOnMargin();
        }
        
        SetupWindowView.Update(Model);
    }

    /// <summary>
    /// The multiplier field of the main take-profit.
    /// The multiplier is kept, and the take-profit stays where it is until its TP button is clicked.
    /// With Lock TP, the lock moves the take-profits, see ApplyTakeProfitMultipliersIfLocked().
    /// </summary>
    private void MainViewOnTakeProfitLockedMultiplierChanged(object sender, TakeProfitLockedMultiplierChangedEventArgs e)
    {
        Model.SetTakeProfitLockedMultiplier(e.LockedMultiplier);
        ApplyTakeProfitMultipliersIfLocked();
        SetupWindowView.Update(Model);
    }

    /// <summary>
    /// The multiplier field of an additional take-profit: the same.
    /// Zero removes the multiplier, and the take-profit follows the main multiplier again.
    /// </summary>
    private void MainViewOnAdditionalTakeProfitMultiplierChanged(object sender, TakeProfitMultiplierChangedEventArgs e)
    {
        if (e.TakeProfitId < 1 || !(e.Multiplier >= 0))
            return;

        Model.SetTakeProfitMultiplier(e.TakeProfitId, e.Multiplier);
        ApplyTakeProfitMultipliersIfLocked();
        SetupWindowView.Update(Model);
    }

    /// <summary>With Lock TP, every take-profit is at the stop-loss distance times its multiplier, so a new multiplier applies at once.</summary>
    private void ApplyTakeProfitMultipliersIfLocked()
    {
        if (!Model.TakeProfits.LockedOnStopLoss)
            return;

        Model.UpdateTakeProfitPipsLockedOnStopLoss();
        SyncAtrTakeProfitMultiplierIfNeeded();
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);

        ValidateOrTruncateLotSizeCappedOnMargin();
    }

    /// <summary>The "TP x" button of an additional take-profit: it goes to the stop-loss distance times its multiplier.</summary>
    private void MainViewOnAdditionalTakeProfitButtonClick(object sender, TakeProfitButtonClickedEventArgs e)
    {
        if (e.TakeProfitId < 1 || e.TakeProfitId >= Model.TakeProfits.List.Count)
            return;

        // With Lock TP, it is there already, see MainViewOnTakeProfitButtonClick().
        if (Model.TakeProfits.LockedOnStopLoss)
            return;

        Model.UpdateTakeProfitPipsLockedOnStopLoss(e.TakeProfitId);
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);

        ValidateOrTruncateLotSizeCappedOnMargin();

        SetupWindowView.Update(Model);
    }

    /// <summary>
    /// The "TP x" button of the main row: the main take-profit goes to the stop-loss distance times its multiplier.
    /// With "Prefill Additional TPs Based on Main", additional take-profits that are at zero are set as well.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void MainViewOnTakeProfitButtonClick(object sender, EventArgs e)
    {
        if (Model.TakeProfits.LockedOnStopLoss)
            return;
        
        Model.UpdateTakeProfitPipsLockedOnStopLoss(id: 0);

        if (InputPrefillAdditionalTpsBasedOnMain)
        {
            for (var index = 1; index < Model.TakeProfits.List.Count; index++)
            {
                var takeProfit = Model.TakeProfits.List[index];

                // At zero: not set.
                var isAtZero = Model.TakeProfits.Mode == TargetMode.Price
                    ? takeProfit.Price == 0
                    : takeProfit.Pips == 0;

                if (isAtZero)
                    Model.UpdateTakeProfitPipsLockedOnStopLoss(index);
            }
        }

        SyncAtrTakeProfitMultiplierIfNeeded();
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        
        ValidateOrTruncateLotSizeCappedOnMargin();

        SetupWindowView.Update(Model);
    }

    private void MainViewOnAtrPeriodChanged(object sender, AtrPeriodChangedEventArgs e)
    {
        Model.Period = e.Period;
        var period = MarketData.GetBars(Model.AtrTimeFrame.ToTimeFrame()); 
        Model.SetAtrIndicator(Indicators.AverageTrueRange(period, e.Period, MovingAverageType.Simple));  
        
        Model.ChangeStopLossPips(Model.GetAtrPips() * Model.StopLossMultiplier);
        Model.UpdateTakeProfitFromAtr();
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnAtrStopLossMultiplierChanged(object sender, AtrStopLossMultiplierChangedEventArgs e)
    {
        Model.StopLossMultiplier = e.StopLossMultiplier;
        
        Model.UpdateStopLossFromAtr();
        
        if (Model.TakeProfits.LockedOnStopLoss)
        {
            Model.UpdateTakeProfitPipsLockedOnStopLoss();
            SyncAtrTakeProfitMultiplierIfNeeded();
        }
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnStopLossSpreadAdjustChanged(object sender, StopLossSpreadAdjustChangedEventArgs e)
    {
        //Independent of ATR: only toggle the flag; the effective SL is derived live via Model.RealStopLossPips.
        Model.StopLossSpreadAdjusted = e.IsEnabled;

        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);

        ValidateOrTruncateLotSizeCappedOnMargin();

        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);

        SetupWindowView.Update(Model);
    }

    private void MainViewOnAtrTakeProfitMultiplierChanged(object sender, AtrTakeProfitMultiplierChangedEventArgs e)
    {
        Model.TakeProfitMultiplier = e.TakeProfitMultiplier;
        
        Model.UpdateTakeProfitFromAtr();
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnTakeProfitSpreadAdjustChanged(object sender, TakeProfitSpreadAdjustChangedEventArgs e)
    {
        //Independent of ATR: only toggle the flag; the effective TP is derived live via Model.RealTakeProfitPips.
        Model.TakeProfitSpreadAdjusted = e.IsEnabled;

        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);

        ValidateOrTruncateLotSizeCappedOnMargin();

        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);

        SetupWindowView.Update(Model);
    }

    private void MainViewOnAtrTimeFrameChanged(object sender, AtrTimeFrameChangedEventArgs e)
    {
        Model.GetNextAtr();
        
        var period = MarketData.GetBars(Model.AtrTimeFrame.ToTimeFrame());
        Model.SetAtrIndicator(Indicators.AverageTrueRange(period, Model.Period, MovingAverageType.Simple));
        
        Model.UpdateStopLossFromAtr();
        Model.UpdateTakeProfitFromAtr();
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.MainView.UpdateAtrTimeFrame(Model);
        SetupWindowView.Update(Model);
    }

    private void MainViewOnStopLimitPriceChanged(object sender, StopLimitPriceChangedEventArgs e)
    {
        if (Model.StopLimitMode == TargetMode.Pips)
            Model.ChangeStopLimitPips(e.StopLimitPrice);
        else
        {
            Model.StopLimitPrice = e.StopLimitPrice;
            Model.StopLimitPipsDistance = 0;
        }
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.Update(Model);
    }

    private void MainViewOnStopLossDefaultClick(object sender, EventArgs e)
    {
        Model.ChangeStopLossPips(Model.StopLoss.InitialDefaultValuePips);
        //Spread Adjustment is applied downstream via Model.RealStopLossPips, so the displayed SL stays the base value.

        if (Model.TakeProfits.LockedOnStopLoss)
        {
            Model.UpdateTakeProfitPipsLockedOnStopLoss();
            SyncAtrTakeProfitMultiplierIfNeeded();
        }
        
        ValidateOrTruncateLotSizeCappedOnMargin();
        
        SetupWindowView.Update(Model);
    }

    private void SyncAtrTakeProfitMultiplierIfNeeded()
    {
        if (InputShowAtrOptions)
            Model.SyncAtrTakeProfitMultiplierFromLocked();
    }

    private bool ShouldSyncAtrStopLossMultiplierFromManualEdit() =>
        InputShowAtrOptions
        && Model.StopLossMultiplier != 0
        && Model.StopLoss.Mode != TargetMode.Price;

    private bool ShouldSyncAtrTakeProfitMultiplierFromManualEdit() =>
        InputShowAtrOptions
        && Model.TakeProfitMultiplier != 0
        && Model.TakeProfits.Mode != TargetMode.Price;

    private void SyncAtrStopLossMultiplierFromManualEdit()
    {
        if (!ShouldSyncAtrStopLossMultiplierFromManualEdit())
            return;

        Model.StopLossMultiplier = Model.StopLoss.Pips / Model.GetAtrPips();
    }

    private void SyncAtrTakeProfitMultiplierFromManualEdit(int takeProfitId = 0)
    {
        if (!ShouldSyncAtrTakeProfitMultiplierFromManualEdit())
            return;

        Model.TakeProfitMultiplier = Model.TakeProfits.List[takeProfitId].Pips / Model.GetAtrPips();
    }
    
    private void ValidateOrTruncateLotSizeCappedOnMargin()
    {
        if (!InputCapPositionSizeBasedOnAvailableMargin) 
            return;
        
        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);

        // A size calculated from risk is capped by the Model (see Model.CapLotsByMargin).
        // A size typed in lots is cut here.
        if (Model.TradeSize.LastRiskValueChanged != LastRiskValueChanged.LotSize ||
            Model.TradeSize.Lots <= Model.MaxPositionSizeByMargin)
            return;

        Model.UpdateWithTradeSizeLots(Model.MaxPositionSizeByMargin);
        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);
    }

    private void MainViewAreaClicked(ButtonClickEventArgs obj)
    {
        //Print($"Main View Area Clicked");
    }
}