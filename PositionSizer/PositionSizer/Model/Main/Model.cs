using System;
using System.Linq;
using System.Text;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public interface IModelResources
{
    double InputFallbackLotSize { get; }
    bool InputCalculateUnadjustedPositionSize { get; }
    bool InputSurpassBrokerMaxPositionSizeWithMultipleTrades { get; }
    bool InputUseCommissionToSetTpDistance { get; }
    bool InputCapPositionSizeBasedOnAvailableMargin { get; }
    RoundingMode InputRoundingPositionSizeAndPotentialReward { get; }
    TimeFrame InputAtrTimeFrame { get; }
    //--
    Symbol Symbol { get; }
    Symbols Symbols { get; }
    Assets Assets { get; }
    Positions Positions { get; }
    TimeFrame TimeFrame { get; }
    PendingOrders PendingOrders { get; }
    IAccount Account { get; }
    void Print(object obj);
}

[Log]
public partial class Model : IModel
{
    #region Resources And Constructor
    
    private IModelResources _resources;

    private double InputFallbackLotSize => _resources.InputFallbackLotSize;
    private bool InputCalculateUnadjustedPositionSize => _resources.InputCalculateUnadjustedPositionSize;
    private bool InputSurpassBrokerMaxPositionSizeWithMultipleTrades => _resources.InputSurpassBrokerMaxPositionSizeWithMultipleTrades;
    private bool InputUseCommissionToSetTpDistance => _resources.InputUseCommissionToSetTpDistance;
    private bool InputCapPositionSizeBasedOnAvailableMargin => _resources.InputCapPositionSizeBasedOnAvailableMargin;
    private RoundingMode InputRoundingPositionSizeAndPotentialReward => _resources.InputRoundingPositionSizeAndPotentialReward;
    private TimeFrame InputAtrTimeFrame => _resources.InputAtrTimeFrame;
    private IAccount Account => _resources.Account;
    private Positions Positions => _resources.Positions;
    private TimeFrame TimeFrame => _resources.TimeFrame;
    private PendingOrders PendingOrders => _resources.PendingOrders;
    private Symbol Symbol => _resources.Symbol;
    private Symbols Symbols => _resources.Symbols;
    private Assets Assets => _resources.Assets;
    
    public Model(IModelResources resources)
    {
        _resources = resources;
    }

    public void SetResources(IModelResources resources)
    {
        _resources = resources;
    }

    #endregion
    
    public string Version { get; set; }
    
    public LastKnownState LastKnownState { get; set; }
    public event EventHandler<EntryPriceUpdatedEventArgs> EntryPriceUpdated;

    #region ForMainView

    /// <summary>
    /// Used for when the settings are restored
    /// It is needed to compare this value to the previous one to know if the symbol has changed
    /// If the value is the same, the entry price, stop limit price, stop loss, take profit, trade size and account size will be restored
    /// if the value is different, new values from entry price, stop limit price, stop loss, take profit, trade size and account size will be used
    /// </summary>
    public string SymbolName { get; set; }
    //independents (Don't need to update if any of the other properties change)
    public TradeType TradeType { get; set; }
    public double EntryPrice { get; set; }
    /// <summary>
    /// For StopLimit Orders
    /// </summary>
    public double StopLimitPrice { get; set; }
    /// <summary>
    /// For StopLimit Orders: whether the stop price is edited/displayed as a pips distance to entry or as a price level
    /// </summary>
    public TargetMode StopLimitMode { get; set; }
    /// <summary>
    /// Intended pips distance to entry in Stop Limit pips mode. Preserved while other order types move entry on ticks.
    /// </summary>
    public double StopLimitPipsDistance { get; set; }
    public OrderType OrderType { get; set; }
    //--
    //dependents (Need to update if any of the other properties change)
    public StopLoss StopLoss { get; set; }
    public TradeSize TradeSize { get; set; }
    public bool HideLines { get; set; }

    /// <summary>Whether the Costs side panel is shown. One of the saved settings.</summary>
    public bool ShowCostsPanel { get; set; }
    
    public AccountSize AccountSize { get; set; }

    // public void ChangeTradeType()
    // {
    //     TradeType = TradeType == TradeType.Buy ? TradeType.Sell : TradeType.Buy;
    //     
    //     //Since TradeType Changed, we need to update StopLoss and TakeProfit
    //     (StopLoss.Price, TakeProfit.Price) = (TakeProfit.Price, StopLoss.Price);
    //     //The SL.Pips and Tp.Pips also need to be updated
    //     StopLoss.Pips = Math.Round(Math.Abs(EntryPrice - StopLoss.Price) / Symbol.PipSize, 1);
    //     TakeProfit.Pips = Math.Round(Math.Abs(EntryPrice - TakeProfit.Price) / Symbol.PipSize, 1);
    //     
    //     //it kinda seems that the reward also needs to be updated, but it's just a rounding issue because of Bid/Ask
    //     ModelUpdated?.Invoke(this, EventArgs.Empty);
    // }

    // public void UpdatePositionSize(double newLots)
    // {
    //     TradeSize.Lots = newLots;
    //     
    //     //The following must also be updated
    //     TradeSize.RiskInCurrency = Symbol.AmountRisked(TradeSize.Volume, StopLoss.Pips);
    //     TradeSize.RiskPercentage = Math.Round((TradeSize.RiskInCurrency / Account.Balance) * 100.0, 2);
    //     TradeSize.RewardRiskRatio = Math.Round(TakeProfit.Pips / StopLoss.Pips, 2);
    //     TradeSize.RewardInCurrency = TradeSize.RiskInCurrency * TradeSize.RewardRiskRatio;
    //     
    //     ModelUpdated?.Invoke(this, EventArgs.Empty);
    // }

    // public void UpdateRiskPercentage(double newRiskPercentage)
    // {
    //     TradeSize.RiskPercentage = newRiskPercentage;
    //     
    //     //The following must also be updated
    //     var amountRisked = AccountSize.Value * (TradeSize.RiskPercentage / 100.0);
    //     TradeSize.Lots = Symbol.VolumeInUnitsToQuantity(Symbol.VolumeForFixedRisk(amountRisked, StopLoss.Pips));
    //     TradeSize.RiskInCurrency = amountRisked;
    //     TradeSize.RewardInCurrency = TradeSize.RiskInCurrency * TradeSize.RewardRiskRatio;
    //     
    //     ModelUpdated?.Invoke(this, EventArgs.Empty);
    // }
    
    // public void UpdateRiskCurrency(double newRiskCurrency)
    // {
    //     TradeSize.RiskInCurrency = newRiskCurrency;
    //     
    //     //The following must also be updated
    //     TradeSize.Lots = Symbol.VolumeInUnitsToQuantity(Symbol.VolumeForFixedRisk(TradeSize.RiskInCurrency, StopLoss.Pips));
    //     TradeSize.RiskPercentage = Math.Round((TradeSize.RiskInCurrency / Account.Balance) * 100.0, 2);
    //     TradeSize.RewardInCurrency = TradeSize.RiskInCurrency * TradeSize.RewardRiskRatio;
    // }
    
    // public void UpdateEntryPrice(double newEntryPrice)
    // {
    //     EntryPrice = newEntryPrice;
    //     
    //     //The following must also be updated
    //     StopLoss.Pips = Math.Round(Math.Abs(EntryPrice - StopLoss.Price) / Symbol.PipSize, 1);
    //     TakeProfit.Pips = Math.Round(Math.Abs(EntryPrice - TakeProfit.Price) / Symbol.PipSize, 1);
    //     TradeSize.Lots = Symbol.VolumeInUnitsToQuantity(Symbol.VolumeForFixedRisk(TradeSize.RiskInCurrency, StopLoss.Pips));
    //     TradeSize.RewardRiskRatio = TakeProfit.Pips / StopLoss.Pips;
    //     TradeSize.RewardInCurrency = TradeSize.RiskInCurrency * TradeSize.RewardRiskRatio;
    //     
    //     ModelUpdated?.Invoke(this, EventArgs.Empty);
    // }
    
    // public void UpdateTakeProfitPrice(double newTakeProfitPrice)
    // {
    //     TakeProfit.Price = newTakeProfitPrice;
    //     
    //     //The following must also be updated
    //     TakeProfit.Pips = Math.Round(Math.Abs(EntryPrice - TakeProfit.Price) / Symbol.PipSize, 1);
    //     TradeSize.RewardRiskRatio = Math.Round(TakeProfit.Pips / StopLoss.Pips, 2);
    //     TradeSize.RewardInCurrency = TradeSize.RiskInCurrency * TradeSize.RewardRiskRatio;
    //     
    //     ModelUpdated?.Invoke(this, EventArgs.Empty);
    // }
    
    // public void UpdateStopLossPrice(double newStopLossPrice)
    // {
    //     StopLoss.Price = newStopLossPrice;
    //     
    //     //The following must also be updated
    //     StopLoss.Pips = Math.Round(Math.Abs(EntryPrice - StopLoss.Price) / Symbol.PipSize, 1);
    //     TradeSize.RewardRiskRatio = Math.Round(TakeProfit.Pips / StopLoss.Pips, 2);
    //     TradeSize.RewardInCurrency = TradeSize.RiskInCurrency * TradeSize.RewardRiskRatio;
    //     TradeSize.Lots = Symbol.VolumeInUnitsToQuantity(Symbol.VolumeForFixedRisk(TradeSize.RiskInCurrency, StopLoss.Pips));
    //     
    //     ModelUpdated?.Invoke(this, EventArgs.Empty);
    // }
    
    /// <summary>
    /// The one place where the account size is calculated, with the rules of MT5.
    /// Balance: the custom balance when it is set, otherwise the account balance.
    /// Equity: the account equity (a custom balance is ignored).
    /// Balance - CPR: the same as Balance, less the current portfolio risk.
    /// Additional funds are added in every mode, unless a custom balance is set.
    /// </summary>
    /// <param name="currentPortfolioRisk">For the Balance - CPR mode only; not subtracted when it is not a finite number.</param>
    public void RefreshAccountSizeValue(double currentPortfolioRisk)
    {
        var balance = AccountSize.IsCustomBalance ? AccountSize.CustomBalance : Account.Balance;
        double value;

        switch (AccountSize.Mode)
        {
            case AccountSizeMode.Equity:
                value = Account.Equity;
                break;
            case AccountSizeMode.Balance:
                value = balance;
                break;
            case AccountSizeMode.BalanceCpr:
                value = balance;

                if (!double.IsNaN(currentPortfolioRisk) && !double.IsInfinity(currentPortfolioRisk))
                    value -= currentPortfolioRisk;

                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        if (!AccountSize.IsCustomBalance)
            value += AccountSize.AdditionalFunds;

        AccountSize.Value = value;
    }

    public void UpdateAccountSizeMode(AccountSizeMode newMode, double currentPortfolioRisk, RoundingMode roundingMode)
    {
        AccountSize.Mode = newMode;

        RefreshAccountSizeValue(currentPortfolioRisk);

        UpdateWithRiskInCurrency(AccountSize.Value * (TradeSize.RiskPercentage / 100.0), roundingMode);
    }
    
    public void UpdateAccountSizeValue(double newValue, RoundingMode roundingMode)
    {
        //If it's equity mode, it can only change automatically
        //If it's Balance CPR, it can only change automatically
        
        if (AccountSize.Mode != AccountSizeMode.Balance)
            return;
        
        // A typed account size is the custom balance, and 0 switches it off, as in MT5.
        AccountSize.CustomBalance = newValue > 0 ? newValue : 0;
        RefreshAccountSizeValue(CurrentPortfolio?.RiskCurrency ?? 0);

        switch (TradeSize.LastRiskValueChanged)
        {
            case LastRiskValueChanged.RiskPercentage:
                UpdateWithRiskPercentage(TradeSize.RiskPercentage, roundingMode);
                break;
            case LastRiskValueChanged.RiskCurrency:
                UpdateWithRiskInCurrency(TradeSize.RiskInCurrency, roundingMode);
                break;
            case LastRiskValueChanged.LotSize:
                UpdateWithTradeSizeLots(TradeSize.Lots);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    public void UpdateAccountSizeValue(RoundingMode roundingMode)
    {
        RefreshAccountSizeValue(CurrentPortfolio?.RiskCurrency ?? 0);
        
        switch (TradeSize.LastRiskValueChanged)
        {
            case LastRiskValueChanged.RiskPercentage:
                UpdateWithRiskPercentage(TradeSize.RiskPercentage, roundingMode);
                break;
            case LastRiskValueChanged.RiskCurrency:
                UpdateWithRiskInCurrency(TradeSize.RiskInCurrency, roundingMode);
                break;
            case LastRiskValueChanged.LotSize:
                UpdateWithTradeSizeLots(TradeSize.Lots);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    //Use stringBuilder, a new line for every property that has a getter and setter
    public override string ToString()
    {
        var sb = new StringBuilder();
        
        sb.AppendLine($"TradeType: {TradeType}");
        sb.AppendLine($"EntryPrice: {EntryPrice}");
        sb.AppendLine($"StopPrice: {StopLimitPrice}");
        sb.AppendLine($"OrderType: {OrderType}");
        sb.AppendLine($"StopLoss: {StopLoss}");
        //Take Profits don't need to be prefixed
        sb.AppendLine($"{TakeProfits}");
        sb.AppendLine($"TradeSize: {TradeSize}");
        sb.AppendLine($"HideLines: {HideLines}");
        sb.AppendLine($"AccountSize: {AccountSize}");
        
        return sb.ToString();
    }

    #endregion

    #region FromAppStateModel

    /// <summary>
    /// The number of decimal places that lots are shown with: those of the volume step, as in MT5.
    /// Eight with "Calculate Unadjusted Position Size".
    /// </summary>
    public int LotsDigits()
    {
        if (InputCalculateUnadjustedPositionSize)
            return 8;

        var stepInLots = Symbol.VolumeInUnitsToQuantity(Symbol.VolumeInUnitsStep);

        // No usable step: two decimal places.
        if (!(stepInLots > 0) || double.IsInfinity(stepInLots))
            return 2;

        return Math.Min(8, BotTools.CountDecimals(stepInLots));
    }

    /// <summary>
    /// The text of the trade confirmation, with the same lines as in MT5 (CheckConfirmation).
    /// Asked for after all the checks, so the size is the one that will be sent.
    /// </summary>
    /// <param name="symbol">The symbol to trade.</param>
    /// <param name="lots">The final total size of the trade in lots.</param>
    /// <param name="numberOfOrders">The number of orders that the size will be sent in.</param>
    public string Trade(Symbol symbol, double lots, int numberOfOrders)
    {
        return Trade(symbol, lots, numberOfOrders, OrderType, EntryPrice, double.NaN);
    }

    /// <summary>The same for the pending order that an Instant order is converted to (PositionSizer.ConvertToPendingAndTrade()).</summary>
    /// <param name="symbol">The symbol to trade.</param>
    /// <param name="lots">The final total size of the trade in lots.</param>
    /// <param name="numberOfOrders">The number of orders that the size will be sent in.</param>
    /// <param name="orderType">The type of the order to send.</param>
    /// <param name="entryPrice">Its entry price.</param>
    /// <param name="orderRisk">Its risk in the account currency; NaN means the risk of the panel, scaled to the size.</param>
    public string Trade(Symbol symbol, double lots, int numberOfOrders, OrderType orderType, double entryPrice, double orderRisk)
    {
        var sb = new StringBuilder();
        var priceFormat = $"0.{new string('0', symbol.Digits)}";
        // With the decimal places of the volume step.
        var size = lots.ToString("F" + LotsDigits());
        // Risk and margin are known for the calculated size and are scaled to the size that is sent.
        var sizeRatio = TradeSize.Lots > 0 ? lots / TradeSize.Lots : 1;
        var risk = double.IsNaN(orderRisk) ? TradeSize.RiskInCurrencyResult * sizeRatio : orderRisk;
        var margin = PositionMargin * sizeRatio;

        // The lines are built from translated pieces, as in MT5 (CheckConfirmation).
        var directionText = TradeType == TradeType.Buy ? Tr.MESSAGE_BUY : Tr.MESSAGE_SELL;
        var orderTypeText = orderType == OrderType.Pending
            ? Tr.BUTTON_ORDER_TYPE_PENDING
            : orderType == OrderType.StopLimit ? Tr.BUTTON_ORDER_TYPE_STOPLIMIT : Tr.BUTTON_ORDER_TYPE_INSTANT;

        sb.AppendLine($"{Tr.MESSAGE_ORDER}: {directionText} {orderTypeText}");
        sb.AppendLine(numberOfOrders > 1
            ? $"{Tr.MESSAGE_SIZE}: {size} ({Tr.MESSAGE_MULTIPLE})"
            : $"{Tr.MESSAGE_SIZE}: {size}");

        var accountLabel = Tr.BUTTON_ACCOUNT_BALANCE;

        if (AccountSize.Mode == AccountSizeMode.Equity)
            accountLabel = Tr.BUTTON_ACCOUNT_EQUITY;
        else if (AccountSize.Mode == AccountSizeMode.BalanceCpr)
            accountLabel = Tr.BUTTON_BALANCE_MINUS_CPR;

        sb.AppendLine($"{accountLabel}: {AccountSize.Value:F2} {Account.Asset.Name}")
            .AppendLine($"{Tr.LABEL_RISK}: {risk:F2} {Account.Asset.Name}")
            .AppendLine($"{Tr.TAB_BUTTON_MARGIN}: {margin:F2} {Account.Asset.Name}");

        if (orderType == OrderType.StopLimit)
            sb.AppendLine($"{Tr.LABEL_STOPPRICE}: {StopLimitPrice.ToString(priceFormat)}");

        sb.AppendLine($"{Tr.LABEL_ENTRY}: {entryPrice.ToString(priceFormat)}");

        if (!DoNotApplyStopLoss)
            sb.AppendLine($"{Tr.LABEL_STOPLOSS}: {StopLoss.Price.ToString(priceFormat)}");

        // Only the take-profits that will be sent: not the unset or invalid ones.
        var sentTakeProfits = TakeProfits.List.Where((x, i) => x.Pips != 0 && !IsTakeProfitInvalid(i, entryPrice)).ToList();

        if (!DoNotApplyTakeProfit && sentTakeProfits.Count > 0)
        {
            if (sentTakeProfits.Count == 1)
                sb.AppendLine($"{Tr.LABEL_TAKEPROFIT}: {sentTakeProfits[0].Price.ToString(priceFormat)}");
            else
                sb.AppendLine($"{Tr.LABEL_TAKEPROFIT}: {sentTakeProfits[0].Price.ToString(priceFormat)} ({Tr.MESSAGE_MULTIPLE})");
        }

        // The expiration time is counted from the moment the orders are sent.
        if (orderType != OrderType.Instant && ExpirationSeconds != 0)
            sb.AppendLine($"{Tr.LABEL_EXPIRY}: {ExpirationSeconds} {Tr.CT_LABEL_SECONDS_SHORT}");

        return sb.ToString();
    }

    #endregion

    public void UpdateEntryPrice(double newPrice, EntryPriceUpdateReason reason)
    {
        if (newPrice.Is(EntryPrice, Symbol.TickSize))
            return;

        //In Stop Limit pips mode, preserve the pips distance to entry: the stop price follows the entry.
        //Both the old (current) and new entry are available here, so the intended distance is recovered from the old entry.
        if (OrderType == OrderType.StopLimit && StopLimitMode == TargetMode.Pips)
        {
            var pips = StopLimitPipsDistance > 0 ? StopLimitPipsDistance : StopLimitPips();
            var sign = TradeType == TradeType.Buy ? 1 : -1;
            StopLimitPrice = newPrice + sign * pips * Symbol.PipSize;
        }

        EntryPrice = newPrice;

        EntryPriceUpdated?.Invoke(this, new EntryPriceUpdatedEventArgs(EntryPrice, reason));
    }
}