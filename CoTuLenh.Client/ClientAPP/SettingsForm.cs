using System.Windows.Forms;

namespace ClientAPP;

public partial class SettingsForm : BaseForm
{
    private bool _animEnabled;
    private bool _sfxEnabled;
    private int _bgmVolume;
    private bool _saved;
    public bool LogoutRequested { get; private set; }

    public SettingsForm()
    {
        InitializeComponent();
        _animEnabled = AppSettings.Instance.AnimationsEnabled;
        _sfxEnabled = AppSettings.Instance.SfxEnabled;
        _bgmVolume = Math.Clamp(AppSettings.Instance.BgmVolume, 0, 100);

        this.Load += SettingsForm_Load;
        this.FormClosed += SettingsForm_FormClosed;
        pnlAnimCard.Paint += CardBorder_Paint;
        pnlSfxCard.Paint += CardBorder_Paint;
        pnlBgmCard.Paint += CardBorder_Paint;
        pnlStatusCard.Paint += CardBorder_Paint;
    }

    private void SettingsForm_Load(object? sender, EventArgs e)
    {
        string realtime = RealtimeService.Instance.IsConnected ? "Đã kết nối" : "Ngoại tuyến";
        lblServerStatus.Text = $"Máy chủ: {ServerConfig.BaseUrl}   •   Realtime: {realtime}";
        trkBgmVolume.Value = _bgmVolume;
        UpdateBgmLabel();
        RefreshToggleButtons();
    }

    private void SettingsForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        if (!_saved && !LogoutRequested)
        {
            BgmService.SetVolume(AppSettings.Instance.BgmVolume);
        }
    }

    private void UpdateBgmLabel()
    {
        lblBgmValue.Text = _bgmVolume <= 0 ? "TẮT" : $"{_bgmVolume}%";
    }

    private void trkBgmVolume_Scroll(object? sender, EventArgs e)
    {
        _bgmVolume = trkBgmVolume.Value;
        UpdateBgmLabel();
        BgmService.SetVolume(_bgmVolume);
    }

    private static void CardBorder_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel p) return;
        using var pen = new Pen(Color.FromArgb(95, 168, 174, 178), 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
    }

    private void RefreshToggleButtons()
    {
        ApplyToggleStyle(btnToggleAnim, _animEnabled);
        ApplyToggleStyle(btnToggleSfx, _sfxEnabled);
        btnTestSfx.Enabled = _sfxEnabled;
    }

    private static void ApplyToggleStyle(Button btn, bool isOn)
    {
        if (isOn)
        {
            btn.Text = "BẬT";
            btn.BackColor = Color.FromArgb(66, 118, 56);
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderColor = Color.FromArgb(146, 204, 126);
        }
        else
        {
            btn.Text = "TẮT";
            btn.BackColor = Color.FromArgb(46, 50, 54);
            btn.ForeColor = Color.FromArgb(170, 176, 182);
            btn.FlatAppearance.BorderColor = Color.FromArgb(96, 102, 108);
        }
    }

    private void btnToggleAnim_Click(object? sender, EventArgs e)
    {
        _animEnabled = !_animEnabled;
        RefreshToggleButtons();
        if (_sfxEnabled) SfxService.PlayClick();
    }

    private void btnToggleSfx_Click(object? sender, EventArgs e)
    {
        _sfxEnabled = !_sfxEnabled;
        RefreshToggleButtons();
        if (_sfxEnabled) SfxService.PlayClick();
    }

    private void btnTestSfx_Click(object? sender, EventArgs e)
    {
        if (_sfxEnabled)
        {
            SfxService.PlayCapture();
        }
    }

    private void btnResetDefault_Click(object? sender, EventArgs e)
    {
        _animEnabled = true;
        _sfxEnabled = true;
        _bgmVolume = 60;
        trkBgmVolume.Value = _bgmVolume;
        UpdateBgmLabel();
        BgmService.SetVolume(_bgmVolume);
        RefreshToggleButtons();
        SfxService.PlayClick();
    }

    private void btnLogout_Click(object? sender, EventArgs e)
    {
        SfxService.PlayClick();
        if (Confirm("Bạn có chắc chắn muốn đăng xuất?"))
        {
            LogoutRequested = true;
            DialogResult = DialogResult.Abort;
            Close();
        }
    }

    private void btnSaveClose_Click(object? sender, EventArgs e)
    {
        AppSettings.Instance.AnimationsEnabled = _animEnabled;
        AppSettings.Instance.SfxEnabled = _sfxEnabled;
        AppSettings.Instance.BgmVolume = _bgmVolume;
        AppSettings.Instance.Save();
        _saved = true;
        SfxService.PlayClick();

        DialogResult = DialogResult.OK;
        Close();
    }
}

