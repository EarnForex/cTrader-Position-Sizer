using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace cAlgo.Robots;

public enum SizeDistributionMode
{
    Ascending,
    Descending,
    EquallyDistributed
}

public class TakeProfits
{
    public int Decimals { get; set; }
    public bool LockedOnStopLoss { get; set; }
    public double LockedMultiplier { get; set; }
    public bool Blocked { get; set; }
    public TargetMode Mode { get; set; }
    public SizeDistributionMode SizeDistributionMode { get; set; } = SizeDistributionMode.EquallyDistributed;

    /// <summary>
    /// Whether the shares can be traded.
    /// They must add up to 99-100 (the limits of MT5) or be the equal shares of <see cref="EqualShare"/>.
    /// </summary>
    public bool DistributionAddsUp
    {
        get
        {
            // Counted in tenths of a percent because a sum of decimal fractions is not exact.
            var sumInTenths = List.Sum(x => Math.Round(x.Distribution * 10));

            if (sumInTenths >= 990 && sumInTenths <= 1000)
                return true;

            return List.Count > 0 && List.All(x => x.Distribution == EqualShare(List.Count));
        }
    }

    /// <summary>The equal share of every take-profit in percent: 100 / count, rounded down to one decimal place.</summary>
    public static double EqualShare(int count)
    {
        return count > 0 ? FloorShare(100.0 / count) : 0;
    }

    /// <summary>A share as it is kept: from 0 to 100, rounded down to one decimal place.</summary>
    public static double FloorShare(double share)
    {
        if (double.IsNaN(share) || share <= 0)
            return 0;

        if (share >= 100)
            return 100;

        // The tiny addition keeps 33.3 * 10 from being rounded down to 332.
        return Math.Floor(share * 10 + 1e-9) / 10;
    }

    /// <summary>
    /// Cached commission offset in pips at 1× SL (TP − SL). Populated by <see cref="Model.RefreshCommissionPipsExtra"/>.
    /// Not used for TP math — SL-based TP uses <see cref="Model.CalculateTakeProfitPipsWithCommission"/> (MQL5 ProcessTPChange).
    /// Persisted for LocalStorage / debug output only.
    /// </summary>
    public double CommissionPipsExtra { get; set; }
    public List<TakeProfit> List { get; set; } = new();

    /// <summary>
    /// The multipliers of the take-profits after the first one, as in MT5 3.17a (ParsedTPMultipliers[]).
    /// The first entry is that of the second take-profit.
    /// A zero or missing entry means no own multiplier, see <see cref="MultiplierOf"/>.
    /// The multiplier of the first take-profit is <see cref="LockedMultiplier"/>.
    /// </summary>
    public List<double> AdditionalMultipliers { get; set; } = new();

    /// <summary>
    /// The multiplier of a take-profit (zero-based), as in MT5 3.17a (GetTPMultiplier()).
    /// Its own when it has one, otherwise the first multiplier times its number.
    /// </summary>
    public double MultiplierOf(int index)
    {
        if (index <= 0)
            return LockedMultiplier;

        if (AdditionalMultipliers != null && index - 1 < AdditionalMultipliers.Count && AdditionalMultipliers[index - 1] > 0)
            return AdditionalMultipliers[index - 1];

        return Math.Round(LockedMultiplier * (index + 1), 8);
    }

    /// <summary>
    /// Gives a take-profit (zero-based) a multiplier of its own.
    /// Zero removes the own multiplier of an additional take-profit.
    /// </summary>
    public void SetMultiplier(int index, double value)
    {
        if (index < 0)
            return;

        if (index == 0)
        {
            LockedMultiplier = value;
            return;
        }

        AdditionalMultipliers ??= new List<double>();

        if (!(value > 0))
        {
            if (index - 1 < AdditionalMultipliers.Count)
                AdditionalMultipliers[index - 1] = 0;

            // Trim trailing entries without a multiplier.
            while (AdditionalMultipliers.Count > 0 && !(AdditionalMultipliers[AdditionalMultipliers.Count - 1] > 0))
                AdditionalMultipliers.RemoveAt(AdditionalMultipliers.Count - 1);

            return;
        }

        // The entry of take-profit n (zero-based) is at n - 1.
        while (AdditionalMultipliers.Count < index)
            AdditionalMultipliers.Add(0);

        AdditionalMultipliers[index - 1] = value;
    }

    /// <summary>Replaces all multipliers: the first is for the first take-profit; without any, the first is 1.</summary>
    public void SetMultipliers(IList<double> multipliers)
    {
        LockedMultiplier = multipliers != null && multipliers.Count > 0 ? multipliers[0] : 1;
        AdditionalMultipliers = new List<double>();

        if (multipliers == null)
            return;

        for (var i = 1; i < multipliers.Count; i++)
            AdditionalMultipliers.Add(multipliers[i]);
    }

    /// <summary>
    /// Applies a changed "TP Multiplier(s) for SL Value" input.
    /// A new or different number replaces the multiplier of its take-profit.
    /// An unchanged number leaves the multiplier of the panel alone.
    /// A removed number removes the multiplier if the panel still has that number.
    /// </summary>
    /// <param name="before">The numbers of the input at the last start.</param>
    /// <param name="now">Its numbers now.</param>
    public void ApplyChangedInput(IList<double> before, IList<double> now)
    {
        var beforeCount = before?.Count ?? 0;
        var nowCount = now?.Count ?? 0;

        var mainBefore = beforeCount > 0 ? before[0] : 1;
        var mainNow = nowCount > 0 ? now[0] : 1;

        if (mainNow != mainBefore)
            LockedMultiplier = mainNow;

        AdditionalMultipliers ??= new List<double>();

        for (var index = 1; index < Math.Max(beforeCount, nowCount); index++)
        {
            var had = index < beforeCount;
            var has = index < nowCount;

            if (has && (!had || now[index] != before[index]))
            {
                SetMultiplier(index, now[index]);
            }
            else if (had && !has && index - 1 < AdditionalMultipliers.Count
                     && AdditionalMultipliers[index - 1] == before[index])
            {
                AdditionalMultipliers[index - 1] = 0;
            }
        }

        // Trim trailing entries without a multiplier.
        while (AdditionalMultipliers.Count > 0 && !(AdditionalMultipliers[AdditionalMultipliers.Count - 1] > 0))
            AdditionalMultipliers.RemoveAt(AdditionalMultipliers.Count - 1);
    }

    /// <summary>
    /// Parses the "TP Multiplier(s) for SL Value" input: comma-separated numbers with a decimal point.
    /// Empty, non-numeric, and non-positive entries are skipped, as in MT5 3.17a (ParseTPMultipliers()).
    /// </summary>
    public static List<double> ParseMultipliers(string text)
    {
        var multipliers = new List<double>();

        if (string.IsNullOrWhiteSpace(text))
            return multipliers;

        foreach (var part in text.Split(','))
        {
            if (double.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                && value > 0 && !double.IsInfinity(value))
                multipliers.Add(value);
        }

        return multipliers;
    }

    /// <summary>The first number of that input, or 1 when it has none.</summary>
    public static double FirstMultiplier(string text)
    {
        var multipliers = ParseMultipliers(text);

        return multipliers.Count > 0 ? multipliers[0] : 1;
    }

    public TakeProfits()
    {
        
    }
    
    public override string ToString()
    {
        var sb = new StringBuilder();

        sb.AppendLine($"TP Settings: Decimals: {Decimals}, LockedOnStopLoss: {LockedOnStopLoss}, LockedMultiplier: {LockedMultiplier}, Blocked: {Blocked}, Mode: {Mode}, SizeDistributionMode: {SizeDistributionMode}, CommissionPipsExtra: {CommissionPipsExtra}");
        
        for (var index = 0; index < List.Count; index++)
        {
            var tp = List[index];
            sb.AppendLine($"==== TP#{index} ====");
            sb.AppendLine($"{tp}");
        }

        return sb.ToString();
    }
}

public class TakeProfit
{
    public double Price { get; set; }
    public double Pips { get; set; }
    public double Distribution { get; set; }

    public override string ToString()
    {
        return $"(Price: {Price}, Pips: {Pips}, Distribution: {Distribution})";
    }
}