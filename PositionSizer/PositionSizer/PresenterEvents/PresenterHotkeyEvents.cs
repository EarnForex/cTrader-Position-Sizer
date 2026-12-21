using System;

namespace cAlgo.Robots;

public partial class PositionSizer
{
    private void SetStopLossWhereMouseIs()
    {
        // A change made by the user: the state is saved after it (MarkStateChanged()).
        // The same in the other hotkey handlers below.
        MarkStateChanged();
        //Print($"Setting SL to {_lastKnownMouseYPosition}");
        // The same as dragging the stop-loss line to this price.
        ApplyStopLossPrice(_lastKnownMouseYPosition);
    }
    
    private void SetTakeProfitWhereMouseIs()
    {
        MarkStateChanged();
        //Print($"Setting TP to {_lastKnownMouseYPosition}");

        if (Model.TakeProfits.LockedOnStopLoss)
            Model.TakeProfits.LockedOnStopLoss = false;
        
        Model.UpdateTakeProfitPrice(0, _lastKnownMouseYPosition);
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
                
        SetupWindowView.Update(Model);
    }
    
    private void SetEntryWhereMouseIs()
    {
        MarkStateChanged();

        // With an Instant order, the hotkey switches to a Pending order first, as in MT5.
        if (Model.OrderType == OrderType.Instant)
            SetupWindowView.MainView.ChangeOrderType();

        // Still Instant: there is no entry price to set.
        if (Model.OrderType == OrderType.Instant)
            return;

        Model.UpdateEntryPrice(_lastKnownMouseYPosition, EntryPriceUpdateReason.SetEntryWhereMouseIs);
    }
    
    private void SwitchStopLossBetweenPipsAndLevel()
    {
        MarkStateChanged();

        Model.StopLoss.Mode = Model.StopLoss.Mode == TargetMode.Pips
            ? TargetMode.Price
            : TargetMode.Pips;
        
        SetupWindowView.Update(Model);
    }
    
    private void SwitchTakeProfitBetweenPipsAndLevel()
    {
        MarkStateChanged();

        Model.TakeProfits.Mode = Model.TakeProfits.Mode == TargetMode.Pips
            ? TargetMode.Price
            : TargetMode.Pips;
        
        SetupWindowView.Update(Model);
    }
    
    private void SwitchStopLimitBetweenPipsAndLevel()
    {
        MarkStateChanged();

        Model.StopLimitMode = Model.StopLimitMode == TargetMode.Pips
            ? TargetMode.Price
            : TargetMode.Pips;
        
        SetupWindowView.Update(Model);
    }

    /// <summary>Shows or hides the Costs side panel (the hotkey and the Costs buttons).</summary>
    private void SwitchCostsPanel()
    {
        MarkStateChanged();

        Model.ShowCostsPanel = !Model.ShowCostsPanel;

        SetupWindowView.RefreshCostsPanel();
    }
}