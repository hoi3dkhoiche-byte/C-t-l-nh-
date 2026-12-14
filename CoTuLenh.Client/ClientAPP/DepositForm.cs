using System.Windows.Forms;

namespace ClientAPP;

public partial class DepositForm : BaseForm
{
    private readonly PictureBox picQr = new();
    private readonly Label lblPayInfo = new();      
    private PaymentOrderModel? _pendingOrder;

    public DepositForm()
    {
        InitializeComponent();
        SetupQrBox();
        this.Load += DepositForm_Load;
        this.FormClosed += DepositForm_FormClosed;
    }

    private void SetupQrBox()
    {
        grpMethods.Visible = false;
        picQr.Location = grpMethods.Location;
        picQr.Size = new Size(grpMethods.Width, grpMethods.Height - 40);   
        picQr.SizeMode = PictureBoxSizeMode.Zoom;
        picQr.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(picQr);

        lblPayInfo.Location = new Point(grpMethods.Left, picQr.Bottom + 2); 
        lblPayInfo.Size = new Size(grpMethods.Width, 38);
        lblPayInfo.Font = new Font("Segoe UI", 8.5F);
        lblPayInfo.TextAlign = ContentAlignment.MiddleCenter;
        Controls.Add(lblPayInfo);

        lstDepositHistory.HorizontalScrollbar = true;
    }

    private void DepositForm_Load(object? sender, EventArgs e)
    {
        UpdateBalanceDisplay();
        RealtimeService.Instance.OnPaymentSuccess += Realtime_OnPaymentSuccess;
        _ = RealtimeService.Instance.ConnectAsync();
        _ = LoadHistoryAsync();                  
    }

    private void DepositForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        RealtimeService.Instance.OnPaymentSuccess -= Realtime_OnPaymentSuccess;
    }

    private void UpdateBalanceDisplay()
    {
        var user = SessionService.Instance.CurrentUser;
        int coins = user?.Coins ?? 0;
        lblCurrentBalance.Text = $"Số dư hiện tại: {coins:N0} Xu";
    }

    private async Task LoadHistoryAsync()
    {
        var items = await GameApiService.Instance.GetPaymentHistoryAsync();
        if (IsDisposed) return;                     

        lstDepositHistory.Items.Clear();            
        if (items == null)
        {
            lstDepositHistory.Items.Add("Không tải được lịch sử nạp");
            return;
        }
        if (items.Count == 0)
        {
            lstDepositHistory.Items.Add("Chưa có giao dịch nạp nào");
            return;
        }
        foreach (var it in items)
        {
            lstDepositHistory.Items.Add($"[{it.PaidAt.ToLocalTime():dd/MM/yyyy HH:mm}] +{it.Coins:N0} Xu ({it.Amount:N0}đ) - {it.Code}");
        }
    }

    private async void btnConfirm_Click(object? sender, EventArgs e)
    {
        string packageId = "pkg_100k";
        if (rad20k.Checked) packageId = "pkg_20k";
        else if (rad50k.Checked) packageId = "pkg_50k";
        else if (rad100k.Checked) packageId = "pkg_100k";
        else if (rad200k.Checked) packageId = "pkg_200k";
        else if (rad500k.Checked) packageId = "pkg_500k";

        ShowLoading(true);
        btnConfirm.Enabled = false;
        var order = await GameApiService.Instance.CreatePaymentAsync(packageId);
        btnConfirm.Enabled = true;
        ShowLoading(false);

        if (order == null)
        {
            ShowError(GameApiService.Instance.LastError ?? "Không tạo được đơn nạp, vui lòng thử lại!");
            return;
        }

        _pendingOrder = order;
        picQr.LoadAsync(order.QrUrl);
        var expiresLocal = order.ExpiresAt.ToLocalTime();
        lblPayInfo.Text = $"{order.Bank} - {order.Account}\nND: {order.Content} (hết hạn {expiresLocal:HH:mm})";   
    }

    private void Realtime_OnPaymentSuccess(PaymentSuccessEvent ev)
    {
        if (this.IsDisposed || !this.IsHandleCreated) return;
        BeginInvoke(() =>
        {
            SessionService.Instance.UpdateCoins(ev.Coins);
            UpdateBalanceDisplay();
            if (_pendingOrder != null && _pendingOrder.Code == ev.Code)
            {
                _pendingOrder = null;
                picQr.Image = null;
                lblPayInfo.Text = "";              
            }
            _ = LoadHistoryAsync();                 
            ShowSuccess($"Đã nhận thanh toán! +{ev.CoinsAdded:N0} Xu");
        });
    }
}