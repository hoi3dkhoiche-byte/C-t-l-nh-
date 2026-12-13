using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text;
using System.Windows.Forms;

namespace ClientAPP;

public partial class HistoryForm : BaseForm
{
    private const int PageSize = 5;

    private List<MatchModel> _allMatches = new();
    private List<MatchModel> _filteredMatches = new();
    private readonly List<MatchCardControl> _cardPool = new();
    private readonly ConcurrentDictionary<string, Bitmap> _avatarCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, bool> _avatarLoading = new(StringComparer.OrdinalIgnoreCase);

    private int _currentPage = 1;
    private bool _isLoadingData = false;

    public HistoryForm()
    {
        InitializeComponent();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        DoubleBuffered = true;

        for (int i = 0; i < PageSize; i++)
        {
            var card = new MatchCardControl(this)
            {
                Visible = false
            };
            _cardPool.Add(card);
            pnlList.Controls.Add(card);
        }

        Load += HistoryForm_Load;
    }

    private async void HistoryForm_Load(object? sender, EventArgs e)
    {
        ApplyResponsiveDialogSize();
        LayoutToolbarControls();
        LayoutFooterControls();
        await LoadHistoryAsync();
    }

    private void ApplyResponsiveDialogSize()
    {
        var wa = Screen.FromControl(this).WorkingArea;
        int chromeW = Math.Max(0, Width - ClientSize.Width);
        int chromeH = Math.Max(0, Height - ClientSize.Height);
        int targetClientW = Math.Min(1120, Math.Max(880, (int)(wa.Width * 0.92f) - chromeW));
        int targetClientH = Math.Min(690, Math.Max(560, (int)(wa.Height * 0.92f) - chromeH));

        ClientSize = new Size(targetClientW, targetClientH);
        Location = new Point(
            wa.Left + Math.Max(0, (wa.Width - Width) / 2),
            wa.Top + Math.Max(0, (wa.Height - Height) / 2));
    }

    private async Task LoadHistoryAsync()
    {
        if (_isLoadingData) return;
        _isLoadingData = true;
        ShowLoading(true);
        btnRefresh.Enabled = false;
        pnlList.Invalidate();

        try
        {
            var me = await AuthService.GetMeAsync();
            if (!IsDisposed && me != null)
            {
                SessionService.Instance.SetCurrentUser(me, SessionService.Instance.Token);
            }

            _allMatches = await GameApiService.Instance.GetMatchHistoryAsync();
        }
        finally
        {
            _isLoadingData = false;
            if (!IsDisposed)
            {
                btnRefresh.Enabled = true;
                ShowLoading(false);
            }
        }

        if (IsDisposed) return;

        pnlHeader.Invalidate();
        ApplyFilterAndBind();
        _ = PreloadAvatarsAsync(_allMatches);
    }

    private static (string AvatarId, string? AvatarUrl, string Username) ResolveMyAvatarInfo(MatchModel m)
    {
        var me = SessionService.Instance.CurrentUser;
        string username = ResolveMyUsername(m);
        string? avatarUrl = !string.IsNullOrWhiteSpace(m.MyAvatarUrl) ? m.MyAvatarUrl : me?.AvatarUrl;
        string avatarId = AvatarService.IsPresetId(m.MyAvatarId)
            ? m.MyAvatarId
            : (me != null && AvatarService.IsPresetId(me.AvatarId) ? me.AvatarId : m.MyAvatarId);
        return (avatarId, avatarUrl, username);
    }

    private async Task PreloadAvatarsAsync(IEnumerable<MatchModel> matches)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tasks = new List<Task>();

        foreach (var m in matches)
        {
            var myInfo = ResolveMyAvatarInfo(m);
            string? myKey = BuildAvatarKey(myInfo.AvatarId, myInfo.AvatarUrl);
            if (!string.IsNullOrEmpty(myKey) && seen.Add(myKey) && !_avatarCache.ContainsKey(myKey) && _avatarLoading.TryAdd(myKey, true))
            {
                var myProxy = new UserModel
                {
                    Username = myInfo.Username,
                    AvatarId = myInfo.AvatarId,
                    AvatarUrl = myInfo.AvatarUrl
                };
                tasks.Add(FetchAndStoreAvatarAsync(myKey, myProxy));
            }

            string? oppKey = BuildAvatarKey(m.OpponentAvatarId, m.OpponentAvatarUrl);
            if (!string.IsNullOrEmpty(oppKey) && seen.Add(oppKey) && !_avatarCache.ContainsKey(oppKey) && _avatarLoading.TryAdd(oppKey, true))
            {
                var oppProxy = new UserModel
                {
                    Username = m.OpponentName,
                    AvatarId = m.OpponentAvatarId,
                    AvatarUrl = m.OpponentAvatarUrl
                };
                tasks.Add(FetchAndStoreAvatarAsync(oppKey, oppProxy));
            }
        }

        if (tasks.Count > 0)
        {
            await Task.WhenAll(tasks);
        }
    }

    private async Task FetchAndStoreAvatarAsync(string key, UserModel proxyUser)
    {
        try
        {
            using var raw = await Task.Run(() => AvatarService.LoadUserAvatarAsync(proxyUser));
            if (raw == null || IsDisposed)
            {
                return;
            }

            var thumb = AvatarService.CreateSquareThumbnail(raw, 96);
            if (IsDisposed)
            {
                thumb.Dispose();
                return;
            }

            _avatarCache.AddOrUpdate(key, thumb, (_, old) =>
            {
                old.Dispose();
                return thumb;
            });

            BeginInvoke(() =>
            {
                if (IsDisposed) return;
                foreach (var card in _cardPool)
                {
                    if (card.Visible) card.Invalidate();
                }
            });
        }
        catch
        {
            // Keep initial fallback if loading fails; leave uncached so Refresh can retry
        }
        finally
        {
            _avatarLoading.TryRemove(key, out _);
        }
    }

    private static string? BuildAvatarKey(string? avatarId, string? avatarUrl)
    {
        if (!string.IsNullOrWhiteSpace(avatarUrl)) return $"url:{avatarUrl.Trim()}";
        if (AvatarService.IsPresetId(avatarId))
        {
            return $"preset:{avatarId!.Trim().ToLowerInvariant()}";
        }
        return null;
    }

    internal Bitmap? GetCachedAvatar(string? avatarId, string? avatarUrl)
    {
        string? key = BuildAvatarKey(avatarId, avatarUrl);
        if (!string.IsNullOrEmpty(key) && _avatarCache.TryGetValue(key, out var bmp))
        {
            return bmp;
        }
        return null;
    }

    private static string ResolveMyUsername(MatchModel m)
    {
        if (!string.IsNullOrWhiteSpace(m.MyUsername)) return m.MyUsername;
        return SessionService.Instance.CurrentUser?.Username ?? "Bạn";
    }

    private void ApplyFilterAndBind()
    {
        string query = txtSearch.Text.Trim();
        int timeIdx = cmbTime.SelectedIndex;
        DateTime nowLocal = DateTime.Now;

        IEnumerable<MatchModel> seq = _allMatches;

        if (!string.IsNullOrEmpty(query))
        {
            string normalizedQuery = query.TrimStart('#');
            seq = seq.Where(m =>
                m.RoomCode.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase) ||
                m.OpponentName.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        seq = timeIdx switch
        {
            1 => seq.Where(m => m.PlayedAt.ToLocalTime().Date == nowLocal.Date),
            2 => seq.Where(m => m.PlayedAt.ToLocalTime() >= nowLocal.AddDays(-7)),
            3 => seq.Where(m => m.PlayedAt.ToLocalTime() >= nowLocal.AddDays(-30)),
            _ => seq
        };

        seq = cmbSort.SelectedIndex switch
        {
            1 => seq.OrderBy(m => m.PlayedAt).ThenBy(m => m.Id),
            2 => seq.OrderByDescending(m => m.EloChange).ThenByDescending(m => m.PlayedAt),
            3 => seq.OrderByDescending(m => m.CoinChange).ThenByDescending(m => m.PlayedAt),
            _ => seq.OrderByDescending(m => m.PlayedAt).ThenByDescending(m => m.Id)
        };

        _filteredMatches = seq.ToList();

        int total = _filteredMatches.Count;
        int totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        _currentPage = Math.Clamp(_currentPage, 1, totalPages);

        var pageItems = _filteredMatches
            .Skip((_currentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        for (int i = 0; i < PageSize; i++)
        {
            if (i < pageItems.Count)
            {
                _cardPool[i].SetMatch(pageItems[i]);
                _cardPool[i].Visible = true;
            }
            else
            {
                _cardPool[i].SetMatch(null);
                _cardPool[i].Visible = false;
            }
        }

        LayoutMatchCards();
        UpdateFooter(total, pageItems.Count, totalPages);
        pnlList.Invalidate();
    }

    private void LayoutToolbarControls()
    {
        int right = pnlToolbar.ClientSize.Width - 24;
        int y = 9;

        btnRefresh.Location = new Point(right - btnRefresh.Width, y);
        right -= btnRefresh.Width + 10;

        cmbTime.Location = new Point(right - cmbTime.Width, y + 1);
        right -= cmbTime.Width + 10;

        cmbSort.Location = new Point(right - cmbSort.Width, y + 1);
        right -= cmbSort.Width + 10;

        pnlSearch.Location = new Point(Math.Max(24, right - pnlSearch.Width), y);
    }

    private void LayoutMatchCards()
    {
        int padX = 24;
        int w = Math.Max(400, pnlList.ClientSize.Width - padX * 2);
        int availH = Math.Max(300, pnlList.ClientSize.Height - 10);
        int gap = 10;
        int cardH = Math.Clamp((availH - gap * (PageSize - 1)) / PageSize, 74, 88);

        int y = 4;
        for (int i = 0; i < _cardPool.Count; i++)
        {
            _cardPool[i].SetBounds(padX, y, w, cardH);
            y += cardH + gap;
        }
    }

    private void LayoutFooterControls()
    {
        lblShowing.Location = new Point(24, Math.Max(8, (pnlFooter.ClientSize.Height - lblShowing.Height) / 2));
        flowPagination.Location = new Point(
            Math.Max(24, pnlFooter.ClientSize.Width - flowPagination.Width - 24),
            Math.Max(8, (pnlFooter.ClientSize.Height - flowPagination.Height) / 2));
    }

    private void UpdateFooter(int total, int pageCount, int totalPages)
    {
        if (total == 0)
        {
            lblShowing.Text = _allMatches.Count == 0
                ? "Chưa có trận đấu nào được ghi nhận"
                : "Không tìm thấy trận đấu phù hợp";
        }
        else
        {
            int start = (_currentPage - 1) * PageSize + 1;
            int end = start + pageCount - 1;
            lblShowing.Text = $"Hiển thị {start} - {end} trong số {total} trận đấu";
        }

        RebuildPagination(totalPages);
        LayoutFooterControls();
    }

    private void RebuildPagination(int totalPages)
    {
        flowPagination.SuspendLayout();
        foreach (Control c in flowPagination.Controls) c.Dispose();
        flowPagination.Controls.Clear();

        flowPagination.Controls.Add(CreatePageArrowButton("‹", _currentPage > 1, () =>
        {
            _currentPage--;
            ApplyFilterAndBind();
        }));

        foreach (int? item in BuildPageSequence(_currentPage, totalPages))
        {
            if (!item.HasValue)
            {
                flowPagination.Controls.Add(new Label
                {
                    Text = "...",
                    AutoSize = false,
                    Size = new Size(26, 30),
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = BattlefieldTheme.TextSecondary,
                    BackColor = Color.Transparent,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    Margin = new Padding(2, 0, 2, 0)
                });
            }
            else
            {
                int pageNum = item.Value;
                bool active = pageNum == _currentPage;
                var btn = CreatePageNumberButton(pageNum.ToString(), active, () =>
                {
                    if (_currentPage == pageNum) return;
                    _currentPage = pageNum;
                    ApplyFilterAndBind();
                });
                flowPagination.Controls.Add(btn);
            }
        }

        flowPagination.Controls.Add(CreatePageArrowButton("›", _currentPage < totalPages, () =>
        {
            _currentPage++;
            ApplyFilterAndBind();
        }));

        flowPagination.ResumeLayout(true);
        flowPagination.PerformLayout();
    }

    private static List<int?> BuildPageSequence(int current, int total)
    {
        var result = new List<int?>();
        if (total <= 6)
        {
            for (int i = 1; i <= total; i++) result.Add(i);
            return result;
        }

        result.Add(1);
        int start = Math.Max(2, current - 1);
        int end = Math.Min(total - 1, current + 1);

        if (current <= 3)
        {
            start = 2;
            end = Math.Min(4, total - 1);
        }
        else if (current >= total - 2)
        {
            start = Math.Max(2, total - 3);
            end = total - 1;
        }

        if (start > 2) result.Add(null);
        for (int i = start; i <= end; i++) result.Add(i);
        if (end < total - 1) result.Add(null);
        result.Add(total);
        return result;
    }

    private static Button CreatePageNumberButton(string text, bool active, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Size = new Size(32, 32),
            Padding = Padding.Empty,
            TextAlign = ContentAlignment.MiddleCenter,
            UseVisualStyleBackColor = false,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9F, active ? FontStyle.Bold : FontStyle.Regular),
            BackColor = active ? BattlefieldTheme.AccentBrassBtn : BattlefieldTheme.BgInput,
            ForeColor = active ? Color.White : BattlefieldTheme.TextSecondary,
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 0, 2, 0)
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = active ? BattlefieldTheme.AccentBrass : Color.FromArgb(62, 70, 78);
        btn.FlatAppearance.MouseOverBackColor = active ? Color.FromArgb(214, 142, 34) : Color.FromArgb(46, 52, 58);
        btn.Click += (_, _) =>
        {
            SfxService.PlayClick();
            onClick();
        };
        return btn;
    }

    private static Button CreatePageArrowButton(string text, bool enabled, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Size = new Size(32, 32),
            Padding = Padding.Empty,
            TextAlign = ContentAlignment.MiddleCenter,
            UseVisualStyleBackColor = false,
            FlatStyle = FlatStyle.Flat,
            Enabled = enabled,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            BackColor = BattlefieldTheme.BgInput,
            ForeColor = enabled ? BattlefieldTheme.TextPrimary : Color.FromArgb(88, 96, 104),
            Cursor = enabled ? Cursors.Hand : Cursors.Default,
            Margin = new Padding(2, 0, 2, 0)
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = Color.FromArgb(62, 70, 78);
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 52, 58);
        btn.Click += (_, _) =>
        {
            SfxService.PlayClick();
            onClick();
        };
        return btn;
    }

    private void PnlHeader_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var rect = pnlHeader.ClientRectangle;
        if (rect.Width <= 0 || rect.Height <= 0) return;

        using (var grad = new LinearGradientBrush(rect, Color.FromArgb(26, 30, 35), BattlefieldTheme.BgHeader, LinearGradientMode.Vertical))
        {
            g.FillRectangle(grad, rect);
        }
        using (var linePen = new Pen(Color.FromArgb(185, BattlefieldTheme.AccentBrass.R, BattlefieldTheme.AccentBrass.G, BattlefieldTheme.AccentBrass.B), 2f))
        {
            g.DrawLine(linePen, 0, rect.Height - 1, rect.Width, rect.Height - 1);
        }

        // Unified Lobby HistoryClock icon + Title + Subtitle
        g.DrawImage(TacticalIcons.HistoryClock, 24, 18, 24, 24);

        using var titleFont = new Font("Segoe UI", 14.5F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 8.8F, FontStyle.Regular);
        using var titleBrush = new SolidBrush(BattlefieldTheme.AccentBrass);
        using var subBrush = new SolidBrush(BattlefieldTheme.TextSecondary);

        g.DrawString("LỊCH SỬ ĐẤU", titleFont, titleBrush, 54, 15);
        g.DrawString("Xem lại lịch sử thi đấu và thống kê các trận đấu", subFont, subBrush, 24, 46);

        // Compute stats from user & loaded matches
        var me = SessionService.Instance.CurrentUser;
        int totalMatches = Math.Max(_allMatches.Count, me?.TotalGames ?? 0);
        double winRate;
        if (_allMatches.Count > 0 && _allMatches.Count >= (me?.TotalGames ?? 0))
        {
            int wins = _allMatches.Count(m => m.Result == "Thắng");
            int losses = _allMatches.Count(m => m.Result == "Thua");
            int decided = wins + losses;
            winRate = decided == 0 ? 0.0 : Math.Round((double)wins / decided * 100.0, 1);
        }
        else
        {
            winRate = me?.WinRate ?? 0.0;
        }

        int currentElo = me?.EloRating ?? (_allMatches.FirstOrDefault()?.MyElo ?? 1200);
        int totalCoinNet = _allMatches.Sum(m => m.CoinChange);

        DrawStatPills(g, rect.Width - 24, totalMatches, winRate, currentElo, totalCoinNet);
    }

    private static void DrawStatPills(Graphics g, int rightEdge, int totalMatches, double winRate, int currentElo, int totalCoinNet)
    {
        string coinVal = $"{(totalCoinNet >= 0 ? "+" : "")}{totalCoinNet:N0}";
        Color coinColor = totalCoinNet > 0
            ? BattlefieldTheme.TextSuccess
            : totalCoinNet < 0 ? BattlefieldTheme.TextRedTeam : BattlefieldTheme.TextPrimary;

        var pills = new (string Label, string Value, Color ValueColor, bool HasCoinIcon)[]
        {
            ("Tổng trận:", $"{totalMatches:N0}", BattlefieldTheme.TextPrimary, false),
            ("Tỉ lệ thắng:", $"{winRate:0.0}%", BattlefieldTheme.AccentBrass, false),
            ("ELO hiện tại:", $"{currentElo:N0}", BattlefieldTheme.TextPrimary, false),
            ("Tổng tiền cược:", coinVal, coinColor, true)
        };

        using var lblFont = new Font("Segoe UI", 8.8F, FontStyle.Regular);
        using var valFont = new Font("Segoe UI", 9.2F, FontStyle.Bold);
        using var lblBrush = new SolidBrush(BattlefieldTheme.TextSecondary);
        using var pillBg = new SolidBrush(Color.FromArgb(28, 32, 36));
        using var pillBorder = new Pen(Color.FromArgb(78, 86, 94), 1f);

        int x = rightEdge;
        int pillH = 34;
        int pillY = 22;

        for (int i = pills.Length - 1; i >= 0; i--)
        {
            var p = pills[i];
            SizeF lblSz = g.MeasureString(p.Label, lblFont);
            SizeF valSz = g.MeasureString(p.Value, valFont);
            int iconW = p.HasCoinIcon ? 36 : 0; // coin icon + "Xu"
            int pillW = (int)Math.Ceiling(lblSz.Width + valSz.Width + iconW + 28);
            x -= pillW;

            var pillRect = new RectangleF(x, pillY, pillW, pillH);
            using var path = CreateRoundedRectPath(pillRect, 17f);
            g.FillPath(pillBg, path);
            g.DrawPath(pillBorder, path);

            float textY = pillY + (pillH - lblSz.Height) * 0.5f;
            float tx = x + 12;
            g.DrawString(p.Label, lblFont, lblBrush, tx, textY);
            tx += lblSz.Width + 2;

            using var valBrush = new SolidBrush(p.ValueColor);
            float valY = pillY + (pillH - valSz.Height) * 0.5f;
            g.DrawString(p.Value, valFont, valBrush, tx, valY);
            tx += valSz.Width + 2;

            if (p.HasCoinIcon)
            {
                g.DrawImage(TacticalIcons.Coin, tx, pillY + (pillH - 15) * 0.5f, 15, 15);
                g.DrawString("Xu", lblFont, lblBrush, tx + 17, textY);
            }

            x -= 8;
        }
    }

    private void PnlSearch_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, pnlSearch.Width - 1f, pnlSearch.Height - 1f);
        using var path = CreateRoundedRectPath(rect, 6f);
        using var bg = new SolidBrush(BattlefieldTheme.BgInput);
        using var border = new Pen(BattlefieldTheme.BorderSteel, 1f);
        g.FillPath(bg, path);
        g.DrawPath(border, path);

        // Magnifying glass icon
        using var iconPen = new Pen(BattlefieldTheme.TextSecondary, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawEllipse(iconPen, 11, 10, 10, 10);
        g.DrawLine(iconPen, 19.5f, 18.5f, 23.5f, 22.5f);
    }

    private void PnlList_Paint(object? sender, PaintEventArgs e)
    {
        if (_filteredMatches.Count > 0) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        string msg = _isLoadingData
            ? "Đang tải lịch sử chiến trận..."
            : (_allMatches.Count == 0
                ? "Bạn chưa có trận đấu nào. Hãy tham gia chiến trường để ghi dấu chiến tích!"
                : "Không có trận đấu nào khớp với bộ lọc hiện tại.");

        int iconSize = 36;
        int cx = pnlList.Width / 2;
        int cy = pnlList.Height / 2 - 14;
        g.DrawImage(TacticalIcons.HistoryClock, cx - iconSize / 2, cy - iconSize, iconSize, iconSize);

        using var font = new Font("Segoe UI", 10.5F, FontStyle.Regular);
        using var brush = new SolidBrush(BattlefieldTheme.TextSecondary);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
        g.DrawString(msg, font, brush, new RectangleF(40, cy + 12, pnlList.Width - 80, 50), sf);
    }

    private void PnlFooter_Paint(object? sender, PaintEventArgs e)
    {
        using var pen = new Pen(Color.FromArgb(48, 54, 60), 1f);
        e.Graphics.DrawLine(pen, 24, 0, pnlFooter.Width - 24, 0);
    }

    internal static bool IsRecordExpired(MatchModel m) =>
        m.RecordExpired || (m.RecordExpiresAt.HasValue && DateTime.UtcNow >= m.RecordExpiresAt.Value.ToUniversalTime());

    internal async Task ExportMatchReportAsync(MatchModel match)
    {
        if (IsRecordExpired(match))
        {
            ShowInfo("Biên bản trận đấu này đã hết hạn (quá 14 ngày).", "Biên bản đã hết hạn");
            return;
        }

        SfxService.PlayClick();
        ShowLoading(true);
        var (record, isExpired, error) = await GameApiService.Instance.GetMatchRecordAsync(match.Id);
        if (!IsDisposed) ShowLoading(false);
        if (IsDisposed) return;

        if (isExpired)
        {
            match.RecordExpired = true;
            foreach (var card in _cardPool)
            {
                if (card.Visible) card.Invalidate();
            }
            ShowInfo("Biên bản trận đấu này đã hết hạn (quá 14 ngày).", "Biên bản đã hết hạn");
            return;
        }

        if (record == null)
        {
            ShowError(error ?? "Không thể tải biên bản trận đấu.");
            return;
        }

        string safeRoom = string.IsNullOrWhiteSpace(match.RoomCode) ? "CTL" : match.RoomCode;
        DateTime playedLocal = match.PlayedAt == DateTime.MinValue
            ? DateTime.Now
            : match.PlayedAt.ToLocalTime();

        using var sfd = new SaveFileDialog
        {
            Title = "Xuất biên bản trận đấu",
            Filter = "Tệp văn bản (*.txt)|*.txt",
            FileName = $"BienBan_{safeRoom}_{playedLocal:yyyyMMdd_HHmm}.txt",
            DefaultExt = "txt"
        };

        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        string myName = ResolveMyUsername(match);
        var myRank = RankSystem.Resolve(match.MyElo, match.MyEliteRank);
        var oppRank = RankSystem.Resolve(match.OpponentElo, match.OpponentEliteRank);
        string oppRankText = $"{oppRank.DisplayName} - {match.OpponentElo} ELO";
        string outcomeEn = match.Result switch
        {
            "Thắng" => "VICTORY",
            "Thua" => "DEFEATED",
            _ => "DRAW"
        };
        DateTime? expiresLocal = record.RecordExpiresAt?.ToLocalTime();

        var sb = new StringBuilder();
        sb.AppendLine("============================================================");
        sb.AppendLine("          BIÊN BẢN TRẬN ĐẤU - CỜ TƯ LỆNH ONLINE");
        sb.AppendLine("============================================================");
        sb.AppendLine($"Mã trận      : #{match.RoomCode}");
        sb.AppendLine($"Thời gian    : {playedLocal:dd/MM/yyyy HH:mm:ss}");
        if (expiresLocal.HasValue)
        {
            sb.AppendLine($"Hạn lưu trữ  : {expiresLocal.Value:dd/MM/yyyy HH:mm:ss}");
        }
        sb.AppendLine($"Kỳ thủ       : {myName} ({myRank.DisplayName} - {match.MyElo} ELO)");
        sb.AppendLine($"Phe          : {(match.Side == "red" ? "Đỏ" : "Xanh")}");
        sb.AppendLine($"Đối thủ      : {match.OpponentName} ({oppRankText})");
        sb.AppendLine($"Kết quả      : {outcomeEn} ({match.Result})");
        sb.AppendLine($"Biến động ELO: {(match.EloChange >= 0 ? "+" : "")}{match.EloChange}");
        sb.AppendLine($"Tiền cược    : {(match.CoinChange > 0 ? "+" : "")}{match.CoinChange:N0} Xu");
        sb.AppendLine("------------------------------------------------------------");
        if (record.Moves.Count > 0)
        {
            sb.AppendLine($"Diễn biến nước đi ({record.Moves.Count} nước):");
            foreach (var mv in record.Moves)
            {
                string sideLabel = string.Equals(mv.By, "red", StringComparison.OrdinalIgnoreCase) ? "Đỏ" : "Xanh";
                string pieceLabel = !string.IsNullOrWhiteSpace(mv.PieceName)
                    ? mv.PieceName
                    : (!string.IsNullOrWhiteSpace(mv.PieceKind) ? mv.PieceKind : mv.PieceId);
                string fromCoord = mv.From.Count >= 2 ? $"({mv.From[0]},{mv.From[1]})" : "(?,?)";
                string toCoord = mv.To.Count >= 2 ? $"({mv.To[0]},{mv.To[1]})" : "(?,?)";
                string action = mv.StandShoot ? "Bắn tại chỗ" : "->";
                var tags = new List<string>();
                if (mv.Captured.Count > 0) tags.Add($"Ăn: {string.Join(", ", mv.Captured)}");
                if (mv.FreeAction) tags.Add("Không tốn lượt");
                if (mv.Promoted.Count > 0) tags.Add($"Phong cấp: {string.Join(", ", mv.Promoted)}");
                string tagText = tags.Count > 0 ? $" [{string.Join(" | ", tags)}]" : "";
                sb.AppendLine($"  {mv.No}. {sideLabel}: {pieceLabel} {fromCoord} {action} {toCoord}{tagText}");
            }
        }
        else
        {
            sb.AppendLine("Diễn biến nước đi: Trận đấu kết thúc trước khi có nước đi nào được thực hiện.");
        }
        sb.AppendLine("============================================================");

        try
        {
            File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            ShowSuccess($"Đã xuất biên bản trận #{match.RoomCode} thành công!", "Xuất biên bản");
        }
        catch (Exception ex)
        {
            ShowError($"Không thể lưu tệp biên bản: {ex.Message}");
        }
    }

    private void DisposeAvatarCache()
    {
        foreach (var kv in _avatarCache)
        {
            kv.Value.Dispose();
        }
        _avatarCache.Clear();
    }

    internal static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2f;
        if (d > rect.Width) d = rect.Width;
        if (d > rect.Height) d = rect.Height;

        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }

    private sealed class MatchCardControl : Control
    {
        private readonly HistoryForm _owner;
        private MatchModel? _match;
        private bool _isHovered;
        private bool _isBtnHovered;
        private RectangleF _exportBtnRect;

        public MatchCardControl(HistoryForm owner)
        {
            _owner = owner;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = BattlefieldTheme.BgDark;
        }

        public void SetMatch(MatchModel? match)
        {
            _match = match;
            _isHovered = false;
            _isBtnHovered = false;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hoverChanged = !_isHovered;
            _isHovered = true;
            bool expired = _match != null && IsRecordExpired(_match);
            bool btnHover = !expired && _exportBtnRect.Contains(e.Location);
            if (btnHover != _isBtnHovered)
            {
                _isBtnHovered = btnHover;
                Cursor = btnHover ? Cursors.Hand : Cursors.Default;
                hoverChanged = true;
            }
            if (hoverChanged) Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = false;
            _isBtnHovered = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override async void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (_match != null && !IsRecordExpired(_match) && e.Button == MouseButtons.Left && _exportBtnRect.Contains(e.Location))
            {
                await _owner.ExportMatchReportAsync(_match);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_match == null || Width <= 10 || Height <= 10) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            var cardRect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using var cardPath = CreateRoundedRectPath(cardRect, 8f);

            Color topBg = _isHovered ? Color.FromArgb(40, 45, 51) : Color.FromArgb(34, 38, 43);
            Color botBg = _isHovered ? Color.FromArgb(28, 32, 37) : Color.FromArgb(24, 27, 31);
            using (var grad = new LinearGradientBrush(cardRect, topBg, botBg, LinearGradientMode.Vertical))
            {
                g.FillPath(grad, cardPath);
            }

            // Left outcome accent strip clipped inside card
            Color accentStripColor = _match.Result switch
            {
                "Thắng" => BattlefieldTheme.AccentBrass,
                "Thua" => BattlefieldTheme.AccentCrimson,
                _ => BattlefieldTheme.TextBlueTeam
            };
            var clipState = g.Save();
            g.SetClip(cardPath);
            using (var stripBrush = new SolidBrush(accentStripColor))
            {
                g.FillRectangle(stripBrush, 0, 0, 4, Height);
            }
            g.Restore(clipState);

            Color borderCol = _isHovered
                ? Color.FromArgb(180, BattlefieldTheme.AccentBrass.R, BattlefieldTheme.AccentBrass.G, BattlefieldTheme.AccentBrass.B)
                : Color.FromArgb(72, 80, 88);
            using (var borderPen = new Pen(borderCol, 1f))
            {
                g.DrawPath(borderPen, cardPath);
            }

            float w = Width;
            float h = Height;
            float cy = h * 0.5f;

            // Column layout (proportional to width)
            float col1X = 18f;
            float col2X = MathF.Max(190f, w * 0.18f);
            float col3CenterX = w * 0.435f;
            float col4X = w * 0.51f;
            float col5X = w * 0.70f;
            float btnW = 184f;
            float btnH = 36f;
            _exportBtnRect = new RectangleF(w - btnW - 18f, cy - btnH * 0.5f, btnW, btnH);

            // 1. Match Info (Room code, Local time, Side)
            DrawMatchInfoCol(g, col1X, cy, _match);

            // 2. Current Player (Avatar + Name + Rank)
            var myInfo = ResolveMyAvatarInfo(_match);
            var myRank = RankSystem.Resolve(_match.MyElo, _match.MyEliteRank);
            var myAvatar = _owner.GetCachedAvatar(myInfo.AvatarId, myInfo.AvatarUrl);
            DrawPlayerCol(g, col2X, cy, col3CenterX - 68f - col2X, myInfo.Username, myRank, myAvatar);

            // 3. Outcome (VICTORY / DEFEATED / DRAW)
            DrawOutcomeCol(g, col3CenterX, cy, _match.Result);

            // 4. Opponent (Avatar + Name + Rank)
            var oppRank = RankSystem.Resolve(_match.OpponentElo, _match.OpponentEliteRank);
            var oppAvatar = _owner.GetCachedAvatar(_match.OpponentAvatarId, _match.OpponentAvatarUrl);
            DrawPlayerCol(g, col4X, cy, col5X - 10f - col4X, _match.OpponentName, oppRank, oppAvatar);

            // 5. ELO & Coin Bet
            DrawStatsCol(g, col5X, cy, _match);

            // 6. Export Match Report Button
            DrawExportButton(g, _exportBtnRect, _isBtnHovered, IsRecordExpired(_match));
        }

        private static void DrawMatchInfoCol(Graphics g, float x, float cy, MatchModel m)
        {
            using var codeFont = new Font("Segoe UI", 10F, FontStyle.Bold);
            using var timeFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            using var sideFont = new Font("Segoe UI", 7.8F, FontStyle.Bold);
            using var codeBrush = new SolidBrush(BattlefieldTheme.TextPrimary);
            using var timeBrush = new SolidBrush(BattlefieldTheme.TextSecondary);

            g.DrawString($"Mã trận: #{m.RoomCode}", codeFont, codeBrush, x, cy - 26f);

            // Small vector clock icon
            float clockY = cy - 4f;
            using (var clockPen = new Pen(BattlefieldTheme.TextSecondary, 1.3f))
            {
                g.DrawEllipse(clockPen, x + 1f, clockY + 1f, 11f, 11f);
                g.DrawLine(clockPen, x + 6.5f, clockY + 3.5f, x + 6.5f, clockY + 6.5f);
                g.DrawLine(clockPen, x + 6.5f, clockY + 6.5f, x + 9f, clockY + 6.5f);
            }

            string timeText = m.PlayedAt == DateTime.MinValue
                ? "--/--/---- --:--"
                : m.PlayedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
            g.DrawString(timeText, timeFont, timeBrush, x + 16f, cy - 5f);

            bool isRed = string.Equals(m.Side, "red", StringComparison.OrdinalIgnoreCase);
            Color sideColor = isRed ? BattlefieldTheme.TextRedTeam : BattlefieldTheme.TextBlueTeam;
            using var sideBrush = new SolidBrush(sideColor);
            g.DrawString(isRed ? "● Phe Đỏ" : "● Phe Xanh", sideFont, sideBrush, x, cy + 14f);
        }

        private static void DrawPlayerCol(Graphics g, float x, float cy, float maxWidth, string name, RankInfo rank, Bitmap? avatar)
        {
            float avSize = 44f;
            var avRect = new RectangleF(x, cy - avSize * 0.5f, avSize, avSize);

            if (avatar != null)
            {
                var st = g.Save();
                using var clip = new GraphicsPath();
                clip.AddEllipse(avRect);
                g.SetClip(clip, CombineMode.Intersect);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(avatar, avRect);
                g.Restore(st);
            }
            else
            {
                string initial = string.IsNullOrWhiteSpace(name) ? "?" : name.Trim()[..1].ToUpperInvariant();
                using (var bg = new LinearGradientBrush(avRect, Color.FromArgb(88, 102, 72), Color.FromArgb(46, 54, 38), LinearGradientMode.ForwardDiagonal))
                {
                    g.FillEllipse(bg, avRect);
                }
                using var initFont = new Font("Segoe UI", 14F, FontStyle.Bold);
                using var initBrush = new SolidBrush(Color.White);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(initial, initFont, initBrush, avRect, sf);
            }

            Color ringColor = Color.FromArgb(200, BattlefieldTheme.AccentBrass.R, BattlefieldTheme.AccentBrass.G, BattlefieldTheme.AccentBrass.B);
            using (var ringPen = new Pen(ringColor, 1.8f))
            {
                g.DrawEllipse(ringPen, avRect);
            }

            float textX = x + avSize + 12f;
            float textW = MathF.Max(60f, maxWidth - avSize - 12f);

            using var nameFont = new Font("Segoe UI", 10F, FontStyle.Bold);
            using var rankFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            using var nameBrush = new SolidBrush(BattlefieldTheme.TextPrimary);
            using var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

            g.DrawString(name, nameFont, nameBrush, new RectangleF(textX, cy - 22f, textW, 22f), sfLeft);

            RankSystem.DrawRankIcon(g, new RectangleF(textX, cy + 3f, 16f, 16f), rank.Tier);
            using var rankBrush = new SolidBrush(rank.PrimaryColor);
            g.DrawString(rank.DisplayName, rankFont, rankBrush, new RectangleF(textX + 20f, cy + 1f, textW - 20f, 20f), sfLeft);
        }

        private static void DrawOutcomeCol(Graphics g, float centerX, float cy, string result)
        {
            (string text, Color color) = result switch
            {
                "Thắng" => ("VICTORY", BattlefieldTheme.AccentBrass),
                "Thua" => ("DEFEATED", Color.FromArgb(182, 190, 198)),
                _ => ("DRAW", BattlefieldTheme.TextBlueTeam)
            };

            using var font = new Font("Segoe UI", 14.5F, FontStyle.Bold);
            using var brush = new SolidBrush(color);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(text, font, brush, new RectangleF(centerX - 66f, cy - 20f, 132f, 40f), sf);
        }

        private static void DrawStatsCol(Graphics g, float x, float cy, MatchModel m)
        {
            bool eloPos = m.EloChange > 0;
            bool eloNeg = m.EloChange < 0;
            Color eloColor = eloPos
                ? BattlefieldTheme.TextSuccess
                : (eloNeg ? BattlefieldTheme.TextRedTeam : BattlefieldTheme.TextSecondary);

            // Vector trend arrow
            using (var arrowPen = new Pen(eloColor, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float ay = cy - 11f;
                if (eloPos)
                {
                    g.DrawLines(arrowPen, new[]
                    {
                        new PointF(x + 1f, ay + 5f),
                        new PointF(x + 6f, ay + 1f),
                        new PointF(x + 9f, ay + 4f),
                        new PointF(x + 15f, ay - 2f)
                    });
                    g.DrawLine(arrowPen, x + 11f, ay - 2f, x + 15f, ay - 2f);
                    g.DrawLine(arrowPen, x + 15f, ay - 2f, x + 15f, ay + 2f);
                }
                else if (eloNeg)
                {
                    g.DrawLines(arrowPen, new[]
                    {
                        new PointF(x + 1f, ay - 2f),
                        new PointF(x + 6f, ay + 3f),
                        new PointF(x + 9f, ay),
                        new PointF(x + 15f, ay + 5f)
                    });
                    g.DrawLine(arrowPen, x + 11f, ay + 5f, x + 15f, ay + 5f);
                    g.DrawLine(arrowPen, x + 15f, ay + 5f, x + 15f, ay + 1f);
                }
                else
                {
                    g.DrawLine(arrowPen, x + 1f, ay + 2f, x + 15f, ay + 2f);
                }
            }

            using var eloFont = new Font("Segoe UI", 9.8F, FontStyle.Bold);
            using var eloBrush = new SolidBrush(eloColor);
            string eloStr = m.EloChange > 0
                ? $"+{m.EloChange} ELO"
                : $"{m.EloChange} ELO";
            g.DrawString(eloStr, eloFont, eloBrush, x + 20f, cy - 20f);

            // Coin bet line
            using var lblFont = new Font("Segoe UI", 8.8F, FontStyle.Regular);
            using var valFont = new Font("Segoe UI", 9F, FontStyle.Bold);
            using var lblBrush = new SolidBrush(BattlefieldTheme.TextSecondary);

            string coinPrefix = "Tiền cược: ";
            string coinVal = $"{(m.CoinChange > 0 ? "+" : "")}{m.CoinChange:N0}";
            Color coinColor = m.CoinChange > 0
                ? BattlefieldTheme.TextSuccess
                : m.CoinChange < 0 ? BattlefieldTheme.TextRedTeam : BattlefieldTheme.TextSecondary;

            float lineY = cy + 4f;
            g.DrawString(coinPrefix, lblFont, lblBrush, x, lineY);
            float prefixW = g.MeasureString(coinPrefix, lblFont).Width;

            using var valBrush = new SolidBrush(coinColor);
            g.DrawString(coinVal, valFont, valBrush, x + prefixW - 2f, lineY);
            float valW = g.MeasureString(coinVal, valFont).Width;

            g.DrawImage(TacticalIcons.Coin, x + prefixW + valW, lineY + 1f, 14f, 14f);
        }

        private static void DrawExportButton(Graphics g, RectangleF rect, bool hovered, bool expired)
        {
            using var path = CreateRoundedRectPath(rect, 6f);
            if (expired)
            {
                using (var bgBrush = new SolidBrush(Color.FromArgb(26, 30, 34)))
                {
                    g.FillPath(bgBrush, path);
                }
                using (var borderPen = new Pen(Color.FromArgb(58, 64, 72), 1f))
                {
                    g.DrawPath(borderPen, path);
                }
                using var expiredFont = new Font("Segoe UI", 8.6F, FontStyle.Italic);
                using var expiredBrush = new SolidBrush(Color.FromArgb(128, 136, 145));
                using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("Biên bản đã hết hạn", expiredFont, expiredBrush, rect, sfCenter);
                return;
            }

            Color bg = hovered ? Color.FromArgb(54, 60, 68) : Color.FromArgb(38, 43, 48);
            Color border = hovered ? BattlefieldTheme.AccentBrass : BattlefieldTheme.BorderSteel;

            using (var bgBrush = new SolidBrush(bg))
            {
                g.FillPath(bgBrush, path);
            }
            using (var borderPen = new Pen(border, 1f))
            {
                g.DrawPath(borderPen, path);
            }

            // Document-export vector icon
            float ix = rect.X + 12f;
            float iy = rect.Y + (rect.Height - 14f) * 0.5f;
            using (var iconPen = new Pen(hovered ? BattlefieldTheme.AccentBrass : BattlefieldTheme.TextSecondary, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawRectangle(iconPen, ix, iy, 10f, 13f);
                g.DrawLine(iconPen, ix + 6f, iy + 6.5f, ix + 13f, iy + 6.5f);
                g.DrawLine(iconPen, ix + 10.5f, iy + 4f, ix + 13f, iy + 6.5f);
                g.DrawLine(iconPen, ix + 10.5f, iy + 9f, ix + 13f, iy + 6.5f);
            }

            using var font = new Font("Segoe UI", 8.6F, FontStyle.Bold);
            using var brush = new SolidBrush(hovered ? Color.White : BattlefieldTheme.TextPrimary);
            using var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
            g.DrawString("Xuất biên bản trận đấu", font, brush, new RectangleF(ix + 18f, rect.Y, rect.Width - 32f, rect.Height), sf);
        }
    }
}
