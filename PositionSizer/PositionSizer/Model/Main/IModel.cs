using System;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;

namespace cAlgo.Robots;

public interface IModel
{
    public string Version { get; set; }
    void SetResources(IModelResources resources);
    public void UpdateMarginValues(IAssetConverter assetConverter, RoundingMode roundingMode);
    public LastKnownState LastKnownState { get; set; }
    
    public event EventHandler<EntryPriceUpdatedEventArgs> EntryPriceUpdated;

    /// <summary>
    /// Used for when the settings are restored
    /// It is needed to compare this value to the previous one to know if the symbol has changed
    /// If the value is the same, the entry price, stop limit price, stop loss, take profit, trade size and account size will be restored
    /// if the value is different, new values from entry price, stop limit price, stop loss, take profit, trade size and account size will be used
    /// </summary>
    string SymbolName { get; set; }

    TradeType TradeType { get; set; }
    double EntryPrice { get; set; }

    /// <summary>
    /// For StopLimit Orders
    /// </summary>
    double StopLimitPrice { get; set; }

    /// <summary>
    /// For StopLimit Orders: whether the stop price is edited/displayed as a pips distance to entry or as a price level
    /// </summary>
    TargetMode StopLimitMode { get; set; }

    /// <summary>
    /// Intended pips distance to entry in Stop Limit pips mode. Preserved while other order types move entry on ticks.
    /// </summary>
    double StopLimitPipsDistance { get; set; }

    OrderType OrderType { get; set; }
    StopLoss StopLoss { get; set; }
    TradeSize TradeSize { get; set; }
    bool HideLines { get; set; }

    /// <summary>Whether the Costs side panel is shown. One of the saved settings.</summary>
    bool ShowCostsPanel { get; set; }

    AccountSize AccountSize { get; set; }
    bool IsAtrModeActive { get; set; }
    int Period { get; set; }
    double StopLossMultiplier { get; set; }
    double TakeProfitMultiplier { get; set; }
    bool StopLossSpreadAdjusted { get; set; }
    bool TakeProfitSpreadAdjusted { get; set; }
    double RealStopLossPips { get; }
    double RealTakeProfitPips(int index);

    /// <summary>The same for an order with another entry price than that of the panel.</summary>
    double RealTakeProfitPips(int index, double entryPrice);

    /// <summary>
    /// The factor for a loss at the stop-loss when the account currency is the base currency of the symbol.
    /// See UseFutureRate in TradeSizeMethods.cs.
    /// </summary>
    double StopLossRateFactor();

    /// <summary>
    /// Whether a part of the trade has no take-profit.
    /// The reward and the reward/risk ratio are not calculated then.
    /// </summary>
    bool IsAnyTakeProfitNotSet();

    SerializableTimeFrame AtrTimeFrame { get; set; }
    AtrCandle AtrCandle { get; set; }
    TakeProfits TakeProfits { get; set; }

    /// <summary>The volume of every take-profit part of the planned size in units.</summary>
    double[] TakeProfitPartVolumes();

    double TrailingStopPips { get; set; }
    double BreakEvenPips { get; set; }
    string Label { get; set; }
    int ExpirationSeconds { get; set; }
    string Comment { get; set; }
    bool AutoSuffix { get; set; }
    int MaxNumberOfTradesTotal { get; set; }
    int MaxNumberOfTradesPerSymbol { get; set; }
    double MaxLotsTotal { get; set; }
    double MaxLotsPerSymbol { get; set; }
    double MaxRiskPctTotal { get; set; }
    double MaxRiskPctPerSymbol { get; set; }
    double MaxMarginPctTotal { get; set; }
    double MaxMarginPctPerSymbol { get; set; }
    double MaxMarginPercentage { get; set; }
    bool DisableTradingWhenLinesAreHidden { get; set; }
    double MaxSlippagePips { get; set; }
    double MaxSpreadPips { get; set; }
    double MaxEntryStopLossDistancePips { get; set; }
    double MinEntryStopLossDistancePips { get; set; }
    double MaxRiskPercentage { get; set; }
    bool SubtractOpenPositionsVolume { get; set; }
    bool SubtractPendingOrdersVolume { get; set; }
    bool DoNotApplyStopLoss { get; set; }
    bool DoNotApplyTakeProfit { get; set; }
    bool AskForConfirmation { get; set; }
    double PositionMargin { get; set; }
    double FutureUsedMargin { get; set; }
    double FutureFreeMargin { get; set; }
    double MaxPositionSizeByMargin { get; set; }
    double CustomLeverage { get; set; }
    double SymbolLeverage { get; set; }
    MarginUtilizationBase MarginUtilizationBase { get; set; }
    double MubStartingBalance { get; set; }
    double MarginUtilizedCurrent { get; set; }
    double MarginUtilizedPosition { get; set; }
    double MarginUtilizedFuture { get; set; }
    double MarginUtilizedCurrentSymbol { get; set; }
    double MarginUtilizationBaseValue { get; set; }
    IncludeOrdersMode IncludeOrdersMode { get; set; }
    IncludeSymbolsMode IncludeSymbolsMode { get; set; }
    IncludeDirectionsMode IncludeDirectionsMode { get; set; }
    bool IgnoreOrdersWithoutStopLoss { get; set; }
    bool IgnoreOrdersWithoutTakeProfit { get; set; }
    Portfolio CurrentPortfolio { get; set; }
    Portfolio PotentialPortfolio { get; set; }
    void UpdateAccountSizeMode(AccountSizeMode newMode, double currentPortfolioRisk, RoundingMode roundingMode);
    void UpdateAccountSizeValue(double newValue, RoundingMode roundingMode);
    void UpdateAccountSizeValue(RoundingMode roundingMode);
    void RefreshAccountSizeValue(double currentPortfolioRisk);
    void UpdateMarginUtilization();
    /// <summary>Calculates the margin of the portfolio for the Margin tab, see Model.CalculatePortfolioMargin().</summary>
    void UpdatePortfolioMargin();
    void UpdatePortfolioMarginPaced();
    double GetPortfolioMargin();
    double GetPotentialPortfolioMargin();
    /// <summary>The margin of the planned position alone, for "Planned Position" of the Margin tab.</summary>
    double PlannedPositionMargin();
    /// <summary>The portfolio margin without and with a trade about to be sent, for the margin limits of the Trading tab.</summary>
    double[] GetTradeLimitMargin(bool chartSymbolOnly, bool isInstant, double entryPrice, double realStopLossPips, double[] partVolumes, bool isConverted);
    double CommissionFromVolume();
    double StandardCommission();

    /// <summary>
    /// How far beyond its entry a position must close to pay for its round-trip commission, in pips.
    /// Zero without "Use Commission to Set TP Distance".
    /// </summary>
    double BreakevenCommissionPips();

    /// <summary>The trading costs of the planned position, for the Costs side panel.</summary>
    Costs CalculateCosts();

    string Trade(Symbol symbol, double lots, int numberOfOrders);

    /// <summary>The confirmation text for an order that differs from that of the panel in type, entry, and risk.</summary>
    string Trade(Symbol symbol, double lots, int numberOfOrders, OrderType orderType, double entryPrice, double orderRisk);

    /// <summary>The number of decimal places that lots are shown with: those of the volume step.</summary>
    int LotsDigits();

    void UpdateWithTradeSizeLots(double lots);
    void UpdateWithRiskInCurrency(double moneyRisk, RoundingMode roundingMode);
    void UpdateWithRiskPercentage(double riskPercentage, RoundingMode roundingMode);
    void SetRiskDefaults(RoundingMode roundingMode);
    public void SetAtrIndicator(AverageTrueRange averageTrueRange);
    double GetAtrPips();
    double GetAtr();

    /// <summary>
    /// This method selects the next timeframe in order
    /// The timeframe list must be picked and ordered in a loop
    /// if the current timeframe is Minute, the next timeframe will be Minute2
    /// if the current timeframe is Minute30, the next timeframe will be Hour
    /// and so on, until the last timeframe is reached then it will start over
    /// </summary>
    // ReSharper disable once CognitiveComplexity
    void GetNextAtr();

    string GetTimeFrameShortName();
    void UpdateStopLossFromTradeTypeChange();
    void UpdateStopLossFromEntryPriceChange();
    void UpdateStopLossFromEntryLineMoved();
    void UpdateStopLossFromAtr();
    void ChangeStopLossPrice(double price);
    void ChangeStopLossPips(double pips);
    void UpdateStopLossPriceFromPips();
    double StopLimitPips();
    void ChangeStopLimitPips(double pips);
    void SyncStopLimitPipsDistanceFromPrice();
    void UpdateTakeProfitsFromEntryPriceChanged();
    void UpdateTakeProfitsFromTradeTypeChange();
    void UpdateTakeProfitPipsLockedOnStopLoss();
    void UpdateTakeProfitPipsLockedOnStopLoss(int id);
    void RefreshCommissionPipsExtra();
    void SetTakeProfitLockedMultiplier(double value);
    void SetTakeProfitMultiplier(int id, double value);
    void SyncAtrTakeProfitMultiplierFromLocked();
    void ChangeTakeProfitPips(int id, double pips);
    void UpdateTakeProfitFromAtr();
    void UpdateTakeProfitPrice(int id, double price);
    void AddNewTakeProfit(bool prefillAdditionalTpsBasedOnMain);
    void UpdateTakeProfitPriceFromPips();
    void NormalizeTakeProfitPips();
    void UpdateReadOnlyValues();
    /// <summary>The same for ticks and the timer: skipped while the portfolio is slow to calculate.</summary>
    void UpdateReadOnlyValuesPaced();
    /// <summary>The cost of the portfolio calculations since the last call, for the log (LogWorkload).</summary>
    string TakePortfolioWalkReport();
    /// <summary>What the portfolio of the Risk tab is calculated from, for the log (LogPortfolioInputs).</summary>
    string DescribePortfolio();
    double GetUpdatedRiskLots();
    double GetUpdatedRiskCurrency();
    /// <summary>The portfolio risk without and with a trade about to be sent, for the risk limits of the Trading tab.</summary>
    double[] GetTradeLimitRisk(bool chartSymbolOnly, bool isInstant, double entryPrice, double realStopLossPips, double[] partVolumes, bool isConverted);
    double GetUpdatedRewardCurrency();
    void UpdateEntryPrice(double price, EntryPriceUpdateReason reason);
    public void UpdateTradeSizeValues(RoundingMode roundingMode);
    public bool IsAnyTakeProfitInvalid();

    /// <summary>Whether the take-profit with this index is on the wrong side of the entry ("Invalid TP").</summary>
    bool IsTakeProfitInvalid(int index);

    /// <summary>The same for an order with another entry price than that of the panel.</summary>
    bool IsTakeProfitInvalid(int index, double entryPrice);
}