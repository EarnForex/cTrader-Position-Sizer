using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots;

/// <summary>
/// The trading costs of the planned position for the Costs side panel, see <see cref="Model.CalculateCosts"/>.
/// Money is in the account currency.
/// </summary>
public class Costs
{
    /// <summary>The current spread in pips.</summary>
    public double SpreadPips { get; set; }

    /// <summary>The cost of the current spread for one lot.</summary>
    public double SpreadPerLot { get; set; }

    /// <summary>The round-trip commission for one lot.</summary>
    public double CommissionPerLot { get; set; }

    /// <summary>The position size in lots.</summary>
    public double PositionSize { get; set; }

    public double TotalPerLot => SpreadPerLot + CommissionPerLot;
    public double SpreadPerPositionSize => SpreadPerLot * PositionSize;
    public double CommissionPerPositionSize => CommissionPerLot * PositionSize;
    public double TotalPerPositionSize => TotalPerLot * PositionSize;

    /// <summary>The potential reward and the risk of the position: the Result column of the Main tab.</summary>
    public double Reward { get; set; }

    public double Risk { get; set; }

    /// <summary>The account size as chosen on the Main tab.</summary>
    public double AccountSizeValue { get; set; }

    /// <summary>The margin of the position: Position Margin on the Margin tab.</summary>
    public double Margin { get; set; }

    /// <summary>The total costs of the position size as a percentage of an amount, as CostsPercentage() in MT5.</summary>
    /// <returns>The percentage, or null when the amount is not above zero.</returns>
    public double? PercentageOf(double amount)
    {
        if (!(amount > 0))
            return null;

        return TotalPerPositionSize / amount * 100;
    }
}

public partial class Model
{
    /// <summary>
    /// Calculates the trading costs of the planned position, as CalculateCosts() in MT5.
    /// Spread: the spread in pips times the pip value of one lot.
    /// Commission: twice StandardCommission(), the one-way commission of one lot.
    /// The spread is in pips here; MT5 shows it in points.
    /// </summary>
    public Costs CalculateCosts()
    {
        // Never below zero, as in MT5 (CurrentSpread()).
        var spread = Symbol.Spread;

        if (!(spread > 0))
            spread = 0;

        var spreadPips = Symbol.PipSize > 0
            ? spread / Symbol.PipSize
            : 0;
        var lotVolume = Symbol.LotSize == 0
            ? InputFallbackLotSize
            : Symbol.LotSize;
        var spreadPerLot = spreadPips * Symbol.PipValue * lotVolume;

        // cTrader has no pip value at the moment.
        if (double.IsNaN(spreadPerLot) || double.IsInfinity(spreadPerLot))
            spreadPerLot = 0;

        return new Costs
        {
            SpreadPips = spreadPips,
            SpreadPerLot = spreadPerLot,
            CommissionPerLot = 2 * StandardCommission(),
            PositionSize = TradeSize.Lots,
            Reward = TradeSize.RewardCurrencyResult,
            Risk = TradeSize.RiskInCurrencyResult,
            AccountSizeValue = AccountSize.Value,
            Margin = PositionMargin
        };
    }
}
