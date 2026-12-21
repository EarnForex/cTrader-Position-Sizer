using System;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots.RiskManagers;

public interface IBreakEvenResources
{
    IEnumerable<Position> PositionsByLabel { get; }
    Symbol Symbol { get; }
    double Bid { get; }
    double Ask { get; }
    TradeResult ModifyPosition(Position position, double? stopLoss, double? takeProfit);
    Positions Positions { get; }
    Color InputBreakevenLineColor { get; }
    LineStyle InputBreakevenLineStyle { get; }
    int InputBreakevenLineWidth { get; }
    bool InputShowMainLineLabels { get; }
    int InputLabelsFontSize { get; }
    /// <summary>How far from the right edge of the chart the line labels end, in pixels.</summary>
    int IndexForLabelReference { get; }
    Chart Chart { get; }
    IModel Model { get; }
}

/// <summary>
/// The breakeven of the Trading tab, as in MT5 (DoBreakEven()).
/// A positive value moves the stop-loss to the breakeven price once the position is that many pips in profit.
/// A negative value moves the take-profit there once the position is that many pips in loss.
/// With "Use Commission to Set TP Distance", the breakeven price covers the round-trip commission.
/// </summary>
public class BreakEven : IRiskManager, IBreakEvenResources
{
    private readonly IBreakEvenResources _resources;

    private const string LineNamePrefix = "Breakeven-";
    private const string LabelNamePrefix = "BreakevenLabel-";

    // The bar index of the labels when they were last placed.
    private int _labelsBarIndex = -1;

    public BreakEven(IBreakEvenResources resources)
    {
        _resources = resources;

        Positions.Closed += OnPositionClosed;
        // The labels stay near the right edge of the chart after scrolling or zooming.
        Chart.ScrollChanged += _ => MoveLabels();
        Chart.ZoomChanged += _ => MoveLabels();
    }

    private void OnPositionClosed(PositionClosedEventArgs obj)
    {
        RemoveTrigger(obj.Position);
    }

    public void Check()
    {
        if (Model.BreakEvenPips == 0)
            return;

        // A new bar or a resized chart also changes the bar of the labels.
        if (HasLabels && _labelsBarIndex != LabelBarIndex())
            MoveLabels();

        var commissionPips = CommissionPips();

        foreach (var pos in PositionsByLabel)
        {
            // Only positions of the chart symbol, as in MT5.
            if (pos.SymbolName != Symbol.Name)
                continue;

            var breakevenPrice = BreakevenPrice(pos, commissionPips);

            // Nothing to do once the stop-loss (or the take-profit, with a negative value) is at the breakeven price or better.
            if (IsAtBreakevenOrBetter(pos, breakevenPrice))
            {
                RemoveTrigger(pos);
                continue;
            }

            if (!IsTriggerReached(pos, breakevenPrice))
            {
                // Drawn once; UpdateTriggers() redraws it.
                if (Chart.FindObject(LineName(pos)) == null)
                    DrawTrigger(pos);

                continue;
            }

            // If the modification fails, the next tick tries again.
            var result = Model.BreakEvenPips > 0
                ? ModifyPosition(pos, breakevenPrice, pos.TakeProfit)
                : ModifyPosition(pos, pos.StopLoss, breakevenPrice);

            if (result.IsSuccessful)
                RemoveTrigger(pos);
        }
    }

    /// <summary>Redraws the trigger lines and their labels.</summary>
    public void UpdateTriggers()
    {
        DeleteTriggers();

        if (Model.BreakEvenPips == 0)
            return;

        var commissionPips = CommissionPips();

        foreach (var pos in PositionsByLabel)
        {
            if (pos.SymbolName != Symbol.Name)
                continue;

            var breakevenPrice = BreakevenPrice(pos, commissionPips);

            if (IsAtBreakevenOrBetter(pos, breakevenPrice))
                continue;

            if (!IsTriggerReached(pos, breakevenPrice))
                DrawTrigger(pos);
        }
    }

    private static string LineName(Position pos)
    {
        return LineNamePrefix + pos.Id;
    }

    private static string LabelName(Position pos)
    {
        return LabelNamePrefix + pos.Id;
    }

    /// <summary>How far beyond the entry the breakeven price is, in pips: zero or the commission distance (Model.BreakevenCommissionPips()).</summary>
    private double CommissionPips()
    {
        try
        {
            return Model.BreakevenCommissionPips();
        }
        catch (Exception)
        {
            return 0;
        }
    }

    /// <summary>The entry price moved in the direction of the profit by the commission distance.</summary>
    private double BreakevenPrice(Position pos, double commissionPips)
    {
        var price = pos.TradeType == TradeType.Buy
            ? pos.EntryPrice + commissionPips * Symbol.PipSize
            : pos.EntryPrice - commissionPips * Symbol.PipSize;

        return Math.Round(price, Symbol.Digits);
    }

    /// <summary>The price at which the breakeven is applied.</summary>
    private double TriggerPrice(Position pos)
    {
        var price = pos.TradeType == TradeType.Buy
            ? pos.EntryPrice + Model.BreakEvenPips * Symbol.PipSize
            : pos.EntryPrice - Model.BreakEvenPips * Symbol.PipSize;

        // Rounded like the breakeven price.
        return Math.Round(price, Symbol.Digits);
    }

    private bool IsAtBreakevenOrBetter(Position pos, double breakevenPrice)
    {
        var isBuy = pos.TradeType == TradeType.Buy;

        if (Model.BreakEvenPips > 0)
        {
            if (!pos.StopLoss.HasValue)
                return false;

            var stopLoss = Math.Round(pos.StopLoss.Value, Symbol.Digits);

            return isBuy ? stopLoss >= breakevenPrice : stopLoss <= breakevenPrice;
        }

        // A negative value: the take-profit is already at the breakeven price or closer to the market.
        if (!pos.TakeProfit.HasValue)
            return false;

        var takeProfit = Math.Round(pos.TakeProfit.Value, Symbol.Digits);

        return isBuy ? takeProfit <= breakevenPrice : takeProfit >= breakevenPrice;
    }

    private bool IsTriggerReached(Position pos, double breakevenPrice)
    {
        var isBuy = pos.TradeType == TradeType.Buy;
        var trigger = TriggerPrice(pos);

        // A stop-loss is moved only when the price is also beyond the breakeven price itself, as in MT5.
        if (Model.BreakEvenPips > 0)
        {
            return isBuy
                ? Symbol.Bid >= trigger && Symbol.Bid >= breakevenPrice
                : Symbol.Ask <= trigger && Symbol.Ask <= breakevenPrice;
        }

        return isBuy ? Symbol.Bid <= trigger : Symbol.Ask >= trigger;
    }

    /// <summary>The font size of the label: smaller than that of the other labels, as in MT5.</summary>
    private int LabelFontSize => Math.Max(8, InputLabelsFontSize - 3);

    /// <summary>Whether the trigger lines have labels: only with a line color and "Show Main Line Labels".</summary>
    private bool HasLabels => InputBreakevenLineColor != Color.Transparent && InputShowMainLineLabels;

    /// <summary>The bar index at which the labels are drawn, as for the labels of the panel's own lines.</summary>
    private int LabelBarIndex()
    {
        try
        {
            return checked((int)Chart.XToBarIndex(Chart.Width - IndexForLabelReference));
        }
        catch (OverflowException)
        {
            return Chart.Bars.Count - 1;
        }
    }

    private void DrawTrigger(Position pos)
    {
        // Without a line color, there is neither a line nor a label.
        if (InputBreakevenLineColor == Color.Transparent)
            return;

        var line = Chart.DrawHorizontalLine(LineName(pos), TriggerPrice(pos), InputBreakevenLineColor, InputBreakevenLineWidth, InputBreakevenLineStyle);
        line.IsHidden = Model.HideLines;

        if (InputShowMainLineLabels)
            DrawLabel(pos, LabelBarIndex());
    }

    /// <summary>Draws the label of a trigger line at the right side of the chart, as in MT5.</summary>
    private void DrawLabel(Position pos, int barIndex)
    {
        var label = Chart.DrawText(LabelName(pos), $"{Tr.MESSAGE_BE_FOR}{(pos.TradeType == TradeType.Buy ? Tr.MESSAGE_BUY : Tr.MESSAGE_SELL)} #{pos.Id}", barIndex, TriggerPrice(pos), InputBreakevenLineColor);
        label.FontSize = LabelFontSize;
        label.VerticalAlignment = VerticalAlignment.Bottom;
        label.HorizontalAlignment = HorizontalAlignment.Left;
        label.IsHidden = Model.HideLines;
    }

    private void MoveLabels()
    {
        if (!HasLabels)
            return;

        _labelsBarIndex = LabelBarIndex();

        if (Model.BreakEvenPips == 0)
            return;

        foreach (var pos in PositionsByLabel)
        {
            if (pos.SymbolName == Symbol.Name && Chart.FindObject(LabelName(pos)) != null)
                DrawLabel(pos, _labelsBarIndex);
        }
    }

    private void RemoveTrigger(Position pos)
    {
        RemoveObject(LineName(pos));
        RemoveObject(LabelName(pos));
    }

    private void RemoveObject(string name)
    {
        if (Chart.FindObject(name) != null)
            Chart.RemoveObject(name);
    }

    private void DeleteTriggers()
    {
        var names = new List<string>();

        foreach (var line in Chart.FindAllObjects<ChartHorizontalLine>())
        {
            if (line.Name.StartsWith(LineNamePrefix))
                names.Add(line.Name);
        }

        foreach (var label in Chart.FindAllObjects<ChartText>())
        {
            if (label.Name.StartsWith(LabelNamePrefix))
                names.Add(label.Name);
        }

        foreach (var name in names)
            Chart.RemoveObject(name);
    }

    #region Resources

    public IEnumerable<Position> PositionsByLabel => _resources.PositionsByLabel;
    public Symbol Symbol => _resources.Symbol;
    public double Bid => _resources.Bid;
    public double Ask => _resources.Ask;
    public Positions Positions => _resources.Positions;
    public Color InputBreakevenLineColor => _resources.InputBreakevenLineColor;
    public LineStyle InputBreakevenLineStyle => _resources.InputBreakevenLineStyle;
    public int InputBreakevenLineWidth => _resources.InputBreakevenLineWidth;
    public bool InputShowMainLineLabels => _resources.InputShowMainLineLabels;
    public int InputLabelsFontSize => _resources.InputLabelsFontSize;
    public int IndexForLabelReference => _resources.IndexForLabelReference;
    public Chart Chart => _resources.Chart;
    public IModel Model => _resources.Model;

    public TradeResult ModifyPosition(Position position, double? stopLoss, double? takeProfit)
    {
        return _resources.ModifyPosition(position, stopLoss, takeProfit);
    }

    #endregion
}