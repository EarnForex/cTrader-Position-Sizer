using System;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;
using PositionSizer.XTextBoxControl.ByTypes;

namespace cAlgo.Robots;

public interface ISwapsViewResources
{
    Symbol Symbol { get; }
    IAccount Account { get; }
    CustomStyle CustomStyle { get; }
    bool InputDarkMode { get; }
    double InputFallbackLotSize { get; }
    Button MakeCostsButton(WindowActive tab);
}

public class SwapsView : Button, ISwapsViewResources
{
    // A year has 360 days for the yearly figures and for a swap in percent per year, as in MT5.
    private const int DaysInYear = 360;

    private readonly ISwapsViewResources _resources;
    private readonly XTextBoxString _nominalLong;
    private readonly XTextBoxString _nominalShort;
    private readonly XTextBoxDouble _dailyLongPerLot;
    private readonly XTextBoxDouble _dailyShortPerLot;
    private readonly XTextBoxDouble _dailyLongPerPositionSize;
    private readonly XTextBoxDouble _dailyShortPerPositionSize;
    private readonly TextBlock _currencyPerPositionSizeValueTextBox;
    private readonly XTextBoxDouble _yearlyLongPerLot;
    private readonly XTextBoxDouble _yearlyShortPerLot;
    private readonly XTextBoxDouble _yearlyLongPerPositionSize;
    private readonly XTextBoxDouble _yearlyShortPerPositionSize;
    private readonly TextBlock _currencyPerPositionSizeYearlyValueTextBox;
    private readonly Grid _grid;

    public SwapsView(ISwapsViewResources resources)
    {
        _resources = resources;
        _grid = new Grid();
        _grid.AddColumns(4);
        _grid.AddRows(9);
        Content = _grid;
        Width = 400;
        
        var row = 0;

        var typeTextBlock = MakeTextBlock(Tr.LABEL_TYPE + ":");
        
        _grid.AddChild(typeTextBlock, row, 0);
        
        var typeTextBox = MakeTextBox(SwapTypeText($"{Symbol.SwapCalculationType}"));
        typeTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        typeTextBox.TextAlignment = TextAlignment.Left;
        
        _grid.AddChild(typeTextBox, row, 1, 1, 2);
        
        row++;
        
        var tripleSwapTextBlock = MakeTextBlock(Tr.LABEL_TRIPLE_SWAP + ":");
        
        _grid.AddChild(tripleSwapTextBlock, row, 0);
        
        var tripleSwapTextBox = MakeTextBox(WeekdayText(Symbol.Swap3DaysRollover.ToString()));
        tripleSwapTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        tripleSwapTextBox.TextAlignment = TextAlignment.Left;
        
        _grid.AddChild(tripleSwapTextBox, row, 1, 1, 2);
        
        row++;
        
        var longTextBlock = MakeTextBlock(Tr.BUTTON_LONG);
        
        _grid.AddChild(longTextBlock, row, 1);
        
        var shortTextBlock = MakeTextBlock(Tr.BUTTON_SHORT);
        
        _grid.AddChild(shortTextBlock, row, 2);
        
        row++;
        
        var nominalTextBlock = MakeTextBlock(Tr.LABEL_NOMINAL + ":");
        
        _grid.AddChild(nominalTextBlock, row, 0);
        
        _nominalLong = MakeTextBox(FormatNominal(Symbol.SwapLong));
        
        _grid.AddChild(_nominalLong, row, 1);
        
        _nominalShort = MakeTextBox(FormatNominal(Symbol.SwapShort));
        
        _grid.AddChild(_nominalShort, row, 2);
        
        row++;
        
        var dailyTextBlock = MakeTextBlock(Tr.LABEL_DAILY + ":");
        
        _grid.AddChild(dailyTextBlock, row, 0);
        
        // The figures per lot are filled in Update().
        _dailyLongPerLot = MakeTextBox(0.0);
        
        _grid.AddChild(_dailyLongPerLot, row, 1);
        
        _dailyShortPerLot = MakeTextBox(0.0);
        
        _grid.AddChild(_dailyShortPerLot, row, 2);
        
        var currencyPerLotTextBlock = MakeTextBlock(Account.Asset.Name + " " + Tr.LABEL_PER_LOT);
        
        _grid.AddChild(currencyPerLotTextBlock, row, 3);
        
        row++;
        
        //todo needs MainModel to be updated
        _dailyLongPerPositionSize = MakeTextBox(0.0);
        
        _grid.AddChild(_dailyLongPerPositionSize, row, 1);
        
        _dailyShortPerPositionSize = MakeTextBox(0.0);
        
        _grid.AddChild(_dailyShortPerPositionSize, row, 2);
        
        _currencyPerPositionSizeValueTextBox = MakeTextBlock(Account.Asset.Name + " " + Tr.LABEL_PER_PS + " (N/A)");
        
        _grid.AddChild(_currencyPerPositionSizeValueTextBox, row, 3);
        
        row++;
        
        var yearlyTextBlock = MakeTextBlock(Tr.LABEL_YEARLY + ":");
        
        _grid.AddChild(yearlyTextBlock, row, 0);
        
        _yearlyLongPerLot = MakeTextBox(0.0);
        
        _grid.AddChild(_yearlyLongPerLot, row, 1);
        
        _yearlyShortPerLot = MakeTextBox(0.0);
        
        _grid.AddChild(_yearlyShortPerLot, row, 2);
        
        var currencyPerYearTextBlock = MakeTextBlock(Account.Asset.Name + " " + Tr.LABEL_PER_LOT);
        
        _grid.AddChild(currencyPerYearTextBlock, row, 3);
        
        row++;
        
        //todo needs MainModel to be updated
        _yearlyLongPerPositionSize = MakeTextBox(0);
        
        _grid.AddChild(_yearlyLongPerPositionSize, row, 1);
        
        _yearlyShortPerPositionSize = MakeTextBox(0);
        
        _grid.AddChild(_yearlyShortPerPositionSize, row, 2);
        
        _currencyPerPositionSizeYearlyValueTextBox = MakeTextBlock(Account.Asset.Name + " " + Tr.LABEL_PER_PS + " (N/A)");
        
        _grid.AddChild(_currencyPerPositionSizeYearlyValueTextBox, row, 3);
        
        row++;
        
        //earnforex.com
        var earnForexTextBlock = MakeTextBlock("www.earnforex.com");
        earnForexTextBlock.FontSize = 10;
        earnForexTextBlock.ForegroundColor = InputDarkMode ? Color.LightGreen : Color.Green;
        
        _grid.AddChild(earnForexTextBlock, row, 0, 1, 2);

        // The button of the Costs side panel, at the right of the row of the website address.
        _grid.AddChild(MakeCostsButton(WindowActive.Swaps), row, 2, 1, 2);
        
        for (var i = 0; i < row; i++)
        {
            _grid.Rows[i].SetHeightToAuto();
        }
        
        _grid.Columns[0].SetWidthInPixels(80);
        
        for (var i = 1; i < 4; i++)
        {
            _grid.Columns[i].SetWidthToAuto();
        }
    }

    public void Update(IModel model)
    {
        // A broker can change the swap rates, so the nominal values are refreshed too.
        _nominalLong.SetValueWithoutTriggeringEvent(FormatNominal(Symbol.SwapLong));
        _nominalShort.SetValueWithoutTriggeringEvent(FormatNominal(Symbol.SwapShort));

        // Per lot. Calculated here because a swap in percent follows the price.
        var lotVolume = Symbol.LotSize == 0
            ? InputFallbackLotSize
            : Symbol.LotSize;
        var dailyLongPerLot = DailySwap(Symbol.SwapLong, lotVolume, model.EntryPrice);
        var dailyShortPerLot = DailySwap(Symbol.SwapShort, lotVolume, model.EntryPrice);

        _dailyLongPerLot.SetValueWithoutTriggeringEvent(dailyLongPerLot);
        _dailyShortPerLot.SetValueWithoutTriggeringEvent(dailyShortPerLot);
        _yearlyLongPerLot.SetValueWithoutTriggeringEvent(dailyLongPerLot * DaysInYear);
        _yearlyShortPerLot.SetValueWithoutTriggeringEvent(dailyShortPerLot * DaysInYear);

        // Per position size.
        var dailyLongPerPositionSize = DailySwap(Symbol.SwapLong, model.TradeSize.Volume, model.EntryPrice);
        var dailyShortPerPositionSize = DailySwap(Symbol.SwapShort, model.TradeSize.Volume, model.EntryPrice);

        _dailyLongPerPositionSize.SetValueWithoutTriggeringEvent(dailyLongPerPositionSize);
        _dailyShortPerPositionSize.SetValueWithoutTriggeringEvent(dailyShortPerPositionSize);
        // The position size with the decimal places of the volume step.
        var positionSize = model.TradeSize.Lots.ToString("F" + model.LotsDigits());
        _currencyPerPositionSizeValueTextBox.Text = Account.Asset.Name + " " + Tr.LABEL_PER_PS + " (" + positionSize + ")";

        _yearlyLongPerPositionSize.SetValueWithoutTriggeringEvent(dailyLongPerPositionSize * DaysInYear);
        _yearlyShortPerPositionSize.SetValueWithoutTriggeringEvent(dailyShortPerPositionSize * DaysInYear);
        _currencyPerPositionSizeYearlyValueTextBox.Text = Account.Asset.Name + " " + Tr.LABEL_PER_PS + " (" + positionSize + ")";
    }

    /// <summary>
    /// The swap of one night for a volume in units, in the account currency, by the swap type of the symbol:
    /// - Pips: the swap is a number of pips.
    /// - Points: the swap is a number of points (ticks).
    /// - Percentage: the swap is percent per year of the position's value at the entry price, with 360 days in a year.
    /// </summary>
    /// <param name="swap">Symbol.SwapLong or Symbol.SwapShort</param>
    /// <param name="volume">Volume in units: one lot or the position size.</param>
    /// <param name="price">The entry price of the planned trade.</param>
    private double DailySwap(double swap, double volume, double price)
    {
        // The value of a price move of 1.0 for one unit of volume, in the account currency.
        var unitValue = Symbol.PipSize > 0
            ? Symbol.PipValue / Symbol.PipSize
            : 0;

        switch (Symbol.SwapCalculationType)
        {
            case SymbolSwapCalculationType.Pips:
                return swap * Symbol.PipValue * volume;
            case SymbolSwapCalculationType.Points:
                return swap * Symbol.TickSize * unitValue * volume;
            case SymbolSwapCalculationType.Percentage:
                return swap / 100 / DaysInYear * volume * price * unitValue;
            default:
                return 0;
        }
    }

    /// <summary>Formats the nominal swap with the decimals it has, four at most, as in MT5.</summary>
    private static string FormatNominal(double swap)
    {
        return swap.ToString("F" + Math.Min(4, BotTools.CountDecimals(swap)));
    }

    /// <summary>The swap type in the language of the panel; an unknown name is shown as it comes.</summary>
    private static string SwapTypeText(string name)
    {
        switch (name)
        {
            case "Pips":
                return Tr.LABEL_POINTS;
            case "Points":
                return Tr.CT_SWAP_TYPE_POINTS;
            case "Percentage":
                return Tr.CT_SWAP_TYPE_PERCENTAGE;
            default:
                return name;
        }
    }

    /// <summary>The day of the triple swap in the language of the panel; an unknown name is shown as it comes.</summary>
    private static string WeekdayText(string name)
    {
        switch (name)
        {
            case "Sunday":
                return Tr.EDIT_WEEKDAY_SUNDAY;
            case "Monday":
                return Tr.EDIT_WEEKDAY_MONDAY;
            case "Tuesday":
                return Tr.EDIT_WEEKDAY_TUESDAY;
            case "Wednesday":
                return Tr.EDIT_WEEKDAY_WEDNESDAY;
            case "Thursday":
                return Tr.EDIT_WEEKDAY_THURSDAY;
            case "Friday":
                return Tr.EDIT_WEEKDAY_FRIDAY;
            case "Saturday":
                return Tr.EDIT_WEEKDAY_SATURDAY;
            default:
                return name;
        }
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

    private XTextBoxString MakeTextBox(string value)
    {
        var tb = new XTextBoxString(value);
        tb.SetCustomStyle(CustomStyle);
        //tb.Border.Width = 100;
        tb.IsReadOnly = true;
        tb.IsHitTestVisible = false;
        
        return tb;
        
        // return new TextBox
        // {
        //     Text = text,
        //     ForegroundColor = Color.Black,
        //     BackgroundColor = Color.Gray,
        //     Width = 100,
        //     HorizontalAlignment = HorizontalAlignment.Left,
        //     VerticalAlignment = VerticalAlignment.Center,
        //     Margin = new Thickness(1),
        //     IsReadOnly = true,
        //     IsHitTestVisible = false
        // };
    }
    
    private XTextBoxDouble MakeTextBox(double value)
    {
        var tb = new XTextBoxDouble(value, 2);
        
        tb.SetCustomStyle(CustomStyle);
        tb.IsReadOnly = true;
        tb.IsHitTestVisible = false;
        
        return tb;
        
        // return new TextBox
        // {
        //     Text = text,
        //     ForegroundColor = Color.Black,
        //     BackgroundColor = Color.Gray,
        //     Width = 100,
        //     HorizontalAlignment = HorizontalAlignment.Left,
        //     VerticalAlignment = VerticalAlignment.Center,
        //     Margin = new Thickness(1),
        //     IsReadOnly = true,
        //     IsHitTestVisible = false
        // };
    }

    public Symbol Symbol => _resources.Symbol;
    public IAccount Account => _resources.Account;
    public CustomStyle CustomStyle => _resources.CustomStyle;
    public bool InputDarkMode => _resources.InputDarkMode;
    public double InputFallbackLotSize => _resources.InputFallbackLotSize;
    public Button MakeCostsButton(WindowActive tab) => _resources.MakeCostsButton(tab);
}