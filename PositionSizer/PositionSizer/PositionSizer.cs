// -------------------------------------------------------------------------------
//   Calculates risk-based position size for your account.
//   Allows trade execution based the calculation results.
//   WARNING: No warranty. This EA is offered "as is". Use at your own risk.
//   Note: Pressing Shift+T will open a trade.
//   
//   Version 1.30
//   Copyright 2024-2026, EarnForex.com
//   https://www.earnforex.com/ctrader-robots/cTrader-Position-Sizer/
// -------------------------------------------------------------------------------

// The language for the names, the groups, and the descriptions of the input parameters.
// Uncomment the line with the chosen language and re-compile.
//#define INPUTS_IN_ARABIC
//#define INPUTS_IN_CHINESE_SIMPLIFIED
//#define INPUTS_IN_CHINESE_TRADITIONAL
//#define INPUTS_IN_JAPANESE
//#define INPUTS_IN_PORTUGUESE
//#define INPUTS_IN_RUSSIAN
//#define INPUTS_IN_SPANISH
//#define INPUTS_IN_UKRAINIAN

// Nothing to change below.
// L is the class with the input texts of the chosen language ("global using").
#if INPUTS_IN_ARABIC
global using L = cAlgo.Robots.InputsArabic;
#elif INPUTS_IN_CHINESE_SIMPLIFIED
global using L = cAlgo.Robots.InputsChineseSimplified;
#elif INPUTS_IN_CHINESE_TRADITIONAL
global using L = cAlgo.Robots.InputsChineseTraditional;
#elif INPUTS_IN_JAPANESE
global using L = cAlgo.Robots.InputsJapanese;
#elif INPUTS_IN_PORTUGUESE
global using L = cAlgo.Robots.InputsPortuguese;
#elif INPUTS_IN_RUSSIAN
global using L = cAlgo.Robots.InputsRussian;
#elif INPUTS_IN_SPANISH
global using L = cAlgo.Robots.InputsSpanish;
#elif INPUTS_IN_UKRAINIAN
global using L = cAlgo.Robots.InputsUkrainian;
#else
global using L = cAlgo.Robots.InputsEnglish;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.RiskManagers;
using cAlgo.Robots.Tools;
using PositionSizer.XTextBoxControl.ByTypes;
using PositionSizer.XTextBoxControl.ControlValue;

namespace cAlgo.Robots;

public class PositionSizerTickEventArgs : EventArgs
{
    public double Bid { get; }
    public double Ask { get; }
    public DateTime Time { get; }

    public PositionSizerTickEventArgs(double bid, double ask, DateTime time)
    {
        Bid = bid;
        Ask = ask;
        Time = time;
    }
}

[Robot(AccessRights = AccessRights.None)]
public partial class PositionSizer : Robot,
    ISetupWindowResources,
    IModelResources,
    IBreakEvenResources,
    ITrailingStopResources
{
    public SetupWindowView SetupWindowView { get; private set; }
    public event EventHandler TimerEvent;
    public event EventHandler StopEvent;
    /// <summary>Fired from OnTick() so tick updates keep working after PC sleep/wake (Symbol.Tick does not).</summary>
    public event EventHandler<PositionSizerTickEventArgs> TickEvent;
    public IModel Model { get; set; }
    public const string Version = "v1.30";
    public CustomStyle CustomStyle { get; private set; }
    public BreakEven BreakEven { get; private set; }
    public TrailingStop TrailingStop { get; private set; }
    public int IndexForLabelReference { get; set; }
    private readonly List<IRiskManager> _riskManagers = new();
    // The inputs that differ from those of the previous start.
    // Empty when the previous ones are not known.
    private List<string> _changedProperties = new();
    // The "TP Multiplier(s) for SL Value" input as it was at the last start.
    private string _previousTakeProfitMultipliersInput;
    private string _fileTag;
    // The name of the settings file in the local storage ("Settings File").
    // Empty when the state is that of this instance.
    private string _settingsFileName = string.Empty;
    // A settings file problem to show to the user once the panel is up; null when none.
    private string _settingsFileProblem;
    // The settings file gave nothing at the start and has not been written since.
    // cTrader does not say whether it is missing or unreadable.
    private bool _settingsFilePending;
    // When a pending settings file may be written (Environment.TickCount64).
    private long _settingsFileHoldUntil = long.MaxValue;
    private const int SettingsFileHoldMilliseconds = 3000;
    // The state is no longer saved in this run because the settings file cannot be used.
    private bool _stateSavingStopped;
    public string CleanBrokerName {get; private set;}
    /// <summary>
    /// Ctrl and Shift multipliers for the +/- buttons.
    /// Null while the multipliers are off (UseKeyMultipliers).
    /// </summary>
    public KeyMultiplierFeature KeyMultiplierFeature { get; private set; }

    /// <summary>
    /// Used for KeepPanelAsIs
    /// Need a way to know if the symbol has changed
    /// Also used with a settings file.
    /// </summary>
    private bool _symbolHasChanged;

    public const int ControlHeight = 26;

    /// <summary>
    /// Debugging aid: with true, the log gets a workload line every WorkloadLogSeconds.
    /// It shows how long ticks, timer events, and order events took.
    /// Not a const, to avoid an unreachable code warning.
    /// </summary>
    private static readonly bool LogWorkload = false;
    private const int WorkloadLogSeconds = 5;

    /// <summary>
    /// Debugging aid: with true, opening the Risk tab logs the inputs of the portfolio calculation.
    /// Not a const, to avoid an unreachable code warning.
    /// </summary>
    private static readonly bool LogPortfolioInputs = false;

    // Workload log: the start of the period and of the last timer event, then the figures of the period.
    private long _workloadPeriodStart;
    private long _workloadLastTimerStart;
    private int _workloadTicks;
    private int _workloadTimerEvents;
    private double _workloadTickMs;
    private double _workloadTimerMs;
    private double _workloadLongestMs;
    private double _workloadLongestTimerGapMs;
    // The part of the longest gap spent outside ticks and timer events, and the time spent in them since the last timer event.
    private double _workloadLongestGapOutsideMs;
    private double _workloadBusyMs;
    // The parts of the current timer event and of the slowest one of the period.
    private readonly StringBuilder _workloadParts = new StringBuilder();
    private string _workloadSlowestParts = "";
    private double _workloadSlowestTimerMs;
    // Order events handled in the period: count, total time, and the longest.
    private int _workloadOrderEvents;
    private double _workloadOrderEventMs;
    private double _workloadLongestOrderEventMs;

    protected override void OnStart()
    {
        // Load the texts in the language of the Language input before anything is shown or logged.
        Tr.Load(InputLanguage);

        if (Symbol.LotSize == 0)
        {
            var msgText = string.Format(Tr.CT_MESSAGE_ZERO_LOT_SIZE, InputFallbackLotSize);
            MessageBox.Show(msgText, Tr.CT_CAPTION_WARNING + "!", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        
        //System.Diagnostics.Debugger.Launch();

        // IndexForLabelReference = RunningMode == RunningMode.VisualBacktesting
        //     ? Bars.Count - 1 - 10
        //     : Chart.LastVisibleBarIndex - 10;
        Initialize();
    }

    protected override void OnBar()
    {
        base.OnBar();
    }

    protected override void OnTick()
    {
        var started = LogWorkload ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;

        TickEvent?.Invoke(this, new PositionSizerTickEventArgs(Symbol.Bid, Symbol.Ask, Server.Time));
        _riskManagers.ForEach(rm => rm.Check());

        if (LogWorkload)
            NoteWorkload(started, false);
    }

    protected override void OnTimer()
    {
        var started = LogWorkload ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;

        if (LogWorkload)
            _workloadParts.Clear();

        OnTimerEvent();

        if (LogWorkload)
            NoteWorkload(started, true);
    }

    /// <summary>LogWorkload: records a handled tick or timer event and writes the log line when the period is over.</summary>
    private void NoteWorkload(long started, bool isTimerEvent)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var milliseconds = WorkloadMilliseconds(started, now);

        if (isTimerEvent)
        {
            _workloadTimerEvents++;
            _workloadTimerMs += milliseconds;

            if (_workloadLastTimerStart != 0)
            {
                var timerGapMs = WorkloadMilliseconds(_workloadLastTimerStart, started);

                if (timerGapMs > _workloadLongestTimerGapMs)
                {
                    _workloadLongestTimerGapMs = timerGapMs;
                    // Less the time spent in ticks and timer events.
                    _workloadLongestGapOutsideMs = Math.Max(0, timerGapMs - _workloadBusyMs);
                }
            }

            _workloadLastTimerStart = started;
            _workloadBusyMs = milliseconds;

            if (milliseconds > _workloadSlowestTimerMs)
            {
                _workloadSlowestTimerMs = milliseconds;
                _workloadSlowestParts = _workloadParts.ToString();
            }
        }
        else
        {
            _workloadTicks++;
            _workloadTickMs += milliseconds;
            _workloadBusyMs += milliseconds;
        }

        _workloadLongestMs = Math.Max(_workloadLongestMs, milliseconds);

        if (_workloadPeriodStart == 0)
        {
            _workloadPeriodStart = now;
            return;
        }

        var periodMs = WorkloadMilliseconds(_workloadPeriodStart, now);

        if (periodMs < WorkloadLogSeconds * 1000)
            return;

        Print($"Workload of the last {periodMs / 1000:F1} s: {_workloadTicks} ticks handled in {_workloadTickMs:F0} ms, "
              + $"{_workloadTimerEvents} timer events in {_workloadTimerMs:F0} ms; the longest of them took {_workloadLongestMs:F0} ms; "
              + $"the longest time from one timer event to the next was {_workloadLongestTimerGapMs:F0} ms, "
              + $"{_workloadLongestGapOutsideMs:F0} ms of it outside the ticks and timer events of the robot "
              + $"({InputRefreshMilliseconds} ms while the robot keeps up).");

        if (_workloadSlowestParts.Length > 0)
            Print($"Slowest timer event of that time, {_workloadSlowestTimerMs:F0} ms: {_workloadSlowestParts}.");

        var portfolioReport = Model?.TakePortfolioWalkReport();

        if (!string.IsNullOrEmpty(portfolioReport))
            Print($"Portfolio risk in that time: {portfolioReport}.");

        if (_workloadOrderEvents > 0)
            Print($"Position and order events of that time: {_workloadOrderEvents} handled in {_workloadOrderEventMs:F0} ms, the longest of them {_workloadLongestOrderEventMs:F0} ms.");

        _workloadPeriodStart = now;
        _workloadTicks = 0;
        _workloadTimerEvents = 0;
        _workloadTickMs = 0;
        _workloadTimerMs = 0;
        _workloadLongestMs = 0;
        _workloadLongestTimerGapMs = 0;
        _workloadLongestGapOutsideMs = 0;
        _workloadSlowestParts = "";
        _workloadSlowestTimerMs = 0;
        _workloadOrderEvents = 0;
        _workloadOrderEventMs = 0;
        _workloadLongestOrderEventMs = 0;
    }

    /// <summary>LogWorkload: the start time of a timer event part; zero when nothing is logged.</summary>
    private long WorkloadPartStart()
    {
        return LogWorkload ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
    }

    /// <summary>LogWorkload: records a finished timer event part and returns the start time of the next one.</summary>
    private long NoteWorkloadPart(string name, long started)
    {
        if (!LogWorkload)
            return 0;

        var now = System.Diagnostics.Stopwatch.GetTimestamp();

        if (_workloadParts.Length > 0)
            _workloadParts.Append(", ");

        _workloadParts.Append(name).Append(' ').Append(WorkloadMilliseconds(started, now).ToString("F0"));

        return now;
    }

    /// <summary>LogWorkload: records a handled order event that started at the given time.</summary>
    private void NoteWorkloadOrderEvent(long started)
    {
        if (!LogWorkload)
            return;

        var milliseconds = WorkloadMilliseconds(started, System.Diagnostics.Stopwatch.GetTimestamp());

        _workloadOrderEvents++;
        _workloadOrderEventMs += milliseconds;
        _workloadLongestOrderEventMs = Math.Max(_workloadLongestOrderEventMs, milliseconds);
    }

    /// <summary>LogPortfolioInputs: logs what the portfolio of the Risk tab is calculated from.</summary>
    private void LogPortfolioInputsNow()
    {
        if (!LogPortfolioInputs)
            return;

        foreach (var line in Model.DescribePortfolio().Split('\n'))
        {
            if (line.Length > 0)
                Print(line);
        }
    }

    private static double WorkloadMilliseconds(long startTimestamp, long endTimestamp)
    {
        return (endTimestamp - startTimestamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    protected override void OnStop()
    {
        // Detach from the static Logger event so this instance is no longer rooted after stop.
        if (_logHandler != null)
        {
            Logger.LogEvent -= _logHandler;
            _logHandler = null;
        }

        OnStopEvent();
    }

    protected override void OnException(Exception exception)
    {
        // A local storage error is not a failure of the robot: it is logged or shown in a message.
        if (HandleLocalStorageError(exception))
            return;

        Print("Message ", exception.Message);
        Print("Stack Trace", exception.StackTrace);
        
        var sbException = new StringBuilder();
        sbException.AppendLine($"Message: {exception.Message}");
        sbException.AppendLine($"StackTrace: {exception.StackTrace}");
        
        Chart.DrawStaticText("Error",
            sbException.ToString(),
            VerticalAlignment.Top,
            HorizontalAlignment.Right,
            Color.Red);

        if (exception.InnerException != null)
        {
            var sbInnerException = new StringBuilder();
            sbInnerException.AppendLine($"Message: {exception.InnerException.Message}");
            sbInnerException.AppendLine($"StackTrace: {exception.InnerException.StackTrace}");
            
            Chart.DrawStaticText("Inner Error", sbInnerException.ToString(), VerticalAlignment.Bottom, HorizontalAlignment.Right, Color.OrangeRed);
        }
    }

    protected virtual void OnTimerEvent()
    {
        if (!LogWorkload)
        {
            TimerEvent?.Invoke(this, EventArgs.Empty);
            return;
        }

        // LogWorkload: the same handlers, one by one, each timed.
        var handlers = TimerEvent?.GetInvocationList();

        if (handlers == null)
            return;

        foreach (var handler in handlers)
        {
            var handlerStarted = System.Diagnostics.Stopwatch.GetTimestamp();

            ((EventHandler)handler).Invoke(this, EventArgs.Empty);

            NoteWorkloadPart(handler.Target?.GetType().Name ?? "handler", handlerStarted);
        }
    }

    protected virtual void OnStopEvent()
    {
        StopEvent?.Invoke(this, EventArgs.Empty);
    }

    public IEnumerable<Position> PositionsByLabel
    {
        get
        {
            return Model.Label == string.Empty 
                ? Positions 
                : Positions.Where(p => p.Label == Model.Label);
        }
    }

    public IEnumerable<PendingOrder> PendingOrdersByLabel
    {
        get
        {
            return Model.Label == string.Empty 
                ? PendingOrders
                : PendingOrders.Where(p => p.Label == Model.Label);
        }
    }

    private void Initialize()
    {
        SetBrokerName();
        SetFileTag();
        ProcessOldAndNewParametersIfNeeded();
        SetSettingsFile();
        SetIndexForLabels();
        SetStyles();
        SetLogger();
        SetKeyMultiplier();
        
        Model = LoggingProxy<IModel>.Create(new Model(this));
        
        var storageModel = LoadSavedModel();

        // A settings file is shared by all symbols, so it is handled as "Keep Panel As Is".
        if (UsesSettingsFile)
            InputSymbolChangeAction = SymbolChangeAction.KeepPanelAsIs;
        
        Model.Version = Version;
        Model.SymbolName = SymbolName.Replace(" ", "");
        
        var canImplementModel = CanImplementModelOrPropertyChange(storageModel);
        ReportSettingsFile(storageModel);

        if (canImplementModel)
            storageModel.SetResources(this);
        
        SetTradeType(canImplementModel, storageModel);
        
        Model.OrderType = canImplementModel && !_changedProperties.Contains("InputOrderType")
            ? storageModel.OrderType
            : InputOrderType;
        
        SetEntryPrice(canImplementModel, storageModel);
        SetAccountSize(canImplementModel, storageModel);
        
        Model.HideLines = canImplementModel && !_changedProperties.Contains("InputShowLinesByDefault")
            ? storageModel.HideLines
            : !InputShowLinesByDefault;

        // The Costs side panel is shown as it was left, unless the "Show Costs Panel" input has changed.
        Model.ShowCostsPanel = canImplementModel && !_changedProperties.Contains("InputShowCostsPanel")
            ? storageModel.ShowCostsPanel
            : InputShowCostsPanel;
        
        SetLastKnownState(canImplementModel, storageModel);
        SetTakeProfits(canImplementModel, storageModel);
        KeepOneTakeProfitOnNettedAccount();
        SetStopLoss(canImplementModel, storageModel);
        SetStopLimitPrice(canImplementModel, storageModel);
        SetTradeSize(canImplementModel, storageModel);
        SetBreakevenManager();
        SetTrailingStopManager();
        
        Model.Label = canImplementModel && !_changedProperties.Contains("InputLabel")
            ? storageModel.Label
            : InputLabel;
        
        Model.Comment = canImplementModel && !_changedProperties.Contains("InputCommentary")
            ? storageModel.Comment
            : InputCommentary;
        
        Model.AutoSuffix = canImplementModel && !_changedProperties.Contains("InputAutoSuffix")
            ? storageModel.AutoSuffix
            : InputAutoSuffix;
        
        Model.MaxSlippagePips = canImplementModel && !_changedProperties.Contains("InputMaxSlippagePips")
            ? storageModel.MaxSlippagePips
            : InputMaxSlippagePips;
        
        Model.MaxSpreadPips = canImplementModel && !_changedProperties.Contains("InputMaxSpreadPips")
            ? storageModel.MaxSpreadPips
            : InputMaxSpreadPips;
        
        Model.MaxEntryStopLossDistancePips =
            canImplementModel && !_changedProperties.Contains("InputMaxEntryStopLossDistancePips")
                ? storageModel.MaxEntryStopLossDistancePips
                : InputMaxEntryStopLossDistancePips;
        
        Model.MinEntryStopLossDistancePips =
            canImplementModel && !_changedProperties.Contains("InputMinEntryStopLossDistancePips")
                ? storageModel.MinEntryStopLossDistancePips
                : InputMinEntryStopLossDistancePips;
        
        Model.MaxRiskPercentage =
            canImplementModel && !_changedProperties.Contains("InputMaxRiskPercentage")
                ? storageModel.MaxRiskPercentage
                : InputMaxRiskPercentage;

        Model.MaxMarginPercentage =
            canImplementModel && !_changedProperties.Contains("InputMaxMarginPercentage")
                ? storageModel.MaxMarginPercentage
                : InputMaxMarginPercentage;
        
        // Both inputs are in lots.
        Model.MaxLotsTotal = canImplementModel && !_changedProperties.Contains("InputMaxPositionSizeTotalForTradingTab")
            ? storageModel.MaxLotsTotal
            : InputMaxPositionSizeTotalForTradingTab;
        
        Model.MaxLotsPerSymbol =
            canImplementModel && !_changedProperties.Contains("InputMaxPositionSizePerSymbolForTradingTab")
                ? storageModel.MaxLotsPerSymbol
                : InputMaxPositionSizePerSymbolForTradingTab;
        
        Model.SubtractOpenPositionsVolume = canImplementModel && !_changedProperties.Contains("InputSubtractOpv")
            ? storageModel.SubtractOpenPositionsVolume
            : InputSubtractOpv;
        
        Model.SubtractPendingOrdersVolume = canImplementModel && !_changedProperties.Contains("InputSubtractPov")
            ? storageModel.SubtractPendingOrdersVolume
            : InputSubtractPov;
        
        Model.DoNotApplyStopLoss = canImplementModel && !_changedProperties.Contains("InputDoNotApplyStopLoss")
            ? storageModel.DoNotApplyStopLoss
            : InputDoNotApplyStopLoss;
        
        Model.DoNotApplyTakeProfit = canImplementModel && !_changedProperties.Contains("InputDoNotApplyTakeProfit")
            ? storageModel.DoNotApplyTakeProfit
            : InputDoNotApplyTakeProfit;
        
        Model.AskForConfirmation = canImplementModel && !_changedProperties.Contains("InputAskForConfirmation")
            ? storageModel.AskForConfirmation
            : InputAskForConfirmation;
        
        Model.TrailingStopPips = canImplementModel && !_changedProperties.Contains("InputTrailingStopPips")
            ? storageModel.TrailingStopPips
            : InputTrailingStopPips;
        
        Model.BreakEvenPips = canImplementModel && !_changedProperties.Contains("InputBreakevenPips")
            ? storageModel.BreakEvenPips
            : InputBreakevenPips;
        
        Model.ExpirationSeconds = canImplementModel && !_changedProperties.Contains("InputExpirySeconds")
            ? storageModel.ExpirationSeconds
            : InputExpirySeconds;
        
        Model.MaxNumberOfTradesTotal = canImplementModel && !_changedProperties.Contains("InputMaxNumberOfTradesTotal")
            ? storageModel.MaxNumberOfTradesTotal
            : InputMaxNumberOfTradesTotal;
        
        Model.MaxNumberOfTradesPerSymbol =
            canImplementModel && !_changedProperties.Contains("InputMaxNumberOfTradesPerSymbol")
                ? storageModel.MaxNumberOfTradesPerSymbol
                : InputMaxNumberOfTradesPerSymbol;
        
        Model.MaxRiskPctTotal = canImplementModel && !_changedProperties.Contains("InputMaxRiskTotal")
            ? storageModel.MaxRiskPctTotal
            : InputMaxRiskTotal;
        
        Model.MaxRiskPctPerSymbol = canImplementModel && !_changedProperties.Contains("InputMaxRiskPerSymbol")
            ? storageModel.MaxRiskPctPerSymbol
            : InputMaxRiskPerSymbol;

        Model.MaxMarginPctTotal = canImplementModel && !_changedProperties.Contains("InputMaxMarginPctTotal")
            ? storageModel.MaxMarginPctTotal
            : InputMaxMarginPctTotal;

        Model.MaxMarginPctPerSymbol = canImplementModel && !_changedProperties.Contains("InputMaxMarginPctPerSymbol")
            ? storageModel.MaxMarginPctPerSymbol
            : InputMaxMarginPctPerSymbol;

        if (Model.MaxMarginPctTotal != 0 && Model.MaxMarginPctTotal < Model.MaxMarginPctPerSymbol)
            Model.MaxMarginPctTotal = Model.MaxMarginPctPerSymbol;
        
        Model.DisableTradingWhenLinesAreHidden =
            canImplementModel && !_changedProperties.Contains("InputDisableTradingWhenLinesAreHidden")
                ? storageModel.DisableTradingWhenLinesAreHidden
                : InputDisableTradingWhenLinesAreHidden;
        
        //For Risk Model
        
        Model.IncludeOrdersMode = canImplementModel && !_changedProperties.Contains("InputIncludeOrdersMode")
            ? storageModel.IncludeOrdersMode
            : InputIncludeOrdersMode;

        Model.IgnoreOrdersWithoutStopLoss =
            canImplementModel && !_changedProperties.Contains("InputIgnoreOrdersWithoutStopLoss")
                ? storageModel.IgnoreOrdersWithoutStopLoss
                : InputIgnoreOrdersWithoutStopLoss;
        
        Model.IgnoreOrdersWithoutTakeProfit =
            canImplementModel && !_changedProperties.Contains("InputIgnoreOrdersWithoutTakeProfit")
                ? storageModel.IgnoreOrdersWithoutTakeProfit
                : InputIgnoreOrdersWithoutTakeProfit;
        
        Model.IncludeSymbolsMode = canImplementModel && !_changedProperties.Contains("InputIncludeSymbolsMode")
            ? storageModel.IncludeSymbolsMode
            : InputIncludeSymbolsMode;
        
        Model.IncludeDirectionsMode = canImplementModel && !_changedProperties.Contains("InputIncludeDirectionsMode")
            ? storageModel.IncludeDirectionsMode
            : InputIncludeDirectionsMode;
        
        SetCurrentPortfolio(canImplementModel, storageModel);
        SetPotentialPortfolio(canImplementModel, storageModel);
        
        //For Margin Model
        Model.CustomLeverage = canImplementModel && !_changedProperties.Contains("InputCustomLeverage")
            ? storageModel.CustomLeverage
            : InputCustomLeverage;

        Model.MarginUtilizationBase = canImplementModel && !_changedProperties.Contains("InputDefaultMarginUtilizationBase")
            ? storageModel.MarginUtilizationBase
            : InputDefaultMarginUtilizationBase;

        Model.MubStartingBalance = canImplementModel && !_changedProperties.Contains("InputDefaultMubStartingBalance")
            ? storageModel.MubStartingBalance
            : InputDefaultMubStartingBalance;

        SetAtrSettings(canImplementModel, storageModel);

        // Trade size is set — apply MQL5 ProcessTPChange for locked TP, or refresh CommissionPipsExtra cache.
        if (Model.TakeProfits.LockedOnStopLoss)
            Model.UpdateTakeProfitPipsLockedOnStopLoss();
        else
            Model.RefreshCommissionPipsExtra();

        if (SavesState)
        {
            StopEvent += (_, _) =>
            {
                //Print($"Stop Event Fired...");
                // Not when the settings file cannot be used or is still pending, see MaySaveState().
                if (!MaySaveState())
                    return;

                // A failure here must not interrupt the stop.
                try
                {
                    SaveState();
                    FlushState();
                }
                catch (Exception exception)
                {
                    Print(string.Format(Tr.CT_LOG_STATE_NOT_SAVED, exception.Message));
                }
            };
        }

        Model.UpdateMarginValues(AssetConverter, InputRoundingPositionSizeAndPotentialReward);
        SetupWindowView = new SetupWindowView(this);
        
        if (InputUseLastSavedSettings && RunningMode == RunningMode.RealTime)
            SetupWindowView.UpdateState(Model.LastKnownState);
        
        StartPresenter();
        Timer.Start(TimeSpan.FromMilliseconds(InputRefreshMilliseconds));

        // Last, because a message box is modal.
        ShowHotkeyProblems();
        ShowSettingsFileProblem();

        // The start-up is over: start the wait for a settings file error from cTrader, see MaySaveState().
        _settingsFileHoldUntil = Environment.TickCount64 + SettingsFileHoldMilliseconds;
    }

    /// <summary>The state of the panel is kept for the next start: "Use Last Saved Settings" is on and the robot runs live.</summary>
    private bool SavesState => InputUseLastSavedSettings && RunningMode == RunningMode.RealTime;

    /// <summary>The state of the panel is read from and saved to a settings file ("Settings File").</summary>
    private bool UsesSettingsFile => _settingsFileName.Length > 0;

    /// <summary>
    /// Puts the model into the local storage of this instance or, with a settings file, into the shared one.
    /// Call only when MaySaveState() allows it.
    /// </summary>
    private void SaveState()
    {
        if (!UsesSettingsFile)
        {
            LocalStorage.SetObject($"{CleanBrokerName}-model{_fileTag}", Model, LocalStorageScope.Instance);
            return;
        }

        LocalStorage.SetObject(_settingsFileName, Model, LocalStorageScope.Type);

        // The first save of a pending settings file: from here on, the file is this robot's own.
        if (_settingsFilePending)
            Print(string.Format(Tr.CT_LOG_SETTINGS_FILE_CREATED, _settingsFileName));

        _settingsFilePending = false;
    }

    /// <summary>
    /// Whether the state of the panel may be saved now.
    /// Not when the settings file cannot be used.
    /// Not while a pending settings file may still turn out to be unreadable (SettingsFileHoldMilliseconds).
    /// </summary>
    private bool MaySaveState()
    {
        if (_stateSavingStopped)
            return false;

        return !_settingsFilePending || Environment.TickCount64 >= _settingsFileHoldUntil;
    }

    /// <summary>Makes cTrader write the saved state to disk at once.</summary>
    private void FlushState()
    {
        LocalStorage.Flush(UsesSettingsFile ? LocalStorageScope.Type : LocalStorageScope.Instance);
    }

    /// <summary>
    /// "Settings File", as in MT5: the state of the panel is read from and saved to a named file.
    /// The file is in the local storage shared by all instances of the robot (LocalStorageScope.Type).
    /// Used only when the state is kept at all (SavesState).
    /// </summary>
    private void SetSettingsFile()
    {
        _settingsFileName = string.Empty;

        if (string.IsNullOrWhiteSpace(InputSettingsFile))
            return;

        if (!SavesState)
        {
            Print(string.Format(Tr.CT_LOG_SETTINGS_FILE_NOT_USED, InputSettingsFile.Trim(), NameOfUseLastSavedSettingsInput));
            return;
        }

        _settingsFileName = CleanSettingsFileName(InputSettingsFile);

        if (UsesSettingsFile)
            return;

        _settingsFileProblem = string.Format(Tr.CT_MESSAGE_SETTINGS_FILE_NAME, InputSettingsFile.Trim());
        Print(_settingsFileProblem);
    }

    /// <summary>
    /// The settings file name as given to the local storage: without ".json", with only Latin letters, digits, spaces, and hyphens.
    /// Empty when no letter or digit is left.
    /// </summary>
    public static string CleanSettingsFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        var cleaned = name.Trim();

        if (cleaned.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned.Substring(0, cleaned.Length - ".json".Length);

        cleaned = Regex.Replace(cleaned, "[^a-zA-Z0-9 -]", "").Trim();

        return Regex.IsMatch(cleaned, "[a-zA-Z0-9]") ? cleaned : string.Empty;
    }

    /// <summary>
    /// The saved state: from the settings file when there is one, otherwise from this instance.
    /// Null when nothing has been saved or when the settings file cannot be used.
    /// A file that cTrader cannot read also comes back as null and stays pending (_settingsFilePending).
    /// </summary>
    private Model LoadSavedModel()
    {
        if (!UsesSettingsFile)
            return LocalStorage.GetObject<Model>($"{CleanBrokerName}-model{_fileTag}", LocalStorageScope.Instance);

        // Set before the file is read, so that an early error is attributed to this file.
        _settingsFilePending = true;

        try
        {
            var fromFile = LocalStorage.GetObject<Model>(_settingsFileName, LocalStorageScope.Type);

            // Nothing: a missing or unreadable file. It stays pending.
            if (fromFile == null)
                return null;

            _settingsFilePending = false;

            if (IsCompleteState(fromFile))
                return fromFile;
        }
        catch (Exception exception)
        {
            // In case cTrader throws after all.
            RejectSettingsFile(string.Format(Tr.CT_MESSAGE_SETTINGS_FILE_UNREADABLE, exception.Message.TrimEnd('.', ' ')));
            return null;
        }

        RejectSettingsFile(Tr.CT_MESSAGE_SETTINGS_FILE_INCOMPLETE);
        return null;
    }

    /// <summary>
    /// The settings file cannot be used: it is unreadable or incomplete.
    /// The file is left as it is, and the state of the panel is not saved in this run.
    /// The problem is logged at once and shown when the panel is up (ShowSettingsFileProblem()).
    /// </summary>
    private void RejectSettingsFile(string reason)
    {
        if (_stateSavingStopped)
            return;

        _settingsFileProblem = string.Format(Tr.CT_MESSAGE_SETTINGS_FILE_REJECTED, _settingsFileName, reason, NameOfSettingsFileInput);
        _settingsFilePending = false;
        _stateSavingStopped = true;
        _settingsFileName = string.Empty;

        Print(_settingsFileProblem);
    }

    /// <summary>
    /// Handles a local storage error that cTrader passes to OnException() as a LocalStorageException.
    /// While the settings file is pending, the error is attributed to it, see RejectSettingsFile().
    /// Any other local storage error is only logged.
    /// Returns true when the exception has been handled.
    /// </summary>
    private bool HandleLocalStorageError(Exception exception)
    {
        if (!IsLocalStorageError(exception))
            return false;

        if (_settingsFilePending)
        {
            RejectSettingsFile(string.Format(Tr.CT_MESSAGE_SETTINGS_FILE_UNREADABLE, exception.Message.TrimEnd('.', ' ')));
            return true;
        }

        Print(string.Format(Tr.CT_LOG_LOCAL_STORAGE_ERROR, exception.GetType().Name, exception.Message));
        return true;
    }

    /// <summary>
    /// Whether an exception is a local storage error (LocalStorageException).
    /// Detected by class name or by a message of the JSON reader.
    /// </summary>
    private static bool IsLocalStorageError(Exception exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            if (current.GetType().Name == "LocalStorageException")
                return true;

            var message = current.Message ?? string.Empty;

            if (message.Contains("deserializ", StringComparison.OrdinalIgnoreCase)
                || Regex.IsMatch(message, @"line \d+, position \d+"))
                return true;
        }

        return false;
    }

    /// <summary>Whether a state read from a settings file has all the parts that the start-up needs.</summary>
    private static bool IsCompleteState(Model state)
    {
        return state.LastKnownState != null
               && state.AccountSize != null
               && state.TradeSize != null
               && state.StopLoss != null
               && state.StopLoss.Pips > 0
               && state.TakeProfits != null
               && state.TakeProfits.List != null
               && state.TakeProfits.List.Count > 0
               && state.TakeProfits.List.All(takeProfit => takeProfit != null)
               && state.CurrentPortfolio != null
               && state.PotentialPortfolio != null;
    }

    /// <summary>Logs whether the settings file gave a state, and which version and symbol saved it.</summary>
    private void ReportSettingsFile(IModel storageModel)
    {
        if (!UsesSettingsFile)
            return;

        // Nothing came back: the file is missing or unreadable, see LoadSavedModel().
        if (storageModel == null)
        {
            Print(string.Format(Tr.CT_LOG_SETTINGS_FILE_NOTHING_LOADED, _settingsFileName, SettingsFileHoldMilliseconds / 1000));
            return;
        }

        var otherSymbol = _symbolHasChanged
            ? " " + Tr.CT_LOG_SETTINGS_FILE_OTHER_SYMBOL
            : string.Empty;

        Print(string.Format(Tr.CT_LOG_SETTINGS_FILE_LOADED, _settingsFileName, storageModel.Version, storageModel.SymbolName) + otherSymbol);
    }

    /// <summary>
    /// Shows a message box that says why the settings file is not in use.
    /// Called when the panel is up and on every timer event; a problem is shown once.
    /// </summary>
    private void ShowSettingsFileProblem()
    {
        if (_settingsFileProblem == null)
            return;

        // Taken before the message box opens, so that it is shown once.
        var problem = _settingsFileProblem;
        _settingsFileProblem = null;

        MessageBox.Show(problem, Tr.CT_CAPTION_WARNING, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>
    /// Whether Ctrl and Shift multiply the step of the +/- buttons by 10, 100, and 1000, as in MT5.
    /// Off: it does not work as of cTrader 5.10.37, which does not report held keys on a button click.
    /// Not a const, to avoid an unreachable code warning.
    /// </summary>
    private static readonly bool UseKeyMultipliers = false;

    private void SetKeyMultiplier()
    {
        if (UseKeyMultipliers)
            KeyMultiplierFeature = new KeyMultiplierFeature(Chart);
    }

    /// <summary>
    /// The number of steps that a +/- button click changes its value by.
    /// Always one while the multipliers are off (UseKeyMultipliers).
    /// </summary>
    public double KeyStepMultiplier()
    {
        return KeyMultiplierFeature?.MultiplierForClick() ?? 1;
    }
    
    public static string CleanName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return string.Empty;

        // Allow only Latin letters (A-Z, a-z), numbers (0-9), and spaces
        // Remove all other characters (like &, @, etc.)
        var cleaned = Regex.Replace(fileName, "[^a-zA-Z0-9 ]", "").Replace(" ", "");;
        
        // Trim leading and trailing spaces (LocalStorage requirement)
        return cleaned.Trim();
    }

    private void SetAtrSettings(bool canImplementModel, IModel storageModel)
    {
        if (canImplementModel)
        {
            Model.IsAtrModeActive = InputShowAtrOptions && (
                _changedProperties.Contains("InputShowAtrOptions")
                    ? InputShowAtrOptions
                    : storageModel.IsAtrModeActive);

            Model.Period = _changedProperties.Contains("InputAtrPeriod") || (_changedProperties.Contains("InputShowAtrOptions") && InputShowAtrOptions)
                ? InputAtrPeriod
                : storageModel.Period;
            
            Model.AtrCandle = _changedProperties.Contains("InputAtrCandle") || (_changedProperties.Contains("InputShowAtrOptions") && InputShowAtrOptions)
                ? InputAtrCandle
                : storageModel.AtrCandle;

            // The timeframe first, then the indicator.
            Model.AtrTimeFrame = _changedProperties.Contains("InputAtrTimeFrame") || storageModel.AtrTimeFrame == null || (_changedProperties.Contains("InputShowAtrOptions") && InputShowAtrOptions)
                ? new SerializableTimeFrame().FromTimeFrame(InputAtrTimeFrame)
                : storageModel.AtrTimeFrame;

            var bars = Model.AtrTimeFrame != null 
                ? MarketData.GetBars(Model.AtrTimeFrame.ToTimeFrame())
                : MarketData.GetBars(InputAtrTimeFrame);

            Model.SetAtrIndicator(Indicators.AverageTrueRange(bars, Model.Period == 0
                    ? InputAtrPeriod
                    : Model.Period,
                MovingAverageType.Simple));

            if (_changedProperties.Contains("InputShowAtrOptions") && InputShowAtrOptions)
            {
                //Means the old state was not ATR, in this case we update based on the SL/TP
                Model.StopLossMultiplier = Model.StopLoss.Pips / Model.GetAtrPips();
            }
            else if (_changedProperties.Contains("InputDefaultAtrMultiplierStopLoss"))
                Model.StopLossMultiplier = InputDefaultAtrMultiplierStopLoss;
            else
                Model.StopLossMultiplier = storageModel.StopLossMultiplier;
            
            if (_changedProperties.Contains("InputShowAtrOptions") && InputShowAtrOptions)
                Model.TakeProfitMultiplier = Model.TakeProfits.List[0].Pips / Model.GetAtrPips();
            else if (_changedProperties.Contains("InputDefaultAtrMultiplierTakeProfit"))
                Model.TakeProfitMultiplier = InputDefaultAtrMultiplierTakeProfit;
            else
                Model.TakeProfitMultiplier = storageModel.TakeProfitMultiplier;

            //Spread Adjustment is independent of ATR now: honor the input only when it was explicitly changed,
            //otherwise restore the saved state (no coupling to InputShowAtrOptions).
            Model.StopLossSpreadAdjusted = _changedProperties.Contains("InputSpreadAdjustmentStopLoss")
                ? InputSpreadAdjustmentStopLoss
                : storageModel.StopLossSpreadAdjusted;

            Model.TakeProfitSpreadAdjusted = _changedProperties.Contains("InputSpreadAdjustmentTakeProfit")
                ? InputSpreadAdjustmentTakeProfit
                : storageModel.TakeProfitSpreadAdjusted;

            if (Model.IsAtrModeActive)
            {
                Model.UpdateStopLossFromAtr();
                Model.UpdateTakeProfitFromAtr();
            }
        }
        else
        {
            if (InputShowAtrOptions)
            {
                Model.IsAtrModeActive = true;
                Model.Period = InputAtrPeriod;
                Model.StopLossMultiplier = InputDefaultAtrMultiplierStopLoss;
                Model.TakeProfitMultiplier = InputDefaultAtrMultiplierTakeProfit;
                Model.AtrTimeFrame = new SerializableTimeFrame().FromTimeFrame(InputAtrTimeFrame);
                Model.StopLossSpreadAdjusted = InputSpreadAdjustmentStopLoss;
                Model.TakeProfitSpreadAdjusted = InputSpreadAdjustmentTakeProfit;
                Model.AtrCandle = InputAtrCandle;
                var bars = MarketData.GetBars(Model.AtrTimeFrame.ToTimeFrame());
                Model.SetAtrIndicator(Indicators.AverageTrueRange(bars, Model.Period, MovingAverageType.Simple));
                Model.ChangeStopLossPips(Model.GetAtrPips());
                Model.ChangeTakeProfitPips(0, Model.GetAtrPips());
            }
            else
            {
                Model.StopLossSpreadAdjusted = InputSpreadAdjustmentStopLoss;
                Model.TakeProfitSpreadAdjusted = InputSpreadAdjustmentTakeProfit;
            }
        }
    }

    private void SetTradeType(bool canImplementModel, IModel storageModel)
    {
        if (canImplementModel)
        {
            if (!_changedProperties.Contains("InputTradeType"))
            {
                Model.TradeType = storageModel.TradeType;
                return;
            }
            
            if (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged)
            {
                Model.TradeType = storageModel.TradeType;
                return;
            }
        }
        
        Model.TradeType = InputTradeType;
    }

    private void SetStopLoss(bool canImplementModel, IModel storageModel)
    {
        if (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged && canImplementModel)
        {
            Model.StopLoss = storageModel.StopLoss;
            Model.UpdateStopLossPriceFromPips();
            return;
        }

        if (!canImplementModel)
        {
            SetDefaultStopLoss();
            return;
        }

        Model.StopLoss = storageModel.StopLoss;

        Model.StopLoss.Mode = _changedProperties.Contains("InputStopLossDistancePipsInsteadOfLevel")
            ? InputStopLossDistancePipsInsteadOfLevel
                ? TargetMode.Pips
                : TargetMode.Price
            : Model.StopLoss.Mode;

        if (_changedProperties.Contains("InputDefaultStopLossPips") && InputDefaultStopLossPips != 0)
        {
            Model.StopLoss.HasDefaultSwitch = true;
            Model.StopLoss.InitialDefaultValuePips = InputDefaultStopLossPips;
            Model.ChangeStopLossPips(InputDefaultStopLossPips);
        }
        else
        {
            if (InputDefaultStopLossPips == 0)
                Model.StopLoss.HasDefaultSwitch = false;
        }

        if (_changedProperties != null && _changedProperties.Contains("InputTradeType"))
            Model.UpdateStopLossFromTradeTypeChange();

        // An Instant order follows the price: a stop-loss kept as a distance moves with the current entry.
        if (Model.OrderType == OrderType.Instant && Model.StopLoss.Mode == TargetMode.Pips)
            Model.UpdateStopLossPriceFromPips();
    }
    
    private void SetDefaultStopLoss()
    {
        Model.StopLoss = new StopLoss();
        
        double stopLossDefaultPips;

        if (InputDefaultStopLossPips == 0)
        {
            stopLossDefaultPips = Model.TradeType == TradeType.Buy 
                ? Model.EntryPrice > Bars.LowPrices.LastValue ? Math.Round(((Model.EntryPrice - Bars.LowPrices.LastValue) / Symbol.PipSize), Symbol.PipDistanceDigits()) : 1
                : Model.EntryPrice < Bars.HighPrices.LastValue ? Math.Round(((Bars.HighPrices.LastValue - Model.EntryPrice) / Symbol.PipSize), Symbol.PipDistanceDigits()) : 1;
            Model.StopLoss.HasDefaultSwitch = false;
        }
        else
        {
            stopLossDefaultPips = InputDefaultStopLossPips;
            Model.StopLoss.HasDefaultSwitch = true;
            Model.StopLoss.InitialDefaultValuePips = InputDefaultStopLossPips;
        }
        
        Model.ChangeStopLossPips(stopLossDefaultPips);
        Model.StopLoss.Mode = InputStopLossDistancePipsInsteadOfLevel
            ? TargetMode.Pips
            : TargetMode.Price;
        
        if (_changedProperties != null && _changedProperties.Contains("InputTradeType"))
            Model.UpdateStopLossFromTradeTypeChange();
    }


    private void SetPotentialPortfolio(bool canImplementModel, IModel storageModel)
    {
        if (!canImplementModel || (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged))
        {
            Model.PotentialPortfolio = new Portfolio();
            return;
        }

        Model.PotentialPortfolio = storageModel.PotentialPortfolio;
    }

    private void SetCurrentPortfolio(bool canImplementModel, IModel storageModel)
    {
        if (!canImplementModel || (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged))
        {
            Model.CurrentPortfolio = new Portfolio();
            return;
        }

        Model.CurrentPortfolio = storageModel.CurrentPortfolio;
    }
    
    private void SetTradeSize(bool canImplementModel, IModel storageModel)
    {
        if (canImplementModel)
        {
            SetTradeSizeWhenModelExists(storageModel);
        }
        else
        {
            SetTradeSizeDefault();
        }
    }
    
    private void SetTradeSizeWhenModelExists(IModel storageModel)
    {
        if (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged)
        {
            Model.TradeSize = new TradeSize(Symbol)
            {
                LastRiskValueChanged = storageModel.TradeSize.LastRiskValueChanged
            };

            switch (storageModel.TradeSize.LastRiskValueChanged)
            {
                case LastRiskValueChanged.LotSize:
                    Model.UpdateWithTradeSizeLots(storageModel.TradeSize.Lots);
                    break;
                case LastRiskValueChanged.RiskCurrency:
                    Model.UpdateWithRiskInCurrency(storageModel.TradeSize.RiskInCurrency, InputRoundingPositionSizeAndPotentialReward);
                    break;
                case LastRiskValueChanged.RiskPercentage:
                    Model.UpdateWithRiskPercentage(storageModel.TradeSize.RiskPercentage, InputRoundingPositionSizeAndPotentialReward);
                    break;
                default:
                    Model.SetRiskDefaults(InputRoundingPositionSizeAndPotentialReward);
                    break;
            }
        }
        else
        {
            storageModel.TradeSize.SetSymbol(Symbol);
            Model.TradeSize = storageModel.TradeSize;

            if (_changedProperties.Contains("InputPositionSizeInLots"))
                Model.UpdateWithTradeSizeLots(InputPositionSizeInLots);
            else if (_changedProperties.Contains("InputMoneyRisk"))
                Model.UpdateWithRiskInCurrency(InputMoneyRisk, InputRoundingPositionSizeAndPotentialReward);
            else if (_changedProperties.Contains("InputRiskPercentage"))
                Model.UpdateWithRiskPercentage(InputRiskPercentage,
                    InputRoundingPositionSizeAndPotentialReward);
            else if (_changedProperties.Contains("InputPositionSizeInLots") &&
                     _changedProperties.Contains("InputMoneyRisk") &&
                     _changedProperties.Contains("InputRiskPercentage"))
                Model.SetRiskDefaults(InputRoundingPositionSizeAndPotentialReward);
        }
    }
    
    private void SetTradeSizeDefault()
    {
        Model.TradeSize = new TradeSize(Symbol);

        if (InputPositionSizeInLots > 0)
            Model.UpdateWithTradeSizeLots(InputPositionSizeInLots);
        else if (InputMoneyRisk > 0)
            Model.UpdateWithRiskInCurrency(InputMoneyRisk, InputRoundingPositionSizeAndPotentialReward);
        else if (InputRiskPercentage > 0)
            Model.UpdateWithRiskPercentage(InputRiskPercentage, InputRoundingPositionSizeAndPotentialReward);
        else if (InputPositionSizeInLots == 0 && InputMoneyRisk == 0 && InputRiskPercentage == 0)
            Model.SetRiskDefaults(InputRoundingPositionSizeAndPotentialReward);
    }

    private void SetTakeProfits(bool canImplementModel, IModel storageModel)
    {
        if (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged && canImplementModel)
        {
            Model.TakeProfits = storageModel.TakeProfits;
            // The price digits are those of the chart symbol, not of the symbol the state was saved on.
            Model.TakeProfits.Decimals = Symbol.Digits;
            Model.UpdateTakeProfitPriceFromPips();
            return;
        }

        if (!canImplementModel)
        {
            SetDefaultTakeProfits();
            return;
        }

        Model.TakeProfits = storageModel.TakeProfits;
        
        Model.TakeProfits.LockedOnStopLoss = _changedProperties.Contains("InputTakeProfitLockedOnStopLoss")
            ? InputTakeProfitLockedOnStopLoss
            : storageModel.TakeProfits.LockedOnStopLoss;
        
        // A changed input replaces only the multipliers whose numbers have changed, see TakeProfits.ApplyChangedInput().
        if (_changedProperties.Contains("InputTakeProfitMultipliers"))
            Model.TakeProfits.ApplyChangedInput(
                TakeProfits.ParseMultipliers(_previousTakeProfitMultipliersInput),
                TakeProfits.ParseMultipliers(InputTakeProfitMultipliers));
        
        Model.TakeProfits.Mode = _changedProperties.Contains("InputTakeProfitDistancePipsInsteadOfLevel")
            ? InputTakeProfitDistancePipsInsteadOfLevel
                ? TargetMode.Pips
                : TargetMode.Price
            : storageModel.TakeProfits.Mode;
        
        Model.TakeProfits.Blocked = _changedProperties.Contains("InputDoNotApplyTakeProfit")
            ? !InputDoNotApplyTakeProfit
            : storageModel.TakeProfits.Blocked;
        
        // Placeholder: CommissionPipsExtra is a persistence/debug cache, not used for TP math.
        // Clear stale saved value when the parameter changes; real value is set after trade size is known (see end of Initialize).
        if (_changedProperties.Contains("InputUseCommissionToSetTpDistance"))
            Model.TakeProfits.CommissionPipsExtra = 0;
        
        if (_changedProperties.Contains("InputDefaultTakeProfitPips"))
            Model.ChangeTakeProfitPips(0, InputDefaultTakeProfitPips);
        
        // Take-profits of an Instant order kept as distances also follow the current price, see SetStopLoss().
        if (Model.OrderType == OrderType.Instant && Model.TakeProfits.Mode == TargetMode.Pips)
            Model.UpdateTakeProfitPriceFromPips();

        if (!_changedProperties.Contains("InputTakeProfitsNumber"))
            return;
        
        if (InputTakeProfitsNumber == 1)
        {
            if (Model.TakeProfits.List.Count > 1)
                //delete all but the first one
                Model.TakeProfits.List.RemoveRange(1, Model.TakeProfits.List.Count - 1);
        }
        else
        {
            AdjustTakeProfitsNumber();
        }

        // The number of take-profits has changed, so the shares are set anew.
        ProcessVolumeDistribution();
    }

    private void SetDefaultTakeProfits()
    {
        Model.TakeProfits = new TakeProfits
        {
            Decimals = Symbol.Digits,
            LockedOnStopLoss = InputTakeProfitLockedOnStopLoss,
            Mode = InputTakeProfitDistancePipsInsteadOfLevel
                ? TargetMode.Pips
                : TargetMode.Price,
            Blocked = !InputDoNotApplyTakeProfit,
            // Placeholder until RefreshCommissionPipsExtra runs after trade size is set (not used for default TP pips).
            CommissionPipsExtra = 0,
        };

        // The multipliers of the input: the first for the main take-profit, the rest for the others.
        Model.TakeProfits.SetMultipliers(TakeProfits.ParseMultipliers(InputTakeProfitMultipliers));
        
        for (int i = 0; i < InputTakeProfitsNumber; i++)
        {
            Model.TakeProfits.List.Add(new TakeProfit
            {
                Pips = InputDefaultTakeProfitPips == 0 ? 0 : InputDefaultTakeProfitPips * (i + 1),
                Price = Model.TradeType == TradeType.Buy
                    ? InputDefaultTakeProfitPips == 0 ? 0 : Model.EntryPrice + InputDefaultTakeProfitPips * (i + 1) * Symbol.PipSize
                    : InputDefaultTakeProfitPips == 0 ? 0 : Model.EntryPrice - InputDefaultTakeProfitPips * (i + 1) * Symbol.PipSize,
                Distribution = EqualShare(InputTakeProfitsNumber)
            });
        }
    }

    private void AdjustTakeProfitsNumber()
    {
        if (Model.TakeProfits.List.Count < InputTakeProfitsNumber)
        {
            for (int i = Model.TakeProfits.List.Count; i < InputTakeProfitsNumber; i++)
            {
                Model.TakeProfits.List.Add(new TakeProfit
                {
                    Pips = InputDefaultTakeProfitPips == 0 ? 0 : InputDefaultTakeProfitPips * (i + 1),
                    Price = InputDefaultTakeProfitPips == 0 ? 0 : InputTradeType == TradeType.Buy
                        ? Model.EntryPrice + InputDefaultTakeProfitPips * (i + 1) * Symbol.PipSize
                        : Model.EntryPrice - InputDefaultTakeProfitPips * (i + 1) * Symbol.PipSize,
                    Distribution = EqualShare(InputTakeProfitsNumber)
                });
            }
        }
        else if (Model.TakeProfits.List.Count > InputTakeProfitsNumber)
        {
            Model.TakeProfits.List.RemoveRange(InputTakeProfitsNumber,
                Model.TakeProfits.List.Count - InputTakeProfitsNumber);
        }
    }

    /// <summary>Whether the account is a netting one: one position per symbol.</summary>
    private bool IsNettedAccount => Account.AccountType == AccountType.Netted;

    /// <summary>
    /// A netting account gets one take-profit, as in MT5.
    /// Orders of a multi-TP trade would merge into one position with one stop-loss and one take-profit.
    /// </summary>
    private void KeepOneTakeProfitOnNettedAccount()
    {
        if (!IsNettedAccount || Model.TakeProfits?.List == null || Model.TakeProfits.List.Count <= 1)
            return;

        var leftOut = Model.TakeProfits.List.Count - 1;

        Model.TakeProfits.List.RemoveRange(1, leftOut);
        // One take-profit with the whole volume.
        ProcessVolumeDistribution();
        Print(string.Format(Tr.CT_LOG_NETTED_ACCOUNT, leftOut));
    }

    private void SetLastKnownState(bool canImplementModel, IModel storageModel)
    {
        // A changed corner moves the panel to the X and Y of the inputs, as in MT5.
        var cornerChanged = canImplementModel && _changedProperties.Contains("InputPanelPositionCorner");
        var xInputChanged = cornerChanged || (canImplementModel && _changedProperties.Contains("InputPanelPositionX"));
        var yInputChanged = cornerChanged || (canImplementModel && _changedProperties.Contains("InputPanelPositionY"));

        if (canImplementModel && !xInputChanged && !yInputChanged)
        {
            Model.LastKnownState = storageModel.LastKnownState;
        }
        else
        {
            if (canImplementModel)
            {
                Model.LastKnownState = storageModel.LastKnownState;

                if (xInputChanged)
                    Model.LastKnownState.X = PanelXFromInputs();

                if (yInputChanged)
                    Model.LastKnownState.Y = InputPanelPositionY;
            }
            else
            {
                Model.LastKnownState = new LastKnownState
                {
                    X = PanelXFromInputs(),
                    Y = InputPanelPositionY,
                    WindowActive = WindowActive.Main
                };
            }
        }
    }

    /// <summary>
    /// The X position of the panel by the "Panel Position" inputs, in pixels from the left edge of the chart.
    /// With the right upper corner, X is counted from the right edge of the chart to the right edge of the panel.
    /// </summary>
    private int PanelXFromInputs()
    {
        if (InputPanelPositionCorner != PanelCorner.RightUpper)
            return InputPanelPositionX;

        return Math.Max(0, (int)Math.Round(Chart.Width - SetupWindowView.BoxWidth - InputPanelPositionX));
    }

    private void SetAccountSize(bool canImplementModel, IModel storageModel)
    {
        if (!canImplementModel)
        {
            SetDefaultAccountSize();
            return;
        }

        // Not with a settings file, which carries these settings from chart to chart.
        if (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged && !UsesSettingsFile)
        {
            SetDefaultAccountSize();
            return;
        }

        Model.AccountSize = storageModel.AccountSize;
        
        if (_changedProperties.Contains("InputAccountSizeMode"))
            Model.AccountSize.Mode = InputAccountSizeMode;
        
        // The saved custom balance is kept unless the input has changed, as in MT5.
        if (_changedProperties.Contains("InputCustomBalance"))
            Model.AccountSize.CustomBalance = InputCustomBalance;

        // Additional funds always come from the input, as in MT5.
        Model.AccountSize.AdditionalFunds = InputAdditionalFunds;

        SetAccountSizeValue();
    }

    private void SetAccountSizeValue()
    {
        // The portfolio risk (Balance - CPR mode) is not known yet; the first timer update accounts for it.
        Model.RefreshAccountSizeValue(0);
    }

    private void SetDefaultAccountSize()
    {
        Model.AccountSize = new AccountSize
        {
            Mode = InputAccountSizeMode,
            CustomBalance = InputCustomBalance,
            AdditionalFunds = InputAdditionalFunds
        };
        
        SetAccountSizeValue();
    }

    private void SetStopLimitPrice(bool canImplementModel, IModel storageModel)
    {
        if (!canImplementModel)
        {
            if (Model.OrderType == OrderType.StopLimit)
                SetDefaultStopLimitPrice();
            else
                Model.StopLimitPrice = 0;
            return;
        }

        if (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged)
        {
            if (Model.OrderType == OrderType.StopLimit)
                SetDefaultStopLimitPrice();
            else
                Model.StopLimitPrice = 0;
            return;
        }

        Model.StopLimitPrice = storageModel.StopLimitPrice;

        Model.StopLimitMode = _changedProperties.Contains("InputStopLimitDistanceInPips")
            ? InputStopLimitDistanceInPips
                ? TargetMode.Pips
                : TargetMode.Price
            : storageModel.StopLimitMode;

        if (_changedProperties.Contains("InputDefaultStopLimitDistance"))
        {
            if (Model.OrderType == OrderType.StopLimit)
                SetDefaultStopLimitPrice();
            else
                Model.StopLimitPrice = 0;
        }

        if (Model.StopLimitMode == TargetMode.Pips && Model.StopLimitPrice != 0 && Model.StopLimitPipsDistance == 0)
            Model.SyncStopLimitPipsDistanceFromPrice();
    }

    private void SetDefaultStopLimitPrice()
    {
        Model.StopLimitMode = InputStopLimitDistanceInPips ? TargetMode.Pips : TargetMode.Price;

        if (InputDefaultStopLimitDistance > 0)
        {
            Model.ChangeStopLimitPips(InputDefaultStopLimitDistance);
            return;
        }

        Model.StopLimitPrice = Model.TradeType == TradeType.Buy
            ? Model.EntryPrice + Math.Min(5 * Symbol.PipSize, (Model.TakeProfits.List[0].Pips / 2.0) * Symbol.PipSize) 
            : Model.EntryPrice - Math.Min(5 * Symbol.PipSize, (Model.TakeProfits.List[0].Pips / 2.0) * Symbol.PipSize);
    }

    private void SetEntryPrice(bool canImplementModel,
        IModel storageModel)
    {
        if (Model.OrderType == OrderType.Instant)
        {
            //no need to check for symbol keep as is
            //because the bot always needs to update to current bid/ask
            Model.EntryPrice = Model.TradeType == TradeType.Buy ? Ask : Bid;
            return;
        }

        if (!canImplementModel)
        {
            SetDefaultEntryPrice();
            return;
        }

        if (InputSymbolChangeAction == SymbolChangeAction.KeepPanelAsIs && _symbolHasChanged)
        {
            SetDefaultEntryPrice();
            return;
        }

        Model.EntryPrice = storageModel.EntryPrice;
    }

    private void SetDefaultEntryPrice()
    {
        Model.EntryPrice = Model.TradeType == TradeType.Buy
            ? Ask + 10 * Symbol.PipSize
            : Bid - 10 * Symbol.PipSize;
    }

    private void ProcessOldAndNewParametersIfNeeded()
    {
        if (!InputUseLastSavedSettings)
            return;

        //Step 1: Load old parameters
        //Step 2: Copy new parameters from this current bot instance
        //Step 3: 
        //  Option A: (Old parameters are not null)
        //      - Compare old parameters with new parameters, in order to save only the changed properties
        //  Option B: (Old parameters are null)
        //Step 4: Save/Update new parameters to file
        //Step 5: Load Default Model
        //Step 6: Load Model from file
        //Step 7: Override Default Model with Model from File if needed
        //Step 8: Override Model from file with changed parameters where it applies
        var oldParameters = LocalStorage.GetObject<ExtractedParameters>($"{CleanBrokerName}-position-sizer-parameters{_fileTag}",
                LocalStorageScope.Instance);
        
        var newParameters = CopyParametersFromInstance();
        
        LoadChangedParametersIfAny(oldParameters, newParameters);
        
        LocalStorage.SetObject($"{CleanBrokerName}-position-sizer-parameters{_fileTag}", newParameters, LocalStorageScope.Instance);
        LocalStorage.Flush(LocalStorageScope.Instance);
        
        //Print("Parameters updated to file...");
    }
    
    private void SetBrokerName()
    {
        CleanBrokerName = CleanName(Account.BrokerName);
    }

    private void SetFileTag()
    {
        _fileTag = string.Empty;
        switch (InputSymbolChangeAction)
        {
            case SymbolChangeAction.EachSymbolOwnSettings:
                _fileTag = $"-{CleanName(SymbolName)}";
                break;
            case SymbolChangeAction.ResetToDefaultsOnSymbolChange:
            case SymbolChangeAction.KeepPanelAsIs:
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private LogEventHandler _logHandler;

    private void SetLogger()
    {
        // The Model's property writes are logged only while debugging, see Logger.Enabled.
        if (!Logger.Enabled)
            return;

        // Keep a reference to the handler so it can be detached in OnStop. Subscribing an
        // anonymous lambda to the STATIC Logger.LogEvent without ever removing it roots this
        // entire Robot instance for the lifetime of the cTrader process, leaking one full
        // instance graph per Stop/Start cycle.
        _logHandler = message => Print(message);
        Logger.LogEvent += _logHandler;
    }

    /// <summary>The manager is always created; it does nothing while Model.TrailingStopPips is 0.</summary>
    private void SetTrailingStopManager()
    {
        TrailingStop = new TrailingStop(this);
        _riskManagers.Add(TrailingStop);
    }

    /// <summary>The manager is always created; it does nothing while Model.BreakEvenPips is 0.</summary>
    private void SetBreakevenManager()
    {
        BreakEven = new BreakEven(this);
        _riskManagers.Add(BreakEven);
    }

    private void SetIndexForLabels()
    {
        IndexForLabelReference = InputTradeButtonOffsetFromTheRight;
    }

    private void SetStyles()
    {
        // With "Auto Detect Dark Mode", the color theme of cTrader decides, as in MT5.
        // "Dark Mode" gets the outcome because the tabs read it.
        if (InputAutoDetectDarkMode)
            InputDarkMode = Application.ColorTheme == ColorTheme.Dark;

        if (InputDarkMode)
            SetDarkModeStyle();
        else
            SetLightModeStyle();
    }

    private bool CanImplementModelOrPropertyChange(IModel m)
    {
        if (!InputUseLastSavedSettings)
            return false;
        
        if (RunningMode != RunningMode.RealTime)
            return false;
        
        if (m == null)
            return false;

        // The state of an instance is used only by the version that saved it.
        // A settings file is kept from version to version, as in MT5.
        if (!UsesSettingsFile && m.Version != Model.Version)
            return false;
        
        switch (InputSymbolChangeAction)
        {
            case SymbolChangeAction.EachSymbolOwnSettings:
                if (m.SymbolName != Model.SymbolName)
                    throw new Exception(
                        $"Symbol Names are supposed to be the same, but they are different: {m.SymbolName} and {Model.SymbolName}");
                return true;
            case SymbolChangeAction.ResetToDefaultsOnSymbolChange:
                var areTheSame = m.SymbolName == Model.SymbolName;
                if (!areTheSame)
                {
                    LocalStorage.Remove($"{CleanBrokerName}-model");
                    LocalStorage.Flush(LocalStorageScope.Instance);
                }

                return areTheSame;
            case SymbolChangeAction.KeepPanelAsIs:
                _symbolHasChanged = m.SymbolName != Model.SymbolName;
                return true;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private void LoadChangedParametersIfAny(ExtractedParameters oldParameters, ExtractedParameters newParameters)
    {
        if (oldParameters == null || oldParameters.Version != newParameters.Version)
        {
            Print(Tr.CT_LOG_OLD_PARAMETERS_NOT_FOUND);
            return;
        }

        _changedProperties = GetChangedProperties(oldParameters, newParameters);
        _previousTakeProfitMultipliersInput = oldParameters.InputTakeProfitMultipliers;
        foreach (var changedProperty in _changedProperties)
        {
            Print(string.Format(
                Tr.CT_LOG_PROPERTY_CHANGED,
                changedProperty,
                oldParameters.GetType().GetProperty(changedProperty).GetValue(oldParameters),
                newParameters.GetType().GetProperty(changedProperty).GetValue(newParameters)));
        }
    }

    public ExtractedParameters CopyParametersFromInstance()
    {
        var newParameters = new ExtractedParameters();
        var properties = typeof(ExtractedParameters).GetProperties();
        
        foreach (var property in properties)
        {
            if (property.Name == "Version")
            {
                property.SetValue(newParameters, Version);
                continue;
            }

            var sourceProperty = this.GetType().GetProperty(property.Name);
            
            if (sourceProperty == null)
                continue;

            //Tell if the property is a color or not
            if (sourceProperty.PropertyType == typeof(Color))
            {
                var value = sourceProperty.GetValue(this);
                var c = new SerializableColor();
                c.FromColor((Color)value); 
                property.SetValue(newParameters, c);
            }
            else if (sourceProperty.PropertyType == typeof(TimeFrame))
            {
                var value = sourceProperty.GetValue(this);
                var tf = new SerializableTimeFrame();
                tf.FromTimeFrame((TimeFrame)value);
                property.SetValue(newParameters, tf);
            }
            else
            {
                var value = sourceProperty.GetValue(this);
                property.SetValue(newParameters, value);
            }
        }

        //Print($"Parameters copied...");
        return newParameters;
    }

    public List<string> GetChangedProperties(ExtractedParameters oldExtractedParameters,
        ExtractedParameters newExtractedParameters)
    {
        var changedProperties = new List<string>();
        var properties = typeof(ExtractedParameters).GetProperties();
        
        foreach (var property in properties)
        {
            var oldValue = property.GetValue(oldExtractedParameters);
            var newValue = property.GetValue(newExtractedParameters);
            
            if (oldValue != null && newValue != null)
            {
                if (!oldValue.Equals(newValue))
                {
                    changedProperties.Add(property.Name);
                }
            }
            else if (oldValue == null && newValue != null)
            {
                changedProperties.Add(property.Name);
            }
            else if (oldValue != null)
            {
                changedProperties.Add(property.Name);
            }
        }

        return changedProperties;
    }

    private void SetRisksOnModel()
    {
        if (InputPositionSizeInLots > 0)
            Model.UpdateWithTradeSizeLots(InputPositionSizeInLots);
        else if (InputMoneyRisk > 0)
            Model.UpdateWithRiskInCurrency(InputMoneyRisk, InputRoundingPositionSizeAndPotentialReward);
        else if (InputRiskPercentage > 0)
            Model.UpdateWithRiskPercentage(InputRiskPercentage, InputRoundingPositionSizeAndPotentialReward);
        else if (InputPositionSizeInLots == 0 && InputMoneyRisk == 0 && InputRiskPercentage == 0)
            Model.SetRiskDefaults(InputRoundingPositionSizeAndPotentialReward);
    }
    
    public XTextBoxDouble MakeTextBoxDouble(double defaultValue, int digits, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler)
    {
        var xtbDouble = new XTextBoxDouble(defaultValue, digits);
        xtbDouble.SetCustomStyle(CustomStyle);
        xtbDouble.ValueUpdated += valueUpdatedHandler;
        xtbDouble.ControlClicked += (_, _) => TrySaveAllTextBoxesContent();  
        return xtbDouble;
    }

    public XTextBoxDoubleNumeric MakeTextBoxDoubleNumeric(double defaultValue, int digits, double changeByFactor, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler)
    {
        var xtb = new XTextBoxDoubleNumeric(defaultValue, digits, changeByFactor);
        xtb.SetCustomStyle(CustomStyle);
        xtb.StepMultiplier = KeyStepMultiplier;
        xtb.ValueUpdated += valueUpdatedHandler;
        xtb.ControlClicked += (_, _) => TrySaveAllTextBoxesContent();
        xtb.IncrementButtonClicked += (_, _) => TrySaveAllTextBoxesContent();
        xtb.DecrementButtonClicked += (_, _) => TrySaveAllTextBoxesContent();
        return xtb;
    }

    public XTextBoxInt MakeTextBoxInt(int defaultValue, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler)
    {
        var xtb = new XTextBoxInt(defaultValue);
        xtb.SetCustomStyle(CustomStyle);
        xtb.ValueUpdated += valueUpdatedHandler;
        xtb.ControlClicked += (_, _) => TrySaveAllTextBoxesContent();
        return xtb;
    }

    public XTextBoxIntNumericUpDown MakeTextBoxIntNumeric(int defaultValue, int changeByFactor, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler)
    {
        var xtb = new XTextBoxIntNumericUpDown(defaultValue, changeByFactor);
        xtb.SetCustomStyle(CustomStyle);
        xtb.ValueUpdated += valueUpdatedHandler;
        xtb.ControlClicked += (_, _) => TrySaveAllTextBoxesContent();
        xtb.IncrementButtonClicked += (_, _) => TrySaveAllTextBoxesContent();
        xtb.DecrementButtonClicked += (_, _) => TrySaveAllTextBoxesContent();
        return xtb;
    }

    public XTextBoxString MakeTextBoxString(string defaultValue, EventHandler<ControlValueUpdatedEventArgs<string>> valueUpdatedHandler)
    {
        var xtb = new XTextBoxString(defaultValue);
        xtb.SetCustomStyle(CustomStyle);
        xtb.ValueUpdated += valueUpdatedHandler;
        xtb.ControlClicked += (_, _) => TrySaveAllTextBoxesContent();
        return xtb;
    }

    private void SetLightModeStyle()
    {
        CustomStyle = new CustomStyle();
        CustomStyle.BackgroundStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FFF7F7F7"));
        
        CustomStyle.ButtonStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FFDDE2EB"));
        CustomStyle.ButtonStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.ButtonStyle.Set(ControlProperty.BorderColor, Color.FromHex("FFB2C3CF"));
        CustomStyle.ButtonStyle.Set(ControlProperty.BorderThickness, 1);
        
        CustomStyle.LockedButtonStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FFC8C8C8"));
        CustomStyle.LockedButtonStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.LockedButtonStyle.Set(ControlProperty.BorderColor, Color.FromHex("FF888888"));
        CustomStyle.LockedButtonStyle.Set(ControlProperty.BorderThickness, 1);
        
        //Spread Adjustment "SA" button when enabled: green that reads on the light panel
        CustomStyle.SpreadAdjustOnButtonStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FF7CC47F"));
        CustomStyle.SpreadAdjustOnButtonStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.SpreadAdjustOnButtonStyle.Set(ControlProperty.BorderColor, Color.FromHex("FF4CAF50"));
        CustomStyle.SpreadAdjustOnButtonStyle.Set(ControlProperty.BorderThickness, 1);
        
        CustomStyle.TextBoxStyle.Set(ControlProperty.BackgroundColor, Color.White);
        CustomStyle.TextBoxStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.TextBoxStyle.Set(ControlProperty.BorderColor, Color.FromHex("FFB2C3CF"));
        CustomStyle.TextBoxStyle.Set(ControlProperty.BorderThickness, 1);
        CustomStyle.TextBoxStyle.Set(ControlProperty.CaretColor, Color.Black);

        // ReSharper disable once StringLiteralTypo
        CustomStyle.ReadOnlyTextBoxStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FFDDDDD3"));
        CustomStyle.ReadOnlyTextBoxStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.ReadOnlyTextBoxStyle.Set(ControlProperty.BorderColor, Color.FromHex("FFB2C3CF"));
        CustomStyle.ReadOnlyTextBoxStyle.Set(ControlProperty.BorderThickness, 1);
        
        CustomStyle.CheckBoxStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FFDDDDD3"));
        CustomStyle.CheckBoxStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.CheckBoxStyle.Set(ControlProperty.BorderThickness, 1);
    }

    private void SetDarkModeStyle()
    {
        CustomStyle = new CustomStyle();
        CustomStyle.BackgroundStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FF666666"));
        CustomStyle.ButtonStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FF9999A1"));
        CustomStyle.ButtonStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.ButtonStyle.Set(ControlProperty.BorderColor,  Color.FromHex("FF888888"));
        CustomStyle.ButtonStyle.Set(ControlProperty.BorderThickness, 1);
        CustomStyle.LockedButtonStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FF909090"));
        CustomStyle.LockedButtonStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.LockedButtonStyle.Set(ControlProperty.BorderColor, Color.FromHex("FF888888"));
        CustomStyle.LockedButtonStyle.Set(ControlProperty.BorderThickness, 1);

        //Spread Adjustment "SA" button when enabled: green that reads on the dark panel
        CustomStyle.SpreadAdjustOnButtonStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FF5E9E64"));
        CustomStyle.SpreadAdjustOnButtonStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.SpreadAdjustOnButtonStyle.Set(ControlProperty.BorderColor, Color.FromHex("FF4C8452"));
        CustomStyle.SpreadAdjustOnButtonStyle.Set(ControlProperty.BorderThickness, 1);

        // ReSharper disable once StringLiteralTypo
        CustomStyle.TextBoxStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FFAAAAAA"));
        CustomStyle.TextBoxStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.TextBoxStyle.Set(ControlProperty.BorderColor, Color.FromHex("FF888888"));
        CustomStyle.TextBoxStyle.Set(ControlProperty.BorderThickness, 1);
        CustomStyle.TextBoxStyle.Set(ControlProperty.CaretColor, Color.Black);

        // ReSharper disable once StringLiteralTypo
        CustomStyle.ReadOnlyTextBoxStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FF999999"));
        CustomStyle.ReadOnlyTextBoxStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.ReadOnlyTextBoxStyle.Set(ControlProperty.BorderColor, Color.FromHex("FF888888"));
        CustomStyle.ReadOnlyTextBoxStyle.Set(ControlProperty.BorderThickness, 1);
        
        CustomStyle.CheckBoxStyle.Set(ControlProperty.BackgroundColor, Color.FromHex("FF999999"));
        CustomStyle.CheckBoxStyle.Set(ControlProperty.ForegroundColor, Color.Black);
        CustomStyle.CheckBoxStyle.Set(ControlProperty.BorderThickness, 1);
    }

    public double PipsToTicks(double pips) =>
        pips * (Symbol.PipSize / Symbol.TickSize);

    public Button MakeButton(string text)
    {
        return new Button
        {
            Style = CustomStyle.ButtonStyle,
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            // Margin = new Thickness(2, 4, 2, 4),
            Margin = 1,
            Height = ControlHeight
        };
    }
}