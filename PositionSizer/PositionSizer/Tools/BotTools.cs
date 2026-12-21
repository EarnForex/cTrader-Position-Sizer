using System;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots.Tools;

public static class BotTools
{
    public static double Round(this double value, int digits = 2)
    {
        return Math.Round(value, digits);
    }

    public static bool Is(this double value, double otherValue, double tolerance = double.Epsilon)
    {
        return Math.Abs(value - otherValue) < tolerance;
    }
    
    public static bool IsNot(this double value, double otherValue, double tolerance = double.Epsilon)
    {
        return !Is(value, otherValue, tolerance);
    }

    public static double StopLossPips(this Position position)
    {
        if (!position.StopLoss.HasValue)
            return 0;
        
        return position.TradeType == TradeType.Buy 
            ? ((position.EntryPrice - position.StopLoss.Value) / position.Symbol.PipSize).Round(position.Symbol.PipDistanceDigits())
            : ((position.StopLoss.Value - position.EntryPrice) / position.Symbol.PipSize).Round(position.Symbol.PipDistanceDigits());
    }
    
    public static double TakeProfitPips(this Position position)
    {
        if (!position.TakeProfit.HasValue)
            return 0;
        
        return position.TradeType == TradeType.Buy 
            ? ((position.TakeProfit.Value - position.EntryPrice) / position.Symbol.PipSize).Round(position.Symbol.PipDistanceDigits())
            : ((position.EntryPrice - position.TakeProfit.Value) / position.Symbol.PipSize).Round(position.Symbol.PipDistanceDigits());
    }

    /// <summary>
    /// The number of decimal places that a distance in pips is kept with: as many as a tick needs.
    /// At least one and at most eight.
    /// </summary>
    public static int PipDistanceDigits(this Symbol symbol)
    {
        if (!(symbol.TickSize > 0) || !(symbol.PipSize > 0))
            return 1;

        return Math.Min(8, Math.Max(1, CountDecimals(symbol.TickSize / symbol.PipSize)));
    }

    public static double Ticks(this Position position)
    {
        return position.Pips * (position.Symbol.PipSize / position.Symbol.TickSize);
    }
    
    public static double PercentageIncrease(double oldValue, double newValue)
    {
        return ((newValue - oldValue) / oldValue) * 100.0;
    }

    public static double PctRisk(this Position position, double equity)
    {
        var symbol = position.Symbol;

        if (position.StopLossPips() <= 0)
            return double.PositiveInfinity;

        return (symbol.AmountRisked(position.VolumeInUnits, position.StopLossPips()) / equity) * 100.0;
    }
    
    /// <summary>
    /// The pip value of the given position size in the account currency: Symbol.PipValue times the volume, as in MT5.
    /// Symbol.AmountRisked(volume, 1) is not used because its result appears to be rounded to cents.
    /// </summary>
    public static double GetPositionPipValue(this Symbol symbol, double lots, double volumeInUnits)
    {
        if (lots <= 0 && volumeInUnits <= 0)
            return 0;

        // The size as it is shown, not adjusted to the broker's limits or volume step.
        var volume = volumeInUnits > 0
            ? volumeInUnits
            : symbol.QuantityToVolumeInUnits(lots);

        if (!(volume > 0) || double.IsInfinity(volume))
            return 0;

        if (symbol.PipValue > 0)
            return symbol.PipValue * volume;

        // cTrader has no pip value at the moment: a rounded figure is better than none.
        return symbol.AmountRisked(volume, 1);
    }

    /// <summary>
    /// Rounds to N significant figures with a minimum decimal-place floor (MT5 Position Sizer parity).
    /// </summary>
    public static double RoundToSignificant(double value, int digits = 2, int minDecimals = 2)
    {
        if (value == 0.0 || digits <= 0)
            return 0;

        var absValue = Math.Abs(value);
        var power = (int)Math.Floor(Math.Log10(absValue));

        // Guard against Log10 floating-point error near exact powers of ten.
        if (absValue >= Math.Pow(10.0, power + 1))
            power++;
        else if (absValue < Math.Pow(10.0, power))
            power--;

        var decimals = digits - 1 - power;
        if (decimals < minDecimals)
            decimals = minDecimals;

        var scale = Math.Pow(10.0, decimals);
        return Math.Round(value * scale) / scale;
    }

    public static int CountDecimals(double value)
    {
        if (value == 0)
        {
            return 0;
        }

        // Convert to string with high precision
        var strValue = value.ToString("0.#############################", CultureInfo.InvariantCulture);
        var decimalIndex = strValue.IndexOf('.');
        if (decimalIndex == -1)
        {
            return 0;
        }

        // Subtract 1 to exclude the decimal point itself
        var decimalCount = strValue.Length - decimalIndex - 1;

        // Remove trailing zeros
        while (strValue[^1] == '0')
        {
            strValue = strValue.Remove(strValue.Length - 1);
            decimalCount--;
        }

        return decimalCount;
    }
    
    /// <summary>
    /// Rounds a volume in units to the volume step.
    /// Unlike Symbol.NormalizeVolumeInUnits(), the result is not adjusted to the broker's minimum and maximum.
    /// </summary>
    public static double RoundToVolumeStep(double volume, double step, RoundingMode roundingMode)
    {
        if (step <= 0 || double.IsNaN(volume) || double.IsInfinity(volume))
            return volume;

        var steps = volume / step;
        var wholeSteps = Math.Round(steps, MidpointRounding.AwayFromZero);

        // A multiple of the step stays as it is in any mode, despite floating-point noise.
        if (Math.Abs(steps - wholeSteps) < 1e-9 * Math.Max(1.0, Math.Abs(steps)))
            return Math.Round(wholeSteps * step, 8);

        if (roundingMode == RoundingMode.Down)
            wholeSteps = Math.Floor(steps);
        else if (roundingMode == RoundingMode.Up)
            wholeSteps = Math.Ceiling(steps);

        return Math.Round(wholeSteps * step, 8);
    }

    /// <summary>
    /// Splits a total volume among the take-profits by their shares, like PositionSizeToArray() in MT5.
    /// Every part is rounded down to the volume step; the remainder is handed out step by step from the first take-profit.
    /// A part below the broker's minimum gets either the minimum or nothing.
    /// </summary>
    /// <param name="totalVolume">The volume to split, in units; expected to be a multiple of the volume step.</param>
    /// <param name="shares">The shares of the take-profits, in percent.</param>
    /// <param name="step">Symbol.VolumeInUnitsStep</param>
    /// <param name="minVolume">Symbol.VolumeInUnitsMin</param>
    /// <returns>The volume of each take-profit in units; zero where there will be no order.</returns>
    public static double[] SplitVolumeByShares(double totalVolume, double[] shares, double step, double minVolume)
    {
        var volumes = new double[shares.Length];

        if (step <= 0 || double.IsNaN(totalVolume) || double.IsInfinity(totalVolume))
        {
            for (var i = 0; i < volumes.Length; i++)
                volumes[i] = totalVolume * shares[i] / 100.0;

            return volumes;
        }

        var totalSteps = (long)Math.Floor(totalVolume / step + 1e-9);
        var minSteps = Math.Max(1L, (long)Math.Ceiling(minVolume / step - 1e-9));
        var steps = new long[shares.Length];
        var remainder = totalSteps;

        for (var i = 0; i < steps.Length; i++)
        {
            if (!(shares[i] > 0))
                continue;

            var partSteps = (long)Math.Floor(totalSteps * shares[i] / 100.0 + 1e-9);

            // A part below the broker's minimum stays empty for now.
            if (partSteps < minSteps)
                continue;

            steps[i] = partSteps;
            remainder -= partSteps;
        }

        // First round: an empty part needs the minimum volume at once; any other part takes one step.
        for (var i = 0; i < steps.Length && remainder > 0; i++)
        {
            if (!(shares[i] > 0))
                continue;

            var needed = steps[i] == 0 ? minSteps : 1L;

            if (needed > remainder)
                continue;

            steps[i] += needed;
            remainder -= needed;
        }

        // The rest goes round, one step at a time, among the parts that have volume.
        var receivers = 0;

        for (var i = 0; i < steps.Length; i++)
        {
            if (shares[i] > 0 && steps[i] > 0)
                receivers++;
        }

        if (remainder > 0 && receivers > 0)
        {
            var fullRounds = remainder / receivers;
            var oneMore = remainder % receivers;

            for (var i = 0; i < steps.Length; i++)
            {
                if (!(shares[i] > 0) || steps[i] == 0)
                    continue;

                steps[i] += fullRounds;

                if (oneMore > 0)
                {
                    steps[i]++;
                    oneMore--;
                }
            }
        }

        for (var i = 0; i < volumes.Length; i++)
            volumes[i] = Math.Round(steps[i] * step, 8);

        return volumes;
    }

    public static string GetDescription(Enum value)
    {
        var fieldInfo = value.GetType().GetField(value.ToString());

        if (fieldInfo == null)
            return value.ToString();

        var attributes = (DescriptionAttribute[])fieldInfo.GetCustomAttributes(typeof(DescriptionAttribute), false);

        return attributes is { Length: > 0 } ? attributes[0].Description : value.ToString();
    }
    
    public static T NextEnumValue<T>(T value) where T : Enum
    {
        var values = (T[])Enum.GetValues(typeof(T));
        int index = Array.IndexOf(values, value);
        return values[(index + 1) % values.Length];
    }
}