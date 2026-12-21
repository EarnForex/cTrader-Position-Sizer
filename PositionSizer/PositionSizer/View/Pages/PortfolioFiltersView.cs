using System;
using cAlgo.API;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public class IncludeOrdersModeChangedEventArgs : EventArgs
{
    public IncludeOrdersMode Mode { get; }

    public IncludeOrdersModeChangedEventArgs(IncludeOrdersMode mode)
    {
        Mode = mode;
    }
}

public class IncludeSymbolsModeChangedEventArgs : EventArgs
{
    public IncludeSymbolsMode Mode { get; }

    public IncludeSymbolsModeChangedEventArgs(IncludeSymbolsMode mode)
    {
        Mode = mode;
    }
}

public class IncludeDirectionsModeChangedEventArgs : EventArgs
{
    public IncludeDirectionsMode Mode { get; }

    public IncludeDirectionsModeChangedEventArgs(IncludeDirectionsMode mode)
    {
        Mode = mode;
    }
}

/// <summary>
/// The three portfolio filters as rows of radio buttons, as in MT5 since 3.17.
/// "Include Orders": All, Open, Pending; "Include Symbols": All, Current, Other; "Include": All, Buy, Sell.
/// The Risk tab and the Margin tab each have a set; both show and change the same settings of the model.
/// Not a control itself: it puts its controls into the grid of a tab, see AddTo().
/// </summary>
public class PortfolioFiltersView
{
    // The settings in the order of their buttons, as in MT5.
    private static readonly IncludeOrdersMode[] OrdersModes = { IncludeOrdersMode.All, IncludeOrdersMode.PositionsOnly, IncludeOrdersMode.PendingOnly };
    private static readonly IncludeSymbolsMode[] SymbolsModes = { IncludeSymbolsMode.All, IncludeSymbolsMode.CurrentOnly, IncludeSymbolsMode.OthersOnly };
    private static readonly IncludeDirectionsMode[] DirectionsModes = { IncludeDirectionsMode.AllDirections, IncludeDirectionsMode.LongOnly, IncludeDirectionsMode.ShortOnly };

    // As high as the rows of the Margin tab.
    private const int RowHeight = 28;

    private readonly CustomStyle _customStyle;
    // All buttons have the same width, so that the buttons of the three rows stand in columns.
    private readonly int _buttonWidth;
    private readonly RadioButton[] _ordersButtons;
    private readonly RadioButton[] _symbolsButtons;
    private readonly RadioButton[] _directionsButtons;
    // True while Update() sets the buttons.
    private bool _isUpdating;

    public event EventHandler<IncludeOrdersModeChangedEventArgs> IncludeOrdersModeChanged;
    public event EventHandler<IncludeSymbolsModeChangedEventArgs> IncludeSymbolsModeChanged;
    public event EventHandler<IncludeDirectionsModeChangedEventArgs> IncludeDirectionsModeChanged;

    /// <param name="groupNamePrefix">The prefix for the names of the three radio button groups; every set needs its own.</param>
    /// <param name="customStyle">The styles of the panel.</param>
    /// <param name="buttonWidth">The width of every radio button, in pixels.</param>
    public PortfolioFiltersView(string groupNamePrefix, CustomStyle customStyle, int buttonWidth)
    {
        _customStyle = customStyle;
        _buttonWidth = buttonWidth;

        _ordersButtons = MakeButtons(groupNamePrefix + "IncludeOrders", Tr.BUTTON_INCLUDE_ORDERS_ALL, Tr.BUTTON_INCLUDE_ORDERS_OPEN, Tr.BUTTON_INCLUDE_ORDERS_PENDING);
        _symbolsButtons = MakeButtons(groupNamePrefix + "IncludeSymbols", Tr.BUTTON_INCLUDE_SYMBOLS_ALL, Tr.BUTTON_INCLUDE_SYMBOLS_CURRENT, Tr.BUTTON_INCLUDE_SYMBOLS_OTHER);
        _directionsButtons = MakeButtons(groupNamePrefix + "IncludeDirections", Tr.BUTTON_INCLUDE_DIRECTIONS_ALL, Tr.BUTTON_INCLUDE_DIRECTIONS_BUY, Tr.BUTTON_INCLUDE_DIRECTIONS_SELL);

        for (var i = 0; i < 3; i++)
        {
            // A separate variable for the handlers of this iteration.
            var index = i;

            _ordersButtons[index].Checked += _ =>
            {
                if (!_isUpdating && _ordersButtons[index].IsChecked == true)
                    IncludeOrdersModeChanged?.Invoke(this, new IncludeOrdersModeChangedEventArgs(OrdersModes[index]));
            };

            _symbolsButtons[index].Checked += _ =>
            {
                if (!_isUpdating && _symbolsButtons[index].IsChecked == true)
                    IncludeSymbolsModeChanged?.Invoke(this, new IncludeSymbolsModeChangedEventArgs(SymbolsModes[index]));
            };

            _directionsButtons[index].Checked += _ =>
            {
                if (!_isUpdating && _directionsButtons[index].IsChecked == true)
                    IncludeDirectionsModeChanged?.Invoke(this, new IncludeDirectionsModeChangedEventArgs(DirectionsModes[index]));
            };
        }
    }

    /// <summary>Puts the three rows into a grid, starting at the given row.</summary>
    public void AddTo(Grid grid, int firstRow, int labelColumn, int labelColumnSpan, int buttonsColumn, int buttonsColumnSpan)
    {
        AddRow(grid, firstRow, Tr.LABEL_INCLUDE_ORDERS, _ordersButtons, labelColumn, labelColumnSpan, buttonsColumn, buttonsColumnSpan);
        AddRow(grid, firstRow + 1, Tr.LABEL_INCLUDE_SYMBOLS, _symbolsButtons, labelColumn, labelColumnSpan, buttonsColumn, buttonsColumnSpan);
        AddRow(grid, firstRow + 2, Tr.LABEL_INCLUDE_DIRECTIONS, _directionsButtons, labelColumn, labelColumnSpan, buttonsColumn, buttonsColumnSpan);
    }

    /// <summary>Shows the settings of the model without raising events.</summary>
    public void Update(IModel model)
    {
        _isUpdating = true;

        try
        {
            Select(_ordersButtons, Array.IndexOf(OrdersModes, model.IncludeOrdersMode));
            Select(_symbolsButtons, Array.IndexOf(SymbolsModes, model.IncludeSymbolsMode));
            Select(_directionsButtons, Array.IndexOf(DirectionsModes, model.IncludeDirectionsMode));
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private static void Select(RadioButton[] buttons, int selected)
    {
        for (var i = 0; i < buttons.Length; i++)
            buttons[i].IsChecked = i == selected;
    }

    private static void AddRow(Grid grid, int row, string label, RadioButton[] buttons, int labelColumn, int labelColumnSpan, int buttonsColumn, int buttonsColumnSpan)
    {
        var textBlock = new TextBlock
        {
            Text = label,
            ForegroundColor = Color.Black,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1)
        };

        grid.AddChild(textBlock, row, labelColumn, 1, labelColumnSpan);

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };

        for (var i = 0; i < buttons.Length; i++)
            panel.AddChild(buttons[i]);

        grid.AddChild(panel, row, buttonsColumn, 1, buttonsColumnSpan);
        grid.Rows[row].SetHeightInPixels(RowHeight);
    }

    private RadioButton[] MakeButtons(string groupName, string first, string second, string third)
    {
        return new[] { MakeButton(groupName, first), MakeButton(groupName, second), MakeButton(groupName, third) };
    }

    private RadioButton MakeButton(string groupName, string text) =>
        new()
        {
            Text = text,
            GroupName = groupName,
            Width = _buttonWidth,
            Margin = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Style = _customStyle.CheckBoxStyle
        };
}