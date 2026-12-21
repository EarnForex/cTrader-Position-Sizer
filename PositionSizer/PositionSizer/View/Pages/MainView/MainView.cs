using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Loader;
using System.Xml.Linq;
using cAlgo.API;
using cAlgo.API.Internals;
using cAlgo.Robots.Tools;
using PositionSizer.XTextBoxControl.ByTypes;
using PositionSizer.XTextBoxControl.ControlValue;
using static cAlgo.Robots.Tools.BotTools;

namespace cAlgo.Robots;

public class MainView : Button, IMainViewResources
{
    #region PrivateFields

    private readonly Grid _grid;
    private readonly IMainViewResources _resources;
    private readonly Button _longShortButton;
    
    private readonly XTextBoxDoubleNumeric _priceTargetTb;
    private readonly XTextBoxDoubleNumeric _stopLossTb;
    private readonly XTextBoxDoubleNumeric _takeProfitTb;
    private readonly XTextBoxDoubleNumeric _stopLimitPriceTextBox;

    private readonly Button _stopLossSaButton;
    private readonly Button _takeProfitSaButton;
    private readonly SpreadAdjustFieldView _stopLossSpreadAdjust;
    private readonly SpreadAdjustFieldView _takeProfitSpreadAdjust;
    
    private readonly Button _orderTypeButton;
    private readonly Button _hideLinesButton;
    private readonly Button _accountSizeModeButton;
    
    private readonly XTextBoxDouble _commissionTextBox;
    private readonly XTextBoxDouble _accountBalanceTextBox;
    private readonly XTextBoxDouble _riskPercentTextBox;
    private readonly XTextBoxDouble _riskCashTextBox;
    private readonly XTextBoxDouble _rewardCashTextBox;
    private readonly XTextBoxDouble _rewardRiskTextBox;
    private readonly XTextBoxDouble _rewardRiskResultTextBox;
    private readonly XTextBoxString _invalidTpTextBox;
    private readonly XTextBoxDouble _positionSizeTextBox;
    private readonly XTextBoxDouble _riskPercentResultTextBox;
    private readonly XTextBoxDouble _riskCashResultTextBox;
    private readonly XTextBoxDouble _rewardCashResultTextBox;
    
    private int _rowIndex;
    private readonly XTextBoxDouble _showPipValueTextBox;
    private double _pipValueDebugLots = -1;
    private double _pipValueDebugVolume = -1;
    private readonly TextBlock _stopPriceTextBlock;
    private readonly TextBlock _wrongStopPriceValueTextBlock;
    private readonly Grid _atrPeriodAndValueGrid;
    private readonly TextBlock _atrPeriodTextBlock;
    private readonly XTextBoxInt _atrPeriodTextBox;
    private readonly TextBlock _atrStopLossMultiplierTextBlock;
    private readonly XTextBoxDouble _atrStopLossMultiplierTextBox;
    private readonly TextBlock _atrCurrentValueTextBlock;
    private readonly TextBlock _atrTpMultiplierTextBlock;
    private readonly XTextBoxDouble _atrTakeProfitMultiplierTextBox;
    private readonly TextBlock _atrTimeFrameTextBlock;
    private readonly Button _atrTimeFrameButton;
    private readonly Grid _takeProfitGrid;
    private readonly List<TakeProfitRowView> _tpViews = new();
    private readonly TextBlock _riskCurrencyTextBlock;
    private readonly TextBlock _rewardCashTextBlock;
    private readonly TextBlock _rewardRiskTextBlock;
    private readonly Button _takeProfitButton;
    private readonly XTextBoxDouble _tpLockedMultiplierTextBox;
    private readonly Button _quickRisk1Button;
    private readonly Button _quickRisk2Button;
    private readonly Grid _quickRiskGrid;
    private readonly TextBlock _accountSizeAsterisk;
    private readonly Grid _rewardRiskResultGrid;
    private readonly Button _tradeButton;
    private readonly CheckBox _lockTpCheckBox;

    #endregion

    #region EventHandlers

    public event EventHandler TradeButtonClicked;
    public event EventHandler<TradeTypeChangedEventArgs> TradeTypeChanged;
    public event EventHandler<TargetPriceChangedEventArgs> TargetPriceChanged;
    public event EventHandler<StopLossPriceChangedEventArgs> StopLossFieldValueChanged;
    public event EventHandler StopLossDefaultClick;
    public event EventHandler<StopLimitPriceChangedEventArgs> StopLimitPriceChanged; 
    public event EventHandler<TakeProfitPriceChangedEventArgs> TakeProfitPriceChanged;
    public event EventHandler<TakeProfitLevelAddedEventArgs> TakeProfitLevelAdded;
    public event EventHandler<TakeProfitLevelRemovedEventArgs> TakeProfitLevelRemoved;
    public event EventHandler<OrderTypeChangedEventArgs> OrderTypeChanged;
    public event EventHandler<HideLinesClickedEventArgs> HideLinesClicked;
    public event EventHandler<AccountValueTypeChangedEventArgs> AccountSizeModeChanged;
    public event EventHandler<AccountValueChangedEventArgs> AccountValueChanged; 
    public event EventHandler<RiskPercentageChangedEventArgs> RiskPercentageChanged;
    public event EventHandler<RiskCashValueChangedEventArgs> RiskCashValueChanged;
    public event EventHandler<PositionSizeValueChangedEventArgs> PositionSizeValueChanged;
    public event EventHandler PositionMaxSizeClicked;
    public event EventHandler<AtrPeriodChangedEventArgs> AtrPeriodChanged;
    public event EventHandler<AtrStopLossMultiplierChangedEventArgs> AtrStopLossMultiplierChanged;
    public event EventHandler<AtrTakeProfitMultiplierChangedEventArgs> AtrTakeProfitMultiplierChanged;
    public event EventHandler<AtrTimeFrameChangedEventArgs> AtrTimeFrameChanged;
    public event EventHandler<StopLossSpreadAdjustChangedEventArgs> StopLossSpreadAdjustChanged;
    public event EventHandler<TakeProfitSpreadAdjustChangedEventArgs> TakeProfitSpreadAdjustChanged;
    public event EventHandler TakeProfitButtonClick;
    public event EventHandler<TpLockChangedEventArgs> TpLockChanged;
    public event EventHandler<TakeProfitLockedMultiplierChangedEventArgs> TakeProfitLockedMultiplierChanged;
    // The same two for the additional take-profits, each with its own TP button and multiplier field.
    public event EventHandler<TakeProfitButtonClickedEventArgs> AdditionalTakeProfitButtonClick;
    public event EventHandler<TakeProfitMultiplierChangedEventArgs> AdditionalTakeProfitMultiplierChanged;

    #endregion

    public MainView(IMainViewResources resources, IModel model)
    {
        _resources = resources;
        _grid = new Grid();
        this.Content = _grid;
        
        _grid.AddColumns(4);
        Width = 400;
        //Height = 300;
        //_grid.ShowGridLines = true;
        
        //--ROW 0
        //Entry TextBlock (Column 0)
        //(Short, Long) Buttons (Column 1)
        //(Price Target) TextBox (Column 2)

        _tradeButton = MakeButton(Tr.BUTTON_TRADE);
        
        if (InputTradeButtonColor != Color.Transparent)
            _tradeButton.BackgroundColor = InputTradeButtonColor;
        
        _tradeButton.Click += OnTradeButtonClicked;
        
        var entryTextBlock = MakeTextBlock(Tr.LABEL_ENTRY);
        
        _longShortButton = MakeButton(Tr.BUTTON_LONG);

        if (InputLongButtonColor != Color.Transparent)
            _longShortButton.BackgroundColor = InputLongButtonColor;
        
        _longShortButton.Width = 59;
        // No padding, so that the longer translations fit.
        _longShortButton.Padding = 0;
        _longShortButton.HorizontalAlignment = HorizontalAlignment.Right;
        _longShortButton.Click += LongShortButtonOnClick;
        
        _priceTargetTb = MakeTextBoxDoubleNumeric(Symbol.Ask, Symbol.Digits, Symbol.TickSize, TextBoxOnPriceTargetValueUpdated);

        _grid.AddRow();

        switch (InputAdditionalTradeButtons)
        {
            case AdditionalTradeButtons.None:
            case AdditionalTradeButtons.AboveTheEntryLine:
                _grid.AddChild(entryTextBlock, _rowIndex, 0);
                break;
            case AdditionalTradeButtons.MainTab:
            case AdditionalTradeButtons.Both:
                _grid.AddChild(_tradeButton, _rowIndex, 0);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
        
        _grid.AddChild(_longShortButton, _rowIndex, 1);
        _grid.AddChild(_priceTargetTb, _rowIndex, 2);
        
        //--NEW ROW
        //Stop Loss TextBlock (Column 0)
        //Stop Loss TextBox(+-) (Column 2)
        
        _stopLossTb = MakeTextBoxDoubleNumeric(Symbol.Ask, Symbol.Digits, Symbol.TickSize, TextBoxOnStopLossValueUpdated);
        _stopLossTb.ValidationAllowZero = false;

        NewRow();

        //Header spanning cols 0-1: the "Stop Loss" label/button (col 0) plus the SA toggle button (col 1),
        //so the SA button sits immediately to the left of the value field in col 2.
        _stopLossSaButton = MakeSaButton();

        var stopLossHeaderGrid = new Grid(1, 2)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 155
        };
        stopLossHeaderGrid.Columns[0].SetWidthInPixels(125);
        stopLossHeaderGrid.Columns[1].SetWidthInPixels(30);

        if (model.StopLoss.HasDefaultSwitch)
        {
            var stopLossDefaultButton = MakeButton(Tr.LABEL_STOPLOSS);
            stopLossDefaultButton.Width = 123;
            stopLossDefaultButton.Click += OnStopLossDefaultButtonOnClick;
            stopLossHeaderGrid.AddChild(stopLossDefaultButton, 0, 0);
        }
        else
        {
            var stopLossTextBlock = MakeTextBlock(Tr.LABEL_STOPLOSS);
            stopLossHeaderGrid.AddChild(stopLossTextBlock, 0, 0);
        }

        stopLossHeaderGrid.AddChild(_stopLossSaButton, 0, 1);

        _stopLossSpreadAdjust = new SpreadAdjustFieldView(_stopLossSaButton, _stopLossTb, CustomStyle);
        _stopLossSpreadAdjust.EnabledChanged += (_, enabled) =>
        {
            TrySaveTextBoxesContent();
            StopLossSpreadAdjustChanged?.Invoke(this, new StopLossSpreadAdjustChangedEventArgs(enabled));
        };

        _grid.AddChild(stopLossHeaderGrid, _rowIndex, 0, 1, 2);
        _grid.AddChild(_stopLossTb, _rowIndex, 2);
        
        //--NEW ROW
        //(+) TP x [multiplier] (Columns 0-1) | Take Profit TextBox (Column 2) | Lock TP (Column 3)

        var addTakeProfitButton = MakeButton("+");
        addTakeProfitButton.Width = 30;
        addTakeProfitButton.Click += AddTakeProfitButtonOnClick;
        // A netting account has one take-profit, so the button is hidden, see IsNettedAccount.
        addTakeProfitButton.IsVisible = !IsNettedAccount;
        
        _takeProfitButton = MakeButton(Tr.BUTTON_TP + " x");
        _takeProfitButton.Width = 51;
        // No padding, so that the Chinese text fits.
        _takeProfitButton.Padding = 0;

        _tpLockedMultiplierTextBox = MakeTextBoxDouble(model.TakeProfits.LockedMultiplier, 0, TextBoxTpLockedMultiplierChanged);
        _tpLockedMultiplierTextBox.UseAdaptiveDecimalPlaces = true;
        // A multiplier must be above zero, as in MT5 3.17a.
        _tpLockedMultiplierTextBox.ValidationAllowZero = false;
        _tpLockedMultiplierTextBox.ChangeWriteAreaWidth(38);
        _tpLockedMultiplierTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        _tpLockedMultiplierTextBox.TextAlignment = TextAlignment.Center;

        //Append an SA toggle button after the [+][TP x][mult] group so it sits just left of the value field in col 2.
        _takeProfitSaButton = MakeSaButton();

        var takeProfitButtonGrid = new Grid(1, 4)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        takeProfitButtonGrid.Columns[0].SetWidthInPixels(32);
        takeProfitButtonGrid.Columns[1].SetWidthInPixels(53);
        takeProfitButtonGrid.Columns[2].SetWidthInPixels(40);
        takeProfitButtonGrid.Columns[3].SetWidthInPixels(30);
        takeProfitButtonGrid.AddChild(addTakeProfitButton, 0, 0);
        takeProfitButtonGrid.AddChild(_takeProfitButton, 0, 1);
        takeProfitButtonGrid.AddChild(_tpLockedMultiplierTextBox, 0, 2);
        takeProfitButtonGrid.AddChild(_takeProfitSaButton, 0, 3);

        _takeProfitTb = model.TakeProfits.Mode == TargetMode.Pips
            ? MakeTextBoxDoubleNumeric(model.TakeProfits.List[0].Pips, 1, 0.1, TakeProfitTextBoxOnTextUpdatedAndValid)
            : MakeTextBoxDoubleNumeric(model.TakeProfits.List[0].Price, Symbol.Digits, Symbol.TickSize, TakeProfitTextBoxOnTextUpdatedAndValid);
        
        _takeProfitButton.Click += TakeProfitButtonOnClick;
        _lockTpCheckBox = MakeCheckBox(Tr.CHECKBOX_TPLOCKEDONSL);
        _lockTpCheckBox.Checked += _ => TpLockChanged?.Invoke(this, new TpLockChangedEventArgs(true));
        _lockTpCheckBox.Unchecked += _ => TpLockChanged?.Invoke(this, new TpLockChangedEventArgs(false));

        _takeProfitSpreadAdjust = new SpreadAdjustFieldView(_takeProfitSaButton, _takeProfitTb, CustomStyle);
        _takeProfitSpreadAdjust.EnabledChanged += (_, enabled) =>
        {
            TrySaveTextBoxesContent();
            TakeProfitSpreadAdjustChanged?.Invoke(this, new TakeProfitSpreadAdjustChangedEventArgs(enabled));
        };

        // The rows of the additional take-profits.
        // Their first four columns match those of the main take-profit row (takeProfitButtonGrid).
        _takeProfitGrid = new Grid(0, 5)
        {
            HorizontalAlignment = HorizontalAlignment.Left
        };
        _takeProfitGrid.Columns[0].SetWidthInPixels(32);
        _takeProfitGrid.Columns[1].SetWidthInPixels(53);
        _takeProfitGrid.Columns[2].SetWidthInPixels(40);
        _takeProfitGrid.Columns[3].SetWidthInPixels(30);
        _takeProfitGrid.Columns[4].SetWidthInPixels(102);

        NewRow();
        _grid.AddChild(takeProfitButtonGrid, _rowIndex, 0, 1, 2);
        _grid.AddChild(_takeProfitTb, _rowIndex, 2);
        _grid.AddChild(_lockTpCheckBox, _rowIndex, 3);

        NewRow();
        _takeProfitGrid.IsVisible = false;
        _grid.AddChild(_takeProfitGrid, _rowIndex, 0, 1, 4);
        
        var tpView = new TakeProfitRowView(_tpViews.Count, addTakeProfitButton, _takeProfitButton, _takeProfitTb);
        
        _tpViews.Add(tpView);
        
        // AddChild(addTakeProfitButton, _rowIndex, 0);
        // AddChild(takeProfitButton, _rowIndex, 1);
        // AddChild(_takeProfitTextBox.ButtonGrid, _rowIndex, 2);
        
        //--NEW ROW (Only if Stop Limit mode is active)
        //Stop Price TextBlock (Column 0-1)
        //Stop Price TextBox(+-) (Column 2)
        
        _stopPriceTextBlock = MakeTextBlock(Tr.LABEL_STOPPRICE);
        _stopLimitPriceTextBox = MakeTextBoxDoubleNumeric(model.StopLimitPrice, Symbol.Digits, Symbol.TickSize, TextBoxOnStopLimitPriceChanged);
        
        _wrongStopPriceValueTextBlock = MakeTextBlock("(" + Tr.LABEL_WARNING_WRONG_VALUE + ")");
        
        _stopPriceTextBlock.IsVisible = false;
        _stopLimitPriceTextBox.IsVisible = false;
        _wrongStopPriceValueTextBlock.IsVisible = false;
        
        //This row should be invisible at start
        NewRow();
        _grid.AddChild(_stopPriceTextBlock, _rowIndex, 0, 1, 2);
        _grid.AddChild(_stopLimitPriceTextBox, _rowIndex, 2);
        _grid.AddChild(_wrongStopPriceValueTextBlock, _rowIndex, 3);

        if (InputShowAtrOptions)
        {
            //THE ATR ROWS Can be disabled if not checked
            //--NEW ROW (ATR Period [ Value ] SL Multiplier [ Value ] SA CheckBox [ Value ])
        
            _atrPeriodTextBlock = MakeTextBlock(Tr.LABEL_ATR_PERIOD);
            _atrPeriodTextBlock.Width = 58;
            _atrPeriodTextBox = new XTextBoxInt(model.Period);
            _atrPeriodTextBox = MakeTextBoxInt(model.Period, TextBoxAtrPeriodChanged);
            _atrPeriodTextBox.ChangeWriteAreaWidth(25);

            _atrPeriodAndValueGrid = new Grid(1, 2)
            {
                //ShowGridLines = true,
                //BackgroundColor = Color.Red,
                Width = 85,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
        
            _atrPeriodAndValueGrid.Columns[0].SetWidthInPixels(55);
            _atrPeriodAndValueGrid.Columns[1].SetWidthInPixels(26);
        
            _atrPeriodAndValueGrid.AddChild(_atrPeriodTextBlock, 0, 0);
            _atrPeriodAndValueGrid.AddChild(_atrPeriodTextBox, 0, 1);
        
            _atrStopLossMultiplierTextBlock = MakeTextBlock(Tr.LABEL_ATR_SL_MULTIPLIER + ":");
            _atrStopLossMultiplierTextBox = MakeTextBoxDouble(model.StopLossMultiplier, 2, TextBoxAtrStopLossMultiplierChanged);
            _atrStopLossMultiplierTextBox.HorizontalAlignment = HorizontalAlignment.Left;
            _atrStopLossMultiplierTextBox.ChangeWriteAreaWidth(40);
            
            _grid.Columns[2].SetWidthInPixels(20);
        
            NewRow();
            _grid.AddChild(_atrPeriodAndValueGrid, _rowIndex, 0, 1, 2);
            _grid.AddChild(_atrStopLossMultiplierTextBlock, _rowIndex, 1);
            _grid.AddChild(_atrStopLossMultiplierTextBox, _rowIndex, 2);
        
            //--NEW ROW (ATR = Current Value) TP Multiplier [ Value ])
            _atrCurrentValueTextBlock = MakeTextBlock(Tr.LABEL_ATR_VALUE + " = 0.0000");
            _atrTpMultiplierTextBlock = MakeTextBlock(Tr.LABEL_ATR_TP_MULTIPLIER + ":");
            _atrTakeProfitMultiplierTextBox = MakeTextBoxDouble(model.TakeProfitMultiplier, 2, TextBoxAtrTakeProfitMultiplierChanged);
            _atrTakeProfitMultiplierTextBox.ChangeWriteAreaWidth(40);
            _atrTakeProfitMultiplierTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        
            NewRow();
            _grid.AddChild(_atrCurrentValueTextBlock, _rowIndex, 0, 1, 2);
            _grid.AddChild(_atrTpMultiplierTextBlock, _rowIndex, 1);
            _grid.AddChild(_atrTakeProfitMultiplierTextBox, _rowIndex, 2);
        
            //--NEW ROW (ATR Timeframe [TimeFrame Button])
            _atrTimeFrameTextBlock = MakeTextBlock(Tr.LABEL_ATR_TIMEFRAME);
            _atrTimeFrameButton = MakeButton(Tr.BUTTON_ATR_PERIOD_CURRENT);
            _atrTimeFrameButton.Click += AtrTimeFrameButtonOnClick;
        
            NewRow();
            _grid.AddChild(_atrTimeFrameTextBlock, _rowIndex, 0, 1, 2);
            _grid.AddChild(_atrTimeFrameButton, _rowIndex, 2);
        }
            
        //--NEW ROW
        //Order Type TextBlock (Column 0)
        //Order Type Button (Column 2)
        //Hide Lines Button (Column 3)
        
        var orderTypeTextBlock = MakeTextBlock(Tr.LABEL_ORDER_TYPE);
        _orderTypeButton = MakeButton("Market");
        _orderTypeButton.Click += OrderTypeButtonOnClick;
        
        _hideLinesButton = MakeButton(Tr.BUTTON_HIDE_LINES);
        _hideLinesButton.Click += OnHideLinesClicked;

        NewRow();
        _grid.AddChild(orderTypeTextBlock, _rowIndex, 0, 1, 2);
        _grid.AddChild(_orderTypeButton, _rowIndex, 2);
        _grid.AddChild(_hideLinesButton, _rowIndex, 3);
        
        //--NEW ROW
        //Commission TextBlock (Column 0-2)
        //Commission TextBox (read-only) (Column 3)
        
        var commissionTextBlock = MakeTextBlock(Tr.LABEL_COSTS_COMMISSION);
        _commissionTextBox = new XTextBoxDouble(Symbol.Commission, 2);
        _commissionTextBox.SetCustomStyle(CustomStyle);
        _commissionTextBox.IsReadOnly = true;

        NewRow();
        _grid.AddChild(commissionTextBlock, _rowIndex, 0, 1, 3);
        _grid.AddChild(_commissionTextBox, _rowIndex, 3);
        
        //--NEW ROW
        //Account Balance Button (Column 0-1)
        //Account Balance TextBox (Column 2-3)

        if (!InputHideAccountSize)
        {
            var accSizeWrapPanel = new WrapPanel();
            
            _accountSizeModeButton = MakeButton(string.Empty);
            _accountSizeModeButton.Click += OnAccountSizeModeChanged;

            _accountBalanceTextBox = MakeTextBoxDouble(9000.00, 2, OnAccountValueChanged);
            // Typing 0 switches the custom balance off, as in MT5.
            // The field then shows the actual account size, hence the re-sync after a valid edit.
            _accountBalanceTextBox.ValidationAllowZero = true;
            _accountBalanceTextBox.TextUpdatedAndValid += (_, _) => _accountBalanceTextBox.SyncDisplayFromValue();

            _accountSizeAsterisk = MakeTextBlock("*");
            _accountSizeAsterisk.FontWeight = FontWeight.Bold;
            _accountSizeAsterisk.FontSize = 12;
            _accountSizeAsterisk.IsVisible = GetAsteriskVisibility(model);
            
            accSizeWrapPanel.AddChild(_accountBalanceTextBox);
            accSizeWrapPanel.AddChild(_accountSizeAsterisk);

            NewRow();
            _grid.AddChild(_accountSizeModeButton, _rowIndex, 0, 1, 2);
            _grid.AddChild(accSizeWrapPanel, _rowIndex, 2, 1, 3);   
        }
        
        //--NEW ROW
        //Input TextBlock (Column 2)
        //Result TextBlock (Column 3)
        
        var inputTextBlock = MakeTextBlock(Tr.LABEL_INPUT);
        var resultTextBlock = MakeTextBlock(Tr.LABEL_RESULT);

        NewRow();
        _grid.AddChild(inputTextBlock, _rowIndex, 2);
        _grid.AddChild(resultTextBlock, _rowIndex, 3);
        
        //--NEW ROW
        //Risk % TextBlock (Column 0-1)
        //Risk % TextBox (Column 2)

        var riskTextBlock = MakeTextBlock(Tr.LABEL_RISK + " %");

        _quickRiskGrid = new Grid(1, 1);
        _quickRiskGrid.AddChild(riskTextBlock, 0, 0);
        
        if (InputQuickRisk1Pct != 0)
        {
            _quickRiskGrid.AddColumn();
            _quickRisk1Button = MakeButton(InputQuickRisk1Pct.ToString(CultureInfo.InvariantCulture));
            _quickRisk1Button.Click += args =>
            {
                TrySaveTextBoxesContent();
                _riskPercentTextBox.Value = InputQuickRisk1Pct;
                RiskPercentageChanged?.Invoke(this, new RiskPercentageChangedEventArgs(InputQuickRisk1Pct));
            };
            _quickRiskGrid.AddChild(_quickRisk1Button, 0, 1);
        }

        if (InputQuickRisk2Pct != 0)
        {
            _quickRiskGrid.AddColumn();
            _quickRisk2Button = MakeButton(InputQuickRisk2Pct.ToString(CultureInfo.InvariantCulture));
            _quickRisk2Button.Click += args =>
            {
                TrySaveTextBoxesContent();
                _riskPercentTextBox.Value = InputQuickRisk2Pct;
                RiskPercentageChanged?.Invoke(this, new RiskPercentageChangedEventArgs(InputQuickRisk2Pct));
            };
            _quickRiskGrid.AddChild(_quickRisk2Button, 0, _quickRiskGrid.Columns.Count - 1);
        }
        
        _riskPercentTextBox = MakeTextBoxDouble(model.TradeSize.RiskPercentage, 2, RiskPercentTextBoxOnValueChanged);
        
        _riskPercentResultTextBox = MakeTextBoxDouble(model.TradeSize.RiskPercentage, 2, RiskPercentTextBoxOnValueChanged);
        _riskPercentResultTextBox.IsReadOnly = true;

        NewRow();
        _grid.AddChild(_quickRiskGrid, _rowIndex, 0, 1, 2);
        _grid.AddChild(_riskPercentTextBox, _rowIndex, 2);
        _grid.AddChild(_riskPercentResultTextBox, _rowIndex, 3);

        if (!InputHideMoneyAndPipsValues)
        {
            //--NEW ROW
            //Risk (USD) TextBlock (Column 0-1)
            //Risk (USD) TextBox (Column 2)
        
            _riskCurrencyTextBlock = MakeTextBlock(Tr.LABEL_RISK + " (" + Account.Asset.Name + ")");
            _riskCashTextBox = MakeTextBoxDouble(model.TradeSize.RiskInCurrency, 2, RiskCashTextBoxOnTextChanged);
        
            _riskCashResultTextBox = MakeTextBoxDouble(model.TradeSize.RiskInCurrency, 2, RiskCashTextBoxOnTextChanged);
            _riskCashResultTextBox.IsReadOnly = true;

            NewRow();
            _grid.AddChild(_riskCurrencyTextBlock, _rowIndex, 0, 1, 2);
            _grid.AddChild(_riskCashTextBox, _rowIndex, 2);
            _grid.AddChild(_riskCashResultTextBox, _rowIndex, 3);

            //--NEW ROW
            //Reward (USD) TextBlock (Column 0-1)
            //Reward (USD) TextBox (Column 2)
        
            _rewardCashTextBlock = MakeTextBlock(Tr.LABEL_REWARD + " (" + Account.Asset.Name + ")");
            _rewardCashTextBox = new XTextBoxDouble(model.TradeSize.RewardInCurrency, 2);
            _rewardCashTextBox.SetCustomStyle(CustomStyle);
            _rewardCashTextBox.IsReadOnly = true;

            _rewardCashResultTextBox = new XTextBoxDouble(model.TradeSize.RewardInCurrency, 2);
            _rewardCashResultTextBox.SetCustomStyle(CustomStyle);
            _rewardCashResultTextBox.IsReadOnly = true;

            NewRow();
            _grid.AddChild(_rewardCashTextBlock, _rowIndex, 0, 1, 2);
            _grid.AddChild(_rewardCashTextBox, _rowIndex, 2);
            _grid.AddChild(_rewardCashResultTextBox, _rowIndex, 3);
        }
        
        //--NEW ROW
        //Reward/Risk TextBlock (Column 0-1)
        //Reward/Risk TextBox (Column 3)

        _rewardRiskTextBlock = MakeTextBlock(Tr.LABEL_REWARD_RISK);
        
        _rewardRiskTextBox = new XTextBoxDouble(model.TradeSize.RewardRiskRatio, 2);
        _rewardRiskTextBox.SetCustomStyle(CustomStyle);
        _rewardRiskTextBox.IsReadOnly = true;
        _rewardRiskTextBox.IsVisible = false;

        _rewardRiskResultGrid = new Grid(2, 1);
        
        _rewardRiskResultTextBox = new XTextBoxDouble(model.TradeSize.RewardRiskRatioResult, 2);
        _rewardRiskResultTextBox.SetCustomStyle(CustomStyle);
        _rewardRiskResultTextBox.IsReadOnly = true;

        _invalidTpTextBox = MakeTextBoxString(Tr.LABEL_WARNING_INVALID_TP, (_, _) => { });
        _invalidTpTextBox.IsReadOnly = true;
        _invalidTpTextBox.ForegroundColor = Color.Red;
        
        _rewardRiskResultGrid.AddChild(_rewardRiskResultTextBox, 0, 0);
        _rewardRiskResultGrid.AddChild(_invalidTpTextBox, 1, 0);

        NewRow();
        _grid.AddChild(_rewardRiskTextBlock, _rowIndex, 0, 1, 2);
        _grid.AddChild(_rewardRiskTextBox, _rowIndex, 2);
        _grid.AddChild(_rewardRiskResultGrid, _rowIndex, 3);
        
        //--NEW ROW
        //Position Size TextBlock (Column 0-1)
        //Position Size TextBox (Column 3)
        NewRow();

        if (InputShowMaxPositionSizeButton)
        {
            var maxPositionSizeButton = MakeButton(Tr.BUTTON_MAX_PS);
            maxPositionSizeButton.Width = 100;

            NewRow();
            _grid.AddChild(maxPositionSizeButton, _rowIndex, 2);
            
            maxPositionSizeButton.Click += args =>
            {
                TrySaveTextBoxesContent();
                PositionMaxSizeClicked?.Invoke(this, EventArgs.Empty);
            };
        }
        
        var positionSizeTextBlock = MakeTextBlock(Tr.LABEL_POSITION_SIZE);
        _positionSizeTextBox = MakeTextBoxDouble(
            defaultValue: model.TradeSize.Lots,
            // The decimal places of the volume step.
            digits: model.LotsDigits(),
            valueUpdatedHandler: PositionSizeTextBoxOnTextChanged);
        // A typed size is brought into the broker's limits and onto the volume step (Model.UpdateWithTradeSizeLots).
        // After an edit, the field shows the size as it is used.
        _positionSizeTextBox.TextUpdatedAndValid += (_, _) => _positionSizeTextBox.SyncDisplayFromValue();
        
        _grid.AddChild(positionSizeTextBlock, _rowIndex, 0, 1, 2);
        _grid.AddChild(_positionSizeTextBox, _rowIndex, 3);
        
        //--NEW ROW
        //Show Pip Value

        if (InputShowPipValue)
        {
            var showPipValueTextBlock = MakeTextBlock(Tr.LABEL_POINT_VALUE + ", " + Account.Asset.Name);
            
            _showPipValueTextBox = new XTextBoxDouble(0.00, Account.Asset.Digits);
            _showPipValueTextBox.UseAdaptiveDecimalPlaces = true;
            _showPipValueTextBox.SetCustomStyle(CustomStyle);
            _showPipValueTextBox.IsReadOnly = true;
        
            NewRow();
            _grid.AddChild(showPipValueTextBlock, _rowIndex, 0, 1, 2);
            _grid.AddChild(_showPipValueTextBox, _rowIndex, 3);   
        }
        
        //--NEW ROW
        //www.earnforex.com TextBlock (Column 0)
        
        var earnForexTextBlock = MakeTextBlock("www.earnforex.com");
        earnForexTextBlock.FontSize = 10;
        earnForexTextBlock.ForegroundColor = InputDarkMode ? Color.LightGreen : Color.Green;

        NewRow();
        _grid.AddChild(earnForexTextBlock, _rowIndex, 0, 1, 2);

        // The button of the Costs side panel, at the right of the row of the website address.
        _grid.AddChild(MakeCostsButton(WindowActive.Main), _rowIndex, 2, 1, 2);
        
        for (int i = 0; i < _rowIndex; i++)
        {
            _grid.Rows[i].SetHeightToAuto();
        }
        
        _grid.Columns[0].SetWidthInPixels(85);
        _grid.Columns[1].SetWidthInPixels(70);
        _grid.Columns[2].SetWidthInPixels(102);
    }

    private void OnStopLossDefaultButtonOnClick(ButtonClickEventArgs args)
    {
        TrySaveTextBoxesContent();
        StopLossDefaultClick?.Invoke(this, EventArgs.Empty);
    }

    private void OnTradeButtonClicked(ButtonClickEventArgs obj)
    {
        TrySaveTextBoxesContent();
        TradeButtonClicked?.Invoke(this, EventArgs.Empty);
    }

    private void NewRow()
    {
        _rowIndex++;
        _grid.AddRow();
    }

    private void TakeProfitButtonOnClick(ButtonClickEventArgs obj)
    {
        TrySaveTextBoxesContent();
        
        TakeProfitButtonClick?.Invoke(this, EventArgs.Empty);
    }

    private void TextBoxTpLockedMultiplierChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        TakeProfitLockedMultiplierChanged?.Invoke(this, new TakeProfitLockedMultiplierChangedEventArgs(e.Value));
    }

    private void TakeProfitTextBoxOnTextUpdatedAndValid(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        TakeProfitPriceChanged?.Invoke(this, new TakeProfitPriceChangedEventArgs(0, e.Value));
    }

    /// <summary>
    /// Whether the account is a netting one.
    /// It has one take-profit, so the "+" button is not shown, see PositionSizer.KeepOneTakeProfitOnNettedAccount().
    /// </summary>
    private bool IsNettedAccount => Account.AccountType == AccountType.Netted;

    private void AddTakeProfitButtonOnClick(ButtonClickEventArgs obj)
    {
        // The button is hidden on a netting account; a click does nothing anyway.
        if (IsNettedAccount)
            return;

        TrySaveTextBoxesContent();
        AddTakeProfitLevel();
    }

    private void AddTakeProfitLevel(bool triggerAlert = true)
    {
        // A new row inside _takeProfitGrid, with its controls under those of the main take-profit:
        // "X", which removes the row, at column 0
        // the "TP x" button of this take-profit at column 1
        // its multiplier at column 2
        // the take-profit itself at column 4

        var removeButton = MakeButton("X");
        removeButton.Width = 30;
        removeButton.Click += RemoveTakeProfitButtonOnClick;

        // Zero-based, like the take-profits of the model: the main one is number 0.
        var id = _tpViews.Count;

        var takeProfitButton = MakeButton(Tr.BUTTON_TP + " x");
        takeProfitButton.Width = 51;
        // No padding, as for the main TP button.
        takeProfitButton.Padding = 0;
        takeProfitButton.Click += _ =>
        {
            // A multiplier that is still being typed counts.
            TrySaveTextBoxesContent();
            AdditionalTakeProfitButtonClick?.Invoke(this, new TakeProfitButtonClickedEventArgs(id));
        };

        // Like the multiplier field of the main take-profit.
        // Its value comes with Update().
        var multiplierTextBox = MakeTextBoxDouble(1, 0,
            (_, args) => AdditionalTakeProfitMultiplierChanged?.Invoke(this, new TakeProfitMultiplierChangedEventArgs(id, args.Value)));
        multiplierTextBox.UseAdaptiveDecimalPlaces = true;
        // Zero means "no multiplier of its own": the take-profit follows the main multiplier again.
        // The field then shows the main multiplier times its number, hence the re-sync after a valid edit.
        multiplierTextBox.TextUpdatedAndValid += (_, _) => multiplierTextBox.SyncDisplayFromValue();
        multiplierTextBox.ChangeWriteAreaWidth(38);
        multiplierTextBox.HorizontalAlignment = HorizontalAlignment.Left;
        multiplierTextBox.TextAlignment = TextAlignment.Center;

        var takeProfitTextBox = new XTextBoxDoubleNumeric(0, Symbol.Digits, Symbol.TickSize);
        takeProfitTextBox.SetCustomStyle(CustomStyle);
        // The other boxes with +/- buttons get this in MakeTextBoxDoubleNumeric().
        takeProfitTextBox.StepMultiplier = KeyStepMultiplier;

        var row = _takeProfitGrid.Rows.Count;

        var tpView = new TakeProfitRowView(id, removeButton, takeProfitButton, takeProfitTextBox)
        {
            MultiplierTextBox = multiplierTextBox
        };

        tpView.TakeProfitValueChanged += (sender, args) =>
            TakeProfitPriceChanged?.Invoke(this, new TakeProfitPriceChangedEventArgs(args.Id, args.Value));

        tpView.TakeProfitControlClicked += (sender, args) => TrySaveTextBoxesContent();

        _tpViews.Add(tpView);

        if (_tpViews.Count > 1)
        {
            if (_tpViews[^2].RemoveButton.Text == "X")
                _tpViews[^2].RemoveButton.IsVisible = false;
        }

        _takeProfitGrid.AddRow();
        _takeProfitGrid.AddChild(removeButton, row, 0);
        _takeProfitGrid.AddChild(takeProfitButton, row, 1);
        _takeProfitGrid.AddChild(multiplierTextBox, row, 2);
        _takeProfitGrid.AddChild(takeProfitTextBox, row, 4);
        _takeProfitGrid.IsVisible = true;

        if (triggerAlert)
            TakeProfitLevelAdded?.Invoke(this, new TakeProfitLevelAddedEventArgs());
    }

    private void RemoveTakeProfitButtonOnClick(ButtonClickEventArgs obj)
    {
        TrySaveTextBoxesContent();
        RemoveTakeProfitLevel();
    }

    private void RemoveTakeProfitLevel(bool triggerAlert = true)
    {
        _tpViews[^1].RemoveButton.Click -= RemoveTakeProfitButtonOnClick;
        _takeProfitGrid.RemoveChild(_tpViews[^1].RemoveButton);
        _takeProfitGrid.RemoveChild(_tpViews[^1].TakeProfitNTextBlock);

        if (_tpViews[^1].MultiplierTextBox != null)
            _takeProfitGrid.RemoveChild(_tpViews[^1].MultiplierTextBox);

        _takeProfitGrid.RemoveChild(_tpViews[^1].TakeProfitTextBox);
        _tpViews.RemoveAt(_tpViews.Count - 1);
        _takeProfitGrid.RemoveRowAt(_takeProfitGrid.Rows.Count - 1);
        _takeProfitGrid.IsVisible = _takeProfitGrid.Rows.Count > 0;

        // The last row gets its button back: the "X" of an additional take-profit or the "+" of the main one.
        if (_tpViews.Count > 0)
            _tpViews[^1].RemoveButton.IsVisible = _tpViews.Count > 1 || !IsNettedAccount;

        if (triggerAlert)
            TakeProfitLevelRemoved?.Invoke(this, new TakeProfitLevelRemovedEventArgs());
    }

    private void AtrTimeFrameButtonOnClick(ButtonClickEventArgs obj)
    {
        TrySaveTextBoxesContent();
        AtrTimeFrameChanged?.Invoke(this, new AtrTimeFrameChangedEventArgs(_atrTimeFrameButton.Text));
    }

    private void TextBoxAtrTakeProfitMultiplierChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        AtrTakeProfitMultiplierChanged?.Invoke(this, new AtrTakeProfitMultiplierChangedEventArgs(e.Value));
    }
    
    public void UpdateAtrTimeFrame(IModel model)
    {
        _atrTimeFrameButton.Text = model.GetTimeFrameShortName();
    }

    public void UpdateAtrValue(IModel model, Symbol symbol)
    {
        _atrCurrentValueTextBlock.Text = $"{Tr.LABEL_ATR_VALUE} = {model.GetAtrPips().ToString($"0.{new string('0', 2)}")}";
    }

    private void TextBoxAtrStopLossMultiplierChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        if (e.Value < 0)
            return;
        
        AtrStopLossMultiplierChanged?.Invoke(this, new AtrStopLossMultiplierChangedEventArgs(e.Value));
    }
    
    private void TextBoxAtrPeriodChanged(object sender, ControlValueUpdatedEventArgs<int> e)
    {
        if (e.Value < 1)
            return;
        
        AtrPeriodChanged?.Invoke(this, new AtrPeriodChangedEventArgs(e.Value));
    }
    
    private void PositionSizeTextBoxOnTextChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        PositionSizeValueChanged?.Invoke(this, new PositionSizeValueChangedEventArgs(e.Value));
    }
    
    private void RiskCashTextBoxOnTextChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        RiskCashValueChanged?.Invoke(this, new RiskCashValueChangedEventArgs(e.Value));
    }
    
    private void RiskPercentTextBoxOnValueChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        RiskPercentageChanged?.Invoke(this, new RiskPercentageChangedEventArgs(e.Value));
    }
    
    private void OnAccountValueChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        AccountValueChanged?.Invoke(this, new AccountValueChangedEventArgs(e.Value));
    }

    private void OnAccountSizeModeChanged(ButtonClickEventArgs obj)
    {
        TrySaveTextBoxesContent();
        //options are Equity, Balance, Balance CPR
        if (_accountSizeModeButton.Text == AccountSizeModeText(AccountSizeMode.Equity))
            AccountSizeModeChanged?.Invoke(this, new AccountValueTypeChangedEventArgs(AccountSizeMode.Balance));
        else if (_accountSizeModeButton.Text == AccountSizeModeText(AccountSizeMode.Balance))
            AccountSizeModeChanged?.Invoke(this, new AccountValueTypeChangedEventArgs(AccountSizeMode.BalanceCpr));
        else
            AccountSizeModeChanged?.Invoke(this, new AccountValueTypeChangedEventArgs(AccountSizeMode.Equity));
    }

    private void OnHideLinesClicked(ButtonClickEventArgs obj)
    {
        TrySaveTextBoxesContent();
        ChangeLinesStatus();
    }

    public void ChangeLinesStatus()
    {
        if (_hideLinesButton.Text == Tr.BUTTON_HIDE_LINES)
        {
            _hideLinesButton.Text = Tr.BUTTON_SHOW_LINES;
            HideLinesClicked?.Invoke(this, new HideLinesClickedEventArgs(true));
        }
        else
        {
            _hideLinesButton.Text = Tr.BUTTON_HIDE_LINES;
            HideLinesClicked?.Invoke(this, new HideLinesClickedEventArgs(false));
        }
    }

    private void OrderTypeButtonOnClick(ButtonClickEventArgs obj)
    {
        TrySaveTextBoxesContent();
        ChangeOrderType();
    }

    public void ChangeOrderType()
    {
        //Options are Market, Pending, Stop Limit, in that order
        if (_orderTypeButton.Text == Tr.BUTTON_ORDER_TYPE_INSTANT)
        {
            _orderTypeButton.Text = Tr.BUTTON_ORDER_TYPE_PENDING;
            OrderTypeChanged?.Invoke(this, new OrderTypeChangedEventArgs(OrderType.Pending));
        }
        else if (_orderTypeButton.Text == Tr.BUTTON_ORDER_TYPE_PENDING && !InputDisableStopLimit)
        {
            _orderTypeButton.Text = Tr.BUTTON_ORDER_TYPE_STOPLIMIT;
            OrderTypeChanged?.Invoke(this, new OrderTypeChangedEventArgs(OrderType.StopLimit));
        }
        else
        {
            _orderTypeButton.Text = Tr.BUTTON_ORDER_TYPE_INSTANT;
            OrderTypeChanged?.Invoke(this, new OrderTypeChangedEventArgs(OrderType.Instant));
        }
    }
    
    private void TextBoxOnStopLimitPriceChanged(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        StopLimitPriceChanged?.Invoke(this, new StopLimitPriceChangedEventArgs(e.Value));
    }
    
    private void TextBoxOnStopLossValueUpdated(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        StopLossFieldValueChanged?.Invoke(this, new StopLossPriceChangedEventArgs(e.Value));
    }
    
    private void TextBoxOnPriceTargetValueUpdated(object sender, ControlValueUpdatedEventArgs<double> e)
    {
        TargetPriceChanged?.Invoke(this, new TargetPriceChangedEventArgs(e.Value));
    }

    private void LongShortButtonOnClick(ButtonClickEventArgs obj)
    {
        TrySaveTextBoxesContent();
        ChangeDirection();
    }

    public void ChangeDirection()
    {
        if (_longShortButton.Text == Tr.BUTTON_LONG)
        {
            _longShortButton.Text = Tr.BUTTON_SHORT;
            
            if (InputShortButtonColor != Color.Transparent)
                _longShortButton.BackgroundColor = InputShortButtonColor;
            
            TradeTypeChanged?.Invoke(this, new TradeTypeChangedEventArgs(TradeType.Sell));
        }
        else
        {
            _longShortButton.Text = Tr.BUTTON_LONG;
            
            if (InputLongButtonColor != Color.Transparent)
                _longShortButton.BackgroundColor = InputLongButtonColor;
            
            TradeTypeChanged?.Invoke(this, new TradeTypeChangedEventArgs(TradeType.Buy));
        }
    } 
    
    public void UpdatePriceTarget(IModel model)
    {
        if (model.OrderType == OrderType.Instant)
        {
            _priceTargetTb.ResetProperty(ControlProperty.BackgroundColor);
            _priceTargetTb.Style = CustomStyle.ReadOnlyTextBoxStyle;
            _priceTargetTb.IsReadOnly = true;
        }
        else
        {
            _priceTargetTb.Style = CustomStyle.TextBoxStyle;
            _priceTargetTb.IsReadOnly = false;
        }

        _priceTargetTb.SetValueWithoutTriggeringEvent(model.EntryPrice);
    }

    public void UpdateStopLossFields(IModel model)
    {
        UpdateStopLossPrecision(model);

        _stopLossTb.Value = model.StopLoss.Mode == TargetMode.Price 
            ? model.StopLoss.Price
            : model.StopLoss.Pips;
    }

    private static bool IsAnyTakeProfitInvalid(IModel model)
    {
        foreach (var tp in model.TakeProfits.List)
        {
            // An unset (zero) take-profit is not invalid: its part of the trade is opened without a take-profit.
            if (tp.Price == 0)
                continue;

            if (model.TradeType == TradeType.Buy)
            {
                if (tp.Price < model.EntryPrice)
                    return true;
            }
            else
            {
                if (tp.Price > model.EntryPrice)
                    return true;
            }
        }

        return false;
    }

    public void Update(IModel model)
    {
        UpdateLongShortButton(model);
        UpdatePriceTarget(model);
        UpdateStopLossPrecision(model);
        UpdateTakeProfitPrecision(model);
        UpdateStopLossText(model);
        UpdateTakeProfitView(model);
        UpdateSpreadAdjustFields(model);
        UpdateTakeProfitLockedMultiplierControls(model);
        UpdateRiskRewardSection(model);
        UpdateStopPriceIfNeeded(model);
        UpdateOrderTypeButton(model);
        UpdateHideShowLines(model);
        UpdateAccountValue(model);
        UpdateRiskPercent(model);
        UpdateRiskCash(model);
        UpdateRewardCash(model);
        UpdateRewardRisk(model);
        UpdatePositionSize(model);
        UpdatePipValue(model);
        UpdateAtrControls(model);
        UpdateCommission(model);
    }

    private void UpdateCommission(IModel model)
    {
        _commissionTextBox.SetValueWithoutTriggeringEvent(model.StandardCommission());
    }

    private void UpdateAtrControls(IModel model)
    {
        if (!model.IsAtrModeActive || !InputShowAtrOptions)
            return;
        
        _atrPeriodTextBox.SetValueWithoutTriggeringEvent(model.Period);
        _atrStopLossMultiplierTextBox.SetValueWithoutTriggeringEvent(model.StopLossMultiplier);
        _atrTakeProfitMultiplierTextBox.IsReadOnly = model.TakeProfits.LockedOnStopLoss;
        _atrTakeProfitMultiplierTextBox.SetValueWithoutTriggeringEvent(model.TakeProfitMultiplier);
        _atrTimeFrameButton.Text = model.GetTimeFrameShortName();
        _atrCurrentValueTextBlock.Text = $"{Tr.LABEL_ATR_VALUE} = {model.GetAtrPips().ToString($"0.{new string('0', 2)}")}";
    }

    private void UpdatePipValue(IModel model)
    {
        if (!InputShowPipValue)
            return;

        var lots = model.TradeSize.Lots;
        var volume = model.TradeSize.Volume;
        // When the account currency is the base currency of the symbol, the pip value is at the rate of the stop-loss, as in MT5.
        var pipValueRaw = Symbol.GetPositionPipValue(lots, volume) * model.StopLossRateFactor();

        if (!lots.Is(_pipValueDebugLots, 1e-12) || !volume.Is(_pipValueDebugVolume, 1e-12))
        {
            _pipValueDebugLots = lots;
            _pipValueDebugVolume = volume;

            var tickFormula = Symbol.TickSize > 0
                ? lots * Symbol.TickValue * (Symbol.PipSize / Symbol.TickSize)
                : 0;

            //Print($"[PipValue debug] vol={volume} lots={lots}");
            //Print($"[PipValue debug] AmountRisked@vol={Symbol.AmountRisked(volume, 1)}");
            //Print($"[PipValue debug] AmountRisked@min={Symbol.AmountRisked(Symbol.VolumeInUnitsMin, 1)}");
            //Print($"[PipValue debug] PipValue={Symbol.PipValue} TickValue={Symbol.TickValue}");
            //Print($"[PipValue debug] Tick formula={tickFormula}");
            //Print($"[PipValue debug] GetPositionPipValue raw={pipValueRaw}");
        }

        var pipValue = pipValueRaw;
        if (pipValue > 0)
            pipValue = RoundToSignificant(pipValue, 2, Account.Asset.Digits);

        _showPipValueTextBox.SetValueWithoutTriggeringEvent(pipValue);
    }

    private void UpdatePositionSize(IModel model)
    {
        _positionSizeTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.Lots);
        _positionSizeTextBox.ForegroundColor = model.TradeSize.IsLotsValueInvalid
            ? Color.Red
            : Color.Black;
    }

    private void UpdateRewardRisk(IModel model)
    {
        if (_invalidTpTextBox.IsVisible)
            return;
        
        if (model.TradeSize.RewardRiskRatio.IsNot(model.TradeSize.RewardRiskRatioResult, 0.01) && !model.IsAnyTakeProfitNotSet())
        {
            _rewardRiskTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.RewardRiskRatio);
            _rewardRiskTextBox.IsVisible = true;
        }
        else
        {
            _rewardRiskTextBox.IsVisible = false;
        }
        
        _rewardRiskResultTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.RewardRiskRatioResult);
    }

    private void UpdateRewardCash(IModel model)
    {
        if (InputHideMoneyAndPipsValues)
            return;
        
        _rewardCashTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.RewardInCurrency);
        _rewardCashResultTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.RewardCurrencyResult);
    }

    private void UpdateRiskCash(IModel model)
    {
        if (InputHideMoneyAndPipsValues)
            return;
        
        _riskCashTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.RiskInCurrency);
        _riskCashResultTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.RiskInCurrencyResult);
    }

    private void UpdateRiskPercent(IModel model)
    {
        _riskPercentTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.RiskPercentage);
        _riskPercentResultTextBox.SetValueWithoutTriggeringEvent(model.TradeSize.RiskPercentageResult);
    }

    private void UpdateHideShowLines(IModel model)
    {
        _hideLinesButton.Text = model.HideLines ? Tr.BUTTON_SHOW_LINES : Tr.BUTTON_HIDE_LINES;
    }

    private void UpdateAccountValue(IModel model)
    {
        if (InputHideAccountSize) 
            return;
        
        _accountSizeModeButton.Text = AccountSizeModeText(model.AccountSize.Mode);
        _accountBalanceTextBox.SetValueWithoutTriggeringEvent(model.AccountSize.Value);

        if (model.AccountSize.Mode == AccountSizeMode.Balance)
        {
            _accountBalanceTextBox.IsReadOnly = false;
            _accountBalanceTextBox.ResetProperty(ControlProperty.BackgroundColor);
            _accountBalanceTextBox.Style = CustomStyle.TextBoxStyle;
        }
        else
        {
            _accountBalanceTextBox.IsReadOnly = true;
            _accountBalanceTextBox.ResetProperty(ControlProperty.BackgroundColor);
            _accountBalanceTextBox.Style = CustomStyle.ReadOnlyTextBoxStyle;
        }

        _accountSizeAsterisk.IsVisible = GetAsteriskVisibility(model);
    }

    private bool GetAsteriskVisibility(IModel model)
    {
        var isVisible = false;

        switch (model.AccountSize.Mode)
        {
            case AccountSizeMode.Balance:
            case AccountSizeMode.BalanceCpr:
                isVisible = model.AccountSize.IsCustomBalance;
                break;
            case AccountSizeMode.Equity:
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
        
        if (!model.AccountSize.IsCustomBalance)
        {
            if (model.AccountSize.HasAdditionalFunds) 
                isVisible = true;
        }

        return isVisible;

        /*
         FROM MQL5
         
        switch(sets.AccountButton)
        {
        default:
        case Balance:
        case Balance_minus_Risk:
            if (sets.CustomBalance > 0)
            {
                if (!m_minimized) m_LblAdditionalFundsAsterisk.Show();
                ObjectSetString(ChartID(), m_name + "m_LblAdditionalFundsAsterisk", OBJPROP_TOOLTIP, TRANSLATION_TOOLTIP_ACCOUNT_SIZE_ASTERISK_CUSTOM);
            }
            else
            {
                m_LblAdditionalFundsAsterisk.Hide();
            }
            break;
        case Equity:
            m_LblAdditionalFundsAsterisk.Hide();
            break;
        }
        if (sets.CustomBalance <= 0)
        {
            if (AdditionalFunds != 0)
            {
                if (!m_minimized) m_LblAdditionalFundsAsterisk.Show();
                string tooltip = "";
                if (AdditionalFunds > 0) tooltip = "+" + DoubleToString(AdditionalFunds, 2) + " " + TRANSLATION_TOOLTIP_ACCOUNT_SIZE_ASTERISK_ADD;
                else if (AdditionalFunds < 0) tooltip = DoubleToString(-AdditionalFunds, 2) + " " + TRANSLATION_TOOLTIP_ACCOUNT_SIZE_ASTERISK_SUB;

                ObjectSetString(ChartID(), m_name + "m_LblAdditionalFundsAsterisk", OBJPROP_TOOLTIP, tooltip);
            }
        }
         */
    }

    private void UpdateOrderTypeButton(IModel model)
    {
        _orderTypeButton.Text = OrderTypeText(model.OrderType);
    }

    /// <summary>The text of the order type button in the language of the panel.</summary>
    private static string OrderTypeText(OrderType orderType)
    {
        switch (orderType)
        {
            case OrderType.Pending:
                return Tr.BUTTON_ORDER_TYPE_PENDING;
            case OrderType.StopLimit:
                return Tr.BUTTON_ORDER_TYPE_STOPLIMIT;
            default:
                return Tr.BUTTON_ORDER_TYPE_INSTANT;
        }
    }

    /// <summary>The text of the account size button in the language of the panel.</summary>
    private static string AccountSizeModeText(AccountSizeMode mode)
    {
        switch (mode)
        {
            case AccountSizeMode.Equity:
                return Tr.BUTTON_ACCOUNT_EQUITY;
            case AccountSizeMode.Balance:
                return Tr.BUTTON_ACCOUNT_BALANCE;
            default:
                return Tr.BUTTON_BALANCE_MINUS_CPR;
        }
    }

    private void UpdateStopPriceIfNeeded(IModel model)
    {
        if (model.OrderType == OrderType.StopLimit)
        {
            UpdateStopLimitPrecision(model);

            _stopPriceTextBlock.Text = model.StopLimitMode == TargetMode.Pips
                ? Tr.LABEL_STOPPRICE + " (" + Tr.LABEL_TAKEPROFIT_MULTIPLE_POINTS + ")"
                : Tr.LABEL_STOPPRICE;

            _stopLimitPriceTextBox.SetValueWithoutTriggeringEvent(model.StopLimitMode == TargetMode.Pips
                ? model.StopLimitPips()
                : model.StopLimitPrice);

            _stopPriceTextBlock.IsVisible = true;
            _stopLimitPriceTextBox.IsVisible = true;

            if (model.StopLimitPrice < model.EntryPrice && model.TradeType == TradeType.Buy)
                _wrongStopPriceValueTextBlock.IsVisible = true;
            else if (model.StopLimitPrice > model.EntryPrice && model.TradeType == TradeType.Sell)
                _wrongStopPriceValueTextBlock.IsVisible = true;
            else
                _wrongStopPriceValueTextBlock.IsVisible = false;
        }
        else
        {
            _stopPriceTextBlock.IsVisible = false;
            _stopLimitPriceTextBox.IsVisible = false;
            _wrongStopPriceValueTextBlock.IsVisible = false;
        }
    }

    private void UpdateRiskRewardSection(IModel model)
    {
        // No reward and no reward/risk ratio while a part of the trade has no take-profit (Model.IsAnyTakeProfitNotSet()).
        // "Invalid TP" still comes first.
        var takeProfitNotSet = model.TakeProfits.List[0].Pips == 0 ||
                               (!IsAnyTakeProfitInvalid(model) && model.IsAnyTakeProfitNotSet());

        if (!InputHideMoneyAndPipsValues)
        {
            if (takeProfitNotSet)
            {
                _rewardCashTextBlock.IsVisible = false;
                _rewardCashTextBox.IsVisible = false;
                _rewardCashResultTextBox.IsVisible = false;
            }
            else if (IsAnyTakeProfitInvalid(model))
            {
                _rewardCashTextBlock.IsVisible = false;
                _rewardCashTextBox.IsVisible = false;
                _rewardCashResultTextBox.IsVisible = false;
            }
            else
            {
                _rewardCashTextBlock.IsVisible = true;
                _rewardCashTextBox.IsVisible = true;
                _rewardCashResultTextBox.IsVisible = true;
            }
        }

        if (takeProfitNotSet)
        {
            _rewardRiskTextBlock.IsVisible = false;
            
            _rewardRiskTextBox.IsVisible = false;
            _rewardRiskResultTextBox.IsVisible = false;

            _invalidTpTextBox.IsVisible = false;
        }
        else if (IsAnyTakeProfitInvalid(model))
        {
            _rewardRiskTextBox.IsVisible = false;
            _rewardRiskResultTextBox.IsVisible = false;
            
            _invalidTpTextBox.IsVisible = true;
        }
        else
        {
            _rewardRiskTextBlock.IsVisible = true;
            _rewardRiskResultTextBox.IsVisible = true;
            
            _invalidTpTextBox.IsVisible = false;
        }
    }

    private void UpdateTakeProfitLockedMultiplierControls(IModel model)
    {
        _tpLockedMultiplierTextBox.SetValueWithoutTriggeringEvent(model.TakeProfits.LockedMultiplier);

        _lockTpCheckBox.IsChecked = model.TakeProfits.LockedOnStopLoss;

        var tpReadOnly = model.TakeProfits.LockedOnStopLoss;
        _takeProfitTb.IsReadOnly = tpReadOnly;
        if (_tpViews.Count > 0)
            _tpViews[0].TakeProfitTextBox.IsReadOnly = tpReadOnly;
    }

    private void UpdateTakeProfitView(IModel model)
    {
        if (model.TakeProfits.List.Count != _tpViews.Count)
        {
            //From the model, we need to add or remove rows for the views
            if (model.TakeProfits.List.Count > _tpViews.Count)
            {
                for (var index = _tpViews.Count; index < model.TakeProfits.List.Count; index++)
                {
                    AddTakeProfitLevel(false);
                }
            }
            //from the views, we need to remove rows
            else
            {
                for (var index = model.TakeProfits.List.Count; index < _tpViews.Count; index++)
                {
                    RemoveTakeProfitLevel(false);
                }
            }
        }

        for (var index = 0; index < model.TakeProfits.List.Count; index++)
        {
            var takeProfit = model.TakeProfits.List[index];

            var tpView = _tpViews[index];

            tpView.TakeProfitTextBox.SetValueWithoutTriggeringEvent(model.TakeProfits.Mode == TargetMode.Price
                ? takeProfit.Price
                : takeProfit.Pips);

            // The multiplier of an additional take-profit: its own or the first one times its number (TakeProfits.MultiplierOf()).
            tpView.MultiplierTextBox?.SetValueWithoutTriggeringEvent(model.TakeProfits.MultiplierOf(index));

            // Under Lock TP, the field of an additional take-profit is read-only, like that of the main one.
            if (index > 0)
                tpView.TakeProfitTextBox.IsReadOnly = model.TakeProfits.LockedOnStopLoss;
        }
    }

    private void UpdateStopLossText(IModel model)
    {
        _stopLossTb.SetValueWithoutTriggeringEvent(model.StopLoss.Mode == TargetMode.Price
            ? model.StopLoss.Price
            : model.StopLoss.Pips);
    }

    /// <summary>
    /// Syncs the SA toggle buttons and the read-only, spread-adjusted value shown below each editable field.
    /// The adjusted value is derived from <see cref="IModel.RealStopLossPips"/> / <see cref="IModel.RealTakeProfitPips"/>
    /// (which apply in both ATR and non-ATR modes) and mirrors the editable field's current mode/precision.
    /// For TP, the green row stays hidden when TP pips are zero even if SA is enabled.
    /// </summary>
    private void UpdateSpreadAdjustFields(IModel model)
    {
        _stopLossSpreadAdjust.SyncEnabled(model.StopLossSpreadAdjusted);
        _stopLossSpreadAdjust.SyncAdjustedRowVisible(model.StopLossSpreadAdjusted);
        if (model.StopLossSpreadAdjusted)
        {
            var realPips = model.RealStopLossPips;
            var value = model.StopLoss.Mode == TargetMode.Pips
                ? realPips
                : model.TradeType == TradeType.Buy
                    ? model.EntryPrice - realPips * Symbol.PipSize
                    : model.EntryPrice + realPips * Symbol.PipSize;

            _stopLossSpreadAdjust.SetAdjustedValue(value, _stopLossTb.Digits, _stopLossTb.ChangeByFactor);
        }

        _takeProfitSpreadAdjust.SyncEnabled(model.TakeProfitSpreadAdjusted);

        //No spread-adjusted TP to show when TP is zero, even if SA is enabled.
        var showTpAdjustedRow = model.TakeProfitSpreadAdjusted && model.TakeProfits.List[0].Pips != 0;
        _takeProfitSpreadAdjust.SyncAdjustedRowVisible(showTpAdjustedRow);
        if (showTpAdjustedRow)
        {
            var realPips = model.RealTakeProfitPips(0);
            var value = model.TakeProfits.Mode == TargetMode.Pips
                ? realPips
                : model.TradeType == TradeType.Buy
                    ? model.EntryPrice + realPips * Symbol.PipSize
                    : model.EntryPrice - realPips * Symbol.PipSize;

            _takeProfitSpreadAdjust.SetAdjustedValue(value, _takeProfitTb.Digits, _takeProfitTb.ChangeByFactor);
        }
    }

    private void UpdateTakeProfitPrecision(IModel model)
    {
        if (model.TakeProfits.Mode == TargetMode.Pips)
        {
            var changeByFactor = Symbol.TickSize / Symbol.PipSize;
            var digits = CountDecimals(changeByFactor);
            
            _takeProfitTb.Digits = digits;
            _takeProfitTb.ChangeByFactor = changeByFactor;
            
            _tpViews.ForEach(view =>
            {
                view.TakeProfitTextBox.Digits = digits;
                view.TakeProfitTextBox.ChangeByFactor = changeByFactor;
            });
        }
        else
        {
            _takeProfitTb.Digits = Symbol.Digits;
            _takeProfitTb.ChangeByFactor = Symbol.TickSize;
            _tpViews.ForEach(view =>
            {
                view.TakeProfitTextBox.Digits = Symbol.Digits;
                view.TakeProfitTextBox.ChangeByFactor = Symbol.TickSize;
            });
        }
    }

    private void UpdateStopLossPrecision(IModel model)
    {
        if (model.StopLoss.Mode == TargetMode.Pips)
        {
            var changeByFactor = Symbol.TickSize / Symbol.PipSize;
            
            _stopLossTb.Digits = CountDecimals(changeByFactor);
            _stopLossTb.ChangeByFactor = changeByFactor;
        }
        else
        {
            _stopLossTb.Digits = Symbol.Digits;
            _stopLossTb.ChangeByFactor = Symbol.TickSize;
        }
    }

    private void UpdateStopLimitPrecision(IModel model)
    {
        if (model.StopLimitMode == TargetMode.Pips)
        {
            var changeByFactor = Symbol.TickSize / Symbol.PipSize;

            _stopLimitPriceTextBox.Digits = CountDecimals(changeByFactor);
            _stopLimitPriceTextBox.ChangeByFactor = changeByFactor;
        }
        else
        {
            _stopLimitPriceTextBox.Digits = Symbol.Digits;
            _stopLimitPriceTextBox.ChangeByFactor = Symbol.TickSize;
        }
    }

    private void UpdateLongShortButton(IModel model)
    {
        _longShortButton.Text = model.TradeType == TradeType.Buy ? Tr.BUTTON_LONG : Tr.BUTTON_SHORT;
    }

    public void TrySaveTextBoxesContent()
    {
        _tpLockedMultiplierTextBox.TryValidateText();
        _tpViews.ForEach(x => x.MultiplierTextBox?.TryValidateText());
        _takeProfitTb.TryValidateText();
        _tpViews.ForEach(x => x.TakeProfitTextBox.TryValidateText());
        _stopLossTb.TryValidateText();
        _priceTargetTb.TryValidateText();
        _stopLimitPriceTextBox.TryValidateText();

        if (InputShowAtrOptions)
        {
            _atrPeriodTextBox.TryValidateText();
            _atrStopLossMultiplierTextBox.TryValidateText();
            _atrTakeProfitMultiplierTextBox.TryValidateText();
        }
        
        if (!InputHideAccountSize)
            _accountBalanceTextBox.TryValidateText();
        
        _riskPercentTextBox.TryValidateText();

        if (!InputHideMoneyAndPipsValues)
            _riskCashTextBox.TryValidateText();
        
        _positionSizeTextBox.TryValidateText();
    }

    private Button MakeSaButton()
    {
        var button = MakeButton(Tr.CHECKBOX_ATR_SA);
        button.Width = 26;
        button.FontSize = 9;
        button.Padding = 0;
        button.HorizontalAlignment = HorizontalAlignment.Right;
        return button;
    }

    private TextBlock MakeTextBlock(string text)
    {
        return new TextBlock
        {
            Text = text,
            ForegroundColor = Color.Black,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1)
        };
    }

    private CheckBox MakeCheckBox(string text) =>
        new()
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Style = _resources.CustomStyle.CheckBoxStyle
        };

    private TextBox MakeTextBox(string text)
    {
        return new TextBox
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 100,
            Height = 30,
            Margin = new Thickness(1)
        };
    }

    #region Resources

    public CustomStyle CustomStyle => _resources.CustomStyle;
    public bool InputCalculateUnadjustedPositionSize => _resources.InputCalculateUnadjustedPositionSize;
    public bool InputShowMaxPositionSizeButton => _resources.InputShowMaxPositionSizeButton;
    public AdditionalTradeButtons InputAdditionalTradeButtons => _resources.InputAdditionalTradeButtons;
    public double InputQuickRisk1Pct => _resources.InputQuickRisk1Pct;
    public double InputQuickRisk2Pct => _resources.InputQuickRisk2Pct;
    public int InputTakeProfitsNumber => _resources.InputTakeProfitsNumber;
    public bool InputShowAtrOptions => _resources.InputShowAtrOptions;
    public bool InputShowPipValue => _resources.InputShowPipValue;
    public bool InputHideAccountSize => _resources.InputHideAccountSize;
    public bool InputHideMoneyAndPipsValues => _resources.InputHideMoneyAndPipsValues;
    public bool InputDisableStopLimit => _resources.InputDisableStopLimit;

    public IAccount Account => _resources.Account;
    public Symbol Symbol => _resources.Symbol;
    public double Bid => _resources.Bid;
    public double Ask => _resources.Ask;
    public Chart Chart => _resources.Chart;
    public void Print(object obj)
    {
        _resources.Print(obj);
    }

    public XTextBoxDouble MakeTextBoxDouble(double defaultValue, int digits, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxDouble(defaultValue, digits, valueUpdatedHandler);
    }

    public XTextBoxDoubleNumeric MakeTextBoxDoubleNumeric(double defaultValue, int digits, double changeByFactor, EventHandler<ControlValueUpdatedEventArgs<double>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxDoubleNumeric(defaultValue, digits, changeByFactor, valueUpdatedHandler);
    }

    public XTextBoxInt MakeTextBoxInt(int defaultValue, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxInt(defaultValue, valueUpdatedHandler);
    }

    public XTextBoxIntNumericUpDown MakeTextBoxIntNumeric(int defaultValue, int changeByFactor, EventHandler<ControlValueUpdatedEventArgs<int>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxIntNumeric(defaultValue, changeByFactor, valueUpdatedHandler);
    }

    public XTextBoxString MakeTextBoxString(string defaultValue, EventHandler<ControlValueUpdatedEventArgs<string>> valueUpdatedHandler)
    {
        return _resources.MakeTextBoxString(defaultValue, valueUpdatedHandler);
    }

    public Button MakeButton(string text)
    {
        return _resources.MakeButton(text);
    }

    public Button MakeCostsButton(WindowActive tab)
    {
        return _resources.MakeCostsButton(tab);
    }

    public double KeyStepMultiplier() => _resources.KeyStepMultiplier();
    public bool InputDarkMode => _resources.InputDarkMode;
    public Color InputLongButtonColor => _resources.InputLongButtonColor;
    public Color InputShortButtonColor => _resources.InputShortButtonColor;
    public Color InputTradeButtonColor => _resources.InputTradeButtonColor;

    #endregion
}