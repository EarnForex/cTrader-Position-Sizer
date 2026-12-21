using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Security;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;

namespace cAlgo.Robots;

public class ChartLinesView : IChartLinesViewResources
{
    private readonly IChartLinesViewResources _resources;
    private readonly IModel _model;

    public event EventHandler<ChartLineMovedEventArgs> EntryLineMoved;
    public event EventHandler<TargetLineMovedEventArgs> TargetLineMoved;
    public event EventHandler<ChartLineMovedEventArgs> StopLossLineMoved;
    public event EventHandler<ChartLineMovedEventArgs> StopPriceLineMoved;
    
    public event EventHandler EntryLineRemoved;
    public event EventHandler<TargetLineRemovedEventArgs> TargetLineRemoved;
    public event EventHandler StopLossLineRemoved;
    public event EventHandler StopPriceLineRemoved;
    
    public event EventHandler TradeButtonClicked;
    
    private double _lastKnownEntryPrice, _lastKnownStopLossPrice, _lastKnownStopPrice;
    private DateTime _lastTimeChecked;
    private double _furtherXCoordinate;
    private Button _tradeButton;
    // Whether the Trade button is on the chart, and its bar and price.
    private bool _tradeButtonIsOnChart;
    private int _tradeButtonBarIndex;
    private double _tradeButtonPrice;

    public IEnumerable<ChartHorizontalLine> HorizontalLines =>
        new[]
        {
            EntryLine,
            StopLossLine,
            StopPriceLine
        }.Concat(TargetLines.Select(x => x.TargetLineObj));

    private int IndexFromXCoordinate
    {
        get
        {
            try
            {
                return checked((int)Chart.XToBarIndex(_furtherXCoordinate));
            }
            catch (OverflowException)
            {
                return Chart.Bars.Count - 1;
            }
        }
    }

    public ChartText EntryText { get; set; }
    public ChartText EntryAdditionalText { get; set; }
    public ChartHorizontalLine StopLossLine { get; set; }
    public ChartHorizontalLine StopPriceLine { get; set; }
    public List<TargetLine> TargetLines { get; set; } = new();
    public ChartHorizontalLine EntryLine { get; private set; }
    public ChartText StopLossText { get; set; }
    public ChartText StopAdditionalText { get; set; }
    public ChartText StopPriceText { get; set; }
    
    private const string EntryLineTag = "EntryLine";
    private const string EntryTextTag = "EntryText";
    private const string EntryAdditionalTextTag = "EntryAdditionalText";
    
    private const string StopLossLineTag = "StopLossLine";
    private const string StopLossTextTag = "StopLossText";
    private const string StopAdditionalTextTag = "StopAdditionalText";
    
    private const string StopPriceLineTag = "StopPriceLine";
    private const string StopPriceTextTag = "StopPriceText";

    public ChartLinesView(IChartLinesViewResources resources, IModel model)
    {
        _resources = resources;
        _model = model;

        Chart.ObjectsRemoved += OnChartObjectsRemoved;
        Chart.ObjectsUpdated += OnChartObjectsUpdated;
        Chart.ScrollChanged += ChartOnScrollChanged;
        TimerEvent += OnTimerEvent;

        _furtherXCoordinate = Chart.Width - IndexForLabelReference;
    }

    private void OnTimerEvent(object sender, EventArgs e)
    {
        if (Server.Time < _lastTimeChecked.AddSeconds(1))
            return;
        
        _furtherXCoordinate = Chart.Width - IndexForLabelReference;
        
        _lastTimeChecked = Server.Time;
        
        DrawEntryText(_model);
        DrawTradeButton(_model);
        DrawStopLine(_model);
        DrawStopText(_model);

        UpdateLines(_model);
        
        if (_model.OrderType == OrderType.StopLimit)
        {
            DrawStopPriceLinesAndText(_model);
        }
    }

    private void ChartOnScrollChanged(ChartScrollEventArgs obj)
    {
        
    }

    private void OnChartObjectsUpdated(ChartObjectsUpdatedEventArgs obj)
    {
        if (EntryLine != null && Chart.FindObject(EntryLine.Name) != null)
        {
            if (EntryLine.Y.IsNot(_lastKnownEntryPrice, Symbol.TickSize))
            {
                OnEntryLineMoved(new ChartLineMovedEventArgs(EntryLine.Y));
                _lastKnownEntryPrice = EntryLine.Y;
                DrawTradeButton(_model);
            }
        }

        for (var index = 0; index < TargetLines.Count; index++)
        {
            var targetLine = TargetLines[index];
            if (targetLine.TargetLineObj != null && Chart.FindObject(targetLine.TargetLineObj.Name) != null)
            {
                if (targetLine.TargetLineObj.Y.IsNot(targetLine.LastKnownYPrice, Symbol.TickSize))
                {
                    OnTargetLineMoved(new TargetLineMovedEventArgs(index, targetLine.TargetLineObj.Y));
                    targetLine.LastKnownYPrice = targetLine.TargetLineObj.Y;
                }
            }
        }
        
        if (StopLossLine != null && Chart.FindObject(StopLossLine.Name) != null)
        {
            if (StopLossLine.Y.IsNot(_lastKnownStopLossPrice, Symbol.TickSize))
            {
                OnStopLineMoved(new ChartLineMovedEventArgs(StopLossLine.Y));
                _lastKnownStopLossPrice = StopLossLine.Y;
            }
        }
        
        if (StopPriceLine != null && Chart.FindObject(StopPriceLine.Name) != null)
        {
            if (StopPriceLine.Y.IsNot(_lastKnownStopPrice, Symbol.TickSize))
            {
                OnStopPriceLineMoved(new ChartLineMovedEventArgs(StopPriceLine.Y));
                _lastKnownStopPrice = StopPriceLine.Y;
            }
        }
    }

    private void OnChartObjectsRemoved(ChartObjectsRemovedEventArgs obj)
    {
        //It should be enough for the interactive lines only
        
        if (EntryLine == null || Chart.FindObject(EntryLineTag) == null) 
            OnEntryLineRemoved();

        for (var index = 0; index < TargetLines.Count; index++)
        {
            var targetLine = TargetLines[index];
            
            if (targetLine.TargetLineObj == null || Chart.FindObject(TargetLine.TargetLineTag + index) == null)
                OnTargetLineRemoved(new TargetLineRemovedEventArgs(index));
        }
        
        if (StopLossLine == null || Chart.FindObject(StopLossLineTag) == null)
            OnStopLineRemoved();
        
        if (StopPriceLine == null || Chart.FindObject(StopPriceLineTag) == null)
            OnStopPriceLineRemoved();
    }

    public void DrawLines(IModel model)
    {
        DrawEntryLine(model);
        DrawEntryText(model);

        DrawTradeButton(model);

        DrawTargetLinesAndText(model);

        DrawStopLine(model);
        DrawStopText(model);
        
        if (model.OrderType == OrderType.StopLimit)
        {
            DrawStopPriceLinesAndText(model);
        }
    }

    private void DrawTradeButton(IModel model)
    {
        if (InputAdditionalTradeButtons is AdditionalTradeButtons.None or AdditionalTradeButtons.MainTab)
            return;

        var barIndex = IndexFromXCoordinate;

        if (_tradeButton == null)
        {
            // var text = InputShowAdditionalEntryLabel ? $"{model.TradeType} {model.OrderType} - {model.TradeSize.Lots:F}" : $"{model.TradeType} {model.OrderType}";
            _tradeButton = new Button
            {
                Text = Tr.BUTTON_TRADE,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Height = PositionSizer.ControlHeight,
                //FontSize = 9,
                Width = 140,
                Margin = new Thickness(-100, -PositionSizer.ControlHeight, 0, 0),
                Style = CustomStyle.ButtonStyle 
            };
            
            if (InputTradeButtonColor != Color.Transparent)
                _tradeButton.BackgroundColor = InputTradeButtonColor;
            
            // //Style = CustomStyle.ButtonStyle,
            // Text = text,
            // HorizontalAlignment = HorizontalAlignment.Left,
            // VerticalAlignment = VerticalAlignment.Center,
            // // Margin = new Thickness(2, 4, 2, 4),
            // Margin = 1,
            // Height = ControlHeight

            _tradeButton.Click += TradeButtonOnClick;
            //Chart.AddControl(_tradeButton);
            Chart.AddControl(_tradeButton, barIndex, model.EntryPrice);
        }
        else
        {
            // The button is moved with Chart.MoveControl() when its bar or the entry price has changed.
            // A button that RemoveLines() has removed is added again.
            if (_tradeButtonIsOnChart && barIndex == _tradeButtonBarIndex && model.EntryPrice == _tradeButtonPrice)
                return;

            // _tradeButton.Text = InputShowAdditionalEntryLabel ? $"{model.TradeType} {model.OrderType} - {model.TradeSize.Lots:F}" : $"{model.TradeType} {model.OrderType}";
            if (_tradeButtonIsOnChart)
                Chart.MoveControl(_tradeButton, barIndex, model.EntryPrice);
            else
                Chart.AddControl(_tradeButton, barIndex, model.EntryPrice);
        }

        _tradeButtonIsOnChart = true;
        _tradeButtonBarIndex = barIndex;
        _tradeButtonPrice = model.EntryPrice;
    }

    /// <summary>
    /// Keeps the Trade button at the entry price between two calls of <see cref="DrawTradeButton"/>.
    /// Called on every update of the lines; only the price changes here.
    /// </summary>
    private void MoveTradeButtonToEntry(IModel model)
    {
        if (_tradeButton == null || !_tradeButtonIsOnChart || model.EntryPrice == _tradeButtonPrice)
            return;

        Chart.MoveControl(_tradeButton, _tradeButtonBarIndex, model.EntryPrice);
        _tradeButtonPrice = model.EntryPrice;
    }

    private void TradeButtonOnClick(ButtonClickEventArgs obj)
    {
        TradeButtonClicked?.Invoke(this, EventArgs.Empty);
    }

    public void DrawStopPriceLinesAndText(IModel model)
    {
        StopPriceLine = Chart.DrawHorizontalLine(StopPriceLineTag, model.StopLimitPrice, InputStopPriceLineColor, InputStopPriceLineWidth, InputStopPriceLineStyle);
        StopPriceLine.IsInteractive = true;
        StopPriceLine.IsHidden = model.HideLines;
        
        _lastKnownStopPrice = model.StopLimitPrice;
        
        // The distance label of the stop price line is one of the main line labels, as in MT5.
        if (!InputShowMainLineLabels)
            return;

        var distanceFromEntry = Math.Abs(model.EntryPrice - model.StopLimitPrice) / Symbol.PipSize;

        StopPriceText = Chart.DrawText(StopPriceTextTag, distanceFromEntry.ToString(PipsFormat), IndexFromXCoordinate, model.StopLimitPrice, InputStopPriceLabelColor);
        StopPriceText.IsHidden = model.HideLines;
        StopPriceText.FontSize = InputLabelsFontSize;
        StopPriceText.VerticalAlignment = VerticalAlignment.Bottom;
        StopPriceText.HorizontalAlignment = HorizontalAlignment.Left;
    }

    public void RemoveStopPriceLinesAndText()
    {
        if (StopPriceLine != null)
            Chart.RemoveObject(StopPriceLineTag);
        
        if (StopPriceText != null)
            Chart.RemoveObject(StopPriceTextTag);
    }
    
    public void UpdateStopPriceLine(IModel model)
    {
        _lastKnownStopPrice = model.StopLimitPrice;
        
        var distanceFromEntry = Math.Abs(model.EntryPrice - model.StopLimitPrice) / Symbol.PipSize;
        
        // There is no label without "Show Main Line Labels".
        if (StopPriceText != null)
        {
            StopPriceText.Y = model.StopLimitPrice;
            StopPriceText.Text = distanceFromEntry.ToString(PipsFormat);
        }

        StopPriceLine.Y = model.StopLimitPrice;
    }

    private void DrawStopText(IModel model)
    {
        if (!InputShowMainLineLabels)
            return;

        int precision = BotTools.CountDecimals(Symbol.TickSize / Symbol.PipSize);
        string formatSpecified = $"F{precision}";
        
        StopLossText = Chart.DrawText(StopLossTextTag, $"{GetStopDistancePips(model).ToString(formatSpecified)}", IndexFromXCoordinate, model.StopLoss.Price, InputStopLossLabelColor);
        StopLossText.IsHidden = model.HideLines;
        StopLossText.FontSize = InputLabelsFontSize;
        StopLossText.VerticalAlignment = VerticalAlignment.Bottom;
        StopLossText.HorizontalAlignment = HorizontalAlignment.Left;
    }

    public void DrawStopLine(IModel model)
    {
        StopLossLine = Chart.DrawHorizontalLine(StopLossLineTag, model.StopLoss.Price, InputStopLossLineColor, InputStopLossLineWidth, InputStopLossLineStyle);
        StopLossLine.IsHidden = model.HideLines;
        StopLossLine.IsInteractive = true;
        
        _lastKnownStopLossPrice = model.StopLoss.Price;

        //StopLossAdditionalText shows SL $/%, example:
        //2.37% (212.99 USD)
        if (InputShowAdditionalStopLossLabel)
        {
            StopAdditionalText = Chart.DrawText(StopAdditionalTextTag, GetExtraStopLossText(model), IndexFromXCoordinate, model.StopLoss.Price, InputStopLossLabelColor);
            StopAdditionalText.FontSize = InputLabelsFontSize;
            StopAdditionalText.VerticalAlignment = VerticalAlignment.Top;
            StopAdditionalText.HorizontalAlignment = HorizontalAlignment.Left;
            StopAdditionalText.IsHidden = model.HideLines;
        }
    }

    public void DrawTargetLinesAndText(IModel model)
    {
        for (var index = 0; index < model.TakeProfits.List.Count; index++)
        {
            var takeProfit = model.TakeProfits.List[index];
            
            var targetLine = new TargetLine
            {
                TargetLineObj = Chart.DrawHorizontalLine(TargetLine.TargetLineTag + index, takeProfit.Price, InputTakeProfitLineColor,
                    InputTakeProfitLineWidth, InputTakeProfitLineStyle),
                LastKnownYPrice = takeProfit.Price
            };

            targetLine.TargetLineObj.IsInteractive = IsTargetLineInteractive(model, index);
            targetLine.TargetLineObj.IsHidden = model.HideLines;
            
            //TargetAdditionalText shows TP $/% + R/R, example:
            //2.37% (212.99 USD) 0.45R
            if (InputShowAdditionalTpLabel)
            {
                targetLine.TargetAdditionalTextObj = Chart.DrawText(TargetLine.TargetAdditionalTextTag + index, 
                    GetExtraTakeProfitText(model, index), IndexFromXCoordinate, takeProfit.Price, InputTpLabelColor);
                targetLine.TargetAdditionalTextObj.FontSize = InputLabelsFontSize;
                targetLine.TargetAdditionalTextObj.VerticalAlignment = VerticalAlignment.Top;
                targetLine.TargetAdditionalTextObj.HorizontalAlignment = HorizontalAlignment.Left;
                targetLine.TargetAdditionalTextObj.IsHidden = model.HideLines;
            }

            if (InputShowMainLineLabels)
            {
                targetLine.TargetTextObj = Chart.DrawText(TargetLine.TargetTextTag + index, GetTargetDistancePips(model, index).ToString(PipsFormat), IndexFromXCoordinate, takeProfit.Price, InputTpLabelColor);
                targetLine.TargetTextObj.FontSize = InputLabelsFontSize;
                targetLine.TargetTextObj.IsHidden = model.HideLines;
                targetLine.TargetTextObj.VerticalAlignment = VerticalAlignment.Bottom;
                targetLine.TargetTextObj.HorizontalAlignment = HorizontalAlignment.Left;
            }
            
            TargetLines.Add(targetLine);
        }
    }

    public void DrawEntryText(IModel model)
    {
        // The distance label of the entry line is one of the main line labels, as in MT5.
        if (InputShowMainLineLabels && model.OrderType != OrderType.Instant)
        {
            int precision = BotTools.CountDecimals(Symbol.TickSize / Symbol.PipSize);
            string formatSpecified = $"F{precision}";
            
            EntryText = Chart.DrawText(EntryTextTag, $"{GetEntryDistancePips(model).ToString(formatSpecified)}", IndexFromXCoordinate, model.EntryPrice, InputEntryLabelColor);
            EntryText.FontSize = InputLabelsFontSize;
            EntryText.VerticalAlignment = VerticalAlignment.Bottom;
            EntryText.HorizontalAlignment = HorizontalAlignment.Left;
            EntryText.IsHidden = model.HideLines;
        }

        //Additional Entry Label just shows the Position Size
        if (InputShowAdditionalEntryLabel /*&& InputAdditionalTradeButtons is AdditionalTradeButtons.Both or AdditionalTradeButtons.AboveTheEntryLine*/)
        {
            EntryAdditionalText = Chart.DrawText(EntryAdditionalTextTag, FormatLots(model, model.TradeSize.Lots), IndexFromXCoordinate, model.EntryPrice, InputEntryLabelColor);
            EntryAdditionalText.FontSize = InputLabelsFontSize;
            EntryAdditionalText.VerticalAlignment = VerticalAlignment.Top;
            EntryAdditionalText.HorizontalAlignment = HorizontalAlignment.Left;
            EntryAdditionalText.IsHidden = model.HideLines;
        }
    }

    public void DrawEntryLine(IModel model)
    {
        EntryLine = Chart.DrawHorizontalLine(EntryLineTag, model.EntryPrice, InputEntryLineColor, InputEntryLineWidth, InputEntryLineStyle);
        EntryLine.IsHidden = model.HideLines || (InputHideEntryLineForInstantOrders && model.OrderType == OrderType.Instant);
        
        if (model.OrderType == OrderType.Instant) 
            EntryLine.IsInteractive = false;   
        
        _lastKnownEntryPrice = model.EntryPrice;
    }

    /// <summary>The format of a distance in pips, with the decimal places of BotTools.PipDistanceDigits().</summary>
    private string PipsFormat => $"F{Symbol.PipDistanceDigits()}";

    private double GetStopDistancePips(IModel model)
    {
        return model.StopLoss.Pips;
    }

    private double GetTargetDistancePips(IModel model, int takeProfitIndex)
    {
        return model.TakeProfits.List[takeProfitIndex].Pips;
    }

    private double GetEntryDistancePips(IModel model)
    {
        return model.TradeType == TradeType.Buy 
            ? (Math.Abs(model.EntryPrice - Symbol.Ask) / Symbol.PipSize).Round(Symbol.PipDistanceDigits()) :
            (Math.Abs(model.EntryPrice - Symbol.Bid) / Symbol.PipSize).Round(Symbol.PipDistanceDigits());
    }
    
    /// <summary>Formats lots for the labels with the decimal places of the volume step (Model.LotsDigits()).</summary>
    private static string FormatLots(IModel model, double lots)
    {
        return lots.ToString("F" + model.LotsDigits());
    }

    private string GetExtraStopLossText(IModel model)
    {
        if (InputHideMoneyAndPipsValues)
            return $"{model.TradeSize.RiskPercentageResult:F2}%";

        return $"{model.TradeSize.RiskPercentageResult:F2}% ({model.TradeSize.RiskInCurrencyResult:F2} {Account.Asset.Name})";
    }

    private string GetExtraTakeProfitText(IModel model, int tpIndex)
    {
        //if there's just one takeProfit-targetLine, it doesn't write the lot sizes
        //if there are multiple takeProfit-targetLines, it writes the lot sizes first (the lot sizes are split equally)
        if (model.TakeProfits.List.Count == 1)
        {
            if (InputHideMoneyAndPipsValues)
                return $"{model.TradeSize.RewardPercentageResult:F2}% {model.TradeSize.RewardRiskRatioResult:F2}R";

            return $"{model.TradeSize.RewardPercentageResult:F2}% ({model.TradeSize.RewardCurrencyResult:F2} {Account.Asset.Name}) {model.TradeSize.RewardRiskRatioResult:F2}R";
        }

        // var distribution = model.TakeProfits.List[tpIndex].Distribution / 100.0;
        // var tpCurrency = Symbol.AmountRisked(model.TradeSize.Volume * distribution, model.TakeProfits.List[tpIndex].Pips);
        // var slRisked = Symbol.AmountRisked(model.TradeSize.Volume * distribution, model.StopLoss.Pips);
        // var tpPct = (tpCurrency / model.AccountSize.Value) * 100.0;
        // var rr = tpCurrency / slRisked;
        // var lots = model.TradeSize.Lots; 
        //     
        // return $"{lots * distribution:F2} Lots {tpPct:F2}% ({tpCurrency:F2} {Account.Asset.Name}) {rr:F2}R";
        
        //--
        
        // The part of the size that this take-profit gets when the trade is sent, not size x share.
        var partVolumes = model.TakeProfitPartVolumes();
        var totalVolume = partVolumes.Sum();
        var volumeDistribution = totalVolume > 0 ? partVolumes[tpIndex] / totalVolume : 0;

        var lots = Symbol.VolumeInUnitsToQuantity(partVolumes[tpIndex]);

        // Calculate reward percentage for this TP using the risk-reward relationship
        var tpPips = model.TakeProfits.List[tpIndex].Pips;
        var slPips = model.StopLoss.Pips;
        var rewardRiskRatio = tpPips / slPips;

        // Distribute the reward percentage and currency proportionally
        var tpPct = model.TradeSize.RiskPercentageResult * rewardRiskRatio * volumeDistribution;
        var tpCurrency = model.TradeSize.RiskInCurrencyResult * rewardRiskRatio * volumeDistribution;

        // The R/R ratio for this specific TP
        var rr = rewardRiskRatio;

        if (InputHideMoneyAndPipsValues)
            return $"{FormatLots(model, lots)} {Tr.LABEL_LOTS} {tpPct:F2}% {rr:F2}R";

        return $"{FormatLots(model, lots)} {Tr.LABEL_LOTS} {tpPct:F2}% ({tpCurrency:F2} {Account.Asset.Name}) {rr:F2}R";
    }
    
    // private void UpdateTextOfFirstTakeProfitWithLots(MainModel model)
    // {
    //     var tpUsd = Symbol.AmountRisked(model.TradeSize.Volume, model.TakeProfits[0].Pips);
    //     var slRisked = Symbol.AmountRisked(model.TradeSize.Volume, model.StopLoss.Pips);
    //     var tpPct = (tpUsd / model.AccountSize.Value) * 100.0;
    //     var rr = tpUsd / slRisked;
    //     
    //     TargetLines[0].TargetAdditionalTextObj.Text = $"{model.TradeSize.Lots:F2} Lots {tpPct:F2}% ({tpUsd:F2} USD) {rr:F2}R";
    // }
    
    private void UpdateTextOfFirstTakeProfitWithoutLots(IModel model)
    {
        if (InputShowAdditionalTpLabel)
        {
            if (InputHideMoneyAndPipsValues)
                TargetLines[0].TargetAdditionalTextObj.Text = $"{model.TradeSize.RewardPercentageResult:F2}% {model.TradeSize.RewardRiskRatioResult:F2}R";
            else
                TargetLines[0].TargetAdditionalTextObj.Text = $"{model.TradeSize.RewardPercentageResult:F2}% ({model.TradeSize.RewardCurrencyResult:F2} {Account.Asset.Name}) {model.TradeSize.RewardRiskRatioResult:F2}R";
        }
    }

    public void UpdateLines(IModel model)
    {
        _lastKnownEntryPrice = model.EntryPrice;
        
        if (EntryLine != null)
        {
            EntryLine.Y = model.EntryPrice;
            EntryLine.IsInteractive = model.OrderType != OrderType.Instant;
            EntryLine.IsHidden = model.HideLines || (InputHideEntryLineForInstantOrders && model.OrderType == OrderType.Instant);
        }

        if (EntryText != null)
        {
            EntryText.Y = model.EntryPrice;
            EntryText.Text = GetEntryDistancePips(model).ToString(PipsFormat);
            EntryText.IsHidden = model.OrderType == OrderType.Instant || model.HideLines;   
        }

        if (EntryAdditionalText != null)
        {
            EntryAdditionalText.Y = model.EntryPrice;
            EntryAdditionalText.Text = FormatLots(model, model.TradeSize.Lots);
            EntryAdditionalText.IsHidden = model.HideLines;
        }

        if (InputShowAdditionalEntryLabel && InputAdditionalTradeButtons is AdditionalTradeButtons.Both or AdditionalTradeButtons.AboveTheEntryLine)
        {
            if (EntryAdditionalText != null)
            {
                EntryAdditionalText.Y = model.EntryPrice;
                EntryAdditionalText.Text = FormatLots(model, model.TradeSize.Lots);
            }
        }
        
        // The Trade button stays at the entry line, see MoveTradeButtonToEntry().
        MoveTradeButtonToEntry(model);

        //This is for when there's a takeProfit removed
        if (model.TakeProfits.List.Count < TargetLines.Count)
        {
            Chart.RemoveObject(TargetLine.TargetLineTag + (TargetLines.Count - 1));
            Chart.RemoveObject(TargetLine.TargetTextTag + (TargetLines.Count - 1));
            Chart.RemoveObject(TargetLine.TargetAdditionalTextTag + (TargetLines.Count - 1));
                
            TargetLines.RemoveAt(TargetLines.Count - 1);
            
            if (model.TakeProfits.List.Count == 1)
                UpdateTextOfFirstTakeProfitWithoutLots(model);
        }
        else
        {
            //maybe there's a new takeProfit added, or an existing one updated
            for (var index = 0; index < model.TakeProfits.List.Count; index++)
            {
                var takeProfit = model.TakeProfits.List[index];
            
                //need to tell apart if there's a new takeProfit added, removed, or an existing one updated
                //for removed, the number of takeProfits in the model is less than the number of targetLines
                //Therefore we remove the last targetLine
                //this one below is for added
                if (index >= TargetLines.Count)
                {
                    var targetLine = new TargetLine
                    {
                        TargetLineObj = Chart.DrawHorizontalLine(TargetLine.TargetLineTag + index, takeProfit.Price, InputTakeProfitLineColor,
                            InputTakeProfitLineWidth, InputTakeProfitLineStyle),
                        LastKnownYPrice = takeProfit.Price
                    };

                    targetLine.TargetLineObj.IsInteractive = IsTargetLineInteractive(model, index);
                    targetLine.TargetLineObj.IsHidden = model.HideLines;
                
                    if (InputShowAdditionalTpLabel)
                    {
                        targetLine.TargetAdditionalTextObj = Chart.DrawText(TargetLine.TargetAdditionalTextTag + index, 
                            GetExtraTakeProfitText(model, index), IndexFromXCoordinate, takeProfit.Price, InputTpLabelColor);
                        targetLine.TargetAdditionalTextObj.FontSize = InputLabelsFontSize;
                        targetLine.TargetAdditionalTextObj.VerticalAlignment = VerticalAlignment.Top;
                        targetLine.TargetAdditionalTextObj.HorizontalAlignment = HorizontalAlignment.Left;
                        targetLine.TargetAdditionalTextObj.IsHidden = model.HideLines;
                    }

                    if (InputShowMainLineLabels)
                    {
                        targetLine.TargetTextObj = Chart.DrawText(TargetLine.TargetTextTag + index, GetTargetDistancePips(model, index).ToString(PipsFormat), IndexFromXCoordinate, takeProfit.Price, InputTpLabelColor);
                        targetLine.TargetTextObj.FontSize = InputLabelsFontSize;
                        targetLine.TargetTextObj.IsHidden = model.HideLines;
                        targetLine.TargetTextObj.VerticalAlignment = VerticalAlignment.Bottom;
                        targetLine.TargetTextObj.HorizontalAlignment = HorizontalAlignment.Left;
                    }
                
                    TargetLines.Add(targetLine);
                    
                    // if (index == model.TakeProfits.Count - 1)
                    //     UpdateTextOfFirstTakeProfitWithLots(model);
                }
                else
                //this one below is for updated
                {
                    var targetLine = TargetLines[index];
            
                    targetLine.LastKnownYPrice = takeProfit.Price;
                    targetLine.TargetLineObj.Y = takeProfit.Price;
                    targetLine.TargetLineObj.IsInteractive = IsTargetLineInteractive(model, index);

                    if (targetLine.TargetTextObj != null)
                    {
                        int precision = BotTools.CountDecimals(Symbol.TickSize / Symbol.PipSize);
                        string formatSpecified = $"F{precision}";
                        
                        targetLine.TargetTextObj = Chart.DrawText(TargetLine.TargetTextTag + index, $"{GetTargetDistancePips(model, index).ToString(formatSpecified)}", IndexFromXCoordinate, takeProfit.Price, InputTpLabelColor);
                        targetLine.TargetTextObj.FontSize = InputLabelsFontSize;
                        targetLine.TargetTextObj.IsHidden = model.HideLines;
                        targetLine.TargetTextObj.VerticalAlignment = VerticalAlignment.Bottom;
                        targetLine.TargetTextObj.HorizontalAlignment = HorizontalAlignment.Left;
                    }
            
                    if (InputShowAdditionalTpLabel)
                    {
                        // An unset (zero) take-profit is not invalid.
                        if (takeProfit.Price != 0 &&
                            (model.TradeType == TradeType.Buy && takeProfit.Price < model.EntryPrice ||
                             model.TradeType == TradeType.Sell && takeProfit.Price > model.EntryPrice))
                        {
                            //draw Invalid TP
                            targetLine.TargetAdditionalTextObj = Chart.DrawText(TargetLine.TargetAdditionalTextTag + index, Tr.LABEL_WARNING_INVALID_TP, IndexFromXCoordinate, takeProfit.Price, InputTpLabelColor); 
                        }
                        else
                        {
                            targetLine.TargetAdditionalTextObj = Chart.DrawText(TargetLine.TargetAdditionalTextTag + index, 
                                GetExtraTakeProfitText(model, index), IndexFromXCoordinate, takeProfit.Price, InputTpLabelColor);    
                        }
                        
                        targetLine.TargetAdditionalTextObj.FontSize = InputLabelsFontSize;
                        targetLine.TargetAdditionalTextObj.VerticalAlignment = VerticalAlignment.Top;
                        targetLine.TargetAdditionalTextObj.HorizontalAlignment = HorizontalAlignment.Left;
                        targetLine.TargetAdditionalTextObj.IsHidden = model.HideLines;
                    }
                    
                    // if (index == model.TakeProfits.Count - 1)
                    //     UpdateTextOfFirstTakeProfitWithLots(model);
                }
            }
        }
        
        if (TargetLines.Count >= 1)
        {
            if (model.TakeProfits.List[0].Pips == 0)
            {
                TargetLines[0].TargetLineObj.IsHidden = true;

                if (InputShowMainLineLabels)
                    TargetLines[0].TargetTextObj.IsHidden = true;
            
                if (InputShowAdditionalTpLabel)
                    TargetLines[0].TargetAdditionalTextObj.IsHidden = true;   
            }
            else
            {
                TargetLines[0].TargetLineObj.IsHidden = model.HideLines;

                if (InputShowMainLineLabels)
                    TargetLines[0].TargetTextObj.IsHidden = model.HideLines;
            
                if (InputShowAdditionalTpLabel)
                    TargetLines[0].TargetAdditionalTextObj.IsHidden = model.HideLines;
            }
        }

        _lastKnownStopLossPrice = model.StopLoss.Price;
        
        if (StopLossLine != null) 
            StopLossLine.Y = model.StopLoss.Price;

        if (StopLossText != null)
        {
            StopLossText.Y = model.StopLoss.Price;
            
            int precision = BotTools.CountDecimals(Symbol.TickSize / Symbol.PipSize);
            string formatSpecified = $"F{precision}";
            
            StopLossText.Text = $"{GetStopDistancePips(model).ToString(formatSpecified)}";
        }

        if (InputShowAdditionalStopLossLabel)
        {
            if (StopAdditionalText != null)
            {
                StopAdditionalText.Y = model.StopLoss.Price;
                StopAdditionalText.Text = GetExtraStopLossText(model);   
            }
        }
        
        if (model.OrderType == OrderType.StopLimit)
        {
            UpdateStopPriceLine(model);
        }
    }
    
    public void RemoveLines()
    {
        RemoveChartObject(EntryLine, EntryLineTag);
        RemoveChartObject(EntryText, EntryTextTag);
        RemoveChartObject(EntryAdditionalText, EntryAdditionalTextTag);
        
        if (_tradeButton != null)
        {
            //Print("Removing trade button");
            Chart.RemoveControl(_tradeButton);
            _tradeButtonIsOnChart = false;
        }

        for (var index = 0; index < TargetLines.Count; index++)
        {
            var targetLine = TargetLines[index];
            
            RemoveChartObject(targetLine.TargetLineObj, TargetLine.TargetLineTag + index);
            RemoveChartObject(targetLine.TargetTextObj, TargetLine.TargetTextTag + index);
            RemoveChartObject(targetLine.TargetAdditionalTextObj, TargetLine.TargetAdditionalTextTag + index);
        }
        
        RemoveChartObject(StopLossLine, StopLossLineTag);
        RemoveChartObject(StopLossText, StopLossTextTag);
        RemoveChartObject(StopAdditionalText, StopAdditionalTextTag);
        RemoveChartObject(StopPriceLine, StopPriceLineTag);
        RemoveChartObject(StopPriceText, StopPriceTextTag);
    }

    public void HideLines()
    {
        if (EntryLine != null)
            EntryLine.IsHidden = true;
        
        if (EntryText != null)
            EntryText.IsHidden = true;
        
        if (InputShowAdditionalEntryLabel /*&& InputAdditionalTradeButtons is AdditionalTradeButtons.Both or AdditionalTradeButtons.AboveTheEntryLine*/)
        {
            if (EntryAdditionalText != null)
                EntryAdditionalText.IsHidden = true;
        }

        for (var index = 0; index < TargetLines.Count; index++)
        {
            var targetLine = TargetLines[index];
            
            if (targetLine.TargetLineObj != null)
                targetLine.TargetLineObj.IsHidden = true;
            
            if (targetLine.TargetTextObj != null)
                targetLine.TargetTextObj.IsHidden = true;
            
            if (InputShowAdditionalTpLabel)
            {
                if (targetLine.TargetAdditionalTextObj != null)
                    targetLine.TargetAdditionalTextObj.IsHidden = true;
            }
        }
        
        if (StopLossLine != null)
            StopLossLine.IsHidden = true;
        
        if (StopLossText != null)
            StopLossText.IsHidden = true;
        
        if (InputShowAdditionalStopLossLabel)
        {
            if (StopAdditionalText != null)
                StopAdditionalText.IsHidden = true;
        }

        if (StopPriceLine != null) 
            StopPriceLine.IsHidden = true;
        
        if (StopPriceText != null)
            StopPriceText.IsHidden = true;
    }

    public void ShowLines()
    {
        if (EntryLine != null)
            EntryLine.IsHidden = false;
        
        if (EntryText != null)
            EntryText.IsHidden = false;
        
        if (InputShowAdditionalEntryLabel /*&& InputAdditionalTradeButtons is AdditionalTradeButtons.Both or AdditionalTradeButtons.AboveTheEntryLine*/)
        {
            if (EntryAdditionalText != null)
                EntryAdditionalText.IsHidden = false;
        }

        for (var index = 0; index < TargetLines.Count; index++)
        {
            var targetLine = TargetLines[index];
            
            if (targetLine.TargetLineObj != null)
                targetLine.TargetLineObj.IsHidden = false;
            
            if (targetLine.TargetTextObj != null)
                targetLine.TargetTextObj.IsHidden = false;
            
            if (InputShowAdditionalTpLabel)
            {
                if (targetLine.TargetAdditionalTextObj != null)
                    targetLine.TargetAdditionalTextObj.IsHidden = false;
            }
        }
        
        if (StopLossLine != null)
            StopLossLine.IsHidden = false;
        
        if (StopLossText != null)
            StopLossText.IsHidden = false;
        
        if (InputShowAdditionalStopLossLabel)
            StopAdditionalText.IsHidden = false;
        
        if (StopPriceLine != null) 
            StopPriceLine.IsHidden = false;
        
        if (StopPriceText != null)
            StopPriceText.IsHidden = false;
    }

    protected virtual void OnStopPriceLineRemoved()
    {
        StopPriceLineRemoved?.Invoke(this, EventArgs.Empty);
    }

    public void RedrawLine(IModel model, int eTakeProfitId)
    {
        var takeProfit = model.TakeProfits.List[eTakeProfitId];
        var targetLine = TargetLines[eTakeProfitId];
        
        //check if targetLine is null or isn't found in the chart
        //redraw it in such case
        if (targetLine.TargetLineObj == null || Chart.FindObject(targetLine.TargetLineObj.Name) == null)
        {
            targetLine.TargetLineObj = Chart.DrawHorizontalLine(TargetLine.TargetLineTag + eTakeProfitId, takeProfit.Price, InputTakeProfitLineColor,
                InputTakeProfitLineWidth, InputTakeProfitLineStyle);
            targetLine.TargetLineObj.IsInteractive = IsTargetLineInteractive(model, eTakeProfitId);
            targetLine.TargetLineObj.IsHidden = model.HideLines;
        }
    }

    // Under Lock TP, no take-profit line can be dragged.
    private static bool IsTargetLineInteractive(IModel model, int index) =>
        !model.TakeProfits.LockedOnStopLoss;

    private void RemoveChartObject(ChartObject chartObject, string tag)
    {
        if (chartObject != null) 
            Chart.RemoveObject(tag);
    }

    #region Resources

    public AdditionalTradeButtons InputAdditionalTradeButtons => _resources.InputAdditionalTradeButtons;

    public event EventHandler TimerEvent
    {
        add => _resources.TimerEvent += value;
        remove => _resources.TimerEvent -= value;
    }

    public Button MakeButton(string text)
    {
        return _resources.MakeButton(text);
    }

    public void Print(object obj)
    {
        _resources.Print(obj);
    }

    public CustomStyle CustomStyle => _resources.CustomStyle;
    public Color InputTradeButtonColor => _resources.InputTradeButtonColor;
    public IAccount Account => _resources.Account;

    public Chart Chart => _resources.Chart;
    public Symbol Symbol => _resources.Symbol;
    public IServer Server => _resources.Server;
    public bool InputHideEntryLineForInstantOrders => _resources.InputHideEntryLineForInstantOrders;

    public Color InputEntryLineColor => _resources.InputEntryLineColor;
    public LineStyle InputEntryLineStyle => _resources.InputEntryLineStyle;
    public int InputEntryLineWidth => _resources.InputEntryLineWidth;
    public bool InputShowMainLineLabels => _resources.InputShowMainLineLabels;
    public int IndexForLabelReference => _resources.IndexForLabelReference;

    public Color InputStopLossLineColor => _resources.InputStopLossLineColor;
    public LineStyle InputStopLossLineStyle => _resources.InputStopLossLineStyle;
    public int InputStopLossLineWidth => _resources.InputStopLossLineWidth;
    public Color InputTakeProfitLineColor => _resources.InputTakeProfitLineColor;
    public LineStyle InputTakeProfitLineStyle => _resources.InputTakeProfitLineStyle;
    public int InputTakeProfitLineWidth => _resources.InputTakeProfitLineWidth;
    public bool InputShowAdditionalStopLossLabel => _resources.InputShowAdditionalStopLossLabel;
    public bool InputShowAdditionalTpLabel => _resources.InputShowAdditionalTpLabel;
    public bool InputShowAdditionalEntryLabel => _resources.InputShowAdditionalEntryLabel;
    public bool InputHideMoneyAndPipsValues => _resources.InputHideMoneyAndPipsValues;
    public Color InputStopLossLabelColor => _resources.InputStopLossLabelColor;

    public Color InputTpLabelColor => _resources.InputTpLabelColor;

    public Color InputStopPriceLabelColor => _resources.InputStopPriceLabelColor;

    public Color InputEntryLabelColor => _resources.InputEntryLabelColor;

    public int InputLabelsFontSize => _resources.InputLabelsFontSize;
    public Color InputStopPriceLineColor => _resources.InputStopPriceLineColor;

    public LineStyle InputStopPriceLineStyle => _resources.InputStopPriceLineStyle;

    public int InputStopPriceLineWidth => _resources.InputStopPriceLineWidth;

    protected virtual void OnEntryLineMoved(ChartLineMovedEventArgs e) => EntryLineMoved?.Invoke(this, e);
    protected virtual void OnTargetLineMoved(TargetLineMovedEventArgs e) => TargetLineMoved?.Invoke(this, e);
    protected virtual void OnStopLineMoved(ChartLineMovedEventArgs e) => StopLossLineMoved?.Invoke(this, e);

    protected virtual void OnEntryLineRemoved()
    {
        EntryLineRemoved?.Invoke(this, EventArgs.Empty);
    }

    protected virtual void OnTargetLineRemoved(TargetLineRemovedEventArgs e)
    {
        TargetLineRemoved?.Invoke(this, e);
    }

    protected virtual void OnStopLineRemoved()
    {
        StopLossLineRemoved?.Invoke(this, EventArgs.Empty);
    }
    
    protected virtual void OnStopPriceLineMoved(ChartLineMovedEventArgs e)
    {
        StopPriceLineMoved?.Invoke(this, e);
    }

    #endregion
}