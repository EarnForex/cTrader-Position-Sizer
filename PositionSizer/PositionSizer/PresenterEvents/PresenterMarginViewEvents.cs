using cAlgo.API;
using cAlgo.API.Internals;
using PositionSizer.XTextBoxControl.ControlValue;

namespace cAlgo.Robots;

public partial class PositionSizer
{
    /// <summary>
    /// Whether the margin of the portfolio is on the screen.
    /// The Margin tab is shown with "Show Additional Margin Settings", and the panel is not minimized.
    /// As in MT5, that margin is calculated only then.
    /// </summary>
    private bool IsPortfolioMarginShown =>
        InputShowAdditionalMarginSettings && !SetupWindowView.IsMinimized && SetupWindowView.ViewUsed == SetupWindowView.MarginView;

    private void MarginViewOnLeverageDisplayChanged(object sender, LeverageDisplayChangedEventArgs e)
    {
        Model.CustomLeverage = e.Leverage;

        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);

        // The planned trade is in the potential portfolio with the margin that the custom leverage gives it.
        if (IsPortfolioMarginShown)
            Model.UpdatePortfolioMargin();

        SetupWindowView.MarginView.Update(Model);
    }

    private void MarginViewOnMarginUtilizationBaseChanged(object sender, MarginUtilizationBaseChangedEventArgs e)
    {
        Model.MarginUtilizationBase = e.Base;

        Model.UpdateMarginUtilization();
        SetupWindowView.Update(Model);
    }

    private void MarginViewOnMubStartingBalanceChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        Model.MubStartingBalance = e.Value;

        Model.UpdateMarginUtilization();
        SetupWindowView.Update(Model);
    }

    private void MarginViewAreaClicked(ButtonClickEventArgs obj)
    {
        //Print($"Margin View Area Clicked");
    }
}
