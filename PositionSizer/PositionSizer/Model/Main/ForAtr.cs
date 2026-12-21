using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots;

public partial class Model
{
    #region ForAtrSection
    
    public bool IsAtrModeActive { get; set; }
    
    public int Period { get; set; }
    public double StopLossMultiplier { get; set; }
    public double TakeProfitMultiplier { get; set; }
    public bool StopLossSpreadAdjusted { get; set; }
    public bool TakeProfitSpreadAdjusted { get; set; }
    public SerializableTimeFrame AtrTimeFrame { get; set; }
    private AverageTrueRange AverageTrueRange { get; set; }
    public AtrCandle AtrCandle { get; set; }

    public void SetAtrIndicator(AverageTrueRange averageTrueRange)
    {
        AverageTrueRange = averageTrueRange;
    }

    public double GetAtrPips() =>
        AtrCandle == AtrCandle.CurrentCandle
            ? AverageTrueRange.Result.LastValue / Symbol.PipSize
            : AverageTrueRange.Result.Last(1) / Symbol.PipSize;
    
    public double GetAtr() => 
        AtrCandle == AtrCandle.CurrentCandle
            ? AverageTrueRange.Result.LastValue
            : AverageTrueRange.Result.Last(1);

    /// <summary>
    /// This method selects the next timeframe in order
    /// The timeframe list must be picked and ordered in a loop
    /// if the current timeframe is Minute, the next timeframe will be Minute2
    /// if the current timeframe is Minute30, the next timeframe will be Hour
    /// and so on, until the last timeframe is reached then it will start over.
    /// A timeframe of the "ATR TimeFrame" input that is not in the list (e.g., Minute45) comes after the last one.
    /// </summary>
    public void GetNextAtr()
    {
        var timeFrames = AtrButtonTimeFrames();
        var index = IndexOfTimeFrame(timeFrames, AtrTimeFrame.ToTimeFrame());
        TimeFrame next;

        if (index < 0)
        {
            // Not one of the timeframes of the button, i.e., the one of the "ATR TimeFrame" input: start from the beginning.
            next = timeFrames[0];
        }
        else if (index < timeFrames.Length - 1)
        {
            next = timeFrames[index + 1];
        }
        else
        {
            // After the last one comes the timeframe of the input, when it is not in the list.
            var inputTimeFrame = InputAtrTimeFrame;

            var inputIsOneMoreStop = inputTimeFrame is not null && IndexOfTimeFrame(timeFrames, inputTimeFrame) < 0;

            next = inputIsOneMoreStop ? inputTimeFrame : timeFrames[0];
        }

        AtrTimeFrame.FromTimeFrame(next);
    }

    /// <summary>The timeframes that the ATR timeframe button cycles through, in this order.</summary>
    private TimeFrame[] AtrButtonTimeFrames()
    {
        return new[]
        {
            TimeFrame.Minute, TimeFrame.Minute2, TimeFrame.Minute3, TimeFrame.Minute4, TimeFrame.Minute5,
            TimeFrame.Minute6, TimeFrame.Minute10, TimeFrame.Minute15, TimeFrame.Minute20, TimeFrame.Minute30,
            TimeFrame.Hour, TimeFrame.Hour2, TimeFrame.Hour3, TimeFrame.Hour4, TimeFrame.Hour6, TimeFrame.Hour8,
            TimeFrame.Hour12, TimeFrame.Daily, TimeFrame.Day2, TimeFrame.Day3, TimeFrame.Weekly, TimeFrame.Monthly
        };
    }

    private static int IndexOfTimeFrame(TimeFrame[] timeFrames, TimeFrame timeFrame)
    {
        for (var i = 0; i < timeFrames.Length; i++)
        {
            if (timeFrames[i] == timeFrame)
                return i;
        }

        return -1;
    }

    // ReSharper disable once CognitiveComplexity
    public string GetTimeFrameShortName()
    {
        var atrTimeFrame = AtrTimeFrame.ToTimeFrame();
        
        if (atrTimeFrame == TimeFrame)
            return Tr.BUTTON_ATR_PERIOD_CURRENT;

        if (atrTimeFrame == TimeFrame.Minute)
            return "Minute";
        if (atrTimeFrame == TimeFrame.Minute2)
            return "Minute 2";
        if (atrTimeFrame == TimeFrame.Minute3)
            return "Minute 3";
        if (atrTimeFrame == TimeFrame.Minute4)
            return "Minute 4";
        if (atrTimeFrame == TimeFrame.Minute5)
            return "Minute 5";
        if (atrTimeFrame == TimeFrame.Minute6)
            return "Minute 6";
        if (atrTimeFrame == TimeFrame.Minute10)
            return "Minute 10";
        if (atrTimeFrame == TimeFrame.Minute15)
            return "Minute 15";
        if (atrTimeFrame == TimeFrame.Minute20)
            return "Minute 20";
        if (atrTimeFrame == TimeFrame.Minute30)
            return "Minute 30";
        if (atrTimeFrame == TimeFrame.Hour)
            return "Hour";
        if (atrTimeFrame == TimeFrame.Hour2)
            return "Hour 2";
        if (atrTimeFrame == TimeFrame.Hour3)
            return "Hour 3";
        if (atrTimeFrame == TimeFrame.Hour4)
            return "Hour 4";
        if (atrTimeFrame == TimeFrame.Hour6)
            return "Hour 6";
        if (atrTimeFrame == TimeFrame.Hour8)
            return "Hour 8";
        if (atrTimeFrame == TimeFrame.Hour12)
            return "Hour 12";
        if (atrTimeFrame == TimeFrame.Daily)
            return "Daily";
        if (atrTimeFrame == TimeFrame.Day2)
            return "Day 2";
        if (atrTimeFrame == TimeFrame.Day3)
            return "Day 3";
        if (atrTimeFrame == TimeFrame.Weekly)
            return "Weekly";
        if (atrTimeFrame == TimeFrame.Monthly)
            return "Monthly";

        // Any other timeframe is that of the "ATR TimeFrame" input, shown by its own name ("Minute 45").
        return NameWithSpaceBeforeNumber(AtrTimeFrame.Name);
    }

    private static string NameWithSpaceBeforeNumber(string name)
    {
        if (string.IsNullOrEmpty(name))
            return string.Empty;

        var numberStart = name.Length;

        while (numberStart > 0 && char.IsDigit(name[numberStart - 1]))
            numberStart--;

        return numberStart > 0 && numberStart < name.Length
            ? name.Substring(0, numberStart) + " " + name.Substring(numberStart)
            : name;
    }

    #endregion
}