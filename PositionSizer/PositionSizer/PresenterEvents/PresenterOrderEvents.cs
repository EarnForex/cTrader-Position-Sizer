using System;
using cAlgo.API;

namespace cAlgo.Robots;

public partial class PositionSizer
{
    // The handlers of position and pending order events.
    // Such an event recalculates the portfolio of the Risk tab and fills that tab when it is shown.
    // The margin figures are recalculated only when a trade has changed the positions, see UpdateMarginAfterTrade().

    // The total bought and sold volumes of all positions when UpdateMarginAfterTrade() last looked.
    private double _marginBoughtVolume = double.NaN;
    private double _marginSoldVolume = double.NaN;

    private void PositionsOnOpened(PositionOpenedEventArgs obj)
    {
        var started = WorkloadPartStart();

        UpdateRiskAfterOrderChange();
        UpdateMarginAfterTrade(true);
        NoteWorkloadOrderEvent(started);
    }

    /// <summary>Recalculates the account size after a position has been closed or modified.</summary>
    private void RefreshAccountSizeAfterPositionChange()
    {
        // The portfolio risk is needed only for the Balance - CPR mode.
        var riskCurrency = Model.AccountSize.Mode == AccountSizeMode.BalanceCpr
            ? Model.GetUpdatedRiskCurrency()
            : 0;

        Model.RefreshAccountSizeValue(riskCurrency);
    }

    private void PositionsOnClosed(PositionClosedEventArgs obj)
    {
        var started = WorkloadPartStart();

        RefreshAccountSizeAfterPositionChange();
        UpdateRiskAfterOrderChange();
        UpdateMarginAfterTrade(true);
        NoteWorkloadOrderEvent(started);
    }

    private void PositionsOnModified(PositionModifiedEventArgs obj)
    {
        var started = WorkloadPartStart();

        RefreshAccountSizeAfterPositionChange();
        UpdateRiskAfterOrderChange();
        // Only when the volume of a position has changed.
        UpdateMarginAfterTrade(false);
        NoteWorkloadOrderEvent(started);
    }

    private void PendingOrdersOnCreated(PendingOrderCreatedEventArgs obj)
    {
        var started = WorkloadPartStart();

        UpdateRiskAfterOrderChange();
        NoteWorkloadOrderEvent(started);
    }

    private void PendingOrdersOnModified(PendingOrderModifiedEventArgs obj)
    {
        var started = WorkloadPartStart();

        UpdateRiskAfterOrderChange();
        NoteWorkloadOrderEvent(started);
    }

    private void PendingOrdersOnDeleted(PendingOrderCancelledEventArgs obj)
    {
        var started = WorkloadPartStart();

        UpdateRiskAfterOrderChange();
        NoteWorkloadOrderEvent(started);
    }

    private void PendingOrdersOnFilled(PendingOrderFilledEventArgs obj)
    {
        var started = WorkloadPartStart();

        UpdateRiskAfterOrderChange();
        NoteWorkloadOrderEvent(started);
    }

    /// <summary>
    /// Recalculates the portfolio of the Risk tab and fills the tab when it is shown.
    /// The same for the portfolio margin while the Margin tab shows it (IsPortfolioMarginShown).
    /// </summary>
    private void UpdateRiskAfterOrderChange()
    {
        Model.UpdateReadOnlyValues();

        if (SetupWindowView.ViewUsed == SetupWindowView.RiskView)
            SetupWindowView.RiskView.Update(Model);

        if (IsPortfolioMarginShown)
        {
            Model.UpdatePortfolioMargin();
            SetupWindowView.MarginView.Update(Model);
        }
    }

    /// <summary>
    /// Recalculates the margin figures after a trade and fills the Margin tab when it is shown.
    /// A trade is a position that has been opened or closed or whose volume has changed.
    /// A changed stop-loss or take-profit (e.g., a trailing stop) does not count.
    /// </summary>
    /// <param name="isOpenedOrClosed">A position has been opened or closed; false for a modified one.</param>
    private void UpdateMarginAfterTrade(bool isOpenedOrClosed)
    {
        double boughtVolume = 0;
        double soldVolume = 0;

        foreach (var position in Positions)
        {
            if (position.TradeType == TradeType.Buy)
                boughtVolume += position.VolumeInUnits;
            else
                soldVolume += position.VolumeInUnits;
        }

        // The first comparison after the start is with double.NaN, which equals nothing.
        var volumeHasChanged = boughtVolume != _marginBoughtVolume || soldVolume != _marginSoldVolume;

        _marginBoughtVolume = boughtVolume;
        _marginSoldVolume = soldVolume;

        if (!isOpenedOrClosed && !volumeHasChanged)
            return;

        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);

        if (SetupWindowView.ViewUsed == SetupWindowView.MarginView)
            SetupWindowView.MarginView.Update(Model);
    }
}