using cAlgo.API;
// The names, groups, and descriptions of the input parameters are constants of L, the class with the texts of the chosen language.
// The language is chosen at the top of PositionSizer.cs.

namespace cAlgo.Robots;

public partial class PositionSizer
{
    #region Language

    /// <summary>
    /// The language of the panel, chart labels, message boxes, and log.
    /// The names and descriptions of the inputs do not follow it, see the top of PositionSizer.cs.
    /// </summary>
    [Parameter(L.InputLanguage_Name, DefaultValue = InterfaceLanguage.English, Group = L.Group_Language, Description = L.InputLanguage_Description)]
    public InterfaceLanguage InputLanguage { get; set; }

    #endregion

    #region Compactness

    /// <summary>
    /// Show pip distance for TP/SL near lines
    /// </summary>
    [Parameter(L.InputShowMainLineLabels_Name, DefaultValue = true, Group = L.Group_Compactness, Description = L.InputShowMainLineLabels_Description)]
    public bool InputShowMainLineLabels { get; set; }

    /// <summary>
    /// Show SL $/% label
    /// </summary>
    [Parameter(L.InputShowAdditionalStopLossLabel_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputShowAdditionalStopLossLabel_Description)]
    public bool InputShowAdditionalStopLossLabel { get; set; }

    /// <summary>
    /// Show TP $/% + R/R label?
    /// </summary>
    [Parameter(L.InputShowAdditionalTpLabel_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputShowAdditionalTpLabel_Description)]
    public bool InputShowAdditionalTpLabel { get; set; }

    /// <summary>
    /// Show Position Size Label?
    /// </summary>
    [Parameter(L.InputShowAdditionalEntryLabel_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputShowAdditionalEntryLabel_Description)]
    public bool InputShowAdditionalEntryLabel { get; set; }
    
    /// <summary>
    /// Hide account size and its buttons on the Main View
    /// </summary>
    [Parameter(L.InputHideAccountSize_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputHideAccountSize_Description)]
    public bool InputHideAccountSize { get; set; }

    /// <summary>
    /// Hide Risk (currency) and Reward (currency) panel rows. SL/TP additional labels show % and R only.
    /// </summary>
    [Parameter(L.InputHideMoneyAndPipsValues_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputHideMoneyAndPipsValues_Description)]
    public bool InputHideMoneyAndPipsValues { get; set; }
    
    [Parameter(L.InputShowPipValue_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputShowPipValue_Description)]
    public bool InputShowPipValue { get; set; }

    [Parameter(L.InputShowMaxPositionSizeButton_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputShowMaxPositionSizeButton_Description)]
    public bool InputShowMaxPositionSizeButton { get; set; }

    [Parameter(L.InputStartPanelMinimized_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputStartPanelMinimized_Description)]
    public bool InputStartPanelMinimized { get; set; }

    /// <summary>
    /// If true, SL and TP can be set via ATR
    /// </summary>
    [Parameter(L.InputShowAtrOptions_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputShowAtrOptions_Description)]
    public bool InputShowAtrOptions { get; set; }

    [Parameter(L.InputShowMaxParametersOnTradingTab_Name, DefaultValue = true, Group = L.Group_Compactness, Description = L.InputShowMaxParametersOnTradingTab_Description)]
    public bool InputShowMaxParametersOnTradingTab { get; set; }

    [Parameter(L.InputShowTradingFusesOnTradingTab_Name, DefaultValue = true, Group = L.Group_Compactness, Description = L.InputShowTradingFusesOnTradingTab_Description)]
    public bool InputShowTradingFusesOnTradingTab { get; set; }

    [Parameter(L.InputShowCheckBoxesOnTradingTab_Name, DefaultValue = true, Group = L.Group_Compactness, Description = L.InputShowCheckBoxesOnTradingTab_Description)]
    public bool InputShowCheckBoxesOnTradingTab { get; set; }

    [Parameter(L.InputHideEntryLineForInstantOrders_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputHideEntryLineForInstantOrders_Description)]
    public bool InputHideEntryLineForInstantOrders { get; set; }

    [Parameter(L.InputShowAdditionalMarginSettings_Name, DefaultValue = false, Group = L.Group_Compactness, Description = L.InputShowAdditionalMarginSettings_Description)]
    public bool InputShowAdditionalMarginSettings { get; set; }
    
    [Parameter(L.InputAdditionalTradeButtons_Name, DefaultValue = AdditionalTradeButtons.None, Group = L.Group_Compactness, Description = L.InputAdditionalTradeButtons_Description)]
    public AdditionalTradeButtons InputAdditionalTradeButtons { get; set; }

    #endregion

    #region Fonts

    [Parameter(L.InputStopLossLabelColor_Name, DefaultValue = "Green", Group = L.Group_Fonts, Description = L.InputStopLossLabelColor_Description)]
    public Color InputStopLossLabelColor { get; set; }

    [Parameter(L.InputTpLabelColor_Name, DefaultValue = "Goldenrod", Group = L.Group_Fonts, Description = L.InputTpLabelColor_Description)]
    public Color InputTpLabelColor { get; set; }

    [Parameter(L.InputStopPriceLabelColor_Name, DefaultValue = "Purple", Group = L.Group_Fonts, Description = L.InputStopPriceLabelColor_Description)]
    public Color InputStopPriceLabelColor { get; set; }

    [Parameter(L.InputEntryLabelColor_Name, DefaultValue = "Blue", Group = L.Group_Fonts, Description = L.InputEntryLabelColor_Description)]
    public Color InputEntryLabelColor { get; set; }

    [Parameter(L.InputLabelsFontSize_Name, DefaultValue = 13, MinValue = 10, MaxValue = 30, Group = L.Group_Fonts, Description = L.InputLabelsFontSize_Description)]
    public int InputLabelsFontSize { get; set; }

    #endregion

    #region Lines

    [Parameter(L.InputEntryLineColor_Name, DefaultValue = "Blue", Group = L.Group_Lines, Description = L.InputEntryLineColor_Description)]
    public Color InputEntryLineColor { get; set; }

    [Parameter(L.InputStopLossLineColor_Name, DefaultValue = "Green", Group = L.Group_Lines, Description = L.InputStopLossLineColor_Description)]
    public Color InputStopLossLineColor { get; set; }

    [Parameter(L.InputTakeProfitLineColor_Name, DefaultValue = "Goldenrod", Group = L.Group_Lines, Description = L.InputTakeProfitLineColor_Description)]
    public Color InputTakeProfitLineColor { get; set; }

    [Parameter(L.InputStopPriceLineColor_Name, DefaultValue = "Purple", Group = L.Group_Lines, Description = L.InputStopPriceLineColor_Description)]
    public Color InputStopPriceLineColor { get; set; }

    [Parameter(L.InputBreakevenLineColor_Name, DefaultValue = "Transparent", Group = L.Group_Lines, Description = L.InputBreakevenLineColor_Description)]
    public Color InputBreakevenLineColor { get; set; }

    [Parameter(L.InputEntryLineStyle_Name, DefaultValue = LineStyle.Solid, Group = L.Group_Lines, Description = L.InputEntryLineStyle_Description)]
    public LineStyle InputEntryLineStyle { get; set; }

    [Parameter(L.InputStopLossLineStyle_Name, DefaultValue = LineStyle.Solid, Group = L.Group_Lines, Description = L.InputStopLossLineStyle_Description)]
    public LineStyle InputStopLossLineStyle { get; set; }

    [Parameter(L.InputTakeProfitLineStyle_Name, DefaultValue = LineStyle.Solid, Group = L.Group_Lines, Description = L.InputTakeProfitLineStyle_Description)]
    public LineStyle InputTakeProfitLineStyle { get; set; }

    [Parameter(L.InputStopPriceLineStyle_Name, DefaultValue = LineStyle.Dots, Group = L.Group_Lines, Description = L.InputStopPriceLineStyle_Description)]
    public LineStyle InputStopPriceLineStyle { get; set; }

    [Parameter(L.InputBreakevenLineStyle_Name, DefaultValue = LineStyle.Dots, Group = L.Group_Lines, Description = L.InputBreakevenLineStyle_Description)]
    public LineStyle InputBreakevenLineStyle { get; set; }

    [Parameter(L.InputEntryLineWidth_Name, DefaultValue = 1, MinValue = 1, Group = L.Group_Lines, Description = L.InputEntryLineWidth_Description)]
    public int InputEntryLineWidth { get; set; }
    
    [Parameter(L.InputStopLossLineWidth_Name, DefaultValue = 1, MinValue = 1, Group = L.Group_Lines, Description = L.InputStopLossLineWidth_Description)]
    public int InputStopLossLineWidth { get; set; }
    
    [Parameter(L.InputTakeProfitLineWidth_Name, DefaultValue = 1, MinValue = 1, Group = L.Group_Lines, Description = L.InputTakeProfitLineWidth_Description)]
    public int InputTakeProfitLineWidth { get; set; }
    
    [Parameter(L.InputStopPriceLineWidth_Name, DefaultValue = 1, MinValue = 1, Group = L.Group_Lines, Description = L.InputStopPriceLineWidth_Description)]
    public int InputStopPriceLineWidth { get; set; }
    
    [Parameter(L.InputBreakevenLineWidth_Name, DefaultValue = 1, MinValue = 1, Group = L.Group_Lines, Description = L.InputBreakevenLineWidth_Description)]
    public int InputBreakevenLineWidth { get; set; }

    #endregion

    #region Defaults

    [Parameter(L.InputTradeType_Name, DefaultValue = TradeType.Buy, Group = L.Group_Defaults, Description = L.InputTradeType_Description)]
    public TradeType InputTradeType { get; set; }

    [Parameter(L.InputDefaultStopLossPips_Name, DefaultValue = 0, MinValue = 0, Step = 0.1, Group = L.Group_Defaults, Description = L.InputDefaultStopLossPips_Description)]
    public double InputDefaultStopLossPips { get; set; }

    [Parameter(L.InputDefaultTakeProfitPips_Name, DefaultValue = 0, MinValue = 0, Step = 0.1, Group = L.Group_Defaults, Description = L.InputDefaultTakeProfitPips_Description)]
    public double InputDefaultTakeProfitPips { get; set; }
    
    /// <summary>
    /// More than 1 Splits trades
    /// </summary>
    [Parameter(L.InputTakeProfitsNumber_Name, DefaultValue = 1, MinValue = 1, MaxValue = 10, Group = L.Group_Defaults, Description = L.InputTakeProfitsNumber_Description)]
    public int InputTakeProfitsNumber { get; set; }

    [Parameter(L.InputOrderType_Name, DefaultValue = OrderType.Instant, Group = L.Group_Defaults, Description = L.InputOrderType_Description)]
    public OrderType InputOrderType { get; set; }

    [Parameter(L.InputShowLinesByDefault_Name, DefaultValue = true, Group = L.Group_Defaults, Description = L.InputShowLinesByDefault_Description)]
    public bool InputShowLinesByDefault { get; set; }
    
    /// SL/TP (Entry In Pending) Lines Selected were removed because it is not needed

    [Parameter(L.InputAtrPeriod_Name, DefaultValue = 14, MinValue = 1, Group = L.Group_Defaults, Description = L.InputAtrPeriod_Description)]
    public int InputAtrPeriod { get; set; }

    [Parameter(L.InputDefaultAtrMultiplierStopLoss_Name, DefaultValue = 0.0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputDefaultAtrMultiplierStopLoss_Description)]
    public double InputDefaultAtrMultiplierStopLoss { get; set; }

    [Parameter(L.InputDefaultAtrMultiplierTakeProfit_Name, DefaultValue = 0.0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputDefaultAtrMultiplierTakeProfit_Description)]
    public double InputDefaultAtrMultiplierTakeProfit { get; set; }

    [Parameter(L.InputAtrTimeFrame_Name, DefaultValue = "Hour", Group = L.Group_Defaults, Description = L.InputAtrTimeFrame_Description)]
    public TimeFrame InputAtrTimeFrame { get; set; }

    /// <summary>
    /// Adjust SL by Spread value
    /// </summary>
    [Parameter(L.InputSpreadAdjustmentStopLoss_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputSpreadAdjustmentStopLoss_Description)]
    public bool InputSpreadAdjustmentStopLoss { get; set; }

    /// <summary>
    /// Adjust TP by Spread value
    /// </summary>
    [Parameter(L.InputSpreadAdjustmentTakeProfit_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputSpreadAdjustmentTakeProfit_Description)]
    public bool InputSpreadAdjustmentTakeProfit { get; set; }

    [Parameter(L.InputAccountSizeMode_Name, DefaultValue = AccountSizeMode.Balance, Group = L.Group_Defaults, Description = L.InputAccountSizeMode_Description)]
    public AccountSizeMode InputAccountSizeMode { get; set; }

    [Parameter(L.InputRiskPercentage_Name, DefaultValue = 1.0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputRiskPercentage_Description)]
    public double InputRiskPercentage { get; set; }

    /// <summary>
    /// If > 0, money risk tolerance in currency
    /// </summary>
    [Parameter(L.InputMoneyRisk_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMoneyRisk_Description)]
    public double InputMoneyRisk { get; set; }

    /// <summary>
    /// If > 0, position size in lots
    /// </summary>
    [Parameter(L.InputPositionSizeInLots_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputPositionSizeInLots_Description)]
    public double InputPositionSizeInLots { get; set; }
    
    [Parameter(L.InputIncludeOrdersMode_Name, DefaultValue = IncludeOrdersMode.All, Group = L.Group_Defaults, Description = L.InputIncludeOrdersMode_Description)]
    public IncludeOrdersMode InputIncludeOrdersMode { get; set; }

    /// <summary>
    /// Ignore Orders Without SL in portfolio risk
    /// </summary>
    [Parameter(L.InputIgnoreOrdersWithoutStopLoss_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputIgnoreOrdersWithoutStopLoss_Description)]
    public bool InputIgnoreOrdersWithoutStopLoss { get; set; }

    /// <summary>
    /// Ignore Orders Without TP in portfolio risk
    /// </summary>
    [Parameter(L.InputIgnoreOrdersWithoutTakeProfit_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputIgnoreOrdersWithoutTakeProfit_Description)]
    public bool InputIgnoreOrdersWithoutTakeProfit { get; set; }

    [Parameter(L.InputIncludeSymbolsMode_Name, DefaultValue = IncludeSymbolsMode.All, Group = L.Group_Defaults, Description = L.InputIncludeSymbolsMode_Description)]
    public IncludeSymbolsMode InputIncludeSymbolsMode { get; set; }
    
    [Parameter(L.InputIncludeDirectionsMode_Name, DefaultValue = IncludeDirectionsMode.AllDirections, Group = L.Group_Defaults, Description = L.InputIncludeDirectionsMode_Description)]
    public IncludeDirectionsMode InputIncludeDirectionsMode { get; set; }

    /// <summary>
    /// Default Custom Leverage for Margin Tab
    /// </summary>
    [Parameter(L.InputCustomLeverage_Name, DefaultValue = 0.0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputCustomLeverage_Description)]
    public double InputCustomLeverage { get; set; }

    [Parameter(L.InputDefaultMarginUtilizationBase_Name, DefaultValue = MarginUtilizationBase.Balance, Group = L.Group_Defaults, Description = L.InputDefaultMarginUtilizationBase_Description)]
    public MarginUtilizationBase InputDefaultMarginUtilizationBase { get; set; }

    [Parameter(L.InputDefaultMubStartingBalance_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputDefaultMubStartingBalance_Description)]
    public double InputDefaultMubStartingBalance { get; set; }

    [Parameter(L.InputLabel_Name, DefaultValue = "PSLabel", Group = L.Group_Defaults, Description = L.InputLabel_Description)]
    public string InputLabel { get; set; }

    [Parameter(L.InputCommentary_Name, DefaultValue = "", Group = L.Group_Defaults, Description = L.InputCommentary_Description)]
    public string InputCommentary { get; set; }

    /// <summary>
    /// Automatic Suffix for order commentary
    /// </summary>
    [Parameter(L.InputAutoSuffix_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputAutoSuffix_Description)]
    public bool InputAutoSuffix { get; set; }

    [Parameter(L.InputDisableTradingWhenLinesAreHidden_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputDisableTradingWhenLinesAreHidden_Description)]
    public bool InputDisableTradingWhenLinesAreHidden { get; set; }

    [Parameter(L.InputMaxSlippagePips_Name, DefaultValue = 0, Step = 0.1, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxSlippagePips_Description)]
    public double InputMaxSlippagePips { get; set; }

    [Parameter(L.InputMaxSpreadPips_Name, DefaultValue = 0, Step = 0.1, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxSpreadPips_Description)]
    public double InputMaxSpreadPips { get; set; }

    [Parameter(L.InputMaxEntryStopLossDistancePips_Name, DefaultValue = 0, Step = 0.1, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxEntryStopLossDistancePips_Description)]
    public double InputMaxEntryStopLossDistancePips { get; set; }

    [Parameter(L.InputMinEntryStopLossDistancePips_Name, DefaultValue = 0, Step = 0.1, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMinEntryStopLossDistancePips_Description)]
    public double InputMinEntryStopLossDistancePips { get; set; }
    
    //input double DefaultMaxRiskPercentage = 0; // MaxRiskPercentage: Maximum risk % for Trading tab.
    [Parameter(L.InputMaxRiskPercentage_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxRiskPercentage_Description)]
    public double InputMaxRiskPercentage { get; set; }

    [Parameter(L.InputMaxMarginPercentage_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxMarginPercentage_Description)]
    public double InputMaxMarginPercentage { get; set; }

    [Parameter(L.InputMaxPositionSizeTotalForTradingTab_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxPositionSizeTotalForTradingTab_Description)]
    public double InputMaxPositionSizeTotalForTradingTab { get; set; }

    [Parameter(L.InputMaxPositionSizePerSymbolForTradingTab_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxPositionSizePerSymbolForTradingTab_Description)]
    public double InputMaxPositionSizePerSymbolForTradingTab { get; set; }

    /// <summary>
    /// Subtract Open Positions Volume (Trading Tab)
    /// </summary>
    [Parameter(L.InputSubtractOpv_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputSubtractOpv_Description)]
    public bool InputSubtractOpv { get; set; }

    /// <summary>
    /// Subtract Pending Orders Volume (Trading Tab)
    /// </summary>
    [Parameter(L.InputSubtractPov_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputSubtractPov_Description)]
    public bool InputSubtractPov { get; set; }

    [Parameter(L.InputDoNotApplyStopLoss_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputDoNotApplyStopLoss_Description)]
    public bool InputDoNotApplyStopLoss { get; set; }

    [Parameter(L.InputDoNotApplyTakeProfit_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputDoNotApplyTakeProfit_Description)]
    public bool InputDoNotApplyTakeProfit { get; set; }

    [Parameter(L.InputAskForConfirmation_Name, DefaultValue = true, Group = L.Group_Defaults, Description = L.InputAskForConfirmation_Description)]
    public bool InputAskForConfirmation { get; set; }

    [Parameter(L.InputPanelPositionX_Name, DefaultValue = 10, MinValue = 0, Group = L.Group_Defaults, Description = L.InputPanelPositionX_Description)]
    public int InputPanelPositionX { get; set; }

    [Parameter(L.InputPanelPositionY_Name, DefaultValue = 10, MinValue = 0, Group = L.Group_Defaults, Description = L.InputPanelPositionY_Description)]
    public int InputPanelPositionY { get; set; }

    /// <summary>With RightUpper, "Panel Position (X)" is counted from the right edge of the chart, see PositionSizer.PanelXFromInputs().</summary>
    [Parameter(L.InputPanelPositionCorner_Name, DefaultValue = PanelCorner.LeftUpper, Group = L.Group_Defaults, Description = L.InputPanelPositionCorner_Description)]
    public PanelCorner InputPanelPositionCorner { get; set; }

    /// <summary>
    /// Lock TP to (multiplied) SL distance
    /// </summary>
    [Parameter(L.InputTakeProfitLockedOnStopLoss_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputTakeProfitLockedOnStopLoss_Description)]
    public bool InputTakeProfitLockedOnStopLoss { get; set; }

    [Parameter(L.InputTrailingStopPips_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputTrailingStopPips_Description)]
    public double InputTrailingStopPips { get; set; }

    /// <summary>Positive for a stop-loss breakeven, negative for a take-profit breakeven, as in MT5. See RiskManagers.BreakEven.</summary>
    [Parameter(L.InputBreakevenPips_Name, DefaultValue = 0, Group = L.Group_Defaults, Description = L.InputBreakevenPips_Description)]
    public double InputBreakevenPips { get; set; }

    [Parameter(L.InputExpirySeconds_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputExpirySeconds_Description)]
    public int InputExpirySeconds { get; set; }

    [Parameter(L.InputMaxNumberOfTradesTotal_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxNumberOfTradesTotal_Description)]
    public int InputMaxNumberOfTradesTotal { get; set; }

    [Parameter(L.InputMaxNumberOfTradesPerSymbol_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxNumberOfTradesPerSymbol_Description)]
    public int InputMaxNumberOfTradesPerSymbol { get; set; }

    [Parameter(L.InputMaxRiskTotal_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxRiskTotal_Description)]
    public double InputMaxRiskTotal { get; set; }

    [Parameter(L.InputMaxRiskPerSymbol_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxRiskPerSymbol_Description)]
    public double InputMaxRiskPerSymbol { get; set; }

    [Parameter(L.InputMaxMarginPctTotal_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxMarginPctTotal_Description)]
    public double InputMaxMarginPctTotal { get; set; }

    [Parameter(L.InputMaxMarginPctPerSymbol_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputMaxMarginPctPerSymbol_Description)]
    public double InputMaxMarginPctPerSymbol { get; set; }

    [Parameter(L.InputStopLossDistancePipsInsteadOfLevel_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputStopLossDistancePipsInsteadOfLevel_Description)]
    public bool InputStopLossDistancePipsInsteadOfLevel { get; set; }

    [Parameter(L.InputTakeProfitDistancePipsInsteadOfLevel_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputTakeProfitDistancePipsInsteadOfLevel_Description)]
    public bool InputTakeProfitDistancePipsInsteadOfLevel { get; set; }

    [Parameter(L.InputStopLimitDistanceInPips_Name, DefaultValue = false, Group = L.Group_Defaults, Description = L.InputStopLimitDistanceInPips_Description)]
    public bool InputStopLimitDistanceInPips { get; set; }

    /// <summary>
    /// If > 0, default Stop Limit distance to entry in pips. When 0, the automatic default distance is used.
    /// </summary>
    [Parameter(L.InputDefaultStopLimitDistance_Name, DefaultValue = 0, MinValue = 0, Group = L.Group_Defaults, Description = L.InputDefaultStopLimitDistance_Description)]
    public double InputDefaultStopLimitDistance { get; set; }

    /// <summary>Whether the Costs side panel is shown at the start.</summary>
    [Parameter(L.InputShowCostsPanel_Name, DefaultValue = false, Group = L.Group_Defaults,
        Description = L.InputShowCostsPanel_Description)]
    public bool InputShowCostsPanel { get; set; }
    
    #endregion

    #region KeyboardShortcuts

    [Parameter(L.InputHotkeyExecuteTrade_Name, DefaultValue = "Shift + T", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeyExecuteTrade_Description)]
    public string InputHotkeyExecuteTrade { get; set; }

    [Parameter(L.InputHotkeySwitchOrderType_Name, DefaultValue = "O", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySwitchOrderType_Description)]
    public string InputHotkeySwitchOrderType { get; set; }

    [Parameter(L.InputHotkeySwitchEntryDirection_Name, DefaultValue = "Tab", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySwitchEntryDirection_Description)]
    public string InputHotkeySwitchEntryDirection { get; set; }

    [Parameter(L.InputHotkeySwitchHideShowLines_Name, DefaultValue = "H", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySwitchHideShowLines_Description)]
    public string InputHotkeySwitchHideShowLines { get; set; }

    /// <summary>
    /// Set SL to where mouse pointer is
    /// </summary>
    [Parameter(L.InputHotkeySetStopLoss_Name, DefaultValue = "S", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySetStopLoss_Description)]
    public string InputHotkeySetStopLoss { get; set; }

    /// <summary>
    /// Set TP to where mouse pointer is
    /// </summary>
    [Parameter(L.InputHotkeySetTakeProfit_Name, DefaultValue = "P", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySetTakeProfit_Description)]
    public string InputHotkeySetTakeProfit { get; set; }

    /// <summary>
    /// Set Entry to where mouse pointer is
    /// </summary>
    [Parameter(L.InputHotkeySetEntry_Name, DefaultValue = "E", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySetEntry_Description)]
    public string InputHotkeySetEntry { get; set; }

    [Parameter(L.InputMinimizeMaximizeHotkeyPanel_Name, DefaultValue = "`", Group = L.Group_KeyboardShortcuts, Description = L.InputMinimizeMaximizeHotkeyPanel_Description)]
    public string InputMinimizeMaximizeHotkeyPanel { get; set; }

    /// <summary>
    /// Switch SL between pips and level
    /// </summary>
    [Parameter(L.InputHotkeySwitchStopLossPipsLevel_Name, DefaultValue = "Shift + S", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySwitchStopLossPipsLevel_Description)]
    public string InputHotkeySwitchStopLossPipsLevel { get; set; }

    [Parameter(L.InputHotkeySwitchTakeProfitPipsLevel_Name, DefaultValue = "Shift + P", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySwitchTakeProfitPipsLevel_Description)]
    public string InputHotkeySwitchTakeProfitPipsLevel { get; set; }

    /// <summary>
    /// Switch Stop Limit between pips distance and level
    /// </summary>
    [Parameter(L.InputHotkeySwitchStopLimitPipsLevel_Name, DefaultValue = "Shift + L", Group = L.Group_KeyboardShortcuts, Description = L.InputHotkeySwitchStopLimitPipsLevel_Description)]
    public string InputHotkeySwitchStopLimitPipsLevel { get; set; }

    /// <summary>
    /// Show/hide the Costs side panel
    /// </summary>
    [Parameter(L.InputHotkeySwitchCostsPanel_Name, DefaultValue = "Shift + C", Group = L.Group_KeyboardShortcuts,
        Description = L.InputHotkeySwitchCostsPanel_Description)]
    public string InputHotkeySwitchCostsPanel { get; set; }

    #endregion

    #region Miscellaneous

    /// <summary>
    /// For the TP buttons and Lock TP: one multiplier or several comma-separated ones, as in MT5 3.17a.
    /// The first is for the main take-profit, see TakeProfits.ParseMultipliers().
    /// </summary>
    [Parameter(L.InputTakeProfitMultipliers_Name, DefaultValue = "1", Group = L.Group_Miscellaneous, Description = L.InputTakeProfitMultipliers_Description)]
    public string InputTakeProfitMultipliers { get; set; }

    /// <summary>
    /// The first multiplier of the input above.
    /// Not an input any more; kept for the saved copy of the inputs (ExtractedParameters).
    /// </summary>
    public double InputTakeProfitMultiplierForStopLossValue => TakeProfits.FirstMultiplier(InputTakeProfitMultipliers);

    /// <summary>
    /// For TP Button
    /// </summary>
    [Parameter(L.InputUseCommissionToSetTpDistance_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputUseCommissionToSetTpDistance_Description)]
    public bool InputUseCommissionToSetTpDistance { get; set; }

    /// <summary>
    /// Show Current Spread in Points or as an SL Ratio
    /// </summary>
    [Parameter(L.InputShowSpread_Name, DefaultValue = ShowSpreadMode.None, Group = L.Group_Miscellaneous, Description = L.InputShowSpread_Description)]
    public ShowSpreadMode InputShowSpread { get; set; }

    /// <summary>
    /// Added to Account Balance for Risk Calculation.
    /// Can be negative, as in MT5.
    /// </summary>
    [Parameter(L.InputAdditionalFunds_Name, DefaultValue = 0.0, Group = L.Group_Miscellaneous, Description = L.InputAdditionalFunds_Description)]
    public double InputAdditionalFunds { get; set; }
    
    /// <summary>
    /// Overrides Additional Funds Value
    /// </summary>
    [Parameter(L.InputCustomBalance_Name, DefaultValue = 0.0, MinValue = 0, Group = L.Group_Miscellaneous, Description = L.InputCustomBalance_Description)]
    public double InputCustomBalance { get; set; }

    /// <summary>
    /// Candle to get ATR Value from
    /// </summary>
    [Parameter(L.InputAtrCandle_Name, DefaultValue = AtrCandle.CurrentCandle, Group = L.Group_Miscellaneous, Description = L.InputAtrCandle_Description)]
    public AtrCandle InputAtrCandle { get; set; }

    [Parameter(L.InputCalculateUnadjustedPositionSize_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputCalculateUnadjustedPositionSize_Description)]
    public bool InputCalculateUnadjustedPositionSize { get; set; }
    
    [Parameter(L.InputSurpassBrokerMaxPositionSizeWithMultipleTrades_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputSurpassBrokerMaxPositionSizeWithMultipleTrades_Description)]
    public bool InputSurpassBrokerMaxPositionSizeWithMultipleTrades { get; set; }
    
    [Parameter(L.InputUseAsyncOrders_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputUseAsyncOrders_Description)]
    public bool InputUseAsyncOrders { get; set; }

    /// <summary>
    /// Position Size and Potential Reward are Rounded Down
    /// </summary>
    [Parameter(L.InputRoundingPositionSizeAndPotentialReward_Name, DefaultValue = RoundingMode.Down, Group = L.Group_Miscellaneous, Description = L.InputRoundingPositionSizeAndPotentialReward_Description)]
    public RoundingMode InputRoundingPositionSizeAndPotentialReward { get; set; }

    /// <summary>
    /// First Quick Risk Percentage Points
    /// </summary>
    [Parameter(L.InputQuickRisk1Pct_Name, DefaultValue = 0.0, MinValue = 0.0, Group = L.Group_Miscellaneous, Description = L.InputQuickRisk1Pct_Description)]
    public double InputQuickRisk1Pct { get; set; }

    [Parameter(L.InputQuickRisk2Pct_Name, DefaultValue = 0.0, MinValue = 0.0, Group = L.Group_Miscellaneous, Description = L.InputQuickRisk2Pct_Description)]
    public double InputQuickRisk2Pct { get; set; }

    /// <summary>
    /// I think this parameter should not be saved, because it deals with the symbol change action and how the settings are restored
    /// </summary>
    [Parameter(L.InputSymbolChangeAction_Name, DefaultValue = SymbolChangeAction.EachSymbolOwnSettings, Group = L.Group_Miscellaneous, Description = L.InputSymbolChangeAction_Description)]
    public SymbolChangeAction InputSymbolChangeAction { get; set; }

    /// <summary>
    /// If true, Stop Limit will be skipped
    /// </summary>
    [Parameter(L.InputDisableStopLimit_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputDisableStopLimit_Description)]
    public bool InputDisableStopLimit { get; set; }

    [Parameter(L.InputStopOrderTriggerMethod_Name, DefaultValue = StopTriggerMethod.Trade, Group = L.Group_Miscellaneous,
        Description = L.InputStopOrderTriggerMethod_Description)]
    public StopTriggerMethod InputStopOrderTriggerMethod { get; set; }

    /// <summary>
    /// With false, a sound is played when the orders of a trade have been sent, see PositionSizer.PlayTradeSound().
    /// Sounds are off by default; in MT5, they are on.
    /// </summary>
    [Parameter(L.InputDisableTradingSounds_Name, DefaultValue = true, Group = L.Group_Miscellaneous, Description = L.InputDisableTradingSounds_Description)]
    public bool InputDisableTradingSounds { get; set; }

    /// <summary>
    /// Apply SL-TP after all trades executed
    /// </summary>
    [Parameter(L.InputApplySlTpAfterAllTradesExecuted_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputApplySlTpAfterAllTradesExecuted_Description)]
    public bool InputApplySlTpAfterAllTradesExecuted { get; set; }

    [Parameter(L.InputDarkMode_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputDarkMode_Description)]
    public bool InputDarkMode { get; set; }

    /// <summary>
    /// The panel follows the color theme of cTrader, whatever "Dark Mode" says, see PositionSizer.SetStyles().
    /// On by default; in MT5, it is off by default.
    /// </summary>
    [Parameter(L.InputAutoDetectDarkMode_Name, DefaultValue = true, Group = L.Group_Miscellaneous, Description = L.InputAutoDetectDarkMode_Description)]
    public bool InputAutoDetectDarkMode { get; set; }

    [Parameter(L.InputRestoreWindowLocationOnChartSizeChange_Name, DefaultValue = true, Group = L.Group_Miscellaneous, Description = L.InputRestoreWindowLocationOnChartSizeChange_Description)]
    public bool InputRestoreWindowLocationOnChartSizeChange { get; set; }

    [Parameter(L.InputUseLastSavedSettings_Name, DefaultValue = true, Group = L.Group_Miscellaneous, Description = L.InputUseLastSavedSettings_Description)]
    public bool InputUseLastSavedSettings { get; set; }

    /// <summary>
    /// With a name here, the state of the panel is read from and saved to a file of that name, as in MT5.
    /// See PositionSizer.SetSettingsFile().
    /// </summary>
    [Parameter(L.InputSettingsFile_Name, DefaultValue = "", Group = L.Group_Miscellaneous, Description = L.InputSettingsFile_Description)]
    public string InputSettingsFile { get; set; }
    
    [Parameter(L.InputPrefillAdditionalTpsBasedOnMain_Name, DefaultValue = true, Group = L.Group_Miscellaneous, Description = L.InputPrefillAdditionalTpsBasedOnMain_Description)]
    public bool InputPrefillAdditionalTpsBasedOnMain { get; set; }

    [Parameter(L.InputAskForConfirmationBeforeClosingThePanel_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputAskForConfirmationBeforeClosingThePanel_Description)]
    public bool InputAskForConfirmationBeforeClosingThePanel { get; set; }
    
    [Parameter(L.InputCapPositionSizeBasedOnAvailableMargin_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputCapPositionSizeBasedOnAvailableMargin_Description)]
    public bool InputCapPositionSizeBasedOnAvailableMargin { get; set; }
    
    [Parameter(L.InputAllowSmallerTradesWhenTradingLimitsAreExceeded_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputAllowSmallerTradesWhenTradingLimitsAreExceeded_Description)]
    public bool InputAllowSmallerTradesWhenTradingLimitsAreExceeded { get; set; }

    /// <summary>
    /// An Instant order that fails the Max or Min Entry/SL distance fuse is replaced with a pending order, as in MT5.
    /// See PositionSizer.ConvertToPendingAndTrade().
    /// </summary>
    [Parameter(L.InputConvertToPendingIfEntrySlDistanceFails_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputConvertToPendingIfEntrySlDistanceFails_Description)]
    public bool InputConvertToPendingIfEntrySlDistanceFails { get; set; }
    
    [Parameter(L.InputLongButtonColor_Name, DefaultValue = "Transparent", Group = L.Group_Miscellaneous, Description = L.InputLongButtonColor_Description)]
    public Color InputLongButtonColor { get; set; }
    
    [Parameter(L.InputShortButtonColor_Name, DefaultValue = "Transparent", Group = L.Group_Miscellaneous, Description = L.InputShortButtonColor_Description)]
    public Color InputShortButtonColor { get; set; }
    
    [Parameter(L.InputTradeButtonColor_Name, DefaultValue = "Transparent", Group = L.Group_Miscellaneous, Description = L.InputTradeButtonColor_Description)]
    public Color InputTradeButtonColor { get; set; }
    
    [Parameter(L.InputTradeButtonOffsetFromTheRight_Name, DefaultValue = 50, Group = L.Group_Miscellaneous, Description = L.InputTradeButtonOffsetFromTheRight_Description)]
    public int InputTradeButtonOffsetFromTheRight { get; set; }
    
    [Parameter(L.InputKeepLinesWhenRobotIsStopped_Name, DefaultValue = false, Group = L.Group_Miscellaneous, Description = L.InputKeepLinesWhenRobotIsStopped_Description)]
    public bool InputKeepLinesWhenRobotIsStopped { get; set; }

    [Parameter(L.InputFallbackLotSize_Name, DefaultValue = 1, MinValue = 0.01, Step = 0.01, Group = L.Group_Miscellaneous, Description = L.InputFallbackLotSize_Description)]
    public double InputFallbackLotSize { get; set; }
    
    #endregion

    #region Names of inputs that messages mention

    // The input names as the parameters window shows them, for the messages and the log.
    private const string NameOfHotkeySwitchEntryDirection = L.InputHotkeySwitchEntryDirection_Name;
    private const string NameOfHotkeySwitchOrderType = L.InputHotkeySwitchOrderType_Name;
    private const string NameOfHotkeySwitchHideShowLines = L.InputHotkeySwitchHideShowLines_Name;
    private const string NameOfHotkeyExecuteTrade = L.InputHotkeyExecuteTrade_Name;
    private const string NameOfHotkeySetStopLoss = L.InputHotkeySetStopLoss_Name;
    private const string NameOfHotkeySetTakeProfit = L.InputHotkeySetTakeProfit_Name;
    private const string NameOfHotkeySetEntry = L.InputHotkeySetEntry_Name;
    private const string NameOfHotkeyMinimizeMaximize = L.InputMinimizeMaximizeHotkeyPanel_Name;
    private const string NameOfHotkeySwitchStopLossPipsLevel = L.InputHotkeySwitchStopLossPipsLevel_Name;
    private const string NameOfHotkeySwitchTakeProfitPipsLevel = L.InputHotkeySwitchTakeProfitPipsLevel_Name;
    private const string NameOfHotkeySwitchStopLimitPipsLevel = L.InputHotkeySwitchStopLimitPipsLevel_Name;
    private const string NameOfHotkeySwitchCostsPanel = L.InputHotkeySwitchCostsPanel_Name;
    private const string NameOfSettingsFileInput = L.InputSettingsFile_Name;
    private const string NameOfUseLastSavedSettingsInput = L.InputUseLastSavedSettings_Name;

    #endregion
    
    //[Parameter("Refresh (ms)", DefaultValue = 20)]
    public int InputRefreshMilliseconds { get; set; } = 20;
}