using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CafeManagement.Core.DTOs.Sync;
using CafeManagement.Wpf.Services.Offline;

namespace CafeManagement.Wpf.Views.Orders;

public partial class SyncQueueWindow : Window
{
    private List<SyncQueueItemViewModel> _allItems = [];
    private string _currentFilter = "ALL";

    public SyncQueueWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshList();
    }

    private void RefreshList()
    {
        var records = OfflineSyncManager.Instance.GetAllQueueOrders();
        _allItems = records
            .OrderByDescending(r => r.SyncStatus == "CONFLICT")
            .ThenByDescending(r => r.CreatedAt)
            .Select(r => new SyncQueueItemViewModel(r))
            .ToList();

        int conflictCount = _allItems.Count(i => i.IsConflict);
        int pendingCount = _allItems.Count(i => !i.IsConflict);
        TxtQueueSummary.Text = $"Tổng: {_allItems.Count} đơn | Xung đột: {conflictCount} | Chờ gửi/Lỗi: {pendingCount}";

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        IEnumerable<SyncQueueItemViewModel> filtered = _allItems;
        if (_currentFilter == "CONFLICT")
        {
            filtered = filtered.Where(i => i.IsConflict);
        }
        else if (_currentFilter == "PENDING_FAILED")
        {
            filtered = filtered.Where(i => !i.IsConflict);
        }

        DgSyncQueue.ItemsSource = new ObservableCollection<SyncQueueItemViewModel>(filtered);
    }

    private void Filter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string filter)
        {
            _currentFilter = filter;
            UpdateFilterButtonsStyle();
            ApplyFilter();
        }
    }

    private void UpdateFilterButtonsStyle()
    {
        BtnFilterAll.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_currentFilter == "ALL" ? "#1E293B" : "#E2E8F0"));
        BtnFilterAll.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_currentFilter == "ALL" ? "#FFFFFF" : "#334155"));

        BtnFilterConflict.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_currentFilter == "CONFLICT" ? "#DC2626" : "#FEE2E2"));
        BtnFilterConflict.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_currentFilter == "CONFLICT" ? "#FFFFFF" : "#B91C1C"));

        BtnFilterPending.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_currentFilter == "PENDING_FAILED" ? "#D97706" : "#FEF3C7"));
        BtnFilterPending.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_currentFilter == "PENDING_FAILED" ? "#FFFFFF" : "#B45309"));
    }

    private async void BtnSyncNow_Click(object sender, RoutedEventArgs e)
    {
        BtnSyncNow.IsEnabled = false;
        try
        {
            bool online = await OfflineSyncManager.Instance.CheckConnectionAsync();
            if (!online)
            {
                MessageBox.Show("Không thể kết nối đến máy chủ API để đồng bộ.", "Đang Offline", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            await OfflineSyncManager.Instance.TriggerSyncAsync(includeConflicts: false);
            RefreshList();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi đồng bộ: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            BtnSyncNow.IsEnabled = true;
        }
    }

    private async void BtnResolveConflict_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not SyncQueueItemViewModel item) return;

        try
        {
            var conflict = item.Record.ConflictDetail;
            if (conflict == null)
            {
                // Nếu bản ghi cũ chưa lưu ConflictDetail, đồng bộ lại kèm conflict để lấy dữ liệu so sánh từ Server
                await OfflineSyncManager.Instance.TriggerSyncAsync(includeConflicts: true);
                RefreshList();
                var updated = _allItems.FirstOrDefault(x => x.Record.LocalId == item.Record.LocalId);
                conflict = updated?.Record.ConflictDetail;
            }

            if (conflict == null)
            {
                MessageBox.Show("Không tìm thấy thông tin đối soát từ máy chủ. Vui lòng kiểm tra kết nối mạng và thử bấm 'Đồng bộ ngay'.",
                    "Thiếu dữ liệu đối soát", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dlg = new SyncConflictDialog(conflict)
            {
                Owner = this
            };

            if (dlg.ShowDialog() == true)
            {
                bool ok = await OfflineSyncManager.Instance.ResolveConflictAsync(
                    conflict.LocalId,
                    conflict.ServerOrderId,
                    dlg.ResultChoice);

                if (ok)
                {
                    MessageBox.Show($"Đã xử lý xung đột đơn #{conflict.OrderNumber} thành công ({dlg.ResultChoice})!",
                        "Đối Soát Thành Công", MessageBoxButton.OK, MessageBoxImage.Information);
                    RefreshList();
                }
                else
                {
                    MessageBox.Show($"Không thể xử lý xung đột đơn #{conflict.OrderNumber}. Vui lòng kiểm tra lại kết nối máy chủ.",
                        "Lỗi Đối Soát", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi mở hộp thoại đối soát: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

public class SyncQueueItemViewModel
{
    public OfflineOrderRecord Record { get; }

    public SyncQueueItemViewModel(OfflineOrderRecord record)
    {
        Record = record;
    }

    public string OrderNumber => Record.OrderNumber;
    public string CreatedAtDisplay => Record.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
    public string FinalAmountDisplay => $"{Record.OrderRequest.FinalAmount:N0} đ";
    public string PaymentMethod => Record.OrderRequest.PaymentMethod;
    public string ErrorMessage => string.IsNullOrWhiteSpace(Record.ErrorMessage) ? "(Đang chờ gửi lên máy chủ)" : Record.ErrorMessage!;
    public bool IsConflict => Record.SyncStatus == "CONFLICT";

    public string StatusBadge => Record.SyncStatus switch
    {
        "CONFLICT" => "⚠️ XUNG ĐỘT",
        "FAILED" => "❌ LỖI GỬI",
        _ => "⏳ CHỜ GỬI"
    };

    public string StatusColor => Record.SyncStatus switch
    {
        "CONFLICT" => "#B91C1C",
        "FAILED" => "#C2410C",
        _ => "#0369A1"
    };

    public string StatusBackground => Record.SyncStatus switch
    {
        "CONFLICT" => "#FEE2E2",
        "FAILED" => "#FFEDD5",
        _ => "#E0F2FE"
    };
}
