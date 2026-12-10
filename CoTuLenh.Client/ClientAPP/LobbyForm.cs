using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClientAPP;

public partial class LobbyForm : BaseForm
{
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

    private bool _isQuickMatching = false;
    private DateTime _quickMatchStartedAt;
    private int _lastQueueSeconds = -1;

    private readonly (string Tag, string Title, string Body)[] _newsSlides =
    {
        ("CHIẾN DỊCH MÙA 1", "Giải Đấu Cờ Tư Lệnh Toàn Quân", "Leo bảng xếp hạng ELO để nhận huy hiệu Tư Lệnh Tối Cao và phần thưởng Xu mỗi tuần."),
        ("CẬP NHẬT CHIẾN THUẬT", "Chế Độ Đấu Máy & Luyện Tập", "Thử nghiệm đội hình mới với Thiếu Tá Quân Khu trước khi bước vào các phòng cược lớn."),
        ("HỆ THỐNG UY TÍN", "Giữ Vững Điểm Thái Độ 10/10", "Hoàn thành trọn vẹn các ván đấu để duy trì điểm uy tín cao và mở khóa đặc quyền phòng VIP.")
    };

    public LobbyForm()
    {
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
        this.Text = $"Cờ Tư Lệnh Online - Trang Chủ ({ServerConfig.BaseUrl})";

        var refreshed = await AuthService.GetMeAsync();
        if (refreshed != null)
        {
            SessionService.Instance.SetCurrentUser(refreshed, SessionService.Instance.Token);
        }

        UpdateUserInfoDisplay();
        BgmService.StartLobbyMusic();
        _ = RealtimeService.Instance.ConnectAsync();
        await RefreshRankAsync();

        var me = SessionService.Instance.CurrentUser;
        if (me != null)
        {
            var currentRankInfo = RankSystem.Resolve(me.EloRating, _currentEliteRank);
            if (RankProgressionTracker.ConsumeRankUpIfAny(currentRankInfo, out var oldRank) && oldRank != null)
            {
                using var rankUp = new RankUpForm(oldRank, currentRankInfo);
                rankUp.ShowDialog(this);
            }
        }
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
        InvalidateAllWidgetContent();
        Invalidate();
    }

    private void AnimTimer_Tick(object? sender, EventArgs e)
    {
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

        if (dirty)
        {
            Invalidate();
        }
    }

    private void LobbyForm_MouseMove(object? sender, MouseEventArgs e)
    {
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
        if (e.Button != MouseButtons.Left) return;
        if (_hoveredWidget != null)
        {
            _pressedWidget = _hoveredWidget;
            _pressedWidget.IsPressed = true;
        }
    }

    private void LobbyForm_MouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        var pressed = _pressedWidget;
        if (pressed != null)
        {
            pressed.IsPressed = false;
            _pressedWidget = null;
            if (pressed.HitTest(e.Location))
            {
                SfxService.PlayClick();
                pressed.OnClick?.Invoke();
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        DrawTacticalBackground(g);

        float layoutScale = MathF.Min(ClientSize.Width / 1280f, ClientSize.Height / 720f);
        _camera.Fov = 960f * layoutScale;
        _camera.Distance = 960f * layoutScale;
        _camera.ViewportCenter = new PointF(ClientSize.Width * 0.5f, ClientSize.Height * 0.5f);

        foreach (var w in _widgets)
        {
            w.Render(g, _camera, layoutScale);
        }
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

        using var lblFont = new Font("Segoe UI", 7.5F, FontStyle.Bold);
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

        using var lblFont = new Font("Segoe UI", 8.2F, FontStyle.Bold);
        using var valFont = new Font("Segoe UI", 21F, FontStyle.Bold);
        using var tierFont = new Font("Segoe UI", 7.6F, FontStyle.Bold);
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

        using var titleFont = new Font("Segoe UI", 10.2F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 7.8F, FontStyle.Regular);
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

        using var arrowFont = new Font("Segoe UI", 12F, FontStyle.Bold);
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
            using var timerFont = new Font("Segoe UI", 9F, FontStyle.Bold);
            using var timerBrush = new SolidBrush(Color.FromArgb(254, 226, 226));
            var sfTimer = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(timerText, timerFont, timerBrush, badgeRect, sfTimer);

            using var cancelTitleFont = new Font("Segoe UI", 16.5F, FontStyle.Bold);
            using var cancelSubFont = new Font("Segoe UI", 8.8F, FontStyle.Regular);
            using var cancelTitleBrush = new SolidBrush(Color.FromArgb(254, 202, 202));
            using var cancelSubBrush = new SolidBrush(Color.FromArgb(245, 208, 208));

            var sfCancel = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("HỦY GHÉP", cancelTitleFont, cancelTitleBrush, new RectangleF(10, 22, r.Width - 20, 38), sfCancel);
            g.DrawString("Đang tìm đối thủ trong hàng đợi...", cancelSubFont, cancelSubBrush, new RectangleF(10, 60, r.Width - 20, 22), sfCancel);
            return;
        }

        using var titleFont = new Font("Segoe UI", 16.5F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 9F, FontStyle.Regular);
        using var titleBrush = new SolidBrush(Color.FromArgb(255, 232, 130));
        using var subBrush = new SolidBrush(Color.FromArgb(235, 225, 195));

        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        float titleShift = animOn ? h * 4f : 0f;
        g.DrawString("GHÉP NHANH", titleFont, titleBrush, new RectangleF(10 - titleShift * 0.5f, 18, r.Width - 20, 42), sf);

        if (animOn && h > 0.05f)
        {
            float chevronShift = ((_quickJoinBoostPhase * 18f) % 10f);
            using var chevFont = new Font("Segoe UI", 14F, FontStyle.Bold);
            using var chevBrush = new SolidBrush(Color.FromArgb(Math.Clamp((int)(h * 240), 0, 255), 255, 240, 165));
            g.DrawString("»", chevFont, chevBrush, new PointF(r.Width - 42 + chevronShift, 24));
        }

        g.DrawString("Tìm đối thủ ngẫu nhiên ngay", subFont, subBrush, new RectangleF(10, 62, r.Width - 20, 26), sf);
    }

    private void DrawQuickJoinBottomFire(Graphics g, RectangleF r, bool animOn)
    {
        // Subtle ember glow along the bottom edge
        var glowRect = new RectangleF(0, r.Height - 24, r.Width, 24);
        using (var emberGlow = new LinearGradientBrush(
            glowRect,
            Color.FromArgb(0, 239, 68, 68),
            Color.FromArgb(135, 249, 115, 22),
            LinearGradientMode.Vertical))
        {
            g.FillRectangle(emberGlow, glowRect);
        }

        if (!animOn) return;

        // Flickering small flame tongues along the bottom edge
        const int flameCount = 18;
        float step = (r.Width - 16f) / flameCount;
        for (int i = 0; i < flameCount; i++)
        {
            float fx = 8f + (i + 0.5f) * step;
            float wave1 = MathF.Sin(_quickJoinFirePhase * 1.4f + i * 1.7f);
            float wave2 = MathF.Cos(_quickJoinFirePhase * 2.1f + i * 2.3f);
            float hOuter = 9f + (wave1 * 0.5f + 0.5f) * 8f + (wave2 * 0.5f + 0.5f) * 4f;
            float wOuter = step * 0.82f;

            var outerPts = new[]
            {
                new PointF(fx - wOuter * 0.5f, r.Height),
                new PointF(fx + wave2 * 2.2f, r.Height - hOuter),
                new PointF(fx + wOuter * 0.5f, r.Height)
            };
            using (var outerBrush = new SolidBrush(Color.FromArgb(185, 249, 115, 22)))
            {
                g.FillPolygon(outerBrush, outerPts);
            }

            float hInner = hOuter * 0.58f;
            float wInner = wOuter * 0.48f;
            var innerPts = new[]
            {
                new PointF(fx - wInner * 0.5f, r.Height),
                new PointF(fx + wave1 * 1.4f, r.Height - hInner),
                new PointF(fx + wInner * 0.5f, r.Height)
            };
            using (var innerBrush = new SolidBrush(Color.FromArgb(225, 253, 224, 71)))
            {
                g.FillPolygon(innerBrush, innerPts);
            }
        }

        // Tiny rising ember sparks from the bottom edge
        for (int i = 0; i < 8; i++)
        {
            float t = (_quickJoinFirePhase * 0.22f + i * 0.137f) % 1f;
            float ex = 16f + ((i * 31f + MathF.Sin(_quickJoinFirePhase + i) * 6f) % (r.Width - 32f));
            float ey = r.Height - 4f - t * 24f;
            int alpha = Math.Clamp((int)((1f - t) * 230), 0, 255);
            using var sparkBrush = new SolidBrush(Color.FromArgb(alpha, 254, 215, 102));
            g.FillEllipse(sparkBrush, ex, ey, 2.8f, 2.8f);
        }
    }

    private static void DrawActionSubCard(Graphics g, RectangleF r, string title, string sub, Color accent)
    {
        using var titleFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 7.6F, FontStyle.Regular);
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

        using var valFont = new Font("Segoe UI", 11F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        using var coinBrush = new SolidBrush(Color.FromArgb(242, 204, 88));
        using var winBrush = new SolidBrush(Color.FromArgb(212, 218, 224));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString($"{coins:N0} Xu", valFont, coinBrush, new RectangleF(46, 0, 170, r.Height), sfLeft);
        g.DrawString($"★ {wins} Chiến thắng", subFont, winBrush, new RectangleF(215, 0, 165, r.Height), sfLeft);
    }

    private static void DrawTopUpButtonFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        using var btnFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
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

        using var lblFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var valFont = new Font("Segoe UI", 22F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 8F, FontStyle.Regular);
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
        using (var avBrush = new LinearGradientBrush(avatarRect, Color.FromArgb(88, 102, 72), Color.FromArgb(46, 54, 38), LinearGradientMode.ForwardDiagonal))
        {
            g.FillEllipse(avBrush, avatarRect);
        }
        using (var avPen = new Pen(Color.FromArgb(200, 212, 175, 75), 2f))
        {
            g.DrawEllipse(avPen, avatarRect);
        }

        using var initFont = new Font("Segoe UI", 28F, FontStyle.Bold);
        using var whiteBrush = new SolidBrush(Color.White);
        var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(initial, initFont, whiteBrush, avatarRect, sfCenter);

        using var nameFont = new Font("Segoe UI", 15F, FontStyle.Bold);
        using var metaFont = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        using var linkFont = new Font("Segoe UI", 9F, FontStyle.Bold);
        using var metaBrush = new SolidBrush(Color.FromArgb(194, 200, 206));
        using var linkBrush = new SolidBrush(Color.FromArgb(234, 194, 88));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString(username, nameFont, whiteBrush, new RectangleF(122, 26, r.Width - 134, 34), sfLeft);
        g.DrawString("Khu vực: VN • LAN", metaFont, metaBrush, new RectangleF(122, 62, r.Width - 134, 22), sfLeft);
        g.DrawString($"Số trận: {total}  •  Tỉ lệ thắng: {winRate}%", metaFont, metaBrush, new RectangleF(122, 86, r.Width - 134, 22), sfLeft);
        g.DrawString("Nhấn để xem hồ sơ chi tiết ›", linkFont, linkBrush, new RectangleF(20, r.Height - 36, r.Width - 40, 24), sfLeft);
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

        using var titleFont = new Font("Segoe UI", 12F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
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

        using var titleFont = new Font("Segoe UI", 12F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
        using var titleBrush = new SolidBrush(accent);
        using var subBrush = new SolidBrush(Color.FromArgb(195, 212, 232));

        var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString(title, titleFont, titleBrush, new RectangleF(56, 18, r.Width - 66, 28), sfLeft);
        g.DrawString(sub, subFont, subBrush, new RectangleF(56, 46, r.Width - 66, 22), sfLeft);
    }

    private void DrawNewsFront(Graphics g, RectangleF r, Hud3DWidget w)
    {
        var slide = _newsSlides[_newsIndex];

        using var tagFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var titleFont = new Font("Segoe UI", 14.5F, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 10F, FontStyle.Regular);
        using var hintFont = new Font("Segoe UI", 8.2F, FontStyle.Italic);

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
        BeginInvoke(() => SetQuickJoinQueueState(false));
    }

    private void Realtime_OnQuickMatchFound(QuickMatchFoundEvent ev)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            SetQuickJoinQueueState(false);
            var room = new RoomModel
            {
                RoomCode = ev.RoomCode,
                HostUserId = ev.HostUserId,
                HostUsername = ev.HostUsername,
                GuestUsername = ev.GuestUsername,
                BetAmount = ev.BetAmount,
                Status = "waiting",
                IsOfflinePractice = false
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
            SetQuickJoinQueueState(false);
            await RealtimeService.Instance.CancelQuickMatchAsync();
            return;
        }

        SetQuickJoinQueueState(true);
        bool ok = await RealtimeService.Instance.JoinQuickMatchAsync();
        if (!ok)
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
        var me = SessionService.Instance.CurrentUser;
        if (me != null)
        {
            RankProgressionTracker.OnMatchStarted(RankSystem.Resolve(me.EloRating, _currentEliteRank));
        }
        var practiceRoom = new RoomModel
        {
            RoomCode = "OFFLINE",
            HostUsername = SessionService.Instance.CurrentUser?.Username ?? "Tôi",
            GuestUsername = "Thiếu Tá Quân Khu (Bot)",
            BetAmount = 0,
            IsOfflinePractice = true
        };
        var gameForm = new GamePlayForm(practiceRoom);
        gameForm.Show();
        this.Hide();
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
