using System.Windows;
using System.Windows.Controls;
using CafeManagement.Core.DTOs.Orders;

namespace CafeManagement.Wpf.Views.Orders;

public partial class OrderReceiptWindow : Window
{
    private readonly OrderDto _order;

    public OrderReceiptWindow(OrderDto order, decimal refundedAmount = 0)
    {
        InitializeComponent();
        _order = order;

        TxtBranchName.Text = !string.IsNullOrWhiteSpace(order.BranchName) ? order.BranchName : "Chi nhánh";
        TxtOrderNumber.Text = $"#{order.OrderNumber}";
        TxtOrderTime.Text = order.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
        TxtCashierName.Text = !string.IsNullOrWhiteSpace(order.CashierName) ? order.CashierName : "Thu ngân";
        TxtOrderType.Text = string.Equals(order.OrderType, "DINE_IN", StringComparison.OrdinalIgnoreCase)
            ? "Tại bàn (Dine-In)"
            : "Mang về (Take-Away)";
        TxtPaymentMethod.Text = string.Equals(order.PaymentMethod, "VIETQR", StringComparison.OrdinalIgnoreCase)
            ? "Chuyển khoản VietQR"
            : "Tiền mặt (Cash)";

        ItemsList.ItemsSource = order.Items.Select(i => new ReceiptLineViewModel(i)).ToList();

        TxtSubTotal.Text = $"{order.SubTotal:N0} đ";
        TxtDiscount.Text = order.DiscountAmount > 0 ? $"-{order.DiscountAmount:N0} đ" : "0 đ";
        RowDiscount.Visibility = order.DiscountAmount > 0 ? Visibility.Visible : Visibility.Collapsed;
        TxtFinalAmount.Text = $"{order.FinalAmount:N0} đ";

        if (refundedAmount > 0)
        {
            BorderRefundNotice.Visibility = Visibility.Visible;
            TxtRefundedAmount.Text = $"-{refundedAmount:N0} đ";
        }

        TxtPrintTime.Text = $"In lúc: {DateTime.Now:dd/MM/yyyy HH:mm:ss}";
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var printDlg = new PrintDialog();
            if (printDlg.ShowDialog() == true)
            {
                printDlg.PrintVisual(ReceiptPrintArea, $"HoaDon_{_order.OrderNumber}");
                MessageBox.Show("Đã gửi lệnh in hóa đơn thành công!", "In Hóa Đơn", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi in hóa đơn: {ex.Message}", "Lỗi In Ấn", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

public class ReceiptLineViewModel
{
    public ReceiptLineViewModel(OrderItemDto item)
    {
        string sizeText = string.IsNullOrWhiteSpace(item.Size) ? "" : $" ({item.Size})";
        ProductDisplay = $"{item.ProductName}{sizeText}";
        Quantity = item.Quantity;
        SubTotalDisplay = $"{item.SubTotal:N0} đ";

        var opts = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.SugarLevel) || !string.IsNullOrWhiteSpace(item.IceLevel))
        {
            opts.Add($"Đường {item.SugarLevel}, Đá {item.IceLevel}");
        }
        if (item.Toppings != null && item.Toppings.Count > 0)
        {
            opts.Add(string.Join(", ", item.Toppings.Select(t => $"+{t.Quantity}x {t.ToppingName}")));
        }
        if (!string.IsNullOrWhiteSpace(item.Note))
        {
            opts.Add($"Ghi chú: {item.Note}");
        }

        OptionsDisplay = string.Join(" | ", opts);
        HasOptions = !string.IsNullOrWhiteSpace(OptionsDisplay);
    }

    public string ProductDisplay { get; }
    public string OptionsDisplay { get; }
    public bool HasOptions { get; }
    public int Quantity { get; }
    public string SubTotalDisplay { get; }
}
