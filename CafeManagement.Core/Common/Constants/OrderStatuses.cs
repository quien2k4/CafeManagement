namespace CafeManagement.Core.Common.Constants;

public static class OrderStatuses
{
    public const string Submitted = "SUBMITTED";
    public const string Paid = "PAID";
    public const string Preparing = "PREPARING";
    public const string Ready = "READY";
    public const string Served = "SERVED";
    public const string Completed = "COMPLETED";
    public const string PartiallyRefunded = "PARTIALLY_REFUNDED";
    public const string Refunded = "REFUNDED";
    public const string Cancelled = "CANCELLED";

    public static readonly string[] RevenueEligibleStatuses =
    [
        Paid,
        Preparing,
        Ready,
        Served,
        Completed,
        PartiallyRefunded,
        Refunded
    ];
}
