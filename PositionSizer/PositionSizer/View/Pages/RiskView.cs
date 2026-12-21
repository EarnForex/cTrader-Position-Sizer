using System;
using System.Globalization;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;
using PositionSizer.XTextBoxControl.ByTypes;
using PositionSizer.XTextBoxControl.ControlValue;

namespace cAlgo.Robots;

public interface IRiskViewResources
{
    IAccount Account { get; }
    CustomStyle CustomStyle { get; }
    void Print(object obj);
    bool InputCalculateUnadjustedPositionSize { get; }
    bool InputDarkMode { get; }
    XTextBoxDouble MakeTextBoxDouble(double defaultValue, int digits, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler);
    XTextBoxString MakeTextBoxString(string defaultValue, EventHandler<ControlValueUpdatedEventArgs<string>> valueUpdatedHandler);
    Button MakeButton(string text);
    Button MakeCostsButton(WindowActive tab);
}

public class RiskView : Button, IRiskViewResources
{
    private readonly Grid _grid;
    private readonly IRiskViewResources _resources;
    private readonly CheckBox _ignoreOrdersWithoutStopLossCheckBox;
    private readonly CheckBox _ignoreOrdersWithoutTakeProfitCheckBox;
    private readonly XTextBoxDouble _currentPortfolioRiskCurrencyTextBox;
    private readonly XTextBoxDouble _currentPortfolioRiskPercentageTextBox;
    private readonly XTextBoxDouble _currentPortfolioLotsTextBox;
    private readonly XTextBoxDouble _currentPortfolioRewardCurrencyTextBox;
    private readonly XTextBoxDouble _currentPortfolioRewardPercentageTextBox;
    private readonly XTextBoxString _currentPortfolioRewardRiskRatioTextBox;
    private readonly XTextBoxDouble _potentialPortfolioRiskCurrencyTextBox;
    private readonly XTextBoxDouble _potentialPortfolioRiskPercentageTextBox;
    private readonly XTextBoxDouble _potentialPortfolioLotsTextBox;
    private readonly XTextBoxDouble _potentialPortfolioRewardCurrencyTextBox;
    private readonly XTextBoxDouble _potentialPortfolioRewardPercentageTextBox;
    private readonly XTextBoxString _potentialPortfolioRewardRiskRatioTextBox;
    private readonly PortfolioFiltersView _filters;
    
    public event EventHandler IgnoreOrdersWithoutStopLossCheckBoxChecked;
    public event EventHandler IgnoreOrdersWithoutStopLossCheckBoxUnchecked;
    public event EventHandler IgnoreOrdersWithoutTakeProfitCheckBoxChecked;
    public event EventHandler IgnoreOrdersWithoutTakeProfitCheckBoxUnchecked;
    public event EventHandler<IncludeOrdersModeChangedEventArgs> IncludeOrdersModeChanged;
    public event EventHandler<IncludeSymbolsModeChangedEventArgs> IncludeSymbolsModeChanged;
    public event EventHandler<IncludeDirectionsModeChangedEventArgs> IncludeDirectionsModeChanged;
    
    // The width of each of the three figure columns, in pixels.
    private const int FiguresColumnWidth = 90;

    public RiskView(IRiskViewResources resources, IModel model)
    {
        _resources = resources;
        _grid = new Grid();
        //_grid.ShowGridLines = true;
        Content = _grid;
        
        _grid.AddColumns(4);
        _grid.AddRows(14);
        Width = 400;

        var row = 0;
        
        // Three rows of radio buttons, then the two checkboxes, as in MT5 since 3.17.
        // The Margin tab can show the same three rows, see PortfolioFiltersView.
        _filters = new PortfolioFiltersView("Risk", _resources.CustomStyle, FiguresColumnWidth);
        _filters.IncludeOrdersModeChanged += (_, e) => IncludeOrdersModeChanged?.Invoke(this, e);
        _filters.IncludeSymbolsModeChanged += (_, e) => IncludeSymbolsModeChanged?.Invoke(this, e);
        _filters.IncludeDirectionsModeChanged += (_, e) => IncludeDirectionsModeChanged?.Invoke(this, e);
        _filters.AddTo(_grid, row, 0, 1, 1, 3);
        _filters.Update(model);
        row += 3;

        #region CheckBoxes
        
        _ignoreOrdersWithoutStopLossCheckBox = MakeCheckBox(Tr.CHECKBOX_IGNORE_ORDERS_WO_SL);
        
        _ignoreOrdersWithoutStopLossCheckBox.Checked += _ => IgnoreOrdersWithoutStopLossCheckBoxChecked?.Invoke(this, EventArgs.Empty);
        _ignoreOrdersWithoutStopLossCheckBox.Unchecked += _ => IgnoreOrdersWithoutStopLossCheckBoxUnchecked?.Invoke(this, EventArgs.Empty);
        
        _grid.AddChild(_ignoreOrdersWithoutStopLossCheckBox, row++, 0, 1, 4);
        
        _ignoreOrdersWithoutTakeProfitCheckBox = MakeCheckBox(Tr.CHECKBOX_IGNORE_ORDERS_WO_TP);
        
        _ignoreOrdersWithoutTakeProfitCheckBox.Checked += _ => IgnoreOrdersWithoutTakeProfitCheckBoxChecked?.Invoke(this, EventArgs.Empty);
        _ignoreOrdersWithoutTakeProfitCheckBox.Unchecked += _ => IgnoreOrdersWithoutTakeProfitCheckBoxUnchecked?.Invoke(this, EventArgs.Empty);
        
        _grid.AddChild(_ignoreOrdersWithoutTakeProfitCheckBox, row++, 0, 1, 4);

        #endregion
        
        #region CurrentPortfolio

        var currentPortfolioRiskCurrencyTextBlock = MakeTextBlock(Tr.LABEL_RISK + " " + Account.Asset.Name);
        
        _grid.AddChild(currentPortfolioRiskCurrencyTextBlock, row, 1);
        
        var currentPortfolioRiskPercentageTextBlock = MakeTextBlock(Tr.LABEL_RISK + " %");
        
        _grid.AddChild(currentPortfolioRiskPercentageTextBlock, row, 2);
        
        var currentPortfolioLotsTextBlock = MakeTextBlock(Tr.LABEL_LOTS);
        
        _grid.AddChild(currentPortfolioLotsTextBlock, row++, 3);
        
        var currentPortfolioLabelTextBlock = MakeTextBlock(Tr.LABEL_CURRENT_PORTFOLIO + ":");
        
        _grid.AddChild(currentPortfolioLabelTextBlock, row, 0);
        
        _currentPortfolioRiskCurrencyTextBox = MakeTextBox(0);
        
        _grid.AddChild(_currentPortfolioRiskCurrencyTextBox, row, 1);
        
        _currentPortfolioRiskPercentageTextBox = MakeTextBox(0);
        
        _grid.AddChild(_currentPortfolioRiskPercentageTextBox, row, 2);
        
        _currentPortfolioLotsTextBox = MakeTextBox(0, model.LotsDigits());
        
        _grid.AddChild(_currentPortfolioLotsTextBox, row++, 3);
        
        var currentPortfolioRewardCurrencyTextBlock = MakeTextBlock(Tr.LABEL_REWARD + " " + Account.Asset.Name);
        
        _grid.AddChild(currentPortfolioRewardCurrencyTextBlock, row, 1);
        
        var currentPortfolioRewardPercentageTextBlock = MakeTextBlock(Tr.LABEL_REWARD + " %");
        
        _grid.AddChild(currentPortfolioRewardPercentageTextBlock, row, 2);
        
        var currentPortfolioRewardRiskRatioTextBlock = MakeTextBlock("RRR");
        
        _grid.AddChild(currentPortfolioRewardRiskRatioTextBlock, row++, 3);
        
        _currentPortfolioRewardCurrencyTextBox = MakeTextBox(0);
        
        _grid.AddChild(_currentPortfolioRewardCurrencyTextBox, row, 1);
        
        _currentPortfolioRewardPercentageTextBox = MakeTextBox(0);
        
        _grid.AddChild(_currentPortfolioRewardPercentageTextBox, row, 2);
        
        _currentPortfolioRewardRiskRatioTextBox = MakeTextBox("0");
        
        _grid.AddChild(_currentPortfolioRewardRiskRatioTextBox, row++, 3);

        #endregion

        #region PotentialPortfolio

        var potentialPortfolioRiskCurrencyTextBlock = MakeTextBlock(Tr.LABEL_RISK + " " + Account.Asset.Name);
        
        _grid.AddChild(potentialPortfolioRiskCurrencyTextBlock, row, 1);
        
        var potentialPortfolioRiskPercentageTextBlock = MakeTextBlock(Tr.LABEL_RISK + " %");
        
        _grid.AddChild(potentialPortfolioRiskPercentageTextBlock, row, 2);
        
        var potentialPortfolioLotsTextBlock = MakeTextBlock(Tr.LABEL_LOTS);
        
        _grid.AddChild(potentialPortfolioLotsTextBlock, row++, 3);
        
        var potentialPortfolioLabelTextBlock = MakeTextBlock(Tr.LABEL_POTENTIAL_PORTFOLIO + ":");
        
        _grid.AddChild(potentialPortfolioLabelTextBlock, row, 0);
        
        _potentialPortfolioRiskCurrencyTextBox = MakeTextBox(0);
        
        _grid.AddChild(_potentialPortfolioRiskCurrencyTextBox, row, 1);
        
        _potentialPortfolioRiskPercentageTextBox = MakeTextBox(0);
        
        _grid.AddChild(_potentialPortfolioRiskPercentageTextBox, row, 2);
        
        _potentialPortfolioLotsTextBox = MakeTextBoxDouble(0, digits: model.LotsDigits(), valueUpdatedHandler: (_,_) => {});
        _potentialPortfolioLotsTextBox.SetCustomStyle(_resources.CustomStyle);
        _potentialPortfolioLotsTextBox.Width = 85;
        _potentialPortfolioLotsTextBox.IsReadOnly = true;
        _potentialPortfolioLotsTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        
        _grid.AddChild(_potentialPortfolioLotsTextBox, row++, 3);
        
        var potentialPortfolioRewardCurrencyTextBlock = MakeTextBlock(Tr.LABEL_REWARD + " " + Account.Asset.Name);
        
        _grid.AddChild(potentialPortfolioRewardCurrencyTextBlock, row, 1);
        
        var potentialPortfolioRewardPercentageTextBlock = MakeTextBlock(Tr.LABEL_REWARD + " %");
        
        _grid.AddChild(potentialPortfolioRewardPercentageTextBlock, row, 2);
        
        var potentialPortfolioRewardRiskRatioTextBlock = MakeTextBlock("RRR");
        
        _grid.AddChild(potentialPortfolioRewardRiskRatioTextBlock, row++, 3);
        
        _potentialPortfolioRewardCurrencyTextBox = MakeTextBox(0);
        
        _grid.AddChild(_potentialPortfolioRewardCurrencyTextBox, row, 1);
        
        _potentialPortfolioRewardPercentageTextBox = MakeTextBox(0);
        
        _grid.AddChild(_potentialPortfolioRewardPercentageTextBox, row, 2);
        
        _potentialPortfolioRewardRiskRatioTextBox = MakeTextBox("0");
        
        _grid.AddChild(_potentialPortfolioRewardRiskRatioTextBox, row++, 3);

        #endregion
        
        //--ROW 13
        //www.earnforex.com TextBlock (Column 0)
        
        var earnForexTextBlock = MakeTextBlock("www.earnforex.com");
        earnForexTextBlock.FontSize = 10;
        earnForexTextBlock.ForegroundColor = InputDarkMode ? Color.LightGreen : Color.Green;
        
        _grid.AddChild(earnForexTextBlock, row, 0);

        // The button of the Costs side panel, at the right of the row of the website address.
        _grid.AddChild(MakeCostsButton(WindowActive.Risk), row, 2, 1, 2);
        
        _grid.Width = 400;
        _grid.Margin = 0;
        _grid.Columns[0].SetWidthInPixels(100);
        _grid.Columns[1].SetWidthInPixels(FiguresColumnWidth);
        _grid.Columns[2].SetWidthInPixels(FiguresColumnWidth);
        _grid.Columns[3].SetWidthInPixels(FiguresColumnWidth);
        //
        // for (int i = 0; i < 13; i++)
        // {
        //     _grid.Rows[i].SetHeightToAuto();
        // }
        //
        // for (int i = 0; i < 4; i++)
        // {
        //     _grid.Columns[i].SetWidthToAuto();
        // }
    }

    public void Update(IModel model)
    {
        _filters.Update(model);
        _ignoreOrdersWithoutStopLossCheckBox.IsChecked = model.IgnoreOrdersWithoutStopLoss;
        _ignoreOrdersWithoutTakeProfitCheckBox.IsChecked = model.IgnoreOrdersWithoutTakeProfit;

        _currentPortfolioRiskCurrencyTextBox.Value = model.CurrentPortfolio.RiskCurrency;
        _currentPortfolioRiskPercentageTextBox.Value = model.CurrentPortfolio.RiskPercentage;
        _currentPortfolioLotsTextBox.Value = model.CurrentPortfolio.Lots;

        _currentPortfolioRewardCurrencyTextBox.Value = model.CurrentPortfolio.RewardCurrency;
        _currentPortfolioRewardPercentageTextBox.Value = model.CurrentPortfolio.RewardPercentage;

        _currentPortfolioRewardRiskRatioTextBox.Value = FormatRewardRiskRatio(model.CurrentPortfolio);
        
        _potentialPortfolioRiskCurrencyTextBox.Value = model.PotentialPortfolio.RiskCurrency;
        _potentialPortfolioRiskPercentageTextBox.Value = model.PotentialPortfolio.RiskPercentage;
        _potentialPortfolioLotsTextBox.Value = model.PotentialPortfolio.Lots;

        _potentialPortfolioRewardCurrencyTextBox.Value = model.PotentialPortfolio.RewardCurrency;
        _potentialPortfolioRewardPercentageTextBox.Value = model.PotentialPortfolio.RewardPercentage;
        
        _potentialPortfolioRewardRiskRatioTextBox.Value = FormatRewardRiskRatio(model.PotentialPortfolio);
    }

    /// <summary>
    /// The reward/risk ratio of a portfolio as text, with the rules of MT5 (CalculatePortfolioRisk).
    /// "-" when both are unlimited or both are absent.
    /// The infinity sign when the reward is unlimited or when there is a reward and no risk.
    /// Zero when the risk is unlimited.
    /// Otherwise, the ratio with two decimal places.
    /// </summary>
    private static string FormatRewardRiskRatio(Portfolio portfolio)
    {
        const string infinitySign = "\u221E";
        var risk = portfolio.RiskCurrency;
        var reward = portfolio.RewardCurrency;

        if (double.IsPositiveInfinity(reward))
            return double.IsPositiveInfinity(risk) ? "-" : infinitySign;

        if (double.IsPositiveInfinity(risk))
            return 0.0.ToString("F2");

        if (risk == 0)
            return reward != 0 ? infinitySign : "-";

        return (reward / risk).ToString("F2");
    }

    private CheckBox MakeCheckBox(string text) =>
        new()
        {
            Text = text,
            Style = _resources.CustomStyle.CheckBoxStyle,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(5)
        };

    private TextBlock MakeTextBlock(string text) =>
        new()
        {
            Text = text,
            ForegroundColor = Color.Black,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1)
        };

    private XTextBoxDouble MakeTextBox(double defaultValue, int digits = 2)
    {
        var tb = MakeTextBoxDouble(defaultValue, digits: digits, valueUpdatedHandler: (_,_) => {});
        tb.SetCustomStyle(_resources.CustomStyle);
        tb.Width = 85;
        tb.IsReadOnly = true;
        tb.HorizontalAlignment = HorizontalAlignment.Left;
    
        return tb;
    
        // return BestTextBoxFactory.Create<double>
        // {
        //     Text = text;
        //     ForegroundColor = Color.Black,
        //     BackgroundColor = Color.Gray,
        //     Width = 100,
        //     HorizontalAlignment = HorizontalAlignment.Left,
        //     VerticalAlignment = VerticalAlignment.Center,
        //     Margin = new Thickness(1),
        //     IsReadOnly = true
        // };
    }
    
    private XTextBoxString MakeTextBox(string text)
    {
        var tb = MakeTextBoxString(text, valueUpdatedHandler: (_,_) => {});
        tb.SetCustomStyle(_resources.CustomStyle);
        tb.Width = 85;
        tb.IsReadOnly = true;
        tb.HorizontalAlignment = HorizontalAlignment.Left;
    
        return tb;
    
        // return BestTextBoxFactory.Create<string>
        // {
        //     Text = text;
        //     ForegroundColor = Color.Black,
        //     BackgroundColor = Color.Gray,
        //     Width = 100,
        //     HorizontalAlignment = HorizontalAlignment.Left,
        //     VerticalAlignment = VerticalAlignment.Center,
        //     Margin = new Thickness(1),
        //     IsReadOnly = true
        // };
    }

    public IAccount Account => _resources.Account;
    public CustomStyle CustomStyle => _resources.CustomStyle;
    public void Print(object obj)
    {
        _resources.Print(obj);
    }

    public bool InputCalculateUnadjustedPositionSize => _resources.InputCalculateUnadjustedPositionSize;

    public bool InputDarkMode => _resources.InputDarkMode;
    public XTextBoxDouble MakeTextBoxDouble(double defaultValue, int digits, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxDouble(defaultValue, digits, valueUpdatedHandler);
    }

    public XTextBoxString MakeTextBoxString(string defaultValue, EventHandler<ControlValueUpdatedEventArgs<string>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxString(defaultValue, valueUpdatedHandler);
    }

    public Button MakeButton(string text) => 
        _resources.MakeButton(text);

    public Button MakeCostsButton(WindowActive tab) =>
        _resources.MakeCostsButton(tab);
}