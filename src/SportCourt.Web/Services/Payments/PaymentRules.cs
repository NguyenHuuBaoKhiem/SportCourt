namespace SportCourt.Web.Services.Payments;

public static class PaymentRules
{
    public const decimal DepositRate = 0.30m;
    public static readonly TimeSpan CustomerPaymentDuration = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan BookingHoldDuration = TimeSpan.FromMinutes(20);

    public static decimal CalculateDeposit(decimal totalAmount)
    {
        if (totalAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalAmount));
        }

        return Math.Min(totalAmount, decimal.Ceiling(totalAmount * DepositRate));
    }

    public static decimal CalculateRemaining(decimal totalAmount, decimal paidAmount)
    {
        if (totalAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalAmount));
        }

        if (paidAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(paidAmount));
        }

        return Math.Max(0m, totalAmount - paidAmount);
    }
}
