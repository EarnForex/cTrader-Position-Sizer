using System;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.Robots.Tools;
using PositionSizer.XTextBoxControl.ByTypes;

namespace cAlgo.Robots;

public class TpDistributionPriceChangedEventArgs : EventArgs
{
    public int Id { get; }
    public double Price { get; }
    
    public TpDistributionPriceChangedEventArgs(int id, double price)
    {
        Id = id;
        Price = price;
    }
}

public class TpDistributionPercentageChangedEventArgs : EventArgs
{
    public int Id { get; }
    public double Percentage { get; }
    
    public TpDistributionPercentageChangedEventArgs(int id, double percentage)
    {
        Id = id;
        Percentage = percentage;
    }
}

public interface ITpDistributionResources
{
    Button MakeButton(string text);
    TextBlock MakeTextBlock(string text);
    CustomStyle CustomStyle { get; }
    void TrySaveTextBoxesContent();
}

public class TpDistribution : CustomControl, ITpDistributionResources
{
    public TextBlock NameTpTextBlock { get; init;}
    public Button FillEquidistantButton { get; init; }
    public Button PlaceBeyondMainTpButton { get; init; }
    public Button ShareOrPercentageButton { get; init; }
    
    public event EventHandler FillEquidistantButtonClick;
    public event EventHandler PlaceBeyondMainTpButtonClick;
    public event EventHandler ShareOrPercentageButtonClick;
    // Raised only by what the user types into a row, see UpdateTpRowValues().
    public event EventHandler<TpDistributionPriceChangedEventArgs> PriceChanged;
    public event EventHandler<TpDistributionPercentageChangedEventArgs> PercentageChanged;
    
    private readonly ITpDistributionResources _resources;
    private readonly IModel _model;
    private readonly Grid _grid;
    public readonly List<TpDistributionRow> TpRows = new();

    public TpDistribution(ITpDistributionResources resources, IModel model)
    {
        _resources = resources;
        _model = model;
        //_grid = new Grid(1, 5);
        /*{
            Width = 370
        };*/
        // Left-aligned, like the rows below.
        // A grid stretched wider than its columns gets one more pixel in every column, and the header would not line up with the rows.
        _grid = new Grid(1, 5) { HorizontalAlignment = HorizontalAlignment.Left };

        NameTpTextBlock = MakeTextBlock(Tr.LABEL_TAKEPROFIT_MULTIPLE_DISTANCE);
        FillEquidistantButton = MakeButton("<<");
        FillEquidistantButton.Width = 35;
        FillEquidistantButton.HorizontalAlignment = HorizontalAlignment.Right;
        PlaceBeyondMainTpButton = MakeButton(">>");
        PlaceBeyondMainTpButton.Width = 35;
        PlaceBeyondMainTpButton.HorizontalAlignment = HorizontalAlignment.Right;
        ShareOrPercentageButton = MakeButton(Tr.LABEL_SHARE + ", %");
        //ShareOrPercentageButton.Margin = new Thickness(10, 0, 0, 0);
        ShareOrPercentageButton.Margin = new Thickness(4, 0, 0, 0);
        //ShareOrPercentageButton.Width = 90;
        ShareOrPercentageButton.HorizontalAlignment = HorizontalAlignment.Left;
        
        FillEquidistantButton.Click += OnFillEquidistantButtonOnClick;
        PlaceBeyondMainTpButton.Click += OnPlaceBeyondMainTpButtonOnClick;
        ShareOrPercentageButton.Click += OnShareOrPercentageButtonOnClick;
        IsVisible = model.TakeProfits.List.Count > 1;

        //_grid.Columns[0].SetWidthInPixels(150);
        _grid.Columns[0].SetWidthInPixels(151);
        _grid.AddChild(NameTpTextBlock, 0, 1);
        _grid.Columns[1].SetWidthInPixels(40);
        _grid.AddChild(FillEquidistantButton, 0, 2);
        _grid.Columns[2].SetWidthInPixels(40);
        _grid.AddChild(PlaceBeyondMainTpButton, 0, 3);
        _grid.Columns[3].SetWidthInPixels(40);
        _grid.AddChild(ShareOrPercentageButton, 0, 4);
        _grid.Columns[4].SetWidthToAuto();
        
        AddChild(_grid);
        
        AddTps(model);
    }
    
    public void AddTps(IModel model)
    {
        if (model.TakeProfits.List.Count <= 1)
            return;
        
        for (var i = 0; i < model.TakeProfits.List.Count; i++)
        {
            var takeProfit = model.TakeProfits.List[i];
            
            var nameTextBlock = MakeTextBlock(Tr.LABEL_TAKEPROFIT + " " + (i + 1));
            
            var priceTextBox = new XTextBoxDouble(takeProfit.Price, model.TakeProfits.Decimals);
            priceTextBox.SetCustomStyle(CustomStyle);
            priceTextBox.HorizontalAlignment = HorizontalAlignment.Right;
            priceTextBox.Width = 118;
            
            // A share can have one decimal place (12.5).
            var percentageTextBox = new XTextBoxDouble(takeProfit.Distribution, 0);
            percentageTextBox.UseAdaptiveDecimalPlaces = true;
            percentageTextBox.SyncDisplayFromValue();
            percentageTextBox.Width = 45;
            percentageTextBox.SetCustomStyle(CustomStyle);
            percentageTextBox.ForegroundColor = model.TakeProfits.DistributionAddsUp ? Color.Black : Color.Red;
            // After an edit, the field shows the share as it is kept: from 0 to 100, with one decimal place.
            percentageTextBox.TextUpdatedAndValid += (_, _) => percentageTextBox.SyncDisplayFromValue();
            
            var tpRow = new TpDistributionRow
            {
                Id = i,
                NameTextBlock = nameTextBlock,
                PriceTextBox = priceTextBox,
                PercentageTextBox = percentageTextBox,
                //ShowGridLines = true
            };

            //tpRow.BackgroundColor = Color.LightSlateGray;
            tpRow.HorizontalAlignment = HorizontalAlignment.Left;
            tpRow.AddRow();
            tpRow.AddChild(tpRow.NameTextBlock, 0, 0);
            //tpRow.Columns[0].SetWidthInPixels(150);
            tpRow.Columns[0].SetWidthInPixels(151);
            
            tpRow.AddChild(tpRow.PriceTextBox, 0, 1);
            //tpRow.Columns[1].SetWidthInPixels(120);
            tpRow.Columns[1].SetWidthInPixels(121);
            tpRow.AddChild(tpRow.PercentageTextBox, 0, 2);
            //tpRow.Columns[2].SetWidthInPixels(50);
            tpRow.Columns[2].SetWidthInPixels(51);

            tpRow.PriceTextBox.ValueUpdated += tpRow.PriceTextBoxOnTextUpdatedAndValid;
            tpRow.PriceTextBox.ControlClicked += (_, _) => TrySaveTextBoxesContent(); 
            tpRow.PercentageTextBox.ValueUpdated += tpRow.PercentageTextBoxOnTextUpdatedAndValid;
            tpRow.PercentageTextBox.ControlClicked += (_, _) => TrySaveTextBoxesContent();
            tpRow.PriceChanged += TpRowOnPriceChanged;
            tpRow.PercentageChanged += TpRowOnPercentageChanged;

            _grid.AddRow();
            TpRows.Add(tpRow);
            _grid.AddChild(tpRow, i + 1, 0, 1, 5);
        }
    }
    
    public void UpdateTpRowValues(IModel tradingModel)
    {
        if (tradingModel.LastKnownState.WindowActive != WindowActive.Trading)
            return;
    
        if (tradingModel.TakeProfits.List.Count != TpRows.Count)
            return;
        
        for (var index = 0; index < TpRows.Count; index++)
        {
            var tpDistRow = TpRows[index];
            var takeProfit = tradingModel.TakeProfits.List[index];

            // Set without events.
            if (tpDistRow.PriceTextBox.Value != takeProfit.Price)
                tpDistRow.PriceTextBox.SetValueWithoutTriggeringEvent(takeProfit.Price);

            if (tpDistRow.PercentageTextBox.Value != takeProfit.Distribution)
                tpDistRow.PercentageTextBox.SetValueWithoutTriggeringEvent(takeProfit.Distribution);

            tpDistRow.PercentageTextBox.ForegroundColor = tradingModel.TakeProfits.DistributionAddsUp ? Color.Black : Color.Red;
        }
    }

    private void OnShareOrPercentageButtonOnClick(ButtonClickEventArgs _)
    {
        ShareOrPercentageButtonClick?.Invoke(this, EventArgs.Empty);
    }

    private void OnPlaceBeyondMainTpButtonOnClick(ButtonClickEventArgs _)
    {
        PlaceBeyondMainTpButtonClick?.Invoke(this, EventArgs.Empty);
    }

    private void OnFillEquidistantButtonOnClick(ButtonClickEventArgs _)
    {
        FillEquidistantButtonClick?.Invoke(this, EventArgs.Empty);
    }

    public void ClearEvents()
    {
        FillEquidistantButton.Click -= OnFillEquidistantButtonOnClick;
        PlaceBeyondMainTpButton.Click -= OnPlaceBeyondMainTpButtonOnClick;
        ShareOrPercentageButton.Click -= OnShareOrPercentageButtonOnClick;
    }

    public Button MakeButton(string text) => _resources.MakeButton(text);

    public TextBlock MakeTextBlock(string text) => _resources.MakeTextBlock(text);
    public CustomStyle CustomStyle => _resources.CustomStyle;
    public void TrySaveTextBoxesContent()
    {
        _resources.TrySaveTextBoxesContent();
    }

    private void TpRowOnPriceChanged(object sender, TpDistributionPriceChangedEventArgs e)
    {
        PriceChanged?.Invoke(this, new TpDistributionPriceChangedEventArgs(e.Id, e.Price));
    }
    
    private void TpRowOnPercentageChanged(object sender, TpDistributionPercentageChangedEventArgs e)
    {
        PercentageChanged?.Invoke(this, new TpDistributionPercentageChangedEventArgs(e.Id, e.Percentage));
    }
}

