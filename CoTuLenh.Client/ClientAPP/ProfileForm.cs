using System.Text.RegularExpressions; //regex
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
            lblWinRate.Text = $"Tỉ lệ thắng: {user.WinRate}%";
        }
    }

    private void btnChangeAvatar_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog();
        ofd.Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp";
        if (ofd.ShowDialog() == DialogResult.OK)
        {
            try
            {
                picAvatar.Image = Image.FromFile(ofd.FileName);
                picAvatar.SizeMode = PictureBoxSizeMode.Zoom;
                ShowSuccess("Đã cập nhật ảnh đại diện!");
            }
            catch (Exception ex)
            {
                ShowError($"Không thể tải ảnh: {ex.Message}");
            }
        }
    }

    private async void btnUpdatePassword_Click(object? sender, EventArgs e)   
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

        string? loi = KiemTraMatKhau(newP);                                    
        if (loi != null)
        {
            ShowError(loi);
            return;
        }

        btnUpdatePassword.Enabled = false;                               
        btnUpdatePassword.Text = "Đang đổi...";
        try
        {
            var result = await AuthService.ChangePasswordAsync(oldP, newP);   
            if (result.Success)                                               
            {
                ShowSuccess(result.Message);
                txtOldPassword.Clear();
                txtNewPassword.Clear();
                txtConfirmPassword.Clear();
            }
            else
            {
                ShowError(result.Message);   
            }
        }
        finally                                                          
        {
            btnUpdatePassword.Enabled = true;                       
            btnUpdatePassword.Text = "Cập nhật";
        }
    }

    private static string? KiemTraMatKhau(string password)    
    {
        if (password.Length < 8) return "Mật khẩu phải từ 8 ký tự trở lên";
        if (password.Length > 64) return "Mật khẩu tối đa 64 ký tự";
        if (!password.All(char.IsAscii)) return "Mật khẩu không được chứa chữ có dấu";         
        if (!Regex.IsMatch(password, "[a-zA-Z]")) return "Mật khẩu phải có ít nhất 1 chữ cái";
        if (!Regex.IsMatch(password, "[0-9]")) return "Mật khẩu phải có ít nhất một chữ số";
        if (!Regex.IsMatch(password, "[^a-zA-Z0-9]")) return "Mật khẩu phải có ít nhất 1 kí tự đặc biệt";
        return null;
    }
}
