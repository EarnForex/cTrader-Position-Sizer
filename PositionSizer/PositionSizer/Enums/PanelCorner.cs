namespace cAlgo.Robots;

/// <summary>
/// The chart corner that the "Panel Position (X)" and "Panel Position (Y)" inputs are counted from.
/// MT5 has four corners; the two lower ones are not possible here because cTrader does not report the size of a control.
/// </summary>
public enum PanelCorner
{
    /// <summary>X from the left edge of the chart, Y from its top.</summary>
    LeftUpper,

    /// <summary>X from the right edge of the chart to the right edge of the panel's box, Y from the top.</summary>
    RightUpper
}
