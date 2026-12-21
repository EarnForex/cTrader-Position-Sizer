using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;
using PositionSizer.XTextBoxControl.ByTypes;

namespace cAlgo.Robots;

public interface ICostsViewResources
{
    Symbol Symbol { get; }
    IAccount Account { get; }
    CustomStyle CustomStyle { get; }
}

/// <summary>
/// The Costs side panel, as in MT5: the spread and commission costs of the planned position.
/// All fields are read-only; the figures come from Model.CalculateCosts().
/// Every width and height is set in pixels, so SetupWindowView knows the size of the panel without measuring.
/// </summary>
public sealed class CostsView : Grid
{
    // The frame around the area, as wide as in MT5.
    private const int FrameWidth = 2;
    // The space between the frame and the rows and columns.
    private const int InnerMargin = 8;
    // The names of the rows; the names of the percentages span the next column too.
    private const int LabelColumnWidth = 100;
    // A field is 100 wide, with a margin of 1 at each side.
    private const int ValueColumnWidth = 102;
    private const int AreaWidth = InnerMargin + LabelColumnWidth + ValueColumnWidth * 2 + InnerMargin;
    // The row of the column headers.
    private const int HeaderRowHeight = 20;
    // A field is 26 high, with a margin of 1 above and below.
    private const int FieldRowHeight = 28;

    // The columns of the area. The first and the last one are side spacing.
    private const int LabelColumn = 1;
    private const int PerLotColumn = 2;
    private const int PerPositionSizeColumn = 3;
    private const int AreaColumnCount = 5;

    // The rows of the area. The first and the last one are top and bottom spacing.
    private const int HeaderRow = 1;
    private const int SpreadPipsRow = 2;
    private const int SpreadRow = 3;
    private const int CommissionRow = 4;
    private const int TotalRow = 5;
    private const int OfRewardRow = 6;
    private const int OfRiskRow = 7;
    private const int OfAccountRow = 8;
    private const int OfMarginRow = 9;
    private const int AreaRowCount = 11;

    private readonly ICostsViewResources _resources;
    private readonly Grid _grid;
    private readonly TextBlock _perPositionSizeTextBlock;
    private readonly XTextBoxDouble _spreadPips;
    private readonly XTextBoxDouble _spreadPerLot;
    private readonly XTextBoxDouble _spreadPerPositionSize;
    private readonly XTextBoxDouble _commissionPerLot;
    private readonly XTextBoxDouble _commissionPerPositionSize;
    private readonly XTextBoxDouble _totalPerLot;
    private readonly XTextBoxDouble _totalPerPositionSize;
    private readonly TextBlock _ofRewardTextBlock;
    private readonly XTextBoxString _ofReward;
    private readonly XTextBoxString _ofRisk;
    private readonly XTextBoxString _ofAccount;
    private readonly XTextBoxString _ofMargin;
    // Whether the reward row is shown, see ShowRewardRow().
    private bool _rewardRowShown = true;

    /// <summary>The width of the panel in pixels.</summary>
    public int PanelWidth => AreaWidth + FrameWidth * 2;

    /// <summary>The height of the panel in pixels; one row less while the reward row is hidden.</summary>
    public int PanelHeight { get; private set; }

    public CostsView(ICostsViewResources resources)
    {
        _resources = resources;

        // The frame: this grid, with the area as its only cell.
        AddRow();
        AddColumn();
        BackgroundColor = Color.Gray;
        Width = PanelWidth;

        _grid = new Grid
        {
            // The color of the tabs, in the light or the dark mode.
            BackgroundColor = (Color)CustomStyle.BackgroundStyle.Get(ControlProperty.BackgroundColor),
            Margin = FrameWidth,
            Width = AreaWidth
        };

        _grid.AddColumns(AreaColumnCount);
        _grid.AddRows(AreaRowCount);
        AddChild(_grid, 0, 0);

        _grid.Columns[0].SetWidthInPixels(InnerMargin);
        _grid.Columns[LabelColumn].SetWidthInPixels(LabelColumnWidth);
        _grid.Columns[PerLotColumn].SetWidthInPixels(ValueColumnWidth);
        _grid.Columns[PerPositionSizeColumn].SetWidthInPixels(ValueColumnWidth);
        _grid.Columns[AreaColumnCount - 1].SetWidthInPixels(InnerMargin);

        _grid.Rows[0].SetHeightInPixels(InnerMargin);
        _grid.Rows[HeaderRow].SetHeightInPixels(HeaderRowHeight);

        for (var row = SpreadPipsRow; row <= OfMarginRow; row++)
            _grid.Rows[row].SetHeightInPixels(FieldRowHeight);

        _grid.Rows[AreaRowCount - 1].SetHeightInPixels(InnerMargin);

        // The headers of the two figure columns.
        // The second one gets the position size in Update().
        _grid.AddChild(MakeTextBlock(Tr.LABEL_COSTS_PER_LOT), HeaderRow, PerLotColumn);

        _perPositionSizeTextBlock = MakeTextBlock(Tr.LABEL_COSTS_PER_PS);
        _grid.AddChild(_perPositionSizeTextBlock, HeaderRow, PerPositionSizeColumn, 1, 2);

        // The spread in pips, with the decimal places of the spread in the caption.
        _grid.AddChild(MakeTextBlock(Tr.LABEL_SPREAD + ", " + Tr.LABEL_TAKEPROFIT_MULTIPLE_POINTS + ":"), SpreadPipsRow, LabelColumn);

        _spreadPips = MakeFigureBox(Symbol.PipDistanceDigits());
        _grid.AddChild(_spreadPips, SpreadPipsRow, PerLotColumn);

        // Money, with the decimal places of the account currency.
        var currency = Account.Asset.Name;
        var digits = Account.Asset.Digits;

        _grid.AddChild(MakeTextBlock(Tr.LABEL_SPREAD + ", " + currency + ":"), SpreadRow, LabelColumn);

        _spreadPerLot = MakeFigureBox(digits);
        _grid.AddChild(_spreadPerLot, SpreadRow, PerLotColumn);

        _spreadPerPositionSize = MakeFigureBox(digits);
        _grid.AddChild(_spreadPerPositionSize, SpreadRow, PerPositionSizeColumn);

        _grid.AddChild(MakeTextBlock(Tr.LABEL_COSTS_COMMISSION + ", " + currency + ":"), CommissionRow, LabelColumn);

        _commissionPerLot = MakeFigureBox(digits);
        _grid.AddChild(_commissionPerLot, CommissionRow, PerLotColumn);

        _commissionPerPositionSize = MakeFigureBox(digits);
        _grid.AddChild(_commissionPerPositionSize, CommissionRow, PerPositionSizeColumn);

        _grid.AddChild(MakeTextBlock(Tr.LABEL_TOTAL_COSTS + ", " + currency + ":"), TotalRow, LabelColumn);

        _totalPerLot = MakeFigureBox(digits);
        _grid.AddChild(_totalPerLot, TotalRow, PerLotColumn);

        _totalPerPositionSize = MakeFigureBox(digits);
        _grid.AddChild(_totalPerPositionSize, TotalRow, PerPositionSizeColumn);

        // The total costs of the position size as percentages.
        // The label of such a row spans the first two columns.
        _ofRewardTextBlock = MakeTextBlock(Tr.LABEL_COSTS_OF_REWARD + ":");
        _grid.AddChild(_ofRewardTextBlock, OfRewardRow, LabelColumn, 1, 2);

        _ofReward = MakePercentageBox();
        _grid.AddChild(_ofReward, OfRewardRow, PerPositionSizeColumn);

        _grid.AddChild(MakeTextBlock(Tr.LABEL_COSTS_OF_RISK + ":"), OfRiskRow, LabelColumn, 1, 2);

        _ofRisk = MakePercentageBox();
        _grid.AddChild(_ofRisk, OfRiskRow, PerPositionSizeColumn);

        _grid.AddChild(MakeTextBlock(Tr.LABEL_COSTS_OF_ACCOUNT + ":"), OfAccountRow, LabelColumn, 1, 2);

        _ofAccount = MakePercentageBox();
        _grid.AddChild(_ofAccount, OfAccountRow, PerPositionSizeColumn);

        _grid.AddChild(MakeTextBlock(Tr.LABEL_COSTS_OF_MARGIN + ":"), OfMarginRow, LabelColumn, 1, 2);

        _ofMargin = MakePercentageBox();
        _grid.AddChild(_ofMargin, OfMarginRow, PerPositionSizeColumn);

        ApplyHeight();
    }

    /// <summary>Fills the fields with the figures of Model.CalculateCosts().</summary>
    public void Update(IModel model)
    {
        var costs = model.CalculateCosts();

        // The position size with the decimal places of the volume step.
        var positionSize = costs.PositionSize.ToString("F" + model.LotsDigits());
        _perPositionSizeTextBlock.Text = Tr.LABEL_COSTS_PER_PS + " (" + positionSize + ")";

        _spreadPips.SetValueWithoutTriggeringEvent(costs.SpreadPips);
        _spreadPerLot.SetValueWithoutTriggeringEvent(costs.SpreadPerLot);
        _spreadPerPositionSize.SetValueWithoutTriggeringEvent(costs.SpreadPerPositionSize);
        _commissionPerLot.SetValueWithoutTriggeringEvent(costs.CommissionPerLot);
        _commissionPerPositionSize.SetValueWithoutTriggeringEvent(costs.CommissionPerPositionSize);
        _totalPerLot.SetValueWithoutTriggeringEvent(costs.TotalPerLot);
        _totalPerPositionSize.SetValueWithoutTriggeringEvent(costs.TotalPerPositionSize);

        _ofReward.SetValueWithoutTriggeringEvent(PercentageText(costs.PercentageOf(costs.Reward)));
        _ofRisk.SetValueWithoutTriggeringEvent(PercentageText(costs.PercentageOf(costs.Risk)));
        _ofAccount.SetValueWithoutTriggeringEvent(PercentageText(costs.PercentageOf(costs.AccountSizeValue)));
        _ofMargin.SetValueWithoutTriggeringEvent(PercentageText(costs.PercentageOf(costs.Margin)));

        // The reward row is shown only while there is a reward, as in MT5.
        ShowRewardRow(costs.Reward > 0);
    }

    /// <summary>Shows or hides the "Total costs as % of Reward" row and adjusts the height of the panel.</summary>
    private void ShowRewardRow(bool show)
    {
        if (_rewardRowShown == show)
            return;

        _rewardRowShown = show;
        _ofRewardTextBlock.IsVisible = show;
        _ofReward.IsVisible = show;
        _grid.Rows[OfRewardRow].SetHeightInPixels(show ? FieldRowHeight : 0);

        ApplyHeight();
    }

    /// <summary>Sets the height of the area and of the panel.</summary>
    private void ApplyHeight()
    {
        var fieldRows = OfMarginRow - SpreadPipsRow + 1;

        if (!_rewardRowShown)
            fieldRows--;

        var areaHeight = InnerMargin + HeaderRowHeight + fieldRows * FieldRowHeight + InnerMargin;

        PanelHeight = areaHeight + FrameWidth * 2;
        _grid.Height = areaHeight;
        Height = PanelHeight;
    }

    /// <summary>Formats a percentage with two decimal places; empty when there is none.</summary>
    private static string PercentageText(double? percentage)
    {
        return percentage.HasValue
            ? percentage.Value.ToString("F2")
            : string.Empty;
    }

    private static TextBlock MakeTextBlock(string text) =>
        new()
        {
            Text = text,
            ForegroundColor = Color.Black,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1)
        };

    /// <summary>A read-only field for a figure.</summary>
    private XTextBoxDouble MakeFigureBox(int digits)
    {
        var tb = new XTextBoxDouble(0, digits);
        tb.SetCustomStyle(CustomStyle);
        tb.IsReadOnly = true;
        tb.IsHitTestVisible = false;

        return tb;
    }

    /// <summary>A read-only field for a percentage; it holds a text, so it can be empty.</summary>
    private XTextBoxString MakePercentageBox()
    {
        var tb = new XTextBoxString(string.Empty);
        tb.SetCustomStyle(CustomStyle);
        tb.IsReadOnly = true;
        tb.IsHitTestVisible = false;

        return tb;
    }

    private Symbol Symbol => _resources.Symbol;
    private IAccount Account => _resources.Account;
    private CustomStyle CustomStyle => _resources.CustomStyle;
}
