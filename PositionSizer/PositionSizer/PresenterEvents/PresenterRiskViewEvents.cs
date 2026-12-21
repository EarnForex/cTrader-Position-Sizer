using System;
using cAlgo.API;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public class PresenterRiskViewEvents
{
    
}

public partial class PositionSizer
{
    // The three portfolio filters: the event says which radio button has been chosen.
    private void RiskViewOnIncludeOrdersModeChanged(object sender, IncludeOrdersModeChangedEventArgs e)
    {
        if (Model.IncludeOrdersMode == e.Mode)
            return;

        Model.IncludeOrdersMode = e.Mode;
        UpdateAfterPortfolioFilterChange();
    }

    private void RiskViewOnIncludeSymbolsModeChanged(object sender, IncludeSymbolsModeChangedEventArgs e)
    {
        if (Model.IncludeSymbolsMode == e.Mode)
            return;

        Model.IncludeSymbolsMode = e.Mode;
        UpdateAfterPortfolioFilterChange();
    }

    private void RiskViewOnIncludeDirectionsModeChanged(object sender, IncludeDirectionsModeChangedEventArgs e)
    {
        if (Model.IncludeDirectionsMode == e.Mode)
            return;

        Model.IncludeDirectionsMode = e.Mode;
        UpdateAfterPortfolioFilterChange();
    }

    /// <summary>
    /// One of the three filters has been changed on the Risk tab or on the Margin tab.
    /// The figures of the Risk tab are recalculated, and both tabs are filled.
    /// </summary>
    private void UpdateAfterPortfolioFilterChange()
    {
        Model.UpdateReadOnlyValues();
        SetupWindowView.RiskView.Update(Model);

        if (IsPortfolioMarginShown)
            Model.UpdatePortfolioMargin();
        else
            Model.UpdateMarginUtilization();

        SetupWindowView.MarginView.Update(Model);
    }
    
    private void IgnoreOrdersWithoutStopLossCheckBoxChecked(object sender, EventArgs e)
    {
        Model.IgnoreOrdersWithoutStopLoss = true;
        
        Model.UpdateReadOnlyValues();
        SetupWindowView.RiskView.Update(Model);
    }
    
    private void IgnoreOrdersWithoutStopLossCheckBoxUnchecked(object sender, EventArgs e)
    {
        Model.IgnoreOrdersWithoutStopLoss = false;
        
        Model.UpdateReadOnlyValues();
        SetupWindowView.RiskView.Update(Model);
    }

    private void IgnoreOrdersWithoutTakeProfitCheckBoxChecked(object sender, EventArgs e)
    {
        Model.IgnoreOrdersWithoutTakeProfit = true;
        
        Model.UpdateReadOnlyValues();
        SetupWindowView.RiskView.Update(Model);
    }

    private void IgnoreOrdersWithoutTakeProfitCheckBoxUnchecked(object sender, EventArgs e)
    {
        Model.IgnoreOrdersWithoutTakeProfit = false;
        
        Model.UpdateReadOnlyValues();
        SetupWindowView.RiskView.Update(Model);
    }

    private void RiskViewAreaClicked(ButtonClickEventArgs obj)
    {
        //Print("Risk View Area Clicked");
    }
}