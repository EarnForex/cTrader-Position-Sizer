using System;
using cAlgo.API;

namespace cAlgo.Robots;

public interface ISelectorViewResources
{
    
}

public class SelectorView : Grid, ISelectorViewResources
{
    private readonly ISelectorViewResources _resources;
    
    private readonly Button _mainButton;
    private readonly Button _riskButton;
    private readonly Button _marginButton;
    private readonly Button _swapsButton;
    private readonly Button _tradingButton;

    public event Action<ButtonClickEventArgs> MainButtonClick;
    public event Action<ButtonClickEventArgs> RiskButtonClick;
    public event Action<ButtonClickEventArgs> MarginButtonClick;
    public event Action<ButtonClickEventArgs> SwapsButtonClick;
    public event Action<ButtonClickEventArgs> TradingButtonClick;

    // The button of the shown tab is darker than the other four, with white text, as in MT5.
    // The two colors (alpha, red, green, blue) are made for the gray of the caption.
    private const string SelectedTabBackground = "FF505050";
    private const string SelectedTabForeground = "FFFFFFFF";

    public SelectorView(ISelectorViewResources resources)
    {
        _resources = resources;

        AddRow();
        AddColumns(5);
        
        //ShowGridLines = true;
        
        _mainButton = CreateButton(Tr.TAB_BUTTON_MAIN);
        _mainButton.Click += args => MainButtonClick?.Invoke(args);
        
        _riskButton = CreateButton(Tr.TAB_BUTTON_RISK);
        _riskButton.Click += args => RiskButtonClick?.Invoke(args);
        
        _marginButton = CreateButton(Tr.TAB_BUTTON_MARGIN);
        _marginButton.Click += args => MarginButtonClick?.Invoke(args);
        
        _swapsButton = CreateButton(Tr.TAB_BUTTON_SWAPS);
        _swapsButton.Click += args => SwapsButtonClick?.Invoke(args);
        
        _tradingButton = CreateButton(Tr.TAB_BUTTON_TRADING);
        _tradingButton.Click += args => TradingButtonClick?.Invoke(args);
        
        AddChild(_mainButton, 0, 0);
        Columns[0].SetWidthToAuto();
        AddChild(_riskButton, 0, 1);
        Columns[1].SetWidthToAuto();
        AddChild(_marginButton, 0, 2);
        Columns[2].SetWidthToAuto();
        AddChild(_swapsButton, 0, 3);
        Columns[3].SetWidthToAuto();
        AddChild(_tradingButton, 0, 4);
        Columns[4].SetWidthToAuto();
    }
    
    /// <summary>Marks the button of the shown tab and unmarks the other four.</summary>
    public void ShowSelected(WindowActive tab)
    {
        Mark(_mainButton, tab == WindowActive.Main);
        Mark(_riskButton, tab == WindowActive.Risk);
        Mark(_marginButton, tab == WindowActive.Margin);
        Mark(_swapsButton, tab == WindowActive.Swaps);
        Mark(_tradingButton, tab == WindowActive.Trading);
    }

    private static void Mark(Button button, bool selected)
    {
        if (selected)
        {
            button.BackgroundColor = Color.FromHex(SelectedTabBackground);
            button.ForegroundColor = Color.FromHex(SelectedTabForeground);
        }
        else
        {
            // Back to the look of an ordinary button.
            button.ResetProperty(ControlProperty.BackgroundColor);
            button.ResetProperty(ControlProperty.ForegroundColor);
        }
    }

    private Button CreateButton(string text)
    {
        return new Button
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = 5
        };
    }
}