using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClientAPP;

public partial class LobbyForm : BaseForm
{
    private static LobbyForm? _activeInstance;
    public static LobbyForm? ActiveInstance => _activeInstance != null && !_activeInstance.IsDisposed ? _activeInstance : null;

    private bool _isInBattleLock = false;
    private Form? _activeBattleForm = null;
    private Bitmap? _blurredLobbyCache = null;
    private Size _blurredCacheSize = Size.Empty;

    public static LobbyForm ShowOrActivate(bool refreshState = true)
    {
        var existing = ActiveInstance;
        if (existing != null)
        {
            if (!existing.Visible) existing.Show();
            if (existing.WindowState == FormWindowState.Minimized)
            {
                existing.WindowState = FormWindowState.Normal;
            }
            existing.BringToFront();
            existing.Activate();
            if (refreshState && !existing._isInBattleLock)
            {
                _ = existing.RefreshLobbyStateAfterReturnAsync();
            }
            return existing;
        }

        var lobby = new LobbyForm();
        lobby.Show();
        return lobby;
    }

    private readonly Hud3DCamera _camera = new();
    private readonly List<Hud3DWidget> _widgets = new();
    private readonly System.Windows.Forms.Timer _animTimer = new();
    private readonly System.Windows.Forms.Timer _newsTimer = new();

    private Hud3DWidget? _hoveredWidget;
    private Hud3DWidget? _pressedWidget;

    private int _currentRank = 0;
    private int? _currentEliteRank = null;
    private int _newsIndex = 0;
    private float _quickJoinBoostPhase = 0f;
    private float _quickJoinFirePhase = 0f;
    private Image? _bgImage;
    private Bitmap? _profileAvatarBitmap;
    private string? _profileAvatarKey;

    private bool _isQuickMatching = false;
    private DateTime _quickMatchStartedAt;
    private int _lastQueueSeconds = -1;

    private sealed class BattlefieldParticle
    {
        public float X, Y, Vx, Vy, Size, Phase, SwayAmp, SwayFreq;
        public int Alpha;
        public Color Color;
        public bool IsSpark;
        public bool IsForeground;
    }

    private readonly List<BattlefieldParticle> _ambientParticles = new();
    private readonly Random _ambientRng = new();
    private float _ambientTime = 0f;
    private bool _ambientInitialized = false;

    private readonly (string Tag, string Title, string Body)[] _newsSlides =
    {
        ("CHIẾN DỊCH MÙA 1", "Giải Đấu Cờ Tư Lệnh Toàn Quân", "Leo bảng xếp hạng ELO để nhận huy hiệu Tư Lệnh Tối Cao và phần thưởng Xu mỗi tuần."),
        ("CẬP NHẬT CHIẾN THUẬT", "Chế Độ Đấu Máy & Luyện Tập", "Thử nghiệm đội hình mới với Thiếu Tá Quân Khu trước khi bước vào các phòng cược lớn."),
        ("HỆ THỐNG UY TÍN", "Giữ Vững Điểm Thái Độ 10/10", "Hoàn thành trọn vẹn các ván đấu để duy trì điểm uy tín cao và mở khóa đặc quyền phòng VIP.")
    };

    private const float DesignWidth = 1280f;
    private const float DesignHeight = 720f;

    private float GetLayoutScale()
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return 1f;
        return MathF.Max(0.4f, MathF.Min(ClientSize.Width / DesignWidth, ClientSize.Height / DesignHeight));
    }

    private static Font CreateHudFont(float basePointSizeAt96Dpi, FontStyle style = FontStyle.Regular, float scale = 1f)
    {
        // 1pt at 96 DPI = 96/72 = 4/3 px. Using GraphicsUnit.Pixel locks font size to the
        // 1280x720 virtual HUD space so fonts scale strictly with screen/window resolution
        // and never double-scale with Windows DPI (125%, 150%, 200%).
        float px = MathF.Max(1f, basePointSizeAt96Dpi * (96f / 72f) * scale);
        return new Font("Segoe UI", px, style, GraphicsUnit.Pixel);
    }

    private void ApplyResponsiveWindowSize()
    {
        var wa = Screen.FromControl(this).WorkingArea;
        int chromeW = Math.Max(0, Size.Width - ClientSize.Width);
        int chromeH = Math.Max(0, Size.Height - ClientSize.Height);

        int maxClientW = Math.Max(MinimumSize.Width - chromeW, (int)(wa.Width * 0.94f) - chromeW);
        int maxClientH = Math.Max(MinimumSize.Height - chromeH, (int)(wa.Height * 0.94f) - chromeH);

        float scale = MathF.Min(maxClientW / DesignWidth, maxClientH / DesignHeight);
        int targetClientW = Math.Max(MinimumSize.Width - chromeW, (int)MathF.Round(DesignWidth * scale));
        int targetClientH = Math.Max(MinimumSize.Height - chromeH, (int)MathF.Round(DesignHeight * scale));

        ClientSize = new Size(targetClientW, targetClientH);
        Location = new Point(
            wa.Left + Math.Max(0, (wa.Width - Width) / 2),
            wa.Top + Math.Max(0, (wa.Height - Height) / 2));
    }

    private void LobbyForm_Resize(object? sender, EventArgs e)
    {
        _blurredLobbyCache?.Dispose();
        _blurredLobbyCache = null;
        _blurredCacheSize = Size.Empty;
        Invalidate();
    }

    public LobbyForm()
    {
        _activeInstance = this;
        InitializeComponent();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;

        LoadBackgroundImage();
        BuildHudWidgets();

        _animTimer.Interval = 16;
        _animTimer.Tick += AnimTimer_Tick;
        _animTimer.Start();

        _newsTimer.Interval = 6000;
        _newsTimer.Tick += (_, _) =>
        {
            _newsIndex = (_newsIndex + 1) % _newsSlides.Length;
            InvalidateWidget("NewsNavigation");
            Invalidate();
        };
        _newsTimer.Start();

        this.Load += LobbyForm_Load;
        this.FormClosed += LobbyForm_FormClosed;
        this.Resize += LobbyForm_Resize;
        this.MouseMove += LobbyForm_MouseMove;
        this.MouseLeave += LobbyForm_MouseLeave;
        this.MouseDown += LobbyForm_MouseDown;
        this.MouseUp += LobbyForm_MouseUp;
        SessionService.Instance.OnUserDataChanged += UpdateUserInfoDisplay;
        RealtimeService.Instance.OnQuickMatchFound += Realtime_OnQuickMatchFound;
        RealtimeService.Instance.OnQuickMatchCancelled += Realtime_OnQuickMatchCancelled;
    }

    private void BuildHudWidgets()
    {
        _widgets.Clear();

        // Top-left utility buttons (FLAT 2D - Battlefield Gunmetal/Steel)
        _widgets.Add(new Hud3DWidget
        {
            Id = "Logout",
            IsFlat = true,
            Center = new Vec3(-565, -305, 0),
            Width = 68,
            Height = 54,
            FillColorTop = Color.FromArgb(210, 56, 28, 26),
            FillColorBottom = Color.FromArgb(225, 32, 16, 15),
            BorderColor = Color.FromArgb(190, 205, 92, 82),
            GlowColor = Color.FromArgb(150, 220, 88, 74),
            OnClick = HandleLogoutClick,
            CustomFrontDraw = (g, r, _) => DrawUtilityIconCard(g, r, "logout", "Thoát", Color.FromArgb(242, 138, 128))
        });

        _widgets.Add(new Hud3DWidget
        {
            Id = "Settings",
            IsFlat = true,
            Center = new Vec3(-485, -305, 0),
            Width = 68,
            Height = 54,
            FillColorTop = Color.FromArgb(210, 38, 42, 46),
            FillColorBottom = Color.FromArgb(225, 22, 25, 28),
            BorderColor = Color.FromArgb(175, 164, 172, 178),
            GlowColor = Color.FromArgb(135, 212, 175, 55),
            OnClick = HandleSettingsClick,
            CustomFrontDraw = (g, r, _) => DrawUtilityIconCard(g, r, "settings", "Cài đặt", Color.FromArgb(218, 222, 226))
        });

        _widgets.Add(new Hud3DWidget
        {
            Id = "Notification",
            IsFlat = true,
            Center = new Vec3(-405, -305, 0),
            Width = 68,
            Height = 54,
            FillColorTop = Color.FromArgb(210, 44, 42, 34),
            FillColorBottom = Color.FromArgb(225, 26, 24, 20),
            BorderColor = Color.FromArgb(185, 212, 175, 75),
            GlowColor = Color.FromArgb(145, 234, 194, 88),
            OnClick = HandleNotificationClick,
            CustomFrontDraw = (g, r, _) => DrawUtilityIconCard(g, r, "bell", "Thông báo", Color.FromArgb(238, 204, 112))
        });

        // Middle-left ELO & Rank (FLAT 2D - 50% opacity fill, full opacity text/border, glow-only hover)
        _widgets.Add(new Hud3DWidget
        {
            Id = "Elo",
            Shape = Hud3DShape.Cylinder,
            IsFlat = true,
            KeepFillOnHover = true,
            Center = new Vec3(-495, -45, 0),
            Width = 128,
            Height = 128,
            FillColorTop = Color.FromArgb(108, 36, 40, 42),
            FillColorBottom = Color.FromArgb(115, 18, 21, 23),
            BorderColor = Color.FromArgb(255, 212, 175, 75),
            GlowColor = Color.FromArgb(190, 230, 188, 78),
            OnClick = OpenLeaderboard,
            CustomFrontDraw = DrawEloFront
        });

        _widgets.Add(new Hud3DWidget
        {
            Id = "ShowCurrentRank",
            IsFlat = true,
            Center = new Vec3(-495, 58, 0),
            Width = 172,
            Height = 56,
            FillColorTop = Color.FromArgb(215, 38, 42, 44),
            FillColorBottom = Color.FromArgb(230, 20, 22, 24),
            BorderColor = Color.FromArgb(185, 198, 168, 92),
            GlowColor = Color.FromArgb(145, 224, 184, 84),
            OnClick = OpenLeaderboard,
            CustomFrontDraw = DrawRankBoxFront
        });

        // Bottom-left Play cluster on one shared 3D plane (perfectly aligned)
        var leftPlayPivot = new Vec3(-385, 248, 0);
        const float leftRotY = -14f;

        _widgets.Add(new Hud3DWidget
        {
            Id = "QuickJoin",
            PlanePivot = leftPlayPivot,
            LocalX = -90,
            LocalY = 0,
            Width = 230,
            Height = 116,
            RotYDeg = leftRotY,
            FillColorTop = Color.FromArgb(230, 58, 44, 16),
            FillColorBottom = Color.FromArgb(240, 30, 22, 8),
            BorderColor = Color.FromArgb(220, 241, 196, 15),
            GlowColor = Color.FromArgb(165, 245, 180, 40),
            OnClick = HandleQuickJoinClick,
            CustomFrontDraw = DrawQuickJoinFront
        });

        _widgets.Add(new Hud3DWidget
        {
            Id = "RoomList",
            PlanePivot = leftPlayPivot,
            LocalX = 123,
            LocalY = -32,
            Width = 164,
            Height = 52,
            RotYDeg = leftRotY,
            FillColorTop = Color.FromArgb(215, 36, 48, 36),
            FillColorBottom = Color.FromArgb(230, 20, 27, 20),
            BorderColor = Color.FromArgb(190, 142, 176, 118),
            GlowColor = Color.FromArgb(145, 158, 196, 124),
            OnClick = OpenRoomListForm,
            CustomFrontDraw = (g, r, _) => DrawActionSubCard(g, r, "DANH SÁCH PHÒNG", "Tạo & vào phòng", Color.FromArgb(186, 218, 158))
        });

        _widgets.Add(new Hud3DWidget
        {
            Id = "VSBot",
            PlanePivot = leftPlayPivot,
            LocalX = 123,
            LocalY = 32,
            Width = 164,
            Height = 52,
            RotYDeg = leftRotY,
            FillColorTop = Color.FromArgb(215, 42, 44, 46),
            FillColorBottom = Color.FromArgb(230, 22, 24, 26),
            BorderColor = Color.FromArgb(185, 168, 176, 182),
            GlowColor = Color.FromArgb(140, 200, 208, 214),
            OnClick = HandleVsBotClick,
            CustomFrontDraw = (g, r, _) => DrawActionSubCard(g, r, "ĐẤU VỚI MÁY", "Luyện tập Offline", Color.FromArgb(214, 222, 228))
        });

        // Right-side tactical HUD on ONE shared 3D plane (Battlefield Command Theme)
        var rightPivot = new Vec3(295, 0, 0);
        const float rightRotY = 22f;

        // Currency bar (non-interactive; only TopUpBtn inside it has hover/click)
        _widgets.Add(new Hud3DWidget
        {
            Id = "TopUpBar",
            IsInteractive = false,
            PlanePivot = rightPivot,
            LocalX = 0,
            LocalY = -280,
            Width = 520,
            Height = 50,
            RotYDeg = rightRotY,
            FillColorTop = Color.FromArgb(210, 34, 36, 38),
            FillColorBottom = Color.FromArgb(228, 18, 20, 22),
            BorderColor = Color.FromArgb(175, 204, 168, 78),
            CustomFrontDraw = DrawMoneyBarFront
        });

        _widgets.Add(new Hud3DWidget
        {
            Id = "TopUpBtn",
            PlanePivot = rightPivot,
            LocalX = 197,
            LocalY = -280,
            Width = 110,
            Height = 36,
            RotYDeg = rightRotY,
            FillColorTop = Color.FromArgb(240, 194, 126, 26),
            FillColorBottom = Color.FromArgb(245, 146, 86, 14),
            BorderColor = Color.FromArgb(235, 242, 210, 110),
            GlowColor = Color.FromArgb(175, 238, 188, 64),
            OnClick = OpenDepositForm,
            CustomFrontDraw = DrawTopUpButtonFront
        });

        // Row 2: AttitudeScore + ProfileBox (AttitudeScore uses 50% opacity fill, full opacity text/border, glow-only hover)
        _widgets.Add(new Hud3DWidget
        {
            Id = "AttitudeScore",
            Shape = Hud3DShape.Cylinder,
            KeepFillOnHover = true,
            PlanePivot = rightPivot,
            LocalX = -179,
            LocalY = -158,
            Width = 162,
            Height = 162,
            RotYDeg = rightRotY,
            FillColorTop = Color.FromArgb(108, 34, 44, 36),
            FillColorBottom = Color.FromArgb(115, 18, 24, 20),
            BorderColor = Color.FromArgb(255, 146, 182, 126),
            GlowColor = Color.FromArgb(185, 162, 204, 134),
            OnClick = HandleAttitudeClick,
            CustomFrontDraw = DrawAttitudeFront
        });

        _widgets.Add(new Hud3DWidget
        {
            Id = "ProfileBox",
            PlanePivot = rightPivot,
            LocalX = 89,
            LocalY = -158,
            Width = 342,
            Height = 162,
            RotYDeg = rightRotY,
            FillColorTop = Color.FromArgb(210, 36, 40, 42),
            FillColorBottom = Color.FromArgb(228, 19, 22, 24),
            BorderColor = Color.FromArgb(175, 168, 174, 178),
            GlowColor = Color.FromArgb(135, 212, 175, 55),
            OnClick = OpenProfileForm,
            CustomFrontDraw = DrawProfileFront
        });

        // Row 3: Shop + MatchHistory (aligned top, bottom, and 16px center gap)
        _widgets.Add(new Hud3DWidget
        {
            Id = "Shop",
            PlanePivot = rightPivot,
            LocalX = -134,
            LocalY = -17,
            Width = 252,
            Height = 88,
            RotYDeg = rightRotY,
            FillColorTop = Color.FromArgb(215, 48, 40, 30),
            FillColorBottom = Color.FromArgb(230, 26, 22, 16),
            BorderColor = Color.FromArgb(185, 204, 162, 92),
            GlowColor = Color.FromArgb(145, 228, 182, 98),
            OnClick = HandleShopClick,
            CustomFrontDraw = (g, r, _) => DrawMidMenuCard(g, r, "shop", "CỬA HÀNG", "Vật phẩm & Quân kỳ", Color.FromArgb(232, 194, 122))
        });

        _widgets.Add(new Hud3DWidget
        {
            Id = "MatchHistory",
            PlanePivot = rightPivot,
            LocalX = 134,
            LocalY = -17,
            Width = 252,
            Height = 88,
            RotYDeg = rightRotY,
            FillColorTop = Color.FromArgb(215, 36, 40, 44),
            FillColorBottom = Color.FromArgb(230, 20, 22, 25),
            BorderColor = Color.FromArgb(180, 172, 180, 186),
            GlowColor = Color.FromArgb(135, 212, 218, 224),
            OnClick = OpenHistoryForm,
            CustomFrontDraw = DrawMatchHistoryCard
        });

        // Row 4: NewsNavigation (aligned left & right with TopUpBar)
        _widgets.Add(new Hud3DWidget
        {
            Id = "NewsNavigation",
            PlanePivot = rightPivot,
            LocalX = 0,
            LocalY = 153,
            Width = 520,
            Height = 220,
            RotYDeg = rightRotY,
            FillColorTop = Color.FromArgb(210, 32, 36, 38),
            FillColorBottom = Color.FromArgb(228, 17, 20, 22),
            BorderColor = Color.FromArgb(175, 164, 170, 174),
            GlowColor = Color.FromArgb(130, 212, 175, 55),
            OnClick = HandleNewsClick,
            CustomFrontDraw = DrawNewsFront
        });
    }

    private void InvalidateWidget(string id)
    {
        var w = _widgets.FirstOrDefault(x => x.Id == id);
        w?.InvalidateContent();
    }

    private void InvalidateAllWidgetContent()
    {
        foreach (var w in _widgets)
        {
            w.InvalidateContent();
        }
    }

    private async void LobbyForm_Load(object? sender, EventArgs e)
    {
        ApplyResponsiveWindowSize();
        this.Text = $"Cờ Tư Lệnh Online - Trang Chủ ({ServerConfig.BaseUrl})";
        _ = RealtimeService.Instance.ConnectAsync();
        await RefreshLobbyStateAfterReturnAsync();
    }

    private async Task RefreshLobbyStateAfterReturnAsync()
    {
        if (IsDisposed) return;
        var refreshed = await AuthService.GetMeAsync();
        if (IsDisposed) return;
        if (refreshed != null)
        {
            SessionService.Instance.SetCurrentUser(refreshed, SessionService.Instance.Token);
        }

        UpdateUserInfoDisplay();
        if (!_isInBattleLock)
        {
            BgmService.StartLobbyMusic();
        }
        await RefreshRankAsync();

        var me = SessionService.Instance.CurrentUser;
        if (me != null && !IsDisposed && !_isInBattleLock)
        {
            var currentRankInfo = RankSystem.Resolve(me.EloRating, _currentEliteRank);
            if (RankProgressionTracker.ConsumeRankUpIfAny(currentRankInfo, out var oldRank) && oldRank != null)
            {
                using var rankUp = new RankUpForm(oldRank, currentRankInfo);
                rankUp.ShowDialog(this);
            }
        }
    }

    public void LockForBattle(Form battleForm)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(() => LockForBattle(battleForm)); } catch { }
            return;
        }

        _isInBattleLock = true;
        _activeBattleForm = battleForm;
        if (_hoveredWidget != null) { _hoveredWidget.IsHovered = false; _hoveredWidget = null; }
        if (_pressedWidget != null) { _pressedWidget.IsPressed = false; _pressedWidget = null; }
        Cursor = Cursors.Default;

        if (_isQuickMatching)
        {
            SetQuickJoinQueueState(false);
        }

        if (!Visible) Show();
        _blurredLobbyCache?.Dispose();
        _blurredLobbyCache = null;
        _blurredCacheSize = Size.Empty;

        battleForm.FormClosed += (_, _) => UnlockFromBattle();
        Invalidate();
    }

    public void UnlockFromBattle()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(UnlockFromBattle); } catch { }
            return;
        }

        if (!_isInBattleLock && _activeBattleForm == null) return;
        _isInBattleLock = false;
        _activeBattleForm = null;
        _blurredLobbyCache?.Dispose();
        _blurredLobbyCache = null;
        _blurredCacheSize = Size.Empty;

        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        BringToFront();
        Activate();
        Invalidate();
        _ = RefreshLobbyStateAfterReturnAsync();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_isInBattleLock && _activeBattleForm != null && !_activeBattleForm.IsDisposed && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            if (_activeBattleForm.WindowState == FormWindowState.Minimized)
            {
                _activeBattleForm.WindowState = FormWindowState.Normal;
            }
            _activeBattleForm.BringToFront();
            _activeBattleForm.Activate();
            return;
        }
        base.OnFormClosing(e);
    }

    private async Task RefreshRankAsync()
    {
        try
        {
            var me = SessionService.Instance.CurrentUser;
            if (me == null) return;
            var board = await GameApiService.Instance.GetLeaderboardAsync();
            var ordered = board.OrderByDescending(u => u.EloRating).ToList();
            int idx = ordered.FindIndex(u => u.Id == me.Id || string.Equals(u.Username, me.Username, StringComparison.OrdinalIgnoreCase));
            _currentRank = idx >= 0 ? idx + 1 : 0;

            var elites = ordered.Where(u => u.EloRating >= 1451).ToList();
            int eliteIdx = elites.FindIndex(u => u.Id == me.Id || string.Equals(u.Username, me.Username, StringComparison.OrdinalIgnoreCase));
            _currentEliteRank = (eliteIdx >= 0 && eliteIdx < 10) ? eliteIdx + 1 : null;

            InvalidateWidget("Elo");
            InvalidateWidget("ShowCurrentRank");
            Invalidate();
        }
        catch
        {
            // Bỏ qua nếu chưa tải được bảng xếp hạng
        }
    }

    private void LobbyForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        if (_activeInstance == this) _activeInstance = null;
        _blurredLobbyCache?.Dispose();
        _blurredLobbyCache = null;
        BgmService.Stop();
        if (_isQuickMatching)
        {
            _isQuickMatching = false;
            _ = RealtimeService.Instance.CancelQuickMatchAsync();
        }
        _animTimer.Stop();
        _newsTimer.Stop();
        _animTimer.Dispose();
        _newsTimer.Dispose();
        _bgImage?.Dispose();
        _bgImage = null;
        _profileAvatarBitmap?.Dispose();
        _profileAvatarBitmap = null;
        _profileAvatarKey = null;
        foreach (var w in _widgets)
        {
            w.DisposeResources();
        }
        SessionService.Instance.OnUserDataChanged -= UpdateUserInfoDisplay;
        RealtimeService.Instance.OnQuickMatchFound -= Realtime_OnQuickMatchFound;
        RealtimeService.Instance.OnQuickMatchCancelled -= Realtime_OnQuickMatchCancelled;
        Application.Exit();
    }

    private void UpdateUserInfoDisplay()
    {
        if (InvokeRequired)
        {
            try { BeginInvoke(UpdateUserInfoDisplay); } catch { }
            return;
        }
        _ = RefreshProfileAvatarAsync();
        InvalidateAllWidgetContent();
        Invalidate();
    }

    private async Task RefreshProfileAvatarAsync()
    {
        var user = SessionService.Instance.CurrentUser;
        string key = AvatarService.GetAvatarCacheKey(user);
        if (string.Equals(key, _profileAvatarKey, StringComparison.Ordinal))
        {
            return;
        }

        _profileAvatarKey = key;
        var bmp = await AvatarService.LoadUserAvatarAsync(user);
        if (IsDisposed)
        {
            bmp?.Dispose();
            return;
        }

        if (!string.Equals(key, _profileAvatarKey, StringComparison.Ordinal))
        {
            bmp?.Dispose();
            return;
        }

        var old = _profileAvatarBitmap;
        _profileAvatarBitmap = bmp;
        old?.Dispose();
        InvalidateAllWidgetContent();
        Invalidate();
    }

    private void AnimTimer_Tick(object? sender, EventArgs e)
    {
        if (_isInBattleLock) return;
        bool dirty = false;
        foreach (var w in _widgets)
        {
            if (w.UpdateAnimation(0.016f))
            {
                dirty = true;
            }

            if (w.Id == "QuickJoin")
            {
                if (_isQuickMatching)
                {
                    int sec = Math.Max(0, (int)(DateTime.Now - _quickMatchStartedAt).TotalSeconds);
                    if (sec != _lastQueueSeconds)
                    {
                        _lastQueueSeconds = sec;
                        w.InvalidateContent();
                        dirty = true;
                    }
                    if (AppSettings.Instance.AnimationsEnabled)
                    {
                        _quickJoinFirePhase += 0.016f * 7.5f;
                        if (_quickJoinFirePhase > 1000f) _quickJoinFirePhase -= 1000f;
                        w.InvalidateContent();
                        dirty = true;
                    }
                }
                if (AppSettings.Instance.AnimationsEnabled && (w.IsHovered || w.HoverProgress > 0.01f))
                {
                    _quickJoinBoostPhase += 0.016f * 2.8f;
                    if (_quickJoinBoostPhase > 100f) _quickJoinBoostPhase -= 100f;
                    w.InvalidateContent();
                    dirty = true;
                }
            }
        }

        if (AppSettings.Instance.AnimationsEnabled)
        {
            UpdateAmbientParticles(0.016f);
            dirty = true;
        }

        if (dirty)
        {
            Invalidate();
        }
    }

    private void LobbyForm_MouseMove(object? sender, MouseEventArgs e)
    {
        if (_isInBattleLock)
        {
            if (_hoveredWidget != null) { _hoveredWidget.IsHovered = false; _hoveredWidget = null; }
            Cursor = Cursors.Default;
            return;
        }
        Hud3DWidget? hit = null;
        for (int i = _widgets.Count - 1; i >= 0; i--)
        {
            if (_widgets[i].HitTest(e.Location))
            {
                hit = _widgets[i];
                break;
            }
        }

        if (hit != _hoveredWidget)
        {
            if (_hoveredWidget != null) _hoveredWidget.IsHovered = false;
            _hoveredWidget = hit;
            if (_hoveredWidget != null) _hoveredWidget.IsHovered = true;
            Cursor = _hoveredWidget != null ? Cursors.Hand : Cursors.Default;
        }
    }

    private void LobbyForm_MouseLeave(object? sender, EventArgs e)
    {
        if (_hoveredWidget != null)
        {
            _hoveredWidget.IsHovered = false;
            _hoveredWidget = null;
            Cursor = Cursors.Default;
        }
    }

    private void LobbyForm_MouseDown(object? sender, MouseEventArgs e)
    {
        if (_isInBattleLock)
        {
            if (_activeBattleForm != null && !_activeBattleForm.IsDisposed)
            {
                if (_activeBattleForm.WindowState == FormWindowState.Minimized)
                {
                    _activeBattleForm.WindowState = FormWindowState.Normal;
                }
                _activeBattleForm.BringToFront();
                _activeBattleForm.Activate();
            }
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (_hoveredWidget != null)
        {
            _pressedWidget = _hoveredWidget;
            _pressedWidget.IsPressed = true;
        }
    }

    private void LobbyForm_MouseUp(object? sender, MouseEventArgs e)
    {
        if (_isInBattleLock)
        {
            _pressedWidget = null;
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        var pressed = _pressedWidget;
        if (pressed != null)
        {
            pressed.IsPressed = false;
            _pressedWidget = null;
            if (pressed.HitTest(e.Location))
            {
                if (pressed.Id is not ("QuickJoin" or "VSBot"))
                {
                    SfxService.PlayClick();
                }
                pressed.OnClick?.Invoke();
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

        var g = e.Graphics;
        if (!_isInBattleLock)
        {
            RenderLobbyScene(g);
            return;
        }

        EnsureBlurredLobbyCache();
        if (_blurredLobbyCache != null)
        {
            g.DrawImage(_blurredLobbyCache, 0, 0);
        }

        using (var tint = new SolidBrush(Color.FromArgb(145, 8, 10, 14)))
        {
            g.FillRectangle(tint, ClientRectangle);
        }

        DrawBattleLockOverlay(g);
    }

    private void RenderLobbyScene(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        DrawTacticalBackground(g);
        DrawBattlefieldAtmosphere(g, foreground: false);

        float layoutScale = GetLayoutScale();
        _camera.Fov = 960f * layoutScale;
        _camera.Distance = 960f * layoutScale;
        _camera.ViewportCenter = new PointF(ClientSize.Width * 0.5f, ClientSize.Height * 0.5f);

        foreach (var w in _widgets)
        {
            w.Render(g, _camera, layoutScale);
        }

        DrawBattlefieldAtmosphere(g, foreground: true);
    }

    private void EnsureBlurredLobbyCache()
    {
        int w = ClientSize.Width;
        int h = ClientSize.Height;
        if (w <= 0 || h <= 0) return;
        if (_blurredLobbyCache != null && _blurredCacheSize == ClientSize) return;

        _blurredLobbyCache?.Dispose();
        _blurredLobbyCache = null;

        using var fullBmp = new Bitmap(w, h);
        using (var fg = Graphics.FromImage(fullBmp))
        {
            RenderLobbyScene(fg);
        }

        int smallW = Math.Max(1, w / 10);
        int smallH = Math.Max(1, h / 10);
        using var smallBmp = new Bitmap(smallW, smallH);
        using (var sg = Graphics.FromImage(smallBmp))
        {
            sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
            sg.DrawImage(fullBmp, new Rectangle(0, 0, smallW, smallH));
        }

        var blurred = new Bitmap(w, h);
        using (var bg = Graphics.FromImage(blurred))
        {
            bg.InterpolationMode = InterpolationMode.HighQualityBilinear;
            bg.DrawImage(smallBmp, new Rectangle(0, 0, w, h));
        }

        _blurredLobbyCache = blurred;
        _blurredCacheSize = ClientSize;
    }

    private void DrawBattleLockOverlay(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        float layoutScale = GetLayoutScale();
        int w = ClientSize.Width;
        int h = ClientSize.Height;
        int bandH = Math.Max(64, (int)MathF.Round(128f * layoutScale));
        int bandY = (h - bandH) / 2;
        var bandRect = new Rectangle(0, bandY, w, bandH);

        using (var bandBrush = new SolidBrush(Color.FromArgb(205, 14, 17, 22)))
        {
            g.FillRectangle(bandBrush, bandRect);
        }
        using (var topPen = new Pen(Color.FromArgb(215, 220, 168, 58), 2f * layoutScale))
        using (var botPen = new Pen(Color.FromArgb(215, 185, 58, 52), 2f * layoutScale))
        {
            g.DrawLine(topPen, 0, bandY, w, bandY);
            g.DrawLine(botPen, 0, bandY + bandH, w, bandY + bandH);
        }

        float padX = 20f * layoutScale;
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var titleFont = CreateHudFont(28F, FontStyle.Bold, layoutScale);
        using var shadowBrush = new SolidBrush(Color.FromArgb(200, 0, 0, 0));
        using var titleBrush = new SolidBrush(Color.FromArgb(255, 215, 96));

        var titleRect = new RectangleF(padX, bandY + 18f * layoutScale, w - padX * 2f, 56f * layoutScale);
        var shadowRect = new RectangleF(titleRect.X + 2f * layoutScale, titleRect.Y + 3f * layoutScale, titleRect.Width, titleRect.Height);
        g.DrawString("ĐANG TRÊN CHIẾN TRẬN", titleFont, shadowBrush, shadowRect, sf);
        g.DrawString("ĐANG TRÊN CHIẾN TRẬN", titleFont, titleBrush, titleRect, sf);

        using var subFont = CreateHudFont(10.5F, FontStyle.Regular, layoutScale);
        using var subBrush = new SolidBrush(Color.FromArgb(215, 214, 220, 226));
        g.DrawString("Sảnh chính đã được khóa — Hoàn thành hoặc thoát trận đấu để tiếp tục",
            subFont, subBrush, new RectangleF(padX, bandY + 76f * layoutScale, w - padX * 2f, 32f * layoutScale), sf);
    }

    private void LoadBackgroundImage()
    {
        _bgImage = BattlefieldTheme.LoadBackgroundImage("lobby_bg.jpg");
    }

    private void DrawTacticalBackground(Graphics g)
    {
        var rect = ClientRectangle;
        if (rect.Width <= 0 || rect.Height <= 0) return;

        if (_bgImage != null)
        {
            float imgW = _bgImage.Width;
            float imgH = _bgImage.Height;
            float scale = MathF.Max(rect.Width / imgW, rect.Height / imgH);
            float drawW = imgW * scale;
            float drawH = imgH * scale;
            float drawX = (rect.Width - drawW) * 0.5f;
            float drawY = (rect.Height - drawH) * 0.5f;
            g.DrawImage(_bgImage, drawX, drawY, drawW, drawH);

            // Subtle smoky vignette so HUD panels stay legible while tank/helicopter scene shines
            using var dimBrush = new SolidBrush(Color.FromArgb(48, 8, 10, 12));
            g.FillRectangle(dimBrush, rect);

            using var vigPath = new GraphicsPath();
            vigPath.AddRectangle(rect);
            using var vigBrush = new PathGradientBrush(vigPath)
            {
                CenterPoint = new PointF(rect.Width * 0.45f, rect.Height * 0.48f),
                CenterColor = Color.FromArgb(0, 0, 0, 0),
                SurroundColors = new[] { Color.FromArgb(135, 8, 10, 12) }
            };
            g.FillRectangle(vigBrush, rect);
        }
        else
        {
            using var bgBrush = new LinearGradientBrush(
                rect,
                Color.FromArgb(18, 20, 22),
                Color.FromArgb(28, 32, 34),
                LinearGradientMode.ForwardDiagonal);
            g.FillRectangle(bgBrush, rect);
        }
    }

    private void InitAmbientParticles(int width, int height)
    {
        _ambientParticles.Clear();
        Color[] dustPalette =
        {
            Color.FromArgb(195, 190, 178),
            Color.FromArgb(168, 162, 152)
        };
        Color[] sparkPalette =
        {
            Color.FromArgb(253, 224, 102),
            Color.FromArgb(249, 115, 22),
            Color.FromArgb(239, 68, 68)
        };

        for (int i = 0; i < 34; i++)
        {
            _ambientParticles.Add(new BattlefieldParticle
            {
                X = (float)(_ambientRng.NextDouble() * width),
                Y = (float)(_ambientRng.NextDouble() * height),
                Vx = 28f + (float)(_ambientRng.NextDouble() * 56f),
                Vy = -20f + (float)(_ambientRng.NextDouble() * 36f),
                Size = 1.8f + (float)(_ambientRng.NextDouble() * 2.8f),
                Phase = (float)(_ambientRng.NextDouble() * Math.PI * 2.0),
                SwayAmp = 4f + (float)(_ambientRng.NextDouble() * 8f),
                SwayFreq = 0.8f + (float)(_ambientRng.NextDouble() * 1.4f),
                Alpha = 38 + _ambientRng.Next(58),
                Color = dustPalette[i % dustPalette.Length],
                IsSpark = false,
                IsForeground = false
            });
        }

        for (int i = 0; i < 22; i++)
        {
            _ambientParticles.Add(new BattlefieldParticle
            {
                X = (float)(_ambientRng.NextDouble() * width),
                Y = (float)(_ambientRng.NextDouble() * height),
                Vx = 80f + (float)(_ambientRng.NextDouble() * 110f),
                Vy = -60f + (float)(_ambientRng.NextDouble() * 48f),
                Size = 1.8f + (float)(_ambientRng.NextDouble() * 2.0f),
                Phase = (float)(_ambientRng.NextDouble() * Math.PI * 2.0),
                SwayAmp = 6f + (float)(_ambientRng.NextDouble() * 12f),
                SwayFreq = 1.8f + (float)(_ambientRng.NextDouble() * 2.2f),
                Alpha = 145 + _ambientRng.Next(95),
                Color = sparkPalette[i % sparkPalette.Length],
                IsSpark = true,
                IsForeground = i < 6
            });
        }

        _ambientInitialized = true;
    }

    private void UpdateAmbientParticles(float dt)
    {
        int w = ClientSize.Width;
        int h = ClientSize.Height;
        if (w <= 0 || h <= 0) return;

        if (!_ambientInitialized)
        {
            InitAmbientParticles(w, h);
        }

        _ambientTime += dt;
        if (_ambientTime > 10000f) _ambientTime -= 10000f;

        foreach (var p in _ambientParticles)
        {
            p.X += p.Vx * dt;
            p.Y += (p.Vy + MathF.Sin(_ambientTime * p.SwayFreq + p.Phase) * p.SwayAmp) * dt;

            if (p.X > w + 16f)
            {
                p.X = -16f;
                p.Y = (float)(_ambientRng.NextDouble() * h);
            }
            if (p.Y < -16f) p.Y = h + 12f;
            else if (p.Y > h + 16f) p.Y = -12f;
        }
    }

    private void DrawBattlefieldAtmosphere(Graphics g, bool foreground)
    {
        if (!AppSettings.Instance.AnimationsEnabled || _ambientParticles.Count == 0) return;

        foreach (var p in _ambientParticles)
        {
            if (p.IsForeground != foreground) continue;

            if (!p.IsSpark)
            {
                using var b = new SolidBrush(Color.FromArgb(p.Alpha, p.Color));
                g.FillEllipse(b, p.X - p.Size * 0.5f, p.Y - p.Size * 0.5f, p.Size, p.Size);
            }
            else
            {
                using var dotBrush = new SolidBrush(Color.FromArgb(p.Alpha, 255, 236, 130));
                g.FillEllipse(dotBrush, p.X - p.Size * 0.55f, p.Y - p.Size * 0.55f, p.Size * 1.1f, p.Size * 1.1f);
            }
        }
    }

    private static void DrawUtilityIconCard(Graphics g, RectangleF r, string kind, string label, Color accent)
    {
        using var pen = new Pen(accent, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = r.Width * 0.5f;
        float cy = r.Height * 0.36f;

        if (kind == "logout")
        {
            g.DrawArc(pen, cx - 8, cy - 7, 16, 16, -50, 280);
            g.DrawLine(pen, cx, cy - 10, cx, cy);
        }
        else if (kind == "settings")
        {
            // Smooth 6-tooth rounded outline gear matching reference icon
            const int ptsCount = 72;
            var gearPts = new PointF[ptsCount];
            for (int i = 0; i < ptsCount; i++)
            {
                float theta = i * (2f * MathF.PI / ptsCount);
                float rad = 8.4f + 2.3f * MathF.Cos(6f * theta - MathF.PI * 0.5f);
                gearPts[i] = new PointF(cx + MathF.Cos(theta) * rad, cy + MathF.Sin(theta) * rad);
            }
            using var gearPen = new Pen(accent, 1.8f) { LineJoin = LineJoin.Round };
            g.DrawPolygon(gearPen, gearPts);
            g.DrawEllipse(gearPen, cx - 3.2f, cy - 3.2f, 6.4f, 6.4f);
        }
        else
        {
            g.DrawArc(pen, cx - 7, cy - 8, 14, 14, 180, 180);
            g.DrawLine(pen, cx - 7, cy - 1, cx - 9, cy + 5);
            g.DrawLine(pen, cx + 7, cy - 1, cx + 9, cy + 5);
            g.DrawLine(pen, cx - 9, cy + 5, cx + 9, cy + 5);
            g.DrawArc(pen, cx - 2.5f, cy + 5, 5, 4, 0, 180);
        }

        using var lblFont = CreateHudFont(7.5F, FontStyle.Bold);
        using var lblBrush = new SolidBrush(Color.FromArgb(225, 235, 245));
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(label, lblFont, lblBrush, new RectangleF(0, r.Height * 0.56f, r.Width, r.Height * 0.38f), sf);
    }

    private void DrawEloFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        var user = SessionService.Instance.CurrentUser;
        int elo = user?.EloRating ?? 1200;
        var rank = RankSystem.Resolve(elo, _currentEliteRank);

        using var ringPen = new Pen(Color.FromArgb(200, rank.PrimaryColor), 3f);
        g.DrawEllipse(ringPen, 9, 9, r.Width - 18, r.Height - 18);

        using var lblFont = CreateHudFont(8.2F, FontStyle.Bold);
        using var valFont = CreateHudFont(21F, FontStyle.Bold);
        using var tierFont = CreateHudFont(7.6F, FontStyle.Bold);
        using var lblBrush = new SolidBrush(Color.FromArgb(220, 226, 232));
        using var valBrush = new SolidBrush(Color.White);
        using var tierBrush = new SolidBrush(rank.PrimaryColor);

        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("ELO", lblFont, lblBrush, new RectangleF(0, 16, r.Width, 18), sf);
        g.DrawString(elo.ToString(), valFont, valBrush, new RectangleF(0, 34, r.Width, 42), sf);

        // Draw rank icon directly to the left of the rank name
        float iconSize = 15f;
        float gap = 3f;
        SizeF textSize = g.MeasureString(rank.DisplayName, tierFont);
        float totalW = iconSize + gap + textSize.Width;
        float startX = (r.Width - totalW) * 0.5f;
        float rowY = 81f;

        RankSystem.DrawRankIcon(g, new RectangleF(startX, rowY + 2f, iconSize, iconSize), rank.Tier);
        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString(rank.DisplayName, tierFont, tierBrush, new RectangleF(startX + iconSize + gap, rowY, textSize.Width + 6f, 20f), sfLeft);
    }

    private void DrawRankBoxFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        string rankText = _currentRank > 0 ? $"HẠNG #{_currentRank}" : "HẠNG #--";
        float h = w.HoverProgress;

        // Left mini podium icon (3 ascending bars)
        Color podiumColor = Color.FromArgb(241, 196, 15);
        using (var podBrush = new SolidBrush(podiumColor))
        {
            g.FillRectangle(podBrush, 12, 31, 4, 9);
            g.FillRectangle(podBrush, 18, 22, 4, 18);
            g.FillRectangle(podBrush, 24, 27, 4, 13);
        }

        using var titleFont = CreateHudFont(10.2F, FontStyle.Bold);
        using var subFont = CreateHudFont(7.8F, FontStyle.Regular);
        using var titleBrush = new SolidBrush(podiumColor);
        using var subBrush = new SolidBrush(Color.FromArgb(195, 222, 250));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString(rankText, titleFont, titleBrush, new RectangleF(34, 7, r.Width - 68, 22), sfLeft);
        g.DrawString("Bảng xếp hạng", subFont, subBrush, new RectangleF(34, 29, r.Width - 68, 18), sfLeft);

        // Right clickable chevron pill
        float pillX = r.Width - 30 + h * 2f;
        var pillRect = new RectangleF(pillX, 14, 20, 26);
        using (var pillBg = new SolidBrush(Color.FromArgb((int)(55 + 75 * h), 212, 175, 75)))
        using (var pillPen = new Pen(Color.FromArgb((int)(140 + 100 * h), 234, 198, 98), 1.1f))
        {
            g.FillRectangle(pillBg, pillRect);
            g.DrawRectangle(pillPen, pillRect.X, pillRect.Y, pillRect.Width, pillRect.Height);
        }

        using var arrowFont = CreateHudFont(12F, FontStyle.Bold);
        using var arrowBrush = new SolidBrush(Color.White);
        var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("›", arrowFont, arrowBrush, new RectangleF(pillRect.X, pillRect.Y - 1, pillRect.Width, pillRect.Height), sfCenter);

        // Subtle bottom clickable lip
        using var lipPen = new Pen(Color.FromArgb((int)(120 + 110 * h), 241, 196, 15), 2f);
        g.DrawLine(lipPen, 10, r.Height - 3, r.Width - 10, r.Height - 3);
    }

    private void DrawQuickJoinFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        float h = w.HoverProgress;
        bool animOn = AppSettings.Instance.AnimationsEnabled;
        if (animOn && h > 0.01f)
        {
            // Speed-boost energy wash & racing streaks left -> right
            Color washColor = _isQuickMatching
                ? Color.FromArgb((int)(60 * h), 248, 113, 113)
                : Color.FromArgb((int)(65 * h), 255, 224, 110);
            using (var wash = new LinearGradientBrush(
                r,
                Color.FromArgb(0, washColor.R, washColor.G, washColor.B),
                washColor,
                LinearGradientMode.Horizontal))
            {
                g.FillRectangle(wash, r);
            }

            float[] laneYs = { 16f, 34f, 56f, 78f, 96f };
            float[] laneLengths = { 54f, 76f, 44f, 68f, 50f };
            for (int i = 0; i < laneYs.Length; i++)
            {
                float t = (_quickJoinBoostPhase + i * 0.23f) % 1f;
                float x = -laneLengths[i] + t * (r.Width + laneLengths[i]);
                float len = laneLengths[i];
                int alpha = Math.Clamp((int)(h * (130 + (i % 2) * 55)), 0, 210);
                Color streakCol = _isQuickMatching
                    ? Color.FromArgb(alpha, 252, 165, 165)
                    : Color.FromArgb(alpha, 255, 232, 130);
                using var streakPen = new Pen(streakCol, 2f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                g.DrawLine(streakPen, x, laneYs[i], x + len, laneYs[i]);
            }
        }

        if (_isQuickMatching)
        {
            DrawQuickJoinBottomFire(g, r, animOn);

            int elapsedSec = Math.Max(0, (int)(DateTime.Now - _quickMatchStartedAt).TotalSeconds);
            string timerText = $"{elapsedSec / 60:D2}:{elapsedSec % 60:D2}";

            // Top-right queue elapsed timer badge
            var badgeRect = new RectangleF(r.Width - 70, 8, 60, 22);
            using (var badgeBg = new SolidBrush(Color.FromArgb(190, 28, 12, 14)))
            using (var badgePen = new Pen(Color.FromArgb(248, 113, 113), 1f))
            {
                g.FillRectangle(badgeBg, badgeRect);
                g.DrawRectangle(badgePen, badgeRect.X, badgeRect.Y, badgeRect.Width, badgeRect.Height);
            }
            using var timerFont = CreateHudFont(9F, FontStyle.Bold);
            using var timerBrush = new SolidBrush(Color.FromArgb(254, 226, 226));
            var sfTimer = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(timerText, timerFont, timerBrush, badgeRect, sfTimer);

            using var cancelTitleFont = CreateHudFont(16.5F, FontStyle.Bold);
            using var cancelSubFont = CreateHudFont(8.8F, FontStyle.Regular);
            using var cancelTitleBrush = new SolidBrush(Color.FromArgb(254, 202, 202));
            using var cancelSubBrush = new SolidBrush(Color.FromArgb(245, 208, 208));

            var sfCancel = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("HỦY GHÉP", cancelTitleFont, cancelTitleBrush, new RectangleF(10, 22, r.Width - 20, 38), sfCancel);
            g.DrawString("Đang tìm đối thủ trong hàng đợi...", cancelSubFont, cancelSubBrush, new RectangleF(10, 60, r.Width - 20, 22), sfCancel);
            return;
        }

        using var titleFont = CreateHudFont(16.5F, FontStyle.Bold);
        using var subFont = CreateHudFont(9F, FontStyle.Regular);
        using var titleBrush = new SolidBrush(Color.FromArgb(255, 232, 130));
        using var subBrush = new SolidBrush(Color.FromArgb(235, 225, 195));

        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        float titleShift = animOn ? h * 4f : 0f;
        g.DrawString("GHÉP NHANH", titleFont, titleBrush, new RectangleF(10 - titleShift * 0.5f, 18, r.Width - 20, 42), sf);

        if (animOn && h > 0.05f)
        {
            float chevronShift = ((_quickJoinBoostPhase * 18f) % 10f);
            using var chevFont = CreateHudFont(14F, FontStyle.Bold);
            using var chevBrush = new SolidBrush(Color.FromArgb(Math.Clamp((int)(h * 240), 0, 255), 255, 240, 165));
            g.DrawString("»", chevFont, chevBrush, new PointF(r.Width - 42 + chevronShift, 24));
        }

        g.DrawString("Tìm đối thủ ngẫu nhiên ngay", subFont, subBrush, new RectangleF(10, 62, r.Width - 20, 26), sf);
    }

    private void DrawQuickJoinBottomFire(Graphics g, RectangleF r, bool animOn)
    {
        var prevSmoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        try
        {
            const float px = 4f;
            int cols = Math.Max(1, (int)Math.Floor((r.Width - 6f) / px));
            float startX = (r.Width - cols * px) * 0.5f;
            int frame = animOn ? (int)(_quickJoinFirePhase * 2.5f) : 0;

            for (int col = 0; col < cols; col++)
            {
                float normX = cols > 1 ? col / (float)(cols - 1) : 0.5f;
                float edgeTaper = Math.Clamp(MathF.Min(normX, 1f - normX) * 5.5f, 0.35f, 1f);

                float w1 = MathF.Sin(frame * 0.72f + col * 0.65f);
                float w2 = MathF.Cos(frame * 1.15f - col * 1.13f);
                int hash = ((col * 73856093) ^ (frame * 19349663)) & 0x7fffffff;
                float jitter = (hash % 100) / 100f;

                int maxRows = animOn ? 6 : 3;
                float rawH = (1.1f + (w1 * 0.5f + 0.5f) * 2.2f + (w2 * 0.5f + 0.5f) * 1.6f + jitter * 1.1f) * edgeTaper;
                int hRows = Math.Clamp((int)MathF.Round(rawH), 1, maxRows);

                for (int row = 0; row < hRows; row++)
                {
                    float ratio = (row + 0.5f) / hRows;
                    float dither = (((col + row + frame) & 1) == 0) ? -0.06f : 0.06f;
                    float band = ratio + dither;

                    Color c;
                    if (band < 0.25f)
                    {
                        c = ((col + row) & 1) == 0
                            ? Color.FromArgb(255, 254, 240, 138)
                            : Color.FromArgb(255, 253, 224, 71);
                    }
                    else if (band < 0.52f)
                    {
                        c = Color.FromArgb(245, 249, 115, 22);
                    }
                    else if (band < 0.78f)
                    {
                        c = Color.FromArgb(230, 234, 88, 12);
                    }
                    else
                    {
                        c = Color.FromArgb(200, 185, 28, 28);
                    }

                    using var b = new SolidBrush(c);
                    g.FillRectangle(b, startX + col * px, r.Height - (row + 1) * px, px, px);
                }
            }

            if (animOn)
            {
                const int sparkCount = 9;
                for (int i = 0; i < sparkCount; i++)
                {
                    int life = (frame + i * 3) % 8;
                    int sparkCol = Math.Clamp(((i * 11 + frame / 2 + (i % 3) * 5) % cols), 0, cols - 1);
                    int baseRow = 4 + (life / 2); // 4..7 rows up (1-4 rows above flame edge)
                    int alpha = Math.Clamp(235 - life * 24, 65, 255);
                    Color sparkColor = life < 3
                        ? Color.FromArgb(alpha, 253, 224, 71)
                        : life < 6
                            ? Color.FromArgb(alpha, 249, 115, 22)
                            : Color.FromArgb(alpha, 185, 28, 28);

                    using var sb = new SolidBrush(sparkColor);
                    g.FillRectangle(sb, startX + sparkCol * px, r.Height - (baseRow + 1) * px, px, px);
                }
            }
        }
        finally
        {
            g.SmoothingMode = prevSmoothing;
        }
    }

    private static void DrawActionSubCard(Graphics g, RectangleF r, string title, string sub, Color accent)
    {
        using var titleFont = CreateHudFont(9.5F, FontStyle.Bold);
        using var subFont = CreateHudFont(7.6F, FontStyle.Regular);
        using var titleBrush = new SolidBrush(accent);
        using var subBrush = new SolidBrush(Color.FromArgb(200, 220, 235));

        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(title, titleFont, titleBrush, new RectangleF(6, 6, r.Width - 12, 22), sf);
        g.DrawString(sub, subFont, subBrush, new RectangleF(6, 26, r.Width - 12, 18), sf);
    }

    private void DrawMoneyBarFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        var user = SessionService.Instance.CurrentUser;
        int coins = user?.Coins ?? 0;
        int wins = user?.Wins ?? 0;

        using (var coinFill = new SolidBrush(Color.FromArgb(250, 204, 21)))
        using (var coinPen = new Pen(Color.FromArgb(254, 240, 138), 1.5f))
        {
            g.FillEllipse(coinFill, 18, 15, 20, 20);
            g.DrawEllipse(coinPen, 18, 15, 20, 20);
        }

        using var valFont = CreateHudFont(11F, FontStyle.Bold);
        using var subFont = CreateHudFont(9.5F, FontStyle.Bold);
        using var coinBrush = new SolidBrush(Color.FromArgb(242, 204, 88));
        using var winBrush = new SolidBrush(Color.FromArgb(212, 218, 224));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString($"{coins:N0} Xu", valFont, coinBrush, new RectangleF(46, 0, 170, r.Height), sfLeft);
        g.DrawString($"★ {wins} Chiến thắng", subFont, winBrush, new RectangleF(215, 0, 165, r.Height), sfLeft);
    }

    private static void DrawTopUpButtonFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        using var btnFont = CreateHudFont(9.5F, FontStyle.Bold);
        using var btnBrush = new SolidBrush(Color.White);
        var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("+ NẠP XU", btnFont, btnBrush, r, sfCenter);
    }

    private void DrawAttitudeFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        int rep = SessionService.Instance.CurrentUser?.Reputation ?? 10;
        float ratio = Math.Clamp(rep / 10f, 0f, 1f);

        var arcRect = new RectangleF(12, 12, r.Width - 24, r.Height - 24);
        using var bgArc = new Pen(Color.FromArgb(45, 255, 255, 255), 6f);
        using var fgArc = new Pen(rep >= 6 ? Color.FromArgb(146, 196, 118) : Color.FromArgb(224, 114, 62), 6f);
        g.DrawEllipse(bgArc, arcRect);
        if (ratio > 0f)
        {
            g.DrawArc(fgArc, arcRect, -90f, 360f * ratio);
        }

        using var lblFont = CreateHudFont(8.5F, FontStyle.Bold);
        using var valFont = CreateHudFont(22F, FontStyle.Bold);
        using var subFont = CreateHudFont(8F, FontStyle.Regular);
        using var lblBrush = new SolidBrush(Color.FromArgb(186, 218, 162));
        using var valBrush = new SolidBrush(Color.White);
        using var subBrush = new SolidBrush(Color.FromArgb(204, 212, 204));

        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("UY TÍN", lblFont, lblBrush, new RectangleF(0, 26, r.Width, 22), sf);
        g.DrawString($"{rep}/10", valFont, valBrush, new RectangleF(0, 54, r.Width, 48), sf);
        g.DrawString("Thái độ thi đấu", subFont, subBrush, new RectangleF(0, 108, r.Width, 20), sf);
    }

    private void DrawProfileFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        var user = SessionService.Instance.CurrentUser;
        string username = string.IsNullOrWhiteSpace(user?.Username) ? "Khách" : user.Username;
        string initial = username.Substring(0, 1).ToUpperInvariant();
        int total = user?.TotalGames ?? 0;
        double winRate = user?.WinRate ?? 0;

        var avatarRect = new RectangleF(20, 26, 86, 86);
        if (_profileAvatarBitmap != null)
        {
            var state = g.Save();
            using var clipPath = new GraphicsPath();
            clipPath.AddEllipse(avatarRect);
            g.SetClip(clipPath, CombineMode.Intersect);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(_profileAvatarBitmap, avatarRect);
            g.Restore(state);
        }
        else
        {
            using (var avBrush = new LinearGradientBrush(avatarRect, Color.FromArgb(88, 102, 72), Color.FromArgb(46, 54, 38), LinearGradientMode.ForwardDiagonal))
            {
                g.FillEllipse(avBrush, avatarRect);
            }
            using var initFont = CreateHudFont(28F, FontStyle.Bold);
            using var initBrush = new SolidBrush(Color.White);
            var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(initial, initFont, initBrush, avatarRect, sfCenter);
        }
        using (var avPen = new Pen(Color.FromArgb(200, 212, 175, 75), 2f))
        {
            g.DrawEllipse(avPen, avatarRect);
        }

        using var whiteBrush = new SolidBrush(Color.White);

        using var nameFont = CreateHudFont(15F, FontStyle.Bold);
        using var metaFont = CreateHudFont(9.5F, FontStyle.Regular);
        using var linkFont = CreateHudFont(9F, FontStyle.Bold);
        using var metaBrush = new SolidBrush(Color.FromArgb(194, 200, 206));
        using var linkBrush = new SolidBrush(Color.FromArgb(234, 194, 88));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString(username, nameFont, whiteBrush, new RectangleF(122, 26, r.Width - 134, 34), sfLeft);

        using var sfMeasure = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap
        };
        const string regionPrefix = "Khu vực: VN";
        float prefixW = g.MeasureString(regionPrefix, metaFont, 300, sfMeasure).Width;
        g.DrawString(regionPrefix, metaFont, metaBrush, new RectangleF(122, 62, prefixW + 10f, 22), sfMeasure);

        float flagX = 122f + prefixW + 6f;
        DrawVietnamFlag(g, new RectangleF(flagX, 67f, 18f, 12f));

        string modeText = $"• {GetConnectionModeLabel()}";
        float modeX = flagX + 24f;
        g.DrawString(modeText, metaFont, metaBrush, new RectangleF(modeX, 62, MathF.Max(40f, r.Width - modeX - 12f), 22), sfMeasure);

        g.DrawString($"Số trận: {total}  •  Tỉ lệ thắng: {winRate}%", metaFont, metaBrush, new RectangleF(122, 86, r.Width - 134, 22), sfLeft);
        g.DrawString("Nhấn để xem hồ sơ chi tiết ›", linkFont, linkBrush, new RectangleF(20, r.Height - 36, r.Width - 40, 24), sfLeft);
    }

    private static string GetConnectionModeLabel()
    {
        try
        {
            string host = ServerConfig.BaseUri.Host;
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
            {
                return "LAN";
            }

            if (System.Net.IPAddress.TryParse(host, out var ip))
            {
                if (System.Net.IPAddress.IsLoopback(ip)) return "LAN";
                byte[] b = ip.GetAddressBytes();
                if (b.Length == 4)
                {
                    if (b[0] == 10 ||
                        (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                        (b[0] == 192 && b[1] == 168) ||
                        (b[0] == 169 && b[1] == 254))
                    {
                        return "LAN";
                    }
                }
            }
        }
        catch { }

        return "Online";
    }

    private static void DrawVietnamFlag(Graphics g, RectangleF rect)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var redBrush = new SolidBrush(Color.FromArgb(218, 37, 29)))
        using (var borderPen = new Pen(Color.FromArgb(160, 255, 255, 255), 0.8f))
        {
            g.FillRectangle(redBrush, rect);
            g.DrawRectangle(borderPen, rect.X, rect.Y, rect.Width, rect.Height);
        }

        float cx = rect.X + rect.Width * 0.5f;
        float cy = rect.Y + rect.Height * 0.5f;
        float outerR = rect.Height * 0.36f;
        float innerR = outerR * 0.382f;
        var pts = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = (-90f + i * 36f) * (MathF.PI / 180f);
            float rad = (i % 2 == 0) ? outerR : innerR;
            pts[i] = new PointF(cx + MathF.Cos(angle) * rad, cy + MathF.Sin(angle) * rad);
        }

        using (var starBrush = new SolidBrush(Color.FromArgb(255, 255, 0)))
        {
            g.FillPolygon(starBrush, pts);
        }

        g.Restore(saved);
    }

    private static void DrawMatchHistoryCard(Graphics g, RectangleF r, Hud3DWidget w)
    {
        Color accent = Color.FromArgb(218, 224, 230);
        using var pen = new Pen(accent, 2.3f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        float ix = 30f;
        float iy = r.Height * 0.5f;
        float rad = 13f;

        // Static counter-clockwise arrow ring
        g.DrawArc(pen, ix - rad, iy - rad, rad * 2f, rad * 2f, -135f, 285f);

        float tipAngle = -135f * (MathF.PI / 180f);
        float tipX = ix + MathF.Cos(tipAngle) * rad;
        float tipY = iy + MathF.Sin(tipAngle) * rad;
        g.DrawLine(pen, tipX, tipY, tipX + 6f, tipY - 1.5f);
        g.DrawLine(pen, tipX, tipY, tipX - 1f, tipY - 6f);

        // Static inner clock hands (L-shape: 12 o'clock and 3 o'clock)
        g.DrawLine(pen, ix, iy - 6.5f, ix, iy);
        g.DrawLine(pen, ix, iy, ix + 5.5f, iy);

        using var titleFont = CreateHudFont(12F, FontStyle.Bold);
        using var subFont = CreateHudFont(8.5F, FontStyle.Regular);
        using var titleBrush = new SolidBrush(accent);
        using var subBrush = new SolidBrush(Color.FromArgb(190, 196, 202));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString("LỊCH SỬ ĐẤU", titleFont, titleBrush, new RectangleF(56, 18, r.Width - 66, 28), sfLeft);
        g.DrawString("Xem lại các trận đã chơi", subFont, subBrush, new RectangleF(56, 46, r.Width - 66, 22), sfLeft);
    }

    private static void DrawMidMenuCard(Graphics g, RectangleF r, string kind, string title, string sub, Color accent)
    {
        using var pen = new Pen(accent, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float ix = 26f;
        float iy = r.Height * 0.5f;

        if (kind == "shop")
        {
            g.DrawRectangle(pen, ix - 9, iy - 5, 20, 14);
            g.DrawArc(pen, ix - 4, iy - 12, 10, 12, 180, 180);
        }
        else
        {
            g.DrawRectangle(pen, ix - 8, iy - 11, 18, 22);
            g.DrawLine(pen, ix - 4, iy - 5, ix + 6, iy - 5);
            g.DrawLine(pen, ix - 4, iy, ix + 6, iy);
            g.DrawLine(pen, ix - 4, iy + 5, ix + 4, iy + 5);
        }

        using var titleFont = CreateHudFont(12F, FontStyle.Bold);
        using var subFont = CreateHudFont(8.5F, FontStyle.Regular);
        using var titleBrush = new SolidBrush(accent);
        using var subBrush = new SolidBrush(Color.FromArgb(195, 212, 232));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString(title, titleFont, titleBrush, new RectangleF(56, 18, r.Width - 66, 28), sfLeft);
        g.DrawString(sub, subFont, subBrush, new RectangleF(56, 46, r.Width - 66, 22), sfLeft);
    }

    private void DrawNewsFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        var slide = _newsSlides[_newsIndex];

        using var tagFont = CreateHudFont(8.5F, FontStyle.Bold);
        using var titleFont = CreateHudFont(14.5F, FontStyle.Bold);
        using var bodyFont = CreateHudFont(10F, FontStyle.Regular);
        using var hintFont = CreateHudFont(8.2F, FontStyle.Italic);

        using var tagBrush = new SolidBrush(Color.FromArgb(234, 194, 88));
        using var titleBrush = new SolidBrush(Color.White);
        using var bodyBrush = new SolidBrush(Color.FromArgb(204, 210, 216));
        using var hintBrush = new SolidBrush(Color.FromArgb(162, 170, 178));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Near };
        g.DrawString($"◆  {slide.Tag}", tagFont, tagBrush, new RectangleF(24, 20, r.Width - 48, 22), sfLeft);
        g.DrawString(slide.Title, titleFont, titleBrush, new RectangleF(24, 46, r.Width - 48, 34), sfLeft);
        g.DrawString(slide.Body, bodyFont, bodyBrush, new RectangleF(24, 88, r.Width - 48, 74), sfLeft);
        g.DrawString("Nhấn để chuyển bản tin ›", hintFont, hintBrush, new RectangleF(24, r.Height - 34, 220, 20), sfLeft);

        for (int i = 0; i < _newsSlides.Length; i++)
        {
            float dx = r.Width - 82 + i * 20;
            float dy = r.Height - 30;
            using var dotBrush = new SolidBrush(i == _newsIndex ? Color.FromArgb(234, 194, 88) : Color.FromArgb(85, 160, 168, 176));
            g.FillEllipse(dotBrush, dx, dy, 10, 10);
        }
    }

    private void SetQuickJoinQueueState(bool queued)
    {
        _isQuickMatching = queued;
        _quickMatchStartedAt = DateTime.Now;
        _lastQueueSeconds = queued ? 0 : -1;

        var w = _widgets.FirstOrDefault(x => x.Id == "QuickJoin");
        if (w != null)
        {
            if (queued)
            {
                w.FillColorTop = Color.FromArgb(230, 82, 24, 24);
                w.FillColorBottom = Color.FromArgb(240, 44, 14, 16);
                w.BorderColor = Color.FromArgb(230, 248, 113, 113);
                w.GlowColor = Color.FromArgb(175, 239, 68, 68);
            }
            else
            {
                w.FillColorTop = Color.FromArgb(230, 58, 44, 16);
                w.FillColorBottom = Color.FromArgb(240, 30, 22, 8);
                w.BorderColor = Color.FromArgb(220, 241, 196, 15);
                w.GlowColor = Color.FromArgb(165, 245, 180, 40);
            }
            w.InvalidateContent();
        }
        Invalidate();
    }

    private void Realtime_OnQuickMatchCancelled()
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            SfxService.PlayStopMatching();
            SetQuickJoinQueueState(false);
        });
    }

    private void Realtime_OnQuickMatchFound(QuickMatchFoundEvent ev)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            SfxService.PlayMatchFound();
            SetQuickJoinQueueState(false);
            var room = new RoomModel
            {
                RoomCode = ev.RoomCode,
                HostUserId = ev.HostUserId,
                HostUsername = ev.HostUsername,
                GuestUsername = ev.GuestUsername,
                BetAmount = ev.BetAmount,
                Status = "waiting"
            };
            JoinRoom(room);
        });
    }

    private void JoinRoom(RoomModel room)
    {
        if (_isQuickMatching)
        {
            SetQuickJoinQueueState(false);
            _ = RealtimeService.Instance.CancelQuickMatchAsync();
        }
        var me = SessionService.Instance.CurrentUser;
        if (me != null)
        {
            RankProgressionTracker.OnMatchStarted(RankSystem.Resolve(me.EloRating, _currentEliteRank));
        }
        var roomForm = new RoomForm(room);
        roomForm.Show();
        this.Hide();
    }

    private void OpenRoomListForm()
    {
        using var form = new RoomListForm();
        if (form.ShowDialog(this) == DialogResult.OK && form.SelectedRoom != null)
        {
            JoinRoom(form.SelectedRoom);
        }
    }

    private async void HandleQuickJoinClick()
    {
        if (_isQuickMatching)
        {
            SfxService.PlayStopMatching();
            SetQuickJoinQueueState(false);
            await RealtimeService.Instance.CancelQuickMatchAsync();
            return;
        }

        SetQuickJoinQueueState(true);
        bool ok = await RealtimeService.Instance.JoinQuickMatchAsync();
        if (ok)
        {
            SfxService.PlayStartMatching();
        }
        else
        {
            SetQuickJoinQueueState(false);
            ShowError("Không thể kết nối máy chủ để vào hàng đợi ghép nhanh!");
        }
    }

    private void HandleVsBotClick()
    {
        if (_isQuickMatching)
        {
            SetQuickJoinQueueState(false);
            _ = RealtimeService.Instance.CancelQuickMatchAsync();
        }
        var practiceRoom = new RoomModel
        {
            RoomCode = "OFFLINE",
            HostUsername = SessionService.Instance.CurrentUser?.Username ?? "Tôi",
            GuestUsername = "Thiếu Tá Quân Khu (Bot)",
            BetAmount = 0
        };
        var gameForm = new GamePlayForm(practiceRoom, isOnline: false);
        LockForBattle(gameForm);
        gameForm.Show();
    }

    private void OpenDepositForm()
    {
        using var depositForm = new DepositForm();
        depositForm.ShowDialog(this);
    }

    private void OpenProfileForm()
    {
        using var profileForm = new ProfileForm();
        profileForm.ShowDialog(this);
    }

    private void OpenLeaderboard()
    {
        using var lbForm = new LeaderboardForm();
        lbForm.ShowDialog(this);
        _ = RefreshRankAsync();
    }

    private void OpenHistoryForm()
    {
        using var historyForm = new HistoryForm();
        historyForm.ShowDialog(this);
    }

    private void HandleAttitudeClick()
    {
        using var repForm = new ReputationForm();
        repForm.ShowDialog(this);
        InvalidateAllWidgetContent();
        Invalidate();
    }

    private void HandleShopClick()
    {
        using var shopForm = new ShopForm();
        shopForm.ShowDialog(this);
        InvalidateAllWidgetContent();
        Invalidate();
    }

    private void HandleNewsClick()
    {
        _newsIndex = (_newsIndex + 1) % _newsSlides.Length;
        InvalidateWidget("NewsNavigation");
        Invalidate();
    }

    private void HandleNotificationClick()
    {
        string status = RealtimeService.Instance.IsConnected ? "Đã kết nối Realtime" : "Đang ngoại tuyến / Chờ kết nối";
        ShowInfo($"Trạng thái máy chủ ({ServerConfig.BaseUrl}): {status}\nChào mừng bạn đến với Cờ Tư Lệnh Online!", "Thông báo hệ thống");
    }

    private async void HandleSettingsClick()
    {
        using var dlg = new SettingsForm();
        dlg.ShowDialog(this);
        if (dlg.LogoutRequested)
        {
            await PerformLogoutAsync();
            return;
        }
        InvalidateAllWidgetContent();
        Invalidate();
    }

    private async void HandleLogoutClick()
    {
        if (Confirm("Bạn có chắc chắn muốn đăng xuất?"))
        {
            await PerformLogoutAsync();
        }
    }

    private async Task PerformLogoutAsync()
    {
        if (_isQuickMatching)
        {
            SetQuickJoinQueueState(false);
            await RealtimeService.Instance.CancelQuickMatchAsync();
        }
        LoginForm.ClearRememberedSession();
        RankProgressionTracker.Reset();
        BgmService.Stop();
        await RealtimeService.Instance.DisconnectAsync();
        SessionService.Instance.Logout();
        new LoginForm().Show();
        if (_activeInstance == this) _activeInstance = null;
        _blurredLobbyCache?.Dispose();
        _blurredLobbyCache = null;
        this.FormClosed -= LobbyForm_FormClosed;
        RealtimeService.Instance.OnQuickMatchFound -= Realtime_OnQuickMatchFound;
        RealtimeService.Instance.OnQuickMatchCancelled -= Realtime_OnQuickMatchCancelled;
        _animTimer.Stop();
        _newsTimer.Stop();
        foreach (var w in _widgets)
        {
            w.DisposeResources();
        }
        this.Close();
    }
}
