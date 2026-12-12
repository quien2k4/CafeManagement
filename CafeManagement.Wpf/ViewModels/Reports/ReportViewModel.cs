using CommunityToolkit.Mvvm.ComponentModel;
using CafeManagement.Core.Common.Constants;

namespace CafeManagement.Wpf.ViewModels.Reports;

public class TopProductItemViewModel
{
    public int Rank { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int TotalQuantity { get; set; }
    public decimal TotalRevenue { get; set; }
    public double PercentOfTotal { get; set; }

    public string RankBadge => Rank switch
    {
        1 => "🥇 1",
        2 => "🥈 2",
        3 => "🥉 3",
        _ => $"#{Rank}"
    };
}

public class OrderReportItemViewModel
{
    public long OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string CashierName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = "CASH";
    public string PaymentMethodDisplay => PaymentMethod == "VIETQR" ? "VietQR (Chuyển khoản)" : "Tiền mặt";
    public string ItemsSummary { get; set; } = string.Empty;
    public decimal FinalAmount { get; set; }
    public string OrderStatus { get; set; } = "PAID";
    public decimal RefundedAmount { get; set; } = 0;

    public decimal RemainingRefundableAmount => Math.Max(0, FinalAmount - RefundedAmount);

    public string StatusText => OrderStatus switch
    {
        OrderStatuses.Refunded => "Đã hoàn tiền",
        OrderStatuses.PartiallyRefunded => $"Hoàn 1 phần ({RefundedAmount:N0} đ)",
        OrderStatuses.Cancelled => "Đã hủy đơn",
        OrderStatuses.Completed => "Hoàn tất (Đã giao)",
        _ => "Đã thanh toán"
    };

    public string StatusColor => OrderStatus switch
    {
        OrderStatuses.Refunded => "#E74C3C",
        OrderStatuses.PartiallyRefunded => "#E67E22",
        OrderStatuses.Cancelled => "#95A5A6",
        _ => "#27AE60"
    };

    public string StatusBadgeBackground => OrderStatus switch
    {
        OrderStatuses.Refunded => "#FDEDEC",
        OrderStatuses.PartiallyRefunded => "#FDF2E9",
        OrderStatuses.Cancelled => "#F2F4F4",
        _ => "#EAFAF1"
    };

    public bool CanRefund => OrderStatus != OrderStatuses.Refunded && OrderStatus != OrderStatuses.Cancelled && RemainingRefundableAmount > 0;

    public bool CanUserRefund { get; set; } = true;
    public bool ShowRefundButton => CanRefund && CanUserRefund;
}
