using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.RiskManagers;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public partial class PositionSizer
{
    private double _lastKnownMouseYPosition;
    private DateTime _oneSecondTimer;
    private int _timerUpdateFailureCount;
    private bool _stateSaveFailureReported;
    // Set when the user changes the panel or the lines; the next timer event saves the state.
    // See MarkStateChanged() and SaveStateAfterChange().
    private bool _stateChanged;
    // When the state was last written to disk after such a change (Environment.TickCount64).
    private long _stateWrittenAt = -StateWriteIntervalMilliseconds;
    private const int StateWriteIntervalMilliseconds = 1000;

    public void StartPresenter()
    {
        SetupWindowView.ChartLinesView.RemoveLines();
        SetupWindowView.WindowActiveChanged += SetupWindowViewOnWindowActiveChanged;
        // The Costs button of every tab.
        // The field being typed into is taken first, as with the other buttons.
        SetupWindowView.CostsButtonClick += (_, _) =>
        {
            TrySaveAllTextBoxesContent();
            SwitchCostsPanel();
        };

        #region MainViewSubscriptions

        SetupWindowView.MainView.TradeButtonClicked += (_, _) => TrySendTrade();
        SetupWindowView.MainView.TradeTypeChanged += MainViewOnTradeTypeChanged;
        SetupWindowView.MainView.TargetPriceChanged += MainViewOnTargetPriceChanged;
        SetupWindowView.MainView.StopLossFieldValueChanged += MainViewOnStopLossFieldValueChanged;
        SetupWindowView.MainView.StopLossDefaultClick += MainViewOnStopLossDefaultClick;
        SetupWindowView.MainView.TakeProfitPriceChanged += MainViewOnTakeProfitPriceChanged;
        SetupWindowView.MainView.StopLimitPriceChanged += MainViewOnStopLimitPriceChanged;
        SetupWindowView.MainView.OrderTypeChanged += MainViewOnOrderTypeChanged;
        SetupWindowView.MainView.HideLinesClicked += MainViewOnHideLinesClicked;
        SetupWindowView.MainView.AccountSizeModeChanged += MainViewOnAccountSizeModeChanged;
        SetupWindowView.MainView.AccountValueChanged += MainViewOnAccountValueChanged;
        SetupWindowView.MainView.RiskPercentageChanged += MainViewOnRiskPercentageChanged;
        SetupWindowView.MainView.RiskCashValueChanged += MainViewOnRiskCashValueChanged;
        SetupWindowView.MainView.PositionSizeValueChanged += MainViewOnPositionSizeValueChanged;
        SetupWindowView.MainView.PositionMaxSizeClicked += MainViewOnPositionMaxSizeClicked;
        SetupWindowView.MainView.TakeProfitLevelAdded += MainViewOnTakeProfitLevelAdded;
        SetupWindowView.MainView.TakeProfitLevelRemoved += MainViewOnTakeProfitLevelRemoved;
        SetupWindowView.MainView.TakeProfitButtonClick += MainViewOnTakeProfitButtonClick;
        SetupWindowView.MainView.TpLockChanged += MainViewOnTpLockChanged;
        SetupWindowView.MainView.TakeProfitLockedMultiplierChanged += MainViewOnTakeProfitLockedMultiplierChanged;
        SetupWindowView.MainView.AdditionalTakeProfitButtonClick += MainViewOnAdditionalTakeProfitButtonClick;
        SetupWindowView.MainView.AdditionalTakeProfitMultiplierChanged += MainViewOnAdditionalTakeProfitMultiplierChanged;
        //spread adjustment (independent of ATR)
        SetupWindowView.MainView.StopLossSpreadAdjustChanged += MainViewOnStopLossSpreadAdjustChanged;
        SetupWindowView.MainView.TakeProfitSpreadAdjustChanged += MainViewOnTakeProfitSpreadAdjustChanged;
        //atr
        SetupWindowView.MainView.AtrPeriodChanged += MainViewOnAtrPeriodChanged;
        SetupWindowView.MainView.AtrStopLossMultiplierChanged += MainViewOnAtrStopLossMultiplierChanged;
        SetupWindowView.MainView.AtrTakeProfitMultiplierChanged += MainViewOnAtrTakeProfitMultiplierChanged;
        SetupWindowView.MainView.AtrTimeFrameChanged += MainViewOnAtrTimeFrameChanged;
        SetupWindowView.MainView.Click += _ => SetupWindowView.MainView.TrySaveTextBoxesContent();;

        #endregion
        
        #region RiskViewSubscriptions

        SetupWindowView.RiskView.IncludeOrdersModeChanged += RiskViewOnIncludeOrdersModeChanged;
        SetupWindowView.RiskView.IncludeSymbolsModeChanged += RiskViewOnIncludeSymbolsModeChanged;
        SetupWindowView.RiskView.IncludeDirectionsModeChanged += RiskViewOnIncludeDirectionsModeChanged;
        SetupWindowView.RiskView.IgnoreOrdersWithoutStopLossCheckBoxChecked += IgnoreOrdersWithoutStopLossCheckBoxChecked;
        SetupWindowView.RiskView.IgnoreOrdersWithoutStopLossCheckBoxUnchecked += IgnoreOrdersWithoutStopLossCheckBoxUnchecked;
        SetupWindowView.RiskView.IgnoreOrdersWithoutTakeProfitCheckBoxChecked += IgnoreOrdersWithoutTakeProfitCheckBoxChecked;
        SetupWindowView.RiskView.IgnoreOrdersWithoutTakeProfitCheckBoxUnchecked += IgnoreOrdersWithoutTakeProfitCheckBoxUnchecked;

        #endregion

        #region MarginViewSubscriptions

        SetupWindowView.MarginView.LeverageDisplayChanged += MarginViewOnLeverageDisplayChanged;
        SetupWindowView.MarginView.MarginUtilizationBaseChanged += MarginViewOnMarginUtilizationBaseChanged;
        SetupWindowView.MarginView.MubStartingBalanceChanged += MarginViewOnMubStartingBalanceChanged;
        // The Margin tab shares the three portfolio filters with the Risk tab, so the handlers are the same.
        SetupWindowView.MarginView.IncludeOrdersModeChanged += RiskViewOnIncludeOrdersModeChanged;
        SetupWindowView.MarginView.IncludeSymbolsModeChanged += RiskViewOnIncludeSymbolsModeChanged;
        SetupWindowView.MarginView.IncludeDirectionsModeChanged += RiskViewOnIncludeDirectionsModeChanged;
        SetupWindowView.MarginView.Click += _ => SetupWindowView.MarginView.TrySaveTextBoxesContent();

        #endregion
        
        #region TradingViewSubscriptions

        SubscribeToTradingViewEvents();

        #endregion

        #region OrderSubscriptions

        Positions.Opened += PositionsOnOpened;
        Positions.Closed += PositionsOnClosed;
        Positions.Modified += PositionsOnModified;
        
        PendingOrders.Created += PendingOrdersOnCreated;
        PendingOrders.Modified += PendingOrdersOnModified;
        PendingOrders.Cancelled += PendingOrdersOnDeleted;
        PendingOrders.Filled += PendingOrdersOnFilled;

        #endregion

        #region Hotkeys

        // In the order in which MT5 checks its hotkeys: the first action gets a shared hotkey, see AddChartHotkey().
        AddChartHotkey(() => { SetupWindowView.MainView.ChangeDirection(); }, InputHotkeySwitchEntryDirection, NameOfHotkeySwitchEntryDirection);
        AddChartHotkey(() => { SetupWindowView.MainView.ChangeOrderType(); }, InputHotkeySwitchOrderType, NameOfHotkeySwitchOrderType);
        AddChartHotkey(() => { SetupWindowView.MainView.ChangeLinesStatus(); }, InputHotkeySwitchHideShowLines, NameOfHotkeySwitchHideShowLines);
        AddChartHotkey(TrySendTrade, InputHotkeyExecuteTrade, NameOfHotkeyExecuteTrade);
        AddChartHotkey(SetStopLossWhereMouseIs, InputHotkeySetStopLoss, NameOfHotkeySetStopLoss);
        AddChartHotkey(SetTakeProfitWhereMouseIs, InputHotkeySetTakeProfit, NameOfHotkeySetTakeProfit);
        AddChartHotkey(SetEntryWhereMouseIs, InputHotkeySetEntry, NameOfHotkeySetEntry);
        AddChartHotkey(() => SetupWindowView.HideOrShow(), InputMinimizeMaximizeHotkeyPanel, NameOfHotkeyMinimizeMaximize);
        AddChartHotkey(SwitchStopLossBetweenPipsAndLevel, InputHotkeySwitchStopLossPipsLevel, NameOfHotkeySwitchStopLossPipsLevel);
        AddChartHotkey(SwitchTakeProfitBetweenPipsAndLevel, InputHotkeySwitchTakeProfitPipsLevel, NameOfHotkeySwitchTakeProfitPipsLevel);
        AddChartHotkey(SwitchStopLimitBetweenPipsAndLevel, InputHotkeySwitchStopLimitPipsLevel, NameOfHotkeySwitchStopLimitPipsLevel);
        AddChartHotkey(SwitchCostsPanel, InputHotkeySwitchCostsPanel, NameOfHotkeySwitchCostsPanel);

        #endregion
        
        #region ChartLinesSubscriptions

        SetupWindowView.ChartLinesView.EntryLineMoved += EntryLineMoved;
        SetupWindowView.ChartLinesView.TargetLineMoved += TargetLineMoved;
        SetupWindowView.ChartLinesView.StopLossLineMoved += StopLossLineMoved;
        SetupWindowView.ChartLinesView.StopPriceLineMoved += StopPriceLineMoved;
        
        SetupWindowView.ChartLinesView.EntryLineRemoved += EntryLineRemoved;
        SetupWindowView.ChartLinesView.TargetLineRemoved += TargetLineRemoved;
        SetupWindowView.ChartLinesView.StopLossLineRemoved += StopLossLineRemoved;
        SetupWindowView.ChartLinesView.StopPriceLineRemoved += StopPriceLineRemoved;
        
        SetupWindowView.ChartLinesView.TradeButtonClicked += (_, _) => TrySendTrade();
        
        Chart.MouseMove += args => _lastKnownMouseYPosition = args.YValue;
        Chart.MouseDown += ChartMouseDown;

        #endregion

        // Every change the user makes in the panel or to the lines is followed by a save of the state.
        MarkStateChangedOnUserEvents();
        // So is the start.
        MarkStateChanged();
        
        //Set Default Values
        Model.UpdateReadOnlyValues();
        SetupWindowView.RiskView.Update(Model);
        
        SetupWindowView.ChartLinesView.DrawLines(Model);
        
        if (Model is { IsAtrModeActive: true } && InputShowAtrOptions)
            SetupWindowView.MainView.UpdateAtrValue(Model, Symbol);
        
        SetupWindowView.Update(Model);
        SetupWindowView.UpdateSpread(Model);

        #region RobotUpdates

        StopEvent += OnStopEvent;
        TickEvent += OnTickEvent;
        TimerEvent += OnTimerEvent;

        #endregion

        #region ModelUpdates

        Model.EntryPriceUpdated += ModelOnEntryPriceUpdated;

        #endregion
    }

    // The hotkeys that have been set: normalized keys (see HotkeyKeys()) with the name of the parameter.
    private readonly Dictionary<string, string> _hotkeysInUse = new();
    // The hotkeys that could not be set, with the reasons, see ShowHotkeyProblems().
    private readonly List<string> _hotkeyProblems = new();

    /// <summary>
    /// Sets a hotkey.
    /// It is not set when cTrader rejects it or when an earlier action of the Position Sizer has the same hotkey.
    /// Both cases are reported (ShowHotkeyProblems()).
    /// </summary>
    /// <param name="handler">What the hotkey does.</param>
    /// <param name="hotkey">The hotkey as it is in the parameter, e.g., "Shift + T".</param>
    /// <param name="parameterName">The name of the parameter, for the message.</param>
    private void AddChartHotkey(Action handler, string hotkey, string parameterName)
    {
        // An empty parameter: no hotkey for this action.
        if (string.IsNullOrWhiteSpace(hotkey))
            return;

        var keys = HotkeyKeys(hotkey);

        if (_hotkeysInUse.TryGetValue(keys, out var usedBy))
        {
            _hotkeyProblems.Add(string.Format(Tr.CT_MESSAGE_HOTKEY_SAME, parameterName, hotkey, usedBy));
            return;
        }

        if (!Chart.AddHotkey(handler, hotkey))
        {
            _hotkeyProblems.Add(string.Format(Tr.CT_MESSAGE_HOTKEY_NOT_ACCEPTED, parameterName, hotkey));
            return;
        }

        _hotkeysInUse[keys] = parameterName;
    }

    /// <summary>Normalizes a hotkey: "Shift+T", "shift + t", and "T + Shift" all give "SHIFT+T".</summary>
    private static string HotkeyKeys(string hotkey)
    {
        var keys = hotkey
            .Split('+')
            .Select(key => key.Trim().ToUpperInvariant())
            .Select(key => key == "CONTROL" ? "CTRL" : key)
            .OrderBy(key => key, StringComparer.Ordinal);

        return string.Join("+", keys);
    }

    /// <summary>
    /// Reports the hotkeys that could not be set: in the log and in one message box.
    /// Called when the panel is up because the message box is modal.
    /// </summary>
    private void ShowHotkeyProblems()
    {
        if (_hotkeyProblems.Count == 0)
            return;

        foreach (var problem in _hotkeyProblems)
            Print(string.Format(Tr.CT_LOG_HOTKEYS, problem));

        // Not in a backtest: nobody may be there to close a message box.
        if (RunningMode != RunningMode.RealTime)
            return;

        var separator = Environment.NewLine + Environment.NewLine;
        var message = Tr.CT_MESSAGE_HOTKEYS_NOT_SET + separator + string.Join(separator, _hotkeyProblems);

        MessageBox.Show(message, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void OnTimerEvent(object sender, EventArgs e)
    {
        // LogWorkload: the parts of this handler are timed one by one, see NoteWorkloadPart().
        var partStarted = WorkloadPartStart();

        // cTrader reports an unreadable settings file with a delay, so the message is shown from here.
        ShowSettingsFileProblem();

        // A change made by the user is saved first, on every timer event.
        SaveStateAfterChange();
        partStarted = NoteWorkloadPart("settings", partStarted);

        // Asynchronous orders are followed from here until their results are in, see ProcessSentOrders().
        ProcessSentOrders();
        partStarted = NoteWorkloadPart("sent orders", partStarted);

        if (_oneSecondTimer == DateTime.MinValue)
        {
            // Server.Time (UTC), like the comparison below.
            _oneSecondTimer = Server.Time;
            return;
        }
        
        if (Server.Time.Subtract(_oneSecondTimer).TotalSeconds < 1)
            return;
        
        _oneSecondTimer = Server.Time;
        partStarted = NoteWorkloadPart("server time", partStarted);
        try
        {
            // In the Balance - CPR mode, the account size depends on the portfolio risk, which moves with the prices.
            // It is recalculated every second, see Model.UpdateReadOnlyValuesPaced().
            if (Model.AccountSize.Mode == AccountSizeMode.BalanceCpr)
                Model.UpdateReadOnlyValuesPaced();

            Model.UpdateAccountSizeValue(InputRoundingPositionSizeAndPotentialReward);
            partStarted = NoteWorkloadPart("account size", partStarted);
            // The free margin and the planned trade change all the time, so the margin figures are refreshed here too.
            Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);

            // The margin of the portfolio, while the Margin tab shows it, see Model.UpdatePortfolioMarginPaced().
            if (IsPortfolioMarginShown)
                Model.UpdatePortfolioMarginPaced();

            partStarted = NoteWorkloadPart("margin", partStarted);
            SetupWindowView.Update(Model);
            NoteWorkloadPart("panel", partStarted);
        }
        catch (Exception ex)
        {
            _timerUpdateFailureCount++;
            Print(string.Format(Tr.CT_LOG_TIMER_UPDATE_FAILED, _timerUpdateFailureCount, ex.Message));
            if (_timerUpdateFailureCount > 4)
                throw;
        }
    }

    /// <summary>
    /// Notes that the user has changed something in the panel or on the chart.
    /// The next timer event saves the state, see <see cref="SaveStateAfterChange"/>.
    /// </summary>
    private void MarkStateChanged()
    {
        _stateChanged = true;
    }

    /// <summary>
    /// Adds a second handler to every event with which the user changes a setting that is kept for the next start.
    /// A new event that changes a setting needs a line here.
    /// The Trading tab events are in <see cref="MarkStateChangedOnTradingViewEvents"/>.
    /// </summary>
    private void MarkStateChangedOnUserEvents()
    {
        // The open tab and the position of the panel.
        SetupWindowView.WindowActiveChanged += (_, _) => MarkStateChanged();
        SetupWindowView.WindowMoved += (_, _) => MarkStateChanged();

        // Main tab
        SetupWindowView.MainView.TradeTypeChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.TargetPriceChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.StopLossFieldValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.StopLossDefaultClick += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.StopLimitPriceChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.TakeProfitPriceChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.TakeProfitLevelAdded += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.TakeProfitLevelRemoved += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.OrderTypeChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.HideLinesClicked += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.AccountSizeModeChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.AccountValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.RiskPercentageChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.RiskCashValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.PositionSizeValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.PositionMaxSizeClicked += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.AtrPeriodChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.AtrStopLossMultiplierChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.AtrTakeProfitMultiplierChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.AtrTimeFrameChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.StopLossSpreadAdjustChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.TakeProfitSpreadAdjustChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.TakeProfitButtonClick += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.TpLockChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.TakeProfitLockedMultiplierChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.AdditionalTakeProfitButtonClick += (_, _) => MarkStateChanged();
        SetupWindowView.MainView.AdditionalTakeProfitMultiplierChanged += (_, _) => MarkStateChanged();

        // Risk tab
        SetupWindowView.RiskView.IgnoreOrdersWithoutStopLossCheckBoxChecked += (_, _) => MarkStateChanged();
        SetupWindowView.RiskView.IgnoreOrdersWithoutStopLossCheckBoxUnchecked += (_, _) => MarkStateChanged();
        SetupWindowView.RiskView.IgnoreOrdersWithoutTakeProfitCheckBoxChecked += (_, _) => MarkStateChanged();
        SetupWindowView.RiskView.IgnoreOrdersWithoutTakeProfitCheckBoxUnchecked += (_, _) => MarkStateChanged();
        SetupWindowView.RiskView.IncludeOrdersModeChanged += (_, _) => MarkStateChanged();
        SetupWindowView.RiskView.IncludeSymbolsModeChanged += (_, _) => MarkStateChanged();
        SetupWindowView.RiskView.IncludeDirectionsModeChanged += (_, _) => MarkStateChanged();

        // Margin tab
        SetupWindowView.MarginView.LeverageDisplayChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MarginView.MarginUtilizationBaseChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MarginView.MubStartingBalanceChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MarginView.IncludeOrdersModeChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MarginView.IncludeSymbolsModeChanged += (_, _) => MarkStateChanged();
        SetupWindowView.MarginView.IncludeDirectionsModeChanged += (_, _) => MarkStateChanged();

        // The lines on the chart.
        SetupWindowView.ChartLinesView.EntryLineMoved += (_, _) => MarkStateChanged();
        SetupWindowView.ChartLinesView.TargetLineMoved += (_, _) => MarkStateChanged();
        SetupWindowView.ChartLinesView.StopLossLineMoved += (_, _) => MarkStateChanged();
        SetupWindowView.ChartLinesView.StopPriceLineMoved += (_, _) => MarkStateChanged();
    }

    /// <summary>The same for the Trading tab, which is recreated each time it is opened.</summary>
    private void MarkStateChangedOnTradingViewEvents()
    {
        SetupWindowView.TradingView.TrailingStopValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.BreakevenValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.LabelValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.ExpiryValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.OrderCommentValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.AutoSuffixValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxNumberOfTradesTotalValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxNumberOfTradesPerSymbolValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxVolumeTotalValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxVolumePerSymbolValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxRiskTotalValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxRiskPerSymbolValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxMarginPctTotalValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxMarginPctPerSymbolValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxMarginPercentageValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.DisableTradingWhenLinesHiddenCheckBoxChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxSlippageValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxSpreadValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxEntrySlDistanceValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MinEntrySlDistanceValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.MaxRiskPercentageValueChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.SubtractOpenPositionsVolumeCheckBoxChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.SubtractPendingOrdersVolumeCheckBoxChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.DoNotApplyStopLossCheckBoxChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.DoNotApplyTakeProfitCheckBoxChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.AskForConfirmationCheckBoxChanged += (_, _) => MarkStateChanged();

        // The take-profit rows.
        SetupWindowView.TradingView.TpDistribution.FillEquidistantButtonClick += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.TpDistribution.PlaceBeyondMainTpButtonClick += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.TpDistribution.ShareOrPercentageButtonClick += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.TpDistribution.PriceChanged += (_, _) => MarkStateChanged();
        SetupWindowView.TradingView.TpDistribution.PercentageChanged += (_, _) => MarkStateChanged();
    }

    /// <summary>
    /// Saves the state after a change made by the user and makes cTrader write it to disk at once.
    /// Called on every timer event; writes at most once a second.
    /// </summary>
    private void SaveStateAfterChange()
    {
        if (!_stateChanged || !SavesState)
            return;

        // Not when the settings file cannot be used or is still pending (MaySaveState()).
        // The change stays noted.
        if (!MaySaveState())
            return;

        var now = Environment.TickCount64;

        if (now - _stateWrittenAt < StateWriteIntervalMilliseconds)
            return;

        _stateWrittenAt = now;
        _stateChanged = false;

        try
        {
            SaveState();
            FlushState();
        }
        catch (Exception ex)
        {
            // One line in the log is enough.
            if (!_stateSaveFailureReported)
                Print(string.Format(Tr.CT_LOG_STATE_NOT_SAVED, ex.Message));

            _stateSaveFailureReported = true;
        }
    }

    private void ChartMouseDown(ChartMouseEventArgs obj)
    {
        TrySaveAllTextBoxesContent();
    }

    private void TrySaveAllTextBoxesContent() 
    {
        switch (Model.LastKnownState.WindowActive)
        {
            case WindowActive.Main:
                SetupWindowView.MainView.TrySaveTextBoxesContent();
                break;
            case WindowActive.Risk:
                break;
            case WindowActive.Margin:
                SetupWindowView.MarginView.TrySaveTextBoxesContent();
                break;
            case WindowActive.Swaps:
                break;
            case WindowActive.Trading:
                SetupWindowView.TradingView.TrySaveTextBoxesContent();
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private void ModelOnEntryPriceUpdated(object sender, EntryPriceUpdatedEventArgs e)
    {
        //Reason: Entry Line Moved
        //Reason: Set Entry Where Mouse Is
        //Reason: Target Price Changed
        //Reason: Tick Update

        if (e.Reason == EntryPriceUpdateReason.EntryLineMoved)
        {
            if (Model.TradeType == TradeType.Buy && 
                e.EntryPrice < Model.StopLoss.Price &&
                Model.EntryPrice < Bid)
            {
                //This is now a sell stop order
                Model.TradeType = TradeType.Sell;
                Model.UpdateStopLossPriceFromPips();
                Model.UpdateTakeProfitPriceFromPips();
            }
            else if (Model.TradeType == TradeType.Buy && 
                     e.EntryPrice < Model.StopLoss.Price 
                     && Model.EntryPrice > Ask)
            {
                //This is now a sell limit order
                Model.TradeType = TradeType.Sell;
                Model.UpdateStopLossPriceFromPips();
                Model.UpdateTakeProfitPriceFromPips();
            }
            else if (Model.TradeType == TradeType.Sell && 
                     e.EntryPrice > Model.StopLoss.Price &&
                     Model.EntryPrice > Ask)
            {
                //This is now a buy stop order
                Model.TradeType = TradeType.Buy;
                Model.UpdateStopLossPriceFromPips();
                Model.UpdateTakeProfitPriceFromPips();
            }
            else if (Model.TradeType == TradeType.Sell && 
                     e.EntryPrice > Model.StopLoss.Price && 
                     Model.EntryPrice < Bid)
            {
                //This is now a buy limit order
                Model.TradeType = TradeType.Buy;
                Model.UpdateStopLossPriceFromPips();
                Model.UpdateTakeProfitPriceFromPips();
            }
            else
            {
                Model.UpdateStopLossFromEntryPriceChange();
                Model.UpdateTakeProfitsFromEntryPriceChanged();
            }
        }
        else
        {
            if (Model.TradeType == TradeType.Buy && Model.EntryPrice <= Model.StopLoss.Price)
            {
                Model.TradeType = TradeType.Sell;
            }
            else if (Model.TradeType == TradeType.Sell && Model.EntryPrice >= Model.StopLoss.Price)
            {
                Model.TradeType = TradeType.Buy;
            }
            
            Model.UpdateStopLossFromEntryPriceChange();
            Model.UpdateTakeProfitsFromEntryPriceChanged();
        }
        
        Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
        
        SetupWindowView.Update(Model);
    }

    private void SubscribeToTradingViewEvents()
    {
        SetupWindowView.TradingView.TradeButtonClicked += (_, _) => TrySendTrade();
        SetupWindowView.TradingView.TrailingStopValueChanged += TradingViewOnTrailingStopValueChanged;
        SetupWindowView.TradingView.BreakevenValueChanged += TradingViewOnBreakevenValueChanged;
        SetupWindowView.TradingView.LabelValueChanged += TradingViewOnLabelValueChanged;
        SetupWindowView.TradingView.ExpiryValueChanged += TradingViewOnExpiryValueChanged;
        SetupWindowView.TradingView.OrderCommentValueChanged += TradingViewOnOrderCommentValueChanged;
        SetupWindowView.TradingView.AutoSuffixValueChanged += TradingViewOnAutoSuffixValueChanged;
        SetupWindowView.TradingView.MaxNumberOfTradesTotalValueChanged += TradingViewOnMaxNumberOfTradesTotalValueChanged;
        SetupWindowView.TradingView.MaxNumberOfTradesPerSymbolValueChanged +=
            TradingViewOnMaxNumberOfTradesPerSymbolValueChanged;
        SetupWindowView.TradingView.MaxVolumeTotalValueChanged += TradingViewOnMaxVolumeTotalValueChanged;
        SetupWindowView.TradingView.MaxVolumePerSymbolValueChanged += TradingViewOnMaxVolumePerSymbolValueChanged;
        SetupWindowView.TradingView.MaxRiskTotalValueChanged += TradingViewOnMaxRiskTotalValueChanged;
        SetupWindowView.TradingView.MaxRiskPerSymbolValueChanged += TradingViewOnMaxRiskPerSymbolValueChanged;
        SetupWindowView.TradingView.MaxMarginPctTotalValueChanged += TradingViewOnMaxMarginPctTotalValueChanged;
        SetupWindowView.TradingView.MaxMarginPctPerSymbolValueChanged += TradingViewOnMaxMarginPctPerSymbolValueChanged;
        SetupWindowView.TradingView.MaxMarginPercentageValueChanged += TradingViewOnMaxMarginPercentageValueChanged;
        SetupWindowView.TradingView.DisableTradingWhenLinesHiddenCheckBoxChanged +=
            TradingViewOnDisableTradingWhenLinesHiddenCheckBoxChanged;
        SetupWindowView.TradingView.MaxSlippageValueChanged += TradingViewOnMaxSlippageValueChanged;
        SetupWindowView.TradingView.MaxSpreadValueChanged += TradingViewOnMaxSpreadValueChanged;
        SetupWindowView.TradingView.MaxEntrySlDistanceValueChanged += TradingViewOnMaxEntrySlDistanceValueChanged;
        SetupWindowView.TradingView.MinEntrySlDistanceValueChanged += TradingViewOnMinEntrySlDistanceValueChanged;
        SetupWindowView.TradingView.MaxRiskPercentageValueChanged += TradingViewOnMaxRiskPercentageValueChanged;
        SetupWindowView.TradingView.SubtractOpenPositionsVolumeCheckBoxChanged +=
            TradingViewOnSubtractOpenPositionsVolumeCheckBoxChanged;
        SetupWindowView.TradingView.SubtractPendingOrdersVolumeCheckBoxChanged +=
            TradingViewOnSubtractPendingOrdersVolumeCheckBoxChanged;
        SetupWindowView.TradingView.DoNotApplyStopLossCheckBoxChanged += TradingViewOnDoNotApplyStopLossCheckBoxChanged;
        SetupWindowView.TradingView.DoNotApplyTakeProfitCheckBoxChanged += TradingViewOnDoNotApplyTakeProfitCheckBoxChanged;
        SetupWindowView.TradingView.AskForConfirmationCheckBoxChanged += TradingViewOnDoNotApplyBreakevenCheckBoxChanged;
        SetupWindowView.TradingView.TpDistribution.FillEquidistantButtonClick += TradingViewOnFillEquidistantButtonClick;
        SetupWindowView.TradingView.TpDistribution.PlaceBeyondMainTpButtonClick += TradingViewOnPlaceBeyondMainTpButtonClick;
        SetupWindowView.TradingView.TpDistribution.ShareOrPercentageButtonClick += TradingViewOnShareOrPercentageButtonClick;
        SetupWindowView.TradingView.TpDistribution.PriceChanged += TradingViewOnPriceChanged;
        SetupWindowView.TradingView.TpDistribution.PercentageChanged += TradingViewOnPercentageChanged;
        SetupWindowView.TradingView.Click += _ => SetupWindowView.TradingView.TrySaveTextBoxesContent();

        MarkStateChangedOnTradingViewEvents();
    }

    private void ProcessVolumeDistribution()
    {
        List<int> volumes;

        switch (Model.TakeProfits.SizeDistributionMode)
        {
            case SizeDistributionMode.Ascending:
                
                volumes = DistributeVolumes(Model.TakeProfits.List.Count);
                volumes.Reverse();

                for (int i = 0; i < Model.TakeProfits.List.Count; i++)
                {
                    Model.TakeProfits.List[i].Distribution = volumes[i];
                }

                break;
            case SizeDistributionMode.Descending:
                
                volumes = DistributeVolumes(Model.TakeProfits.List.Count);

                for (int i = 0; i < Model.TakeProfits.List.Count; i++)
                {
                    Model.TakeProfits.List[i].Distribution = volumes[i];
                }

                break;
            case SizeDistributionMode.EquallyDistributed:
                
                for (int i = 0; i < Model.TakeProfits.List.Count; i++)
                {
                    Model.TakeProfits.List[i].Distribution =
                        EqualShare(Model.TakeProfits.List.Count);
                }

                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    /// <summary>The equal share of every take-profit in percent: 100 / count, rounded down to one decimal place.</summary>
    private static double EqualShare(int count)
    {
        return TakeProfits.EqualShare(count);
    }

    private void ChangeDistributionMode()
    {
        if (Model.TakeProfits.SizeDistributionMode == SizeDistributionMode.Ascending)
            Model.TakeProfits.SizeDistributionMode = SizeDistributionMode.Descending;
        else if (Model.TakeProfits.SizeDistributionMode == SizeDistributionMode.Descending)
            Model.TakeProfits.SizeDistributionMode = SizeDistributionMode.EquallyDistributed;
        else if (Model.TakeProfits.SizeDistributionMode == SizeDistributionMode.EquallyDistributed)
            Model.TakeProfits.SizeDistributionMode = SizeDistributionMode.Ascending;
    }

    private List<int> DistributeVolumes(int numTrades)
    {
        // Predefined percentages
        int[] fixedPercentages = { 50, 25, 13, 6, 3, 2, 1 };
        int remainingPercentage = 100;
        List<int> distribution = new List<int>();

        // Assign fixed percentages
        for (int i = 0; i < Math.Min(numTrades, fixedPercentages.Length); i++)
        {
            distribution.Add(fixedPercentages[i]);
            remainingPercentage -= fixedPercentages[i];
        }

        // Adjust remaining percentages to ensure the total sums to 100
        if (numTrades > fixedPercentages.Length)
        {
            for (int i = distribution.Count; i < numTrades; i++)
            {
                distribution.Add(0);
            }
        }
        else
        {
            int lastIndex = distribution.Count - 1;
            distribution[lastIndex] += remainingPercentage; // Adjust the last percentage
        }

        return distribution;
    }

    private void OnTickEvent(object sender, PositionSizerTickEventArgs e)
    {
        if (double.IsNaN(e.Ask) || double.IsNaN(e.Bid))
            return;

        SetupWindowView.UpdateSpread(Model);
        // The Costs side panel shows the spread, so it follows every tick.
        SetupWindowView.UpdateCosts(Model);

        if (SetupWindowView.ViewUsed == SetupWindowView.RiskView)
        {
            // On every tick, unless the portfolio is slow to calculate, see Model.UpdateReadOnlyValuesPaced().
            Model.UpdateReadOnlyValuesPaced();
            SetupWindowView.RiskView.Update(Model);
        }

        if (Model is { IsAtrModeActive: true } && InputShowAtrOptions)
            SetupWindowView.MainView.UpdateAtrValue(Model, Symbol);

        if (Model.OrderType != OrderType.Instant)
        {
            //Pending/stop-limit orders don't track the entry price on tick, but their effective (spread-adjusted)
            //SL/TP still move with the spread, so keep PS/risk/reward in sync whenever Spread Adjustment is active
            //(both ATR and non-ATR modes). Instant orders already recompute every tick via the entry-price update below.
            if (Model.StopLossSpreadAdjusted || Model.TakeProfitSpreadAdjusted)
            {
                Model.UpdateTradeSizeValues(InputRoundingPositionSizeAndPotentialReward);
                SetupWindowView.Update(Model);
            }

            return;
        }

        Model.UpdateEntryPrice(Model.TradeType == TradeType.Buy ? e.Ask : e.Bid, EntryPriceUpdateReason.TickUpdate);
    }

    private void OnStopEvent(object sender, EventArgs e)
    {
        if (!InputKeepLinesWhenRobotIsStopped)
            SetupWindowView.ChartLinesView.RemoveLines();
        else
        {
            foreach (var line in SetupWindowView.ChartLinesView.HorizontalLines)
            {
                line.IsInteractive = true;
                line.IsHidden = false;
            }
        }
    }
    
    private void SetupWindowViewOnWindowActiveChanged(object sender, WindowActiveChangedEventArgs e)
    {
        Model.LastKnownState.WindowActive = e.WindowActive;
        
        if (e.WindowActive == WindowActive.Trading)
        {
            SubscribeToTradingViewEvents();
            //SetupWindowView.TradingView.Refresh(PositionSizerModel.Model);
            SetupWindowView.TradingView.UpdateValues(Model);
        }
        else if (e.WindowActive == WindowActive.Risk)
        {
            Model.UpdateReadOnlyValues();
            SetupWindowView.RiskView.Update(Model);
            LogPortfolioInputsNow();
        }
        // The Margin and Swaps tabs are filled when they are opened (RefreshOnlyShownTab).
        else if (e.WindowActive == WindowActive.Margin)
        {
            // The margin of the portfolio is calculated when this tab is opened.
            if (InputShowAdditionalMarginSettings)
                Model.UpdatePortfolioMargin();

            SetupWindowView.MarginView.Update(Model);
        }
        else if (e.WindowActive == WindowActive.Swaps)
        {
            SetupWindowView.SwapsView.Update(Model);
        }
    }

    private void ChangeOrderTypeTo(OrderType orderType)
    {
        var previousOrderType = Model.OrderType;

        if (previousOrderType == OrderType.StopLimit && orderType != OrderType.StopLimit
            && Model.StopLimitMode == TargetMode.Pips && Model.StopLimitPrice != 0)
            Model.SyncStopLimitPipsDistanceFromPrice();

        Model.OrderType = orderType;
        
        if (Model.OrderType == OrderType.StopLimit)
        {
            if (Model.StopLimitPrice == 0)
                SetDefaultStopLimitPrice();
            else if (Model.StopLimitMode == TargetMode.Pips && Model.StopLimitPipsDistance > 0)
                Model.ChangeStopLimitPips(Model.StopLimitPipsDistance);

            SetupWindowView.ChartLinesView.DrawStopPriceLinesAndText(Model);
        }
        else
        {
            SetupWindowView.ChartLinesView.RemoveStopPriceLinesAndText();
        }
    }
}