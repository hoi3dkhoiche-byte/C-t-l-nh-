using System.Windows.Forms;

namespace ClientAPP;

public partial class ProfileForm : BaseForm
{
    public ProfileForm()
    {
        InitializeComponent();
        this.Load += ProfileForm_Load;
    }

    private void ProfileForm_Load(object? sender, EventArgs e)
    {
        LoadUserData();
        _ = RefreshAvatarAsync();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        var old = picAvatar.Image;
        picAvatar.Image = null;
        old?.Dispose();
        base.OnFormClosed(e);
    }

    private async Task RefreshAvatarAsync()
    {
        var user = SessionService.Instance.CurrentUser;
        Bitmap? bmp = await AvatarService.LoadUserAvatarAsync(user);
        if (IsDisposed)
        {
            bmp?.Dispose();
            return;
        }

        bmp ??= AvatarService.CreateDefaultInitialBitmap(user?.Username, 116);
        var old = picAvatar.Image;
        picAvatar.Image = bmp;
        picAvatar.SizeMode = PictureBoxSizeMode.Zoom;
        old?.Dispose();
    }

    private void LoadUserData()
    {
        var user = SessionService.Instance.CurrentUser;
        if (user != null)
        {
            lblUsername.Text = $"Tài khoản: {user.Username}";
            lblEmail.Text = $"Email: {user.Email}";
            lblElo.Text = $"Điểm ELO: {user.EloRating}";
            lblCoins.Text = $"Số dư: {user.Coins:N0} Xu";

            lblTotalMatches.Text = $"Tổng trận: {user.TotalGames}";
            lblWins.Text = $"Thắng: {user.Wins}";
            lblLosses.Text = $"Thua: {user.Losses}";
            lblDraws.Text = $"Hòa: {user.Draws}";
            lblWinRate.Text = $"Tỉ lệ thắng: {user.WinRate}%";
        }
    }

    private async void btnChangeAvatar_Click(object? sender, EventArgs e)
    {
        using var picker = new AvatarPickerForm();
        if (picker.ShowDialog(this) == DialogResult.OK)
        {
            await RefreshAvatarAsync();
            ShowSuccess("Đã cập nhật ảnh đại diện!");
        }
    }

    private void btnUpdatePassword_Click(object? sender, EventArgs e)
    {
        string oldP = txtOldPassword.Text;
        string newP = txtNewPassword.Text;
        string confP = txtConfirmPassword.Text;

        if (string.IsNullOrEmpty(oldP) || string.IsNullOrEmpty(newP))
        {
            ShowError("Vui lòng nhập đầy đủ mật khẩu cũ và mới!");
            return;
        }

        if (newP != confP)
        {
            ShowError("Mật khẩu xác nhận không khớp!");
            return;
        }

        if (newP.Length < 6)
        {
            ShowError("Mật khẩu mới phải có ít nhất 6 ký tự!");
            return;
        }

        ShowSuccess("Đổi mật khẩu thành công!");
        txtOldPassword.Clear();
        txtNewPassword.Clear();
        txtConfirmPassword.Clear();
    }
}
