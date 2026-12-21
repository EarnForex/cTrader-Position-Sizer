using System;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;
using PositionSizer.XTextBoxControl.ByTypes;
using PositionSizer.XTextBoxControl.ControlValue;

namespace cAlgo.Robots;

public interface ISetupWindowResources
{
    IModel Model { get; }
    public CustomStyle CustomStyle { get; }
    IAccount Account { get; }
    IServer Server { get; }
    Chart Chart { get; }
    void Print(object obj);
    event EventHandler TimerEvent;
    Symbol Symbol { get; }
    double Ask { get; }
    double Bid { get; }
    void Stop();
    int IndexForLabelReference { get; }
    bool InputCalculateUnadjustedPositionSize { get; } 
    bool InputShowAdditionalStopLossLabel { get; }
    bool InputShowAdditionalTpLabel { get; }
    bool InputShowAdditionalEntryLabel { get; }
    bool InputShowPipValue { get; }
    //--
    bool InputShowMaxPositionSizeButton { get; }
    bool InputStartPanelMinimized { get; }
    bool InputUseLastSavedSettings { get; }
    bool InputShowMainLineLabels { get; }
    bool InputHideEntryLineForInstantOrders { get; }
    Color InputEntryLineColor { get; }
    LineStyle InputEntryLineStyle { get; }
    int InputEntryLineWidth { get; }
    double InputQuickRisk1Pct { get; }
    double InputQuickRisk2Pct { get; }
    bool InputDisableStopLimit { get; }
    Color InputStopLossLineColor { get; }
    LineStyle InputStopLossLineStyle { get; }
    int InputStopLossLineWidth { get; }
    
    Color InputTakeProfitLineColor { get; }
    LineStyle InputTakeProfitLineStyle { get; }
    int InputTakeProfitLineWidth { get; }
    
    Color InputStopLossLabelColor { get; }
    Color InputTpLabelColor { get; }
    Color InputStopPriceLabelColor { get; }
    Color InputEntryLabelColor { get; }
    int InputTakeProfitsNumber { get; }
    int InputLabelsFontSize { get; }
    ShowSpreadMode InputShowSpread { get; }
    int InputPanelPositionX { get;  }
    int InputPanelPositionY { get; }
    bool InputHideAccountSize { get; }
    bool InputHideMoneyAndPipsValues { get; }
    LineStyle InputStopPriceLineStyle { get; }
    int InputStopPriceLineWidth { get; }
    Color InputStopPriceLineColor { get; }
    bool InputShowAtrOptions { get; }
    bool InputShowMaxParametersOnTradingTab { get; }
    bool InputShowTradingFusesOnTradingTab { get; }
    AdditionalTradeButtons InputAdditionalTradeButtons { get; }
    bool InputShowCheckBoxesOnTradingTab { get; }
    bool InputShowAdditionalMarginSettings { get; }
    IAssetConverter AssetConverter { get; }
    bool InputRestoreWindowLocationOnChartSizeChange { get; }
    bool InputAskForConfirmationBeforeClosingThePanel { get; }
    XTextBoxDouble MakeTextBoxDouble(double defaultValue, int digits, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler);
    XTextBoxDoubleNumeric MakeTextBoxDoubleNumeric(double defaultValue, int digits, double changeByFactor, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler);
    XTextBoxInt MakeTextBoxInt(int defaultValue, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler);
    XTextBoxIntNumericUpDown MakeTextBoxIntNumeric(int defaultValue, int changeByFactor, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler);
    XTextBoxString MakeTextBoxString(string defaultValue, EventHandler<ControlValueUpdatedEventArgs<string>> valueUpdatedHandler);
    Button MakeButton(string text);
    double KeyStepMultiplier();
    bool InputDarkMode { get; }
    LocalStorage LocalStorage { get; }
    string CleanBrokerName { get; }
    Color InputLongButtonColor { get; }
    Color InputShortButtonColor { get; }
    Color InputTradeButtonColor { get; }
    double InputFallbackLotSize { get; }
}

public enum WindowActive
{
    Main,
    Risk,
    Margin,
    Swaps,
    Trading
}

public class WindowActiveChangedEventArgs : EventArgs
{
    public WindowActive WindowActive { get; }

    public WindowActiveChangedEventArgs(WindowActive windowActive)
    {
        WindowActive = windowActive;
    }
}

public class LastKnownState
{
    public WindowActive WindowActive { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
}

public sealed class SetupWindowView : Grid, 
    ISetupWindowResources,
    ISelectorViewResources,
    IMainViewResources,
    IRiskViewResources,
    IChartLinesViewResources,
    ITradingViewResources,
    IMarginViewResources,
    ISwapsViewResources,
    ICostsViewResources
{
    private readonly ISetupWindowResources _resources;
    private readonly Button _hideShow;
    private readonly Button _close;
    // The panel is shown in a draggable box of the chart (cTrader 5.2 and later).
    // The user drags it by the caption, see PlacePanel().
    private readonly ChartDraggable _draggable;
    private readonly StackPanel _stackPanel;
    private readonly SelectorView _selectorView;
    private readonly TextBlock _title;
    public MainView MainView { get; }
    public RiskView RiskView { get; }
    public MarginView MarginView { get; }
    public SwapsView SwapsView { get; }
    public TradingView TradingView { get; set; }
    public ChartLinesView ChartLinesView { get; }

    // The Costs side panel, its holder (see CostsHolderHeight), and the Costs buttons of the tabs (see MakeCostsButton()).
    public CostsView CostsView { get; }
    private readonly Canvas _costsHolder;
    private readonly Dictionary<WindowActive, Button> _costsButtons = new();
    // The top of the side panel in its holder, see UpdateCosts().
    private double _costsViewTop = double.NaN;

    public ControlBase ViewUsed { get; private set; }
    private bool _selectorVisible = true;

    private const int WindowWidth = 400;

    // The frame and the grip strip that cTrader puts around the box content, in pixels.
    private const int BoxFrame = 5;
    private const int BoxGripStrip = 8;

    /// <summary>
    /// The width that the panel takes from the left edge of its box, in pixels.
    /// Used to place the panel from the right edge of the chart ("Panel Position Corner").
    /// The Costs side panel is not counted.
    /// </summary>
    public static int BoxWidth => BoxIsBehindCaption
        ? WindowWidth - BoxCover
        : WindowWidth + BoxGripStrip + 2 * BoxFrame;

    /// <summary>
    /// Whether the box of the panel shows the move grip of cTrader.
    /// Without the grip, the box cannot be dragged at all.
    /// </summary>
    private const bool PanelMoveGrip = true;

    /// <summary>
    /// With true, the box holds a caption-sized canvas, and the rest of the panel hangs below it.
    /// With false, the whole panel is in the box, with the grip half-way down its left side.
    /// Not a const, to avoid an unreachable code warning.
    /// </summary>
    private static readonly bool PanelGripAtTheTop = true;

    /// <summary>The height of the caption row in pixels, for PanelGripAtTheTop.</summary>
    private const int CaptionHeight = 30;

    /// <summary>
    /// How far the box reaches above the caption, in pixels, for PanelGripAtTheTop.
    /// Not used with the box behind the caption (PanelBoxBehindCaption).
    /// </summary>
    private const int GripAboveCaption = 10;

    /// <summary>
    /// Whether a press on the caption goes through to the box, so that the caption drags the panel.
    /// With true, the caption's gray is a control that the mouse does not see (IsHitTestVisible).
    /// Not a const, to avoid an unreachable code warning.
    /// </summary>
    private static readonly bool PanelMoveCaption = true;

    /// <summary>
    /// Whether the box is hidden behind the caption.
    /// Needs PanelGripAtTheTop and PanelMoveCaption.
    /// With false, the box is around the caption, with a band above it.
    /// Not a const, to avoid an unreachable code warning.
    /// </summary>
    private static readonly bool PanelBoxBehindCaption = true;

    /// <summary>For PanelBoxBehindCaption: how far inside the edges of the caption the box ends, in pixels.</summary>
    private const int BoxCover = 1;

    // Whether the box really is behind the caption.
    private static bool BoxIsBehindCaption => PanelBoxBehindCaption && PanelMoveCaption && PanelGripAtTheTop;

    public event EventHandler HideShowClickEvent;
    
    public event EventHandler<WindowActiveChangedEventArgs> WindowActiveChanged; 
    
    /// <summary>
    /// The panel has moved: the user dragged it, or it was put back into a smaller chart (CheckOrFixBorders()).
    /// Its position is one of the saved settings.
    /// </summary>
    public event EventHandler WindowMoved;

    /// <summary>The Costs button of a tab has been clicked.</summary>
    public event EventHandler CostsButtonClick;

    public string TitleAndVersion { get; set; }
    
    private DateTime _lastTimeCheckedForWindow = DateTime.MinValue;
    private double _lastKnownChartWidth, _lastKnownChartHeight;
    
    //triangle up icon is \ud83d\uddd5
    public string DirectionArrow => Model.TradeType == TradeType.Buy ? "\u25B2" : "\u25BC";

    public SetupWindowView(ISetupWindowResources resources)
    {
        _resources = resources;
        
        AddRows(3);
        // Two columns: the panel and the Costs side panel.
        // The second one has no width while the side panel is hidden, see RefreshCostsPanel().
        AddColumns(2);
        Columns[0].SetWidthInPixels(WindowWidth);
        Columns[1].SetWidthInPixels(0);

        TitleAndVersion = $"{DirectionArrow} Position Sizer ({Model.Version})";
        
        //ShowGridLines = true;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        Width = WindowWidth;
        _lastKnownChartWidth = Chart.Width;
        _lastKnownChartHeight = Chart.Height;

        // The first row is the caption: the title and the buttons to minimize and to close the panel.
        var topGrid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Width = WindowWidth
        };

        topGrid.AddRow();
        topGrid.AddColumns(4);

        // The gray of the caption.
        // With PanelMoveCaption, it is a separate control that the mouse does not see.
        if (PanelMoveCaption)
        {
            topGrid.AddChild(new Grid
            {
                BackgroundColor = Color.Gray,
                IsHitTestVisible = false
            }, 0, 0, 1, 4);
        }
        else
        {
            topGrid.BackgroundColor = Color.Gray;
        }

        _title = new TextBlock
        {
            Margin = new Thickness(5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            // With PanelMoveCaption, a press on the title goes through to the box.
            IsHitTestVisible = !PanelMoveCaption,
            Text = TitleAndVersion
        };
        
        // The minimized state is restored only with "Use Last Saved Settings".
        var wasHidden = InputUseLastSavedSettings
            ? LocalStorage.GetString($"{CleanBrokerName}-wasHidden")
            : null;

        _hideShow = new Button
        {
            //Text = InputStartPanelMinimized ? "Show" : "Hide",
            Text = InputStartPanelMinimized || wasHidden == "Y" ? "🗗" : "\ud83d\uddd5",
            Margin = new Thickness(5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
        };
        
        _hideShow.Click += HideShow_Click;
        
        _close = new Button
        {
            Text = "\ud83d\uddd9",
            Margin = new Thickness(5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top
        };
        
        _close.Click += Close_Click;
        
        topGrid.AddChild(_title, 0, 0);
        topGrid.Columns[0].SetWidthToAuto();
        
        // The second column is the free part of the caption between the title and the buttons.
        
        topGrid.AddChild(_hideShow, 0, 2);
        topGrid.Columns[2].SetWidthToAuto();
        
        topGrid.AddChild(_close, 0, 3);
        topGrid.Columns[3].SetWidthToAuto();
        
        AddChild(topGrid, 0, 0);
        Rows[0].SetHeightToAuto();
        
        _stackPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            BackgroundColor = Color.Gray,
            //Height = 800,
            Width = WindowWidth
        };
        
        _selectorView = new SelectorView(this)
        {
            //Width = WindowWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
            //BackgroundColor = Color.White,
            ShowGridLines = false
        };

        _stackPanel.AddChild(_selectorView);
        
        AddChild(_stackPanel, 1, 0);
        Rows[1].SetHeightToAuto();
        
        _selectorView.MainButtonClick += SelectorViewOnMainButtonClick;
        _selectorView.RiskButtonClick += SelectorViewOnRiskButtonClick;
        _selectorView.MarginButtonClick += SelectorViewOnMarginButtonClick;
        _selectorView.SwapsButtonClick += SelectorViewOnSwapsButtonClick;
        _selectorView.TradingButtonClick += SelectorViewOnTradingButtonClick;

        MainView = new MainView(this, Model)
        {
            Style = CustomStyle.BackgroundStyle,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        
        ViewUsed = MainView;
        _stackPanel.AddChild(ViewUsed);
        _selectorView.ShowSelected(WindowActive.Main);

        RiskView = new RiskView(this, Model)
        {
            Style = CustomStyle.BackgroundStyle,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        
        MarginView = new MarginView(this)
        {
            Style = CustomStyle.BackgroundStyle,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        
        SwapsView = new SwapsView(this)
        {
            Style = CustomStyle.BackgroundStyle,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        
        TradingView = new TradingView(this, Model)
        {
            Style = CustomStyle.BackgroundStyle,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        
        // The Costs side panel: in a holder at the bottom of the second column (see CostsHolderHeight).
        CostsView = new CostsView(this)
        {
            Left = 0
        };

        _costsHolder = new Canvas
        {
            Width = CostsView.PanelWidth,
            Height = CostsHolderHeight,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom
        };

        _costsHolder.AddChild(CostsView);
        AddChild(_costsHolder, 0, 1, 2, 1);
        RefreshCostsPanel();

        ChartLinesView = new ChartLinesView(this, Model);
        
        TimerEvent += OnTimerEvent;

        // The panel goes into a draggable box (see BoxContent()).
        // The box starts at the saved position or at that of the "Panel Position" inputs.
        var startingState = Model.LastKnownState;

        _draggable = Chart.Draggables.Add();
        _draggable.ShowGrip = PanelMoveGrip;
        _draggable.X = startingState?.X ?? InputPanelPositionX;
        _draggable.Y = startingState?.Y ?? InputPanelPositionY;
        _draggable.Child = BoxContent();
        _draggable.LocationChanged += Draggable_LocationChanged;
        
        if (InputStartPanelMinimized || wasHidden == "Y")
            HideShow_Click(null);
    }

    /// <summary>
    /// Whether Update() fills only the shown tab instead of all five.
    /// The Main tab is always updated because the hotkeys read its buttons.
    /// Not a const, to avoid an unreachable code warning.
    /// </summary>
    private static readonly bool RefreshOnlyShownTab = true;

    public void Update(IModel model)
    {
        ChartLinesView.UpdateLines(model);
        UpdateSpread(model);
        MainView.Update(model);

        if (!RefreshOnlyShownTab || ViewUsed == RiskView)
            RiskView.Update(model);

        if (!RefreshOnlyShownTab || ViewUsed == TradingView)
            TradingView.UpdateValues(model);

        if (!RefreshOnlyShownTab || ViewUsed == MarginView)
            MarginView.Update(model);

        if (!RefreshOnlyShownTab || ViewUsed == SwapsView)
            SwapsView.Update(model);

        UpdateCosts(model);
        
        //Chart.DrawStaticText("PositionSizer", model.MainModel.ToString(), VerticalAlignment.Bottom, HorizontalAlignment.Right, Color.Red);
    }
    
    public void UpdateState(LastKnownState lastKnownState)
    {
        switch (lastKnownState.WindowActive)
        {
            case WindowActive.Main:
                SelectorViewOnMainButtonClick(null);
                break;
            case WindowActive.Risk:
                SelectorViewOnRiskButtonClick(null);
                break;
            case WindowActive.Margin:
                SelectorViewOnMarginButtonClick(null);
                break;
            case WindowActive.Swaps:
                SelectorViewOnSwapsButtonClick(null);
                break;
            case WindowActive.Trading:
                SelectorViewOnTradingButtonClick(null);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
        
        PlacePanel(lastKnownState.X, lastKnownState.Y);
    }

    private void SelectorViewOnTradingButtonClick(ButtonClickEventArgs obj)
    {
        if (ViewUsed == TradingView)
            return;
        
        TradingView.Dispose();
        TradingView = new TradingView(this, Model)
        {
            Style = CustomStyle.BackgroundStyle,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        
        OnWindowActiveChanged(new WindowActiveChangedEventArgs(WindowActive.Trading));
        
        _stackPanel.RemoveChild(ViewUsed);
        ViewUsed = TradingView;
        _stackPanel.AddChild(ViewUsed);
        _selectorView.ShowSelected(WindowActive.Trading);
    }

    private void SelectorViewOnSwapsButtonClick(ButtonClickEventArgs obj)
    {
        if (ViewUsed == SwapsView)
            return;
        
        OnWindowActiveChanged(new WindowActiveChangedEventArgs(WindowActive.Swaps));
        
        _stackPanel.RemoveChild(ViewUsed);
        ViewUsed = SwapsView;
        _stackPanel.AddChild(ViewUsed);
        _selectorView.ShowSelected(WindowActive.Swaps);
    }

    private void SelectorViewOnMarginButtonClick(ButtonClickEventArgs obj)
    {
        if (ViewUsed == MarginView)
            return;
        
        OnWindowActiveChanged(new WindowActiveChangedEventArgs(WindowActive.Margin));
        
        _stackPanel.RemoveChild(ViewUsed);
        ViewUsed = MarginView;
        _stackPanel.AddChild(ViewUsed);
        _selectorView.ShowSelected(WindowActive.Margin);
    }

    private void SelectorViewOnRiskButtonClick(ButtonClickEventArgs obj)
    {
        if (ViewUsed == RiskView)
            return;
        
        OnWindowActiveChanged(new WindowActiveChangedEventArgs(WindowActive.Risk));

        _stackPanel.RemoveChild(ViewUsed);
        ViewUsed = RiskView;
        _stackPanel.AddChild(ViewUsed);
        _selectorView.ShowSelected(WindowActive.Risk);
    }

    private void SelectorViewOnMainButtonClick(ButtonClickEventArgs obj)
    {
        if (ViewUsed == MainView)
            return;
        
        OnWindowActiveChanged(new WindowActiveChangedEventArgs(WindowActive.Main));
        
        _stackPanel.RemoveChild(ViewUsed);
        ViewUsed = MainView;
        _stackPanel.AddChild(ViewUsed);
        _selectorView.ShowSelected(WindowActive.Main);
    }

    private void OnTimerEvent(object sender, EventArgs args)
    {
        if (_lastTimeCheckedForWindow == DateTime.MinValue)
        {
            _lastTimeCheckedForWindow = Server.Time;
            return;
        }
        
        if (Server.Time.Subtract(_lastTimeCheckedForWindow).TotalSeconds > 1)
        {
            _lastTimeCheckedForWindow = Server.Time;
            CheckOrFixBorders();
        }
    }

    private void CheckOrFixBorders()
    {
        if (!InputRestoreWindowLocationOnChartSizeChange)
            return;
        
        if (Chart.Width.Is(_lastKnownChartWidth) && Chart.Height.Is(_lastKnownChartHeight))
            return;

        var left = _draggable.X;

        if (Chart.Width.IsNot(_lastKnownChartWidth))
        {
            if (Chart.Width < _lastKnownChartWidth)
                if (Chart.Width < left + WindowWidth)
                    left = 10;

            _lastKnownChartWidth = Chart.Width;
        }
        
        var top = _draggable.Y;
        
        if (Chart.Height.IsNot(_lastKnownChartHeight))
        {
            if (Chart.Height < _lastKnownChartHeight)
                // The Margin tab is taller with the additional settings.
                if (Chart.Height < top + (InputShowAdditionalMarginSettings ? 610 : 350))
                    top = 10;

            _lastKnownChartHeight = Chart.Height;
        }
        
        PlacePanel(left, top);

        // Rounded as in Draggable_LocationChanged().
        var x = (int)Math.Round(left);
        var y = (int)Math.Round(top);

        // The same position as before: nothing to save.
        if (x == Model.LastKnownState.X && y == Model.LastKnownState.Y)
            return;

        Model.LastKnownState.X = x;
        Model.LastKnownState.Y = y;

        // Saved like a position that the user dragged the panel to.
        OnWindowMoved();
    }

    private void Close_Click(ButtonClickEventArgs obj)
    {
        if (InputAskForConfirmationBeforeClosingThePanel)
        {
            var result = MessageBox.Show(Tr.MESSAGE_ARE_YOU_SURE
                , Tr.MESSAGE_EXIT
                , MessageBoxButton.YesNo, MessageBoxImage.Question);
        
            if (result != MessageBoxResult.Yes)
                return;
        }

        Stop();
    }

    /// <summary>
    /// The content of the draggable box: the panel itself or, with PanelGripAtTheTop, a canvas that holds the panel.
    /// A canvas does not size itself to its children, so the panel reaches beyond the box.
    /// </summary>
    private ControlBase BoxContent()
    {
        if (!PanelGripAtTheTop)
            return this;

        var canvas = new Canvas();

        if (BoxIsBehindCaption)
        {
            canvas.Width = WindowWidth - BoxGripStrip - 2 * BoxFrame - 2 * BoxCover;
            canvas.Height = CaptionHeight - 2 * BoxFrame - 2 * BoxCover;
            Left = -(BoxGripStrip + BoxFrame + BoxCover);
            Top = -(BoxFrame + BoxCover);
        }
        else
        {
            canvas.Width = WindowWidth;
            canvas.Height = GripAboveCaption + CaptionHeight;
            Left = 0;
            Top = GripAboveCaption;
        }

        canvas.AddChild(this);

        return canvas;
    }

    /// <summary>Puts the panel at a position on the chart, in pixels from the left and top of the chart area.</summary>
    private void PlacePanel(double x, double y)
    {
        if (_draggable.X != x)
            _draggable.X = x;

        if (_draggable.Y != y)
            _draggable.Y = y;
    }

    /// <summary>The box of the panel has moved; the position is kept for the next start.</summary>
    private void Draggable_LocationChanged(ChartDraggableLocationChangedEventArgs args)
    {
        var x = (int)Math.Round(args.Draggable.X);
        var y = (int)Math.Round(args.Draggable.Y);

        // Nothing new, e.g., the panel was placed by the code.
        if (x == Model.LastKnownState.X && y == Model.LastKnownState.Y)
            return;

        Model.LastKnownState.X = x;
        Model.LastKnownState.Y = y;

        OnWindowMoved();
    }

    private void HideShow_Click(ButtonClickEventArgs obj)
    {
        HideOrShow();
    }
    
    /// <summary>The current spread in pips for the title, with as many decimal places as a tick needs.</summary>
    private string SpreadInPips()
    {
        return (Symbol.Spread / Symbol.PipSize).ToString("F" + Symbol.PipDistanceDigits());
    }

    public void UpdateSpread(IModel model)
    {
        TitleAndVersion = $"{DirectionArrow} Position Sizer ({model.Version})";
        
        _title.Text = InputShowSpread switch
        {
            ShowSpreadMode.None => TitleAndVersion,
            ShowSpreadMode.Pips => $"{TitleAndVersion} - {Tr.LABEL_SPREAD}: {SpreadInPips()}",
            ShowSpreadMode.Spread_SL_Ratio =>
                $"{TitleAndVersion} - {Tr.LABEL_SPREAD}: {((Symbol.Spread / Symbol.PipSize) / model.StopLoss.Pips):P2}",
            _ => throw new ArgumentOutOfRangeException()
        };
    }
    
    public bool IsMinimized => !_selectorVisible;

    public void HideOrShow()
    {
        //selector will be the reference to see if the window is visible or not
        _selectorVisible = !_selectorVisible;

        if (_selectorVisible)
        {
            _hideShow.Text = "\ud83d\uddd5";

            _stackPanel.AddChild(_selectorView);
            _stackPanel.RemoveChild(ViewUsed);
            
            LocalStorage.SetString($"{CleanBrokerName}-wasHidden", "N", LocalStorageScope.Instance);
            LocalStorage.Flush(LocalStorageScope.Instance);

            ViewUsed = Model.LastKnownState.WindowActive switch
            {
                WindowActive.Main => MainView,
                WindowActive.Trading => TradingView,
                WindowActive.Risk => RiskView,
                WindowActive.Margin => MarginView,
                WindowActive.Swaps => SwapsView,
                _ => throw new ArgumentOutOfRangeException()
            };

            _stackPanel.AddChild(ViewUsed);
            _selectorView.ShowSelected(Model.LastKnownState.WindowActive);
        }
        else
        {
            _hideShow.Text = "🗗";

            LocalStorage.SetString($"{CleanBrokerName}-wasHidden", "Y", LocalStorageScope.Instance);
            LocalStorage.Flush(LocalStorageScope.Instance);
            
            _stackPanel.RemoveChild(_selectorView);
            _stackPanel.RemoveChild(ViewUsed);
        }

        // The Costs side panel is hidden with a minimized panel and comes back with it.
        RefreshCostsPanel();

        OnHideShowClickEvent();
    }

    /// <summary>
    /// The height of the Costs side panel's holder, in pixels.
    /// The side panel hangs in a canvas at the bottom of the second column and reaches up from it.
    /// So it does not affect the row heights, and its bottom stays level with the panel's bottom, as in MT5.
    /// </summary>
    private const int CostsHolderHeight = 1;

    // The Costs button of a tab: 16 pixels high and without a margin, to keep the row of the website address low.
    private const int CostsButtonWidth = 64;
    private const int CostsButtonHeight = 16;
    private const int CostsButtonFontSize = 10;

    /// <summary>Whether the Costs side panel is shown: the model says so, and the panel is not minimized.</summary>
    private bool IsCostsViewShown => Model.ShowCostsPanel && !IsMinimized;

    /// <summary>
    /// Creates the Costs button of a tab.
    /// The Trading tab is recreated each time it is opened, so its new button replaces the old one.
    /// </summary>
    public Button MakeCostsButton(WindowActive tab)
    {
        var button = MakeButton(string.Empty);
        button.Width = CostsButtonWidth;
        button.Height = CostsButtonHeight;
        button.FontSize = CostsButtonFontSize;
        button.Padding = 0;
        button.Margin = 0;
        button.HorizontalAlignment = HorizontalAlignment.Right;
        button.Click += CostsButton_Click;

        _costsButtons[tab] = button;
        UpdateCostsButton(button);

        return button;
    }

    private void CostsButton_Click(ButtonClickEventArgs obj)
    {
        CostsButtonClick?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The arrows point right while the side panel is hidden; they point left, and the button looks pressed, while it is shown.</summary>
    private void UpdateCostsButton(Button button)
    {
        button.Text = Model.ShowCostsPanel ? Tr.BUTTON_COSTS + " <<" : Tr.BUTTON_COSTS + " >>";
        button.Style = Model.ShowCostsPanel ? CustomStyle.LockedButtonStyle : CustomStyle.ButtonStyle;
    }

    /// <summary>Shows or hides the Costs side panel as the model says and updates the Costs buttons.</summary>
    public void RefreshCostsPanel()
    {
        var shown = IsCostsViewShown;

        // Filled before it is shown.
        UpdateCosts(Model);

        // The column is as wide as the side panel while shown and has no width while hidden.
        var width = shown ? CostsView.PanelWidth : 0;

        _costsHolder.IsVisible = shown;
        Columns[1].SetWidthInPixels(width);
        Width = WindowWidth + width;

        foreach (var button in _costsButtons.Values)
            UpdateCostsButton(button);
    }

    /// <summary>
    /// Fills the Costs side panel and keeps its bottom level with the bottom of the panel.
    /// Does nothing while the side panel is hidden.
    /// </summary>
    public void UpdateCosts(IModel model)
    {
        if (!IsCostsViewShown)
            return;

        CostsView.Update(model);

        // The side panel changes its height at the top, so its top is moved to keep the bottom level.
        double top = CostsHolderHeight - CostsView.PanelHeight;

        if (top == _costsViewTop)
            return;

        _costsViewTop = top;
        CostsView.Top = top;
    }

    public IModel Model => _resources.Model;

    public CustomStyle CustomStyle => _resources.CustomStyle;

    public IAccount Account => _resources.Account;
    public IServer Server => _resources.Server;

    public Chart Chart => _resources.Chart;

    public void Print(object obj)
    {
        _resources.Print(obj);
    }

    public bool InputAskForConfirmationBeforeClosingThePanel => _resources.InputAskForConfirmationBeforeClosingThePanel;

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

    public event EventHandler TimerEvent
    {
        add => _resources.TimerEvent += value;
        remove => _resources.TimerEvent -= value;
    }

    public Symbol Symbol => _resources.Symbol;

    public double Ask => _resources.Ask;

    public double Bid => _resources.Bid;

    public void Stop()
    {
        _resources.Stop();
    }

    public int IndexForLabelReference => _resources.IndexForLabelReference;
    public bool InputCalculateUnadjustedPositionSize => _resources.InputCalculateUnadjustedPositionSize;
    public bool InputHideAccountSize => _resources.InputHideAccountSize;
    public bool InputHideMoneyAndPipsValues => _resources.InputHideMoneyAndPipsValues;
    public bool InputShowAdditionalStopLossLabel => _resources.InputShowAdditionalStopLossLabel;
    public bool InputShowAdditionalTpLabel => _resources.InputShowAdditionalTpLabel;
    public bool InputShowAdditionalEntryLabel => _resources.InputShowAdditionalEntryLabel;
    public bool InputShowAtrOptions => _resources.InputShowAtrOptions;
    public bool InputShowMaxParametersOnTradingTab => _resources.InputShowMaxParametersOnTradingTab;
    public bool InputShowTradingFusesOnTradingTab => _resources.InputShowTradingFusesOnTradingTab;
    public AdditionalTradeButtons InputAdditionalTradeButtons => _resources.InputAdditionalTradeButtons;
    public bool InputShowCheckBoxesOnTradingTab => _resources.InputShowCheckBoxesOnTradingTab;
    public bool InputShowAdditionalMarginSettings => _resources.InputShowAdditionalMarginSettings;
    public IAssetConverter AssetConverter => _resources.AssetConverter;
    public bool InputRestoreWindowLocationOnChartSizeChange => _resources.InputRestoreWindowLocationOnChartSizeChange;

    public bool InputShowPipValue => _resources.InputShowPipValue;
    public bool InputShowMaxPositionSizeButton => _resources.InputShowMaxPositionSizeButton;
    public bool InputStartPanelMinimized => _resources.InputStartPanelMinimized;
    public bool InputUseLastSavedSettings => _resources.InputUseLastSavedSettings;
    public bool InputShowMainLineLabels => _resources.InputShowMainLineLabels;
    public bool InputHideEntryLineForInstantOrders => _resources.InputHideEntryLineForInstantOrders;

    public Color InputEntryLineColor => _resources.InputEntryLineColor;
    public LineStyle InputEntryLineStyle => _resources.InputEntryLineStyle;
    public int InputEntryLineWidth => _resources.InputEntryLineWidth;
    public double InputQuickRisk1Pct => _resources.InputQuickRisk1Pct;
    public double InputQuickRisk2Pct => _resources.InputQuickRisk2Pct;
    public bool InputDisableStopLimit => _resources.InputDisableStopLimit;

    public Color InputStopLossLineColor => _resources.InputStopLossLineColor;
    public LineStyle InputStopLossLineStyle => _resources.InputStopLossLineStyle;
    public int InputStopLossLineWidth => _resources.InputStopLossLineWidth;
    public Color InputTakeProfitLineColor => _resources.InputTakeProfitLineColor;
    public LineStyle InputTakeProfitLineStyle => _resources.InputTakeProfitLineStyle;
    public int InputTakeProfitLineWidth => _resources.InputTakeProfitLineWidth;
    public Color InputStopLossLabelColor => _resources.InputStopLossLabelColor;
    public Color InputTpLabelColor => _resources.InputTpLabelColor;
    public Color InputStopPriceLabelColor => _resources.InputStopPriceLabelColor;
    public Color InputEntryLabelColor => _resources.InputEntryLabelColor;
    public int InputTakeProfitsNumber => _resources.InputTakeProfitsNumber;

    public int InputLabelsFontSize => _resources.InputLabelsFontSize;
    public ShowSpreadMode InputShowSpread => _resources.InputShowSpread;
    public int InputPanelPositionX => _resources.InputPanelPositionX;
    public int InputPanelPositionY => _resources.InputPanelPositionY;
    public LineStyle InputStopPriceLineStyle => _resources.InputStopPriceLineStyle;
    public int InputStopPriceLineWidth => _resources.InputStopPriceLineWidth;
    public Color InputStopPriceLineColor => _resources.InputStopPriceLineColor;
    public Button MakeButton(string text) => _resources.MakeButton(text);
    public double KeyStepMultiplier() => _resources.KeyStepMultiplier();
    public bool InputDarkMode => _resources.InputDarkMode;
    public Color InputLongButtonColor => _resources.InputLongButtonColor;
    public Color InputShortButtonColor => _resources.InputShortButtonColor;
    public Color InputTradeButtonColor => _resources.InputTradeButtonColor;

    public LocalStorage LocalStorage => _resources.LocalStorage;
    public string CleanBrokerName => _resources.CleanBrokerName;
    public double InputFallbackLotSize => _resources.InputFallbackLotSize;

    private void OnHideShowClickEvent()
    {
        HideShowClickEvent?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowActiveChanged(WindowActiveChangedEventArgs e)
    {
        WindowActiveChanged?.Invoke(this, e);
    }

    private void OnWindowMoved()
    {
        WindowMoved?.Invoke(this, EventArgs.Empty);
    }
}