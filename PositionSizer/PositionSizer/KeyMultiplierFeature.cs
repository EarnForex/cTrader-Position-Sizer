using System;
using cAlgo.API;

namespace cAlgo.Robots;

/// <summary>
/// Ctrl and Shift multipliers for the +/- buttons, as in MT5 (KeyBasedMultiplier()): 10 steps with Ctrl, 100 with Shift, 1000 with both.
/// Not in use: UseKeyMultipliers is false (PositionSizer.cs).
/// It does not work as of cTrader 5.10.37, which does not report held keys on a button click or the release of a key.
/// The key state is guessed from Chart.KeyDown and the chart's mouse events.
/// </summary>
public class KeyMultiplierFeature
{
    public const double CtrlMultiplier = 10;
    public const double ShiftMultiplier = 100;
    public const double CtrlShiftMultiplier = 1000;

    // How long Ctrl and Shift count as held after the last sign that they are, in milliseconds.
    private const double HeldMilliseconds = 1100;

    private bool _ctrl;
    private bool _shift;
    private DateTime _lastSign = DateTime.MinValue;

    public KeyMultiplierFeature(Chart chart)
    {
        chart.KeyDown += OnKeyDown;
        chart.MouseMove += OnMouseEvent;
        chart.MouseDown += OnMouseEvent;
    }

    private void OnKeyDown(ChartKeyboardEventArgs args)
    {
        var isCtrlKey = args.Key == Key.LeftCtrl || args.Key == Key.RightCtrl;
        var isShiftKey = args.Key == Key.LeftShift || args.Key == Key.RightShift;

        // Another key: no modifier is held for a click.
        if (!isCtrlKey && !isShiftKey)
        {
            Release();
            return;
        }

        Hold(isCtrlKey || args.CtrlKey, isShiftKey || args.ShiftKey);
    }

    private void OnMouseEvent(ChartMouseEventArgs args)
    {
        if (args.CtrlKey || args.ShiftKey)
            Hold(args.CtrlKey, args.ShiftKey);
        else
            Release();
    }

    private void Hold(bool ctrl, bool shift)
    {
        _ctrl = ctrl;
        _shift = shift;
        _lastSign = DateTime.UtcNow;
    }

    private void Release()
    {
        _ctrl = false;
        _shift = false;
        _lastSign = DateTime.MinValue;
    }

    private bool IsHeld(DateTime now)
    {
        var elapsed = (now - _lastSign).TotalMilliseconds;

        return elapsed >= 0 && elapsed <= HeldMilliseconds;
    }

    /// <summary>The number of steps for a +/- button click at this moment: 1, 10, 100, or 1000.</summary>
    public double Multiplier()
    {
        if (!IsHeld(DateTime.UtcNow))
            return 1;

        if (_ctrl && _shift)
            return CtrlShiftMultiplier;

        if (_ctrl)
            return CtrlMultiplier;

        return _shift ? ShiftMultiplier : 1;
    }

    /// <summary>
    /// The multiplier for the +/- button click being handled.
    /// Call once per click: a multiplied click counts as a sign that the keys are still held.
    /// </summary>
    public double MultiplierForClick()
    {
        var multiplier = Multiplier();

        if (multiplier > 1)
            _lastSign = DateTime.UtcNow;

        return multiplier;
    }
}