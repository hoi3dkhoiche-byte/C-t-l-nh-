using System.Windows.Forms;

namespace ClientAPP;

public partial class DepositForm : BaseForm
{
    private readonly PictureBox picQr = new();      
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
        picQr.Size = grpMethods.Size;
        picQr.SizeMode = PictureBoxSizeMode.Zoom;  
        picQr.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(picQr);
    }

    private void DepositForm_Load(object? sender, EventArgs e)
    {
        UpdateBalanceDisplay();
        RealtimeService.Instance.OnPaymentSuccess += Realtime_OnPaymentSuccess;   
        _ = RealtimeService.Instance.ConnectAsync();  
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
        lstDepositHistory.Items.Insert(0,
            $"[{DateTime.Now:dd/MM HH:mm}] Chờ thanh toán {order.Amount:N0}đ -> +{order.Coins:N0} Xu | {order.Bank} {order.Account} | ND: {order.Content} | hết hạn {expiresLocal:HH:mm}");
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
            }
            lstDepositHistory.Items.Insert(0, $"[{DateTime.Now:dd/MM HH:mm}] Nạp +{ev.CoinsAdded:N0} Xu ({ev.Code}) - Thành công");
            ShowSuccess($"Đã nhận thanh toán! +{ev.CoinsAdded:N0} Xu");
        });
    }
}