namespace cAlgo.Robots;

public class AccountSize
{
    public AccountSizeMode Mode { get; set; }

    /// <summary>The account size used in all calculations, set only by Model.RefreshAccountSizeValue().</summary>
    public double Value { get; set; }

    /// <summary>
    /// From the Additional Funds input.
    /// Added to the account size in every mode, unless a custom balance is set.
    /// </summary>
    public double AdditionalFunds { get; set; }

    /// <summary>
    /// From the Custom Balance input or typed into the account size field (Balance mode). 0 = not set.
    /// Replaces the account balance in the Balance and Balance - CPR modes; ignored in the Equity mode.
    /// </summary>
    public double CustomBalance { get; set; }

    public bool HasAdditionalFunds => AdditionalFunds != 0;
    public bool IsCustomBalance => CustomBalance > 0;

    public override string ToString()
    {
        return $"Mode: {Mode}, Value: {Value}, HasAdditionalFunds: {HasAdditionalFunds}, AdditionalFunds: {AdditionalFunds}, IsCustomBalance: {IsCustomBalance}, CustomBalance: {CustomBalance}";
    }
}