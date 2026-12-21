using System;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;
using PositionSizer.XTextBoxControl.ByTypes;
using PositionSizer.XTextBoxControl.ControlValue;

namespace cAlgo.Robots;

public interface IMarginViewResources
{
    IAccount Account { get; }
    Symbol Symbol { get; }
    IModel Model { get; }
    CustomStyle CustomStyle { get; }
    IAssetConverter AssetConverter { get; }
    bool InputShowAdditionalMarginSettings { get; }
    XTextBoxDouble MakeTextBoxDouble(double defaultValue, int digits, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler);
    XTextBoxDoubleNumeric MakeTextBoxDoubleNumeric(double defaultValue, int digits, double changeByFactor, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler);
    XTextBoxInt MakeTextBoxInt(int defaultValue, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler);
    XTextBoxIntNumericUpDown MakeTextBoxIntNumeric(int defaultValue, int changeByFactor, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler);
    XTextBoxString MakeTextBoxString(string defaultValue, EventHandler<ControlValueUpdatedEventArgs<string>> valueUpdatedHandler);
    bool InputDarkMode { get; }
    Button MakeCostsButton(WindowActive tab);
}

public class LeverageDisplayChangedEventArgs : EventArgs
{
    public double Leverage { get; }

    public LeverageDisplayChangedEventArgs(double leverage)
    {
        Leverage = leverage;
    }
}

public class MarginUtilizationBaseChangedEventArgs : EventArgs
{
    public MarginUtilizationBase Base { get; }

    public MarginUtilizationBaseChangedEventArgs(MarginUtilizationBase @base)
    {
        Base = @base;
    }
}

public class MarginView : Button, IMarginViewResources
{
    private const int UtilizationColumnWidth = 85;
    private const int UtilizationTextBoxWriteAreaWidth = UtilizationColumnWidth - 4;
    /// <summary>
    /// Pixel width of N utilization textboxes in adjacent <see cref="UtilizationColumnWidth"/> columns.
    /// Each box is <see cref="UtilizationTextBoxWriteAreaWidth"/> wide and left-aligned, leaving 4 px
    /// slack per column; only the last column's trailing slack is excluded from the combined span.
    /// </summary>
    private const int CombinedTwoUtilizationTextBoxesWidth = UtilizationColumnWidth * 2 - 4;
    private const int CombinedThreeUtilizationTextBoxesWidth = UtilizationColumnWidth * 3 - 4;
    private const int CompactValueColumnWidth = 110;
    private const int CompactTrailingColumnWidth = 130;
    private const int CombinedCompactValueColumnsWidth = CompactValueColumnWidth + CompactTrailingColumnWidth - 4;
    private const int LeverageInfoColumn = 3;
    private const string MarginUtilBaseGroupName = "MarginUtilBase";

    private readonly IMarginViewResources _resources;
    private readonly bool _showAdditionalMarginSettings;

    /// <summary>
    /// Position margin shows the margin that will be used for the calculated position.
    /// Negative value means that the future used margin will be lower than the current
    /// due to lower requirement for margin of the hedged positions.
    /// </summary>
    private readonly XTextBoxDouble _positionMarginTextBox;

    /// <summary>
    /// Future used margin is calculated based on the current used margin and position margin.
    /// </summary>
    private readonly XTextBoxDouble _futureUsedMarginTextBox;

    /// <summary>
    /// Future free margin shows how much free margin you will have left after opening the
    /// calculated position.
    /// </summary>
    private readonly XTextBoxDouble _futureFreeMarginTextBox;
    private readonly TextBlock _futureFreeMarginTextBlock;

    /// <summary>
    /// Maximum position size by margin displays the biggest trade you can take with your currently
    /// available free margin and leverage.
    /// </summary>
    private readonly XTextBoxDouble _maxPositionSizeByMarginTextBox;

    /// <summary>
    /// Custom leverage input lets you set your own leverage
    /// for all the margin calculations done by this expert advisor.
    /// </summary>
    private readonly XTextBoxDouble _customLeverageTextBox;

    /// <summary>"(Symbol = 1:N)": the leverage that the planned position really gets, see Model.SymbolLeverage.</summary>
    private readonly TextBlock _symbolLeverageTextBlock;

    // With "Show Additional Margin Settings": the three portfolio filters and the margins of the current portfolio, the potential portfolio, and the planned position.
    private readonly PortfolioFiltersView _portfolioFilters;
    private readonly XTextBoxDouble _currentPortfolioMarginTextBox;
    private readonly XTextBoxDouble _marginUtilizedCurrentTextBox;
    private readonly XTextBoxDouble _potentialPortfolioMarginTextBox;
    private readonly XTextBoxDouble _marginUtilizedFutureTextBox;
    private readonly XTextBoxDouble _plannedPositionMarginTextBox;
    private readonly XTextBoxDouble _marginUtilizedPositionTextBox;
    private readonly RadioButton _balanceBaseRadioButton;
    private readonly RadioButton _startingBalanceBaseRadioButton;
    private readonly RadioButton _freeMarginBaseRadioButton;
    private readonly TextBlock _baseValueLabelTextBlock;
    private readonly XTextBoxDouble _baseValueTextBox;

    private readonly Grid _grid;
    private bool _isUpdating;

    public event EventHandler<LeverageDisplayChangedEventArgs> LeverageDisplayChanged;
    public event EventHandler<MarginUtilizationBaseChangedEventArgs> MarginUtilizationBaseChanged;
    public event EventHandler<ControlValueUpdatedEventArgs<double>> MubStartingBalanceChanged;
    // The three portfolio filters: the same events as those of the Risk tab.
    public event EventHandler<IncludeOrdersModeChangedEventArgs> IncludeOrdersModeChanged;
    public event EventHandler<IncludeSymbolsModeChangedEventArgs> IncludeSymbolsModeChanged;
    public event EventHandler<IncludeDirectionsModeChangedEventArgs> IncludeDirectionsModeChanged;

    public MarginView(IMarginViewResources resources)
    {
        _resources = resources;
        _showAdditionalMarginSettings = resources.InputShowAdditionalMarginSettings;
        _grid = new Grid();
        Content = _grid;

        var columnCount = _showAdditionalMarginSettings ? 5 : 4;
        var rowCount = _showAdditionalMarginSettings ? 16 : 7;

        _grid.AddColumns(columnCount);
        _grid.AddRows(rowCount);
        Width = 400;

        var row = 0;

        var positionMarginTextBlock = MakeTextBlock(Tr.LABEL_POSITION_MARGIN + ":");

        _grid.AddChild(positionMarginTextBlock, row, 0, 1, 2);

        _positionMarginTextBox = new XTextBoxDouble(0, 2);
        _positionMarginTextBox.SetCustomStyle(CustomStyle);
        _positionMarginTextBox.IsReadOnly = true;
        _positionMarginTextBox.ChangeWriteAreaWidth(
            _showAdditionalMarginSettings ? CombinedThreeUtilizationTextBoxesWidth : CombinedCompactValueColumnsWidth);
        _positionMarginTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        _positionMarginTextBox.TextAlignment = TextAlignment.Right;

        _grid.AddChild(_positionMarginTextBox, row, 2, 1, columnCount - 2);

        row++;

        var futureUsedMarginTextBlock = MakeTextBlock(Tr.LABEL_FUTURE_USED_MARGIN + ":");

        _grid.AddChild(futureUsedMarginTextBlock, row, 0, 1, 2);

        _futureUsedMarginTextBox = new XTextBoxDouble(0, 2);
        _futureUsedMarginTextBox.SetCustomStyle(CustomStyle);
        _futureUsedMarginTextBox.IsReadOnly = true;
        _futureUsedMarginTextBox.ChangeWriteAreaWidth(
            _showAdditionalMarginSettings ? CombinedThreeUtilizationTextBoxesWidth : CombinedCompactValueColumnsWidth);
        _futureUsedMarginTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        _futureUsedMarginTextBox.TextAlignment = TextAlignment.Right;

        _grid.AddChild(_futureUsedMarginTextBox, row, 2, 1, columnCount - 2);

        row++;

        _futureFreeMarginTextBlock = MakeTextBlock(Tr.LABEL_FUTURE_FREE_MARGIN + ":");

        _grid.AddChild(_futureFreeMarginTextBlock, row, 0, 1, 2);

        _futureFreeMarginTextBox = new XTextBoxDouble(0, 2);
        _futureFreeMarginTextBox.SetCustomStyle(CustomStyle);
        _futureFreeMarginTextBox.IsReadOnly = true;
        _futureFreeMarginTextBox.ChangeWriteAreaWidth(
            _showAdditionalMarginSettings ? CombinedThreeUtilizationTextBoxesWidth : CombinedCompactValueColumnsWidth);
        _futureFreeMarginTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        _futureFreeMarginTextBox.TextAlignment = TextAlignment.Right;

        _grid.AddChild(_futureFreeMarginTextBox, row, 2, 1, columnCount - 2);

        row++;

        var customLeverageTextBlock = MakeTextBlock(Tr.LABEL_CUSTOM_LEVERAGE + " = 1:");

        _grid.AddChild(customLeverageTextBlock, row, 0, 1, 2);

        _customLeverageTextBox = MakeTextBoxDouble(0, 2, OnCustomLeverageTextBoxOnTextUpdatedAndValid);
        _customLeverageTextBox.ChangeWriteAreaWidth(UtilizationTextBoxWriteAreaWidth);
        _customLeverageTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        _customLeverageTextBox.VerticalAlignment = VerticalAlignment.Center;

        _grid.AddChild(_customLeverageTextBox, row, 2, 1, _showAdditionalMarginSettings ? 2 : 1);

        var defaultLeverageTextBlock = MakeTextBlock("(" + Tr.LABEL_DEFAULT + " = 1:" + Account.PreciseLeverage + ")");

        defaultLeverageTextBlock.Margin = new Thickness(0, 0, 0, 0);

        // This text and the symbol leverage text in the next row span to the right edge of the tab.
        var leverageInfoColumnSpan = columnCount - LeverageInfoColumn;

        _grid.AddChild(defaultLeverageTextBlock, row, LeverageInfoColumn, 1, leverageInfoColumnSpan);

        row++;

        // Filled in Update() from the margin of the planned position.
        _symbolLeverageTextBlock = MakeTextBlock("(" + Tr.LABEL_SYMBOL + " = 1:?)");

        _symbolLeverageTextBlock.Margin = new Thickness(0, 0, 0, 0);

        _grid.AddChild(_symbolLeverageTextBlock, row, LeverageInfoColumn, 1, leverageInfoColumnSpan);

        row++;

        var maxPositionSizeByMargin = MakeTextBlock(Tr.LABEL_MAX_PS_BY_MARGIN + ":");

        _grid.AddChild(maxPositionSizeByMargin, row, 0, 1, 2);

        _maxPositionSizeByMarginTextBox = MakeTextBoxDouble(0, Model.LotsDigits(), (_, _) => { });
        _maxPositionSizeByMarginTextBox.SetCustomStyle(CustomStyle);
        // The figure is calculated, not an input, as in MT5.
        _maxPositionSizeByMarginTextBox.IsReadOnly = true;
        _maxPositionSizeByMarginTextBox.ChangeWriteAreaWidth(UtilizationTextBoxWriteAreaWidth);
        _maxPositionSizeByMarginTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        _maxPositionSizeByMarginTextBox.TextAlignment = TextAlignment.Right;

        _grid.AddChild(_maxPositionSizeByMarginTextBox, row, 2, 1, _showAdditionalMarginSettings ? 2 : 1);

        row++;

        if (_showAdditionalMarginSettings)
        {
            // The three filters of the Risk tab, as in MT5 since 3.17.
            // They decide which positions and pending orders the two portfolio figures are calculated from.
            _portfolioFilters = new PortfolioFiltersView("Margin", CustomStyle, UtilizationColumnWidth);
            _portfolioFilters.IncludeOrdersModeChanged += (_, e) => IncludeOrdersModeChanged?.Invoke(this, e);
            _portfolioFilters.IncludeSymbolsModeChanged += (_, e) => IncludeSymbolsModeChanged?.Invoke(this, e);
            _portfolioFilters.IncludeDirectionsModeChanged += (_, e) => IncludeDirectionsModeChanged?.Invoke(this, e);
            _portfolioFilters.AddTo(_grid, row, 0, 2, 2, 3);
            _portfolioFilters.Update(Model);

            row += 3;

            // Then three rows, each with an amount in the account currency and its percentage of the base.
            var marginCurrencyHeaderTextBlock = MakeTextBlock(Tr.TAB_BUTTON_MARGIN + " " + Account.Asset.Name);
            marginCurrencyHeaderTextBlock.HorizontalAlignment = HorizontalAlignment.Center;
            _grid.AddChild(marginCurrencyHeaderTextBlock, row, 2);

            var marginPercentageHeaderTextBlock = MakeTextBlock(Tr.TAB_BUTTON_MARGIN + " %");
            marginPercentageHeaderTextBlock.HorizontalAlignment = HorizontalAlignment.Center;
            _grid.AddChild(marginPercentageHeaderTextBlock, row, 3);

            row++;

            // The maximum margin that the filtered positions and pending orders can need, see Model.CalculatePortfolioMargin().
            var currentPortfolioTextBlock = MakeTextBlock(Tr.LABEL_CURRENT_PORTFOLIO + ":");
            _grid.AddChild(currentPortfolioTextBlock, row, 0, 1, 2);

            _currentPortfolioMarginTextBox = MakeMarginAmountTextBox();
            _grid.AddChild(_currentPortfolioMarginTextBox, row, 2);

            _marginUtilizedCurrentTextBox = MakeUtilizationTextBox();
            _grid.AddChild(_marginUtilizedCurrentTextBox, row, 3);

            row++;

            // The same with the planned position.
            var potentialPortfolioTextBlock = MakeTextBlock(Tr.LABEL_POTENTIAL_PORTFOLIO + ":");
            _grid.AddChild(potentialPortfolioTextBlock, row, 0, 1, 2);

            _potentialPortfolioMarginTextBox = MakeMarginAmountTextBox();
            _grid.AddChild(_potentialPortfolioMarginTextBox, row, 2);

            _marginUtilizedFutureTextBox = MakeUtilizationTextBox();
            _grid.AddChild(_marginUtilizedFutureTextBox, row, 3);

            row++;

            // The planned position alone, see Model.PlannedPositionMargin().
            var plannedPositionTextBlock = MakeTextBlock(Tr.LABEL_PLANNED_POSITION + ":");
            _grid.AddChild(plannedPositionTextBlock, row, 0, 1, 2);

            _plannedPositionMarginTextBox = MakeMarginAmountTextBox();
            _grid.AddChild(_plannedPositionMarginTextBox, row, 2);

            _marginUtilizedPositionTextBox = MakeUtilizationTextBox();
            _grid.AddChild(_marginUtilizedPositionTextBox, row, 3);

            row++;

            var baseTextBlock = MakeTextBlock(Tr.LABEL_MU_BASE + ":");
            _grid.AddChild(baseTextBlock, row, 0, 1, 2);

            _balanceBaseRadioButton = MakeBaseRadioButton(Tr.RGP_MU_BALANCE, MarginUtilizationBase.Balance);
            _startingBalanceBaseRadioButton = MakeBaseRadioButton(Tr.RGP_MU_STARTING_BALANCE, MarginUtilizationBase.StartingBalance);
            _freeMarginBaseRadioButton = MakeBaseRadioButton(Tr.RGP_MU_FREE_MARGIN, MarginUtilizationBase.FreeMargin);

            var baseRadioPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            baseRadioPanel.AddChild(_balanceBaseRadioButton);
            baseRadioPanel.AddChild(_startingBalanceBaseRadioButton);
            baseRadioPanel.AddChild(_freeMarginBaseRadioButton);

            _grid.AddChild(baseRadioPanel, row, 2, 1, 3);

            row++;

            _baseValueLabelTextBlock = MakeTextBlock(Tr.LABEL_MU_BASE_CURRENCY + ", " + Account.Asset.Name + ":");
            _grid.AddChild(_baseValueLabelTextBlock, row, 0, 1, 2);

            _baseValueTextBox = MakeTextBoxDouble(0, Account.Asset.Digits, OnBaseValueTextBoxOnTextUpdatedAndValid);
            _baseValueTextBox.SetCustomStyle(CustomStyle);
            _baseValueTextBox.ChangeWriteAreaWidth(CombinedTwoUtilizationTextBoxesWidth);
            _baseValueTextBox.HorizontalAlignment = HorizontalAlignment.Left;
            _baseValueTextBox.TextAlignment = TextAlignment.Right;

            _grid.AddChild(_baseValueTextBox, row, 2, 1, 2);

            row++;
        }
        else
        {
            _portfolioFilters = null;
            _currentPortfolioMarginTextBox = null;
            _marginUtilizedCurrentTextBox = null;
            _potentialPortfolioMarginTextBox = null;
            _marginUtilizedFutureTextBox = null;
            _plannedPositionMarginTextBox = null;
            _marginUtilizedPositionTextBox = null;
            _balanceBaseRadioButton = null;
            _startingBalanceBaseRadioButton = null;
            _freeMarginBaseRadioButton = null;
            _baseValueLabelTextBlock = null;
            _baseValueTextBox = null;
        }

        var earnForexTextBlock = MakeTextBlock("www.earnforex.com");
        earnForexTextBlock.FontSize = 10;
        earnForexTextBlock.ForegroundColor = InputDarkMode ? Color.LightGreen : Color.Green;

        _grid.AddChild(earnForexTextBlock, row, 0);

        // The button of the Costs side panel, at the right of the row of the website address.
        _grid.AddChild(MakeCostsButton(WindowActive.Margin), row, 2, 1, columnCount - 2);

        for (var i = 0; i < row; i++)
            _grid.Rows[i].SetHeightInPixels(28);

        _grid.Columns[0].SetWidthInPixels(100);
        _grid.Columns[1].SetWidthInPixels(25);

        if (_showAdditionalMarginSettings)
        {
            _grid.Columns[2].SetWidthInPixels(UtilizationColumnWidth);
            _grid.Columns[3].SetWidthInPixels(UtilizationColumnWidth);
            _grid.Columns[4].SetWidthInPixels(UtilizationColumnWidth);
        }
        else
        {
            _grid.Columns[2].SetWidthInPixels(CompactValueColumnWidth);
            _grid.Columns[3].SetWidthInPixels(CompactTrailingColumnWidth);
        }
    }

    private XTextBoxDouble MakeUtilizationTextBox()
    {
        var textBox = MakeTextBoxDouble(0, 2, (_, _) => { });
        textBox.SetCustomStyle(CustomStyle);
        textBox.IsReadOnly = true;
        textBox.ChangeWriteAreaWidth(UtilizationTextBoxWriteAreaWidth);
        textBox.HorizontalAlignment = HorizontalAlignment.Left;
        textBox.TextAlignment = TextAlignment.Right;
        return textBox;
    }

    /// <summary>A field for a margin in the account currency, as wide as the percentage field next to it.</summary>
    private XTextBoxDouble MakeMarginAmountTextBox()
    {
        var textBox = MakeTextBoxDouble(0, Account.Asset.Digits, (_, _) => { });
        textBox.SetCustomStyle(CustomStyle);
        textBox.IsReadOnly = true;
        textBox.ChangeWriteAreaWidth(UtilizationTextBoxWriteAreaWidth);
        textBox.HorizontalAlignment = HorizontalAlignment.Left;
        textBox.TextAlignment = TextAlignment.Right;
        return textBox;
    }

    private RadioButton MakeBaseRadioButton(string text, MarginUtilizationBase baseMode)
    {
        var radioButton = new RadioButton
        {
            Text = text,
            GroupName = MarginUtilBaseGroupName,
            FontSize = 10,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Style = CustomStyle.CheckBoxStyle
        };

        radioButton.Checked += _ =>
        {
            if (_isUpdating || radioButton.IsChecked != true)
                return;

            MarginUtilizationBaseChanged?.Invoke(this, new MarginUtilizationBaseChangedEventArgs(baseMode));
        };

        return radioButton;
    }

    private void OnCustomLeverageTextBoxOnTextUpdatedAndValid(object sender, ControlValueUpdatedEventArgs<double> args)
    {
        LeverageDisplayChanged?.Invoke(this, new LeverageDisplayChangedEventArgs(args.Value));
    }

    private void OnBaseValueTextBoxOnTextUpdatedAndValid(object sender, ControlValueUpdatedEventArgs<double> args)
    {
        MubStartingBalanceChanged?.Invoke(this, args);
    }

    public void Update(IModel model)
    {
        _isUpdating = true;

        try
        {
            _customLeverageTextBox.SetValueWithoutTriggeringEvent(model.CustomLeverage);
            _positionMarginTextBox.SetValueWithoutTriggeringEvent(model.PositionMargin);
            _futureUsedMarginTextBox.SetValueWithoutTriggeringEvent(model.FutureUsedMargin);

            _futureFreeMarginTextBox.SetValueWithoutTriggeringEvent(model.FutureFreeMargin);
            _futureFreeMarginTextBlock.ForegroundColor = model.FutureFreeMargin >= 0 ? Color.Black : Color.Red;
            _futureFreeMarginTextBox.ForegroundColor = model.FutureFreeMargin >= 0 ? Color.Black : Color.Red;

            _maxPositionSizeByMarginTextBox.SetValueWithoutTriggeringEvent(model.MaxPositionSizeByMargin);

            if (model.SymbolLeverage > 0)
                _symbolLeverageTextBlock.Text = "(" + Tr.LABEL_SYMBOL + " = 1:" + FormatLeverage(model.SymbolLeverage) + ")";

            if (!_showAdditionalMarginSettings)
                return;

            _portfolioFilters.Update(model);

            // The two portfolio rows show the last calculation of the presenter (PositionSizer.IsPortfolioMarginShown).
            _currentPortfolioMarginTextBox.SetValueWithoutTriggeringEvent(model.GetPortfolioMargin());
            _marginUtilizedCurrentTextBox.SetValueWithoutTriggeringEvent(model.MarginUtilizedCurrent);
            _potentialPortfolioMarginTextBox.SetValueWithoutTriggeringEvent(model.GetPotentialPortfolioMargin());
            _marginUtilizedFutureTextBox.SetValueWithoutTriggeringEvent(model.MarginUtilizedFuture);
            _plannedPositionMarginTextBox.SetValueWithoutTriggeringEvent(model.PlannedPositionMargin());
            _marginUtilizedPositionTextBox.SetValueWithoutTriggeringEvent(model.MarginUtilizedPosition);

            SyncBaseRadioButtons(model.MarginUtilizationBase);
            UpdateBaseValueControls(model);
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void SyncBaseRadioButtons(MarginUtilizationBase selectedBase)
    {
        _balanceBaseRadioButton.IsChecked = selectedBase == MarginUtilizationBase.Balance;
        _startingBalanceBaseRadioButton.IsChecked = selectedBase == MarginUtilizationBase.StartingBalance;
        _freeMarginBaseRadioButton.IsChecked = selectedBase == MarginUtilizationBase.FreeMargin;
    }

    private void UpdateBaseValueControls(IModel model)
    {
        _baseValueLabelTextBlock.Text = Tr.LABEL_MU_BASE_CURRENCY + ", " + Account.Asset.Name + ":";

        var isStartingBalance = model.MarginUtilizationBase == MarginUtilizationBase.StartingBalance;
        _baseValueTextBox.IsReadOnly = !isStartingBalance;

        if (isStartingBalance)
            _baseValueTextBox.SetValueWithoutTriggeringEvent(model.MubStartingBalance);
        else
            _baseValueTextBox.SetValueWithoutTriggeringEvent(model.MarginUtilizationBaseValue);
    }

    /// <summary>Formats the leverage: no decimals when they are less than 1% of the value, otherwise two at most.</summary>
    private static string FormatLeverage(double leverage)
    {
        var rounded = Math.Round(leverage);

        return Math.Abs(leverage - rounded) / leverage < 0.01
            ? rounded.ToString("F0")
            : leverage.ToString("0.##");
    }

    private TextBlock MakeTextBlock(string text) =>
        new()
        {
            Text = text,
            ForegroundColor = Color.Black,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1)
        };

    public IAccount Account => _resources.Account;
    public Symbol Symbol => _resources.Symbol;
    public IModel Model => _resources.Model;
    public CustomStyle CustomStyle => _resources.CustomStyle;
    public IAssetConverter AssetConverter => _resources.AssetConverter;
    public bool InputShowAdditionalMarginSettings => _resources.InputShowAdditionalMarginSettings;

    public XTextBoxDouble MakeTextBoxDouble(double defaultValue, int digits, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxDouble(defaultValue, digits, valueUpdatedHandler);
    }

    public XTextBoxDoubleNumeric MakeTextBoxDoubleNumeric(double defaultValue, int digits, double changeByFactor, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxDoubleNumeric(defaultValue, digits, changeByFactor, valueUpdatedHandler);
    }

    public XTextBoxInt MakeTextBoxInt(int defaultValue, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxInt(defaultValue, valueUpdatedHandler);
    }

    public XTextBoxIntNumericUpDown MakeTextBoxIntNumeric(int defaultValue, int changeByFactor, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxIntNumeric(defaultValue, changeByFactor, valueUpdatedHandler);
    }

    public XTextBoxString MakeTextBoxString(string defaultValue, EventHandler<ControlValueUpdatedEventArgs<string>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxString(defaultValue, valueUpdatedHandler);
    }

    public bool InputDarkMode => _resources.InputDarkMode;

    public Button MakeCostsButton(WindowActive tab) => _resources.MakeCostsButton(tab);

    public void TrySaveTextBoxesContent()
    {
        _customLeverageTextBox.TryValidateText();

        if (_showAdditionalMarginSettings && _baseValueTextBox is { IsReadOnly: false })
            _baseValueTextBox.TryValidateText();
    }
}
