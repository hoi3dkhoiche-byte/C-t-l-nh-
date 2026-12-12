using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClientAPP;

public partial class ShopForm : BaseForm
{
    private readonly PieceView _previewRed = new() { Kind = PieceKind.Commander, Side = "red", DisplayName = "Tư Lệnh" };
    private readonly PieceView _previewBlue = new() { Kind = PieceKind.Tank, Side = "blue", DisplayName = "Xe Tăng" };
    private bool _suppressShopRefresh;

    public ShopForm()
    {
        InitializeComponent();
        this.Load += ShopForm_Load;
        this.FormClosed += ShopForm_FormClosed;
        SessionService.Instance.OnUserDataChanged += RefreshBalances;
        InventoryService.Instance.OnInventoryChanged += OnInventoryChanged;
    }

    private void ShopForm_Load(object? sender, EventArgs e)
    {
        RefreshBalances();
        BuildLootboxCards();
        BuildSkinCards();
    }

    private void ShopForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        SessionService.Instance.OnUserDataChanged -= RefreshBalances;
        InventoryService.Instance.OnInventoryChanged -= OnInventoryChanged;
    }

    private void OnInventoryChanged()
    {
        if (InvokeRequired)
        {
            try { BeginInvoke(OnInventoryChanged); } catch { }
            return;
        }
        if (_suppressShopRefresh) return;
        RefreshBalances();
        BuildSkinCards();
    }

    private void RefreshBalances()
    {
        if (InvokeRequired)
        {
            try { BeginInvoke(RefreshBalances); } catch { }
            return;
        }
        if (_suppressShopRefresh) return;

        int coins = SessionService.Instance.CurrentUser?.Coins ?? 0;
        lblCoinsBalance.Text = $"Xu: {coins:N0}";
        lblTokensBalance.Text = $"Token: {InventoryService.Instance.Tokens:N0}";
    }

    private void BuildLootboxCards()
    {
        flowLootboxes.Controls.Clear();
        foreach (var box in LootboxCatalog.All)
        {
            flowLootboxes.Controls.Add(CreateLootboxCard(box));
        }
    }

    private Panel CreateLootboxCard(LootboxDef box)
    {
        var card = new Panel
        {
            Size = new Size(284, 232),
            BackColor = BattlefieldTheme.BgPanel,
            Margin = new Padding(8)
        };

        card.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var topStrip = new SolidBrush(box.AccentColor);
            g.FillRectangle(topStrip, 0, 0, card.Width, 4);

            // Vector tactical supply crate emblem
            var crateRect = new RectangleF(108, 16, 68, 52);
            using var crateBg = new SolidBrush(Color.FromArgb(40, box.AccentColor));
            using var cratePen = new Pen(box.AccentColor, 2f) { LineJoin = LineJoin.Round };
            g.FillRectangle(crateBg, crateRect);
            g.DrawRectangle(cratePen, crateRect.X, crateRect.Y, crateRect.Width, crateRect.Height);
            g.DrawLine(cratePen, crateRect.X, crateRect.Y + 14, crateRect.Right, crateRect.Y + 14);
            g.DrawRectangle(cratePen, crateRect.X + 26, crateRect.Y + 10, 16, 10);

            using var borderPen = new Pen(BattlefieldTheme.BorderSteel, 1.4f);
            g.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var lblName = new Label
        {
            Text = box.Name,
            Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
            ForeColor = box.AccentColor,
            Location = new Point(12, 76),
            Size = new Size(260, 24),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblSub = new Label
        {
            Text = box.Subtitle,
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = BattlefieldTheme.TextSecondary,
            Location = new Point(12, 100),
            Size = new Size(260, 18),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblRates = new Label
        {
            Text = $"Tỉ lệ Skin: {box.SkinChancePercent}%  •  Token: {box.MinTokens}–{box.MaxTokens}\n" +
                   $"Hiếm {box.RareWeight}% | Sử Thi {box.EpicWeight}% | Huyền Thoại {box.LegendaryWeight}%",
            Font = new Font("Segoe UI", 8.2F),
            ForeColor = BattlefieldTheme.TextPrimary,
            Location = new Point(10, 126),
            Size = new Size(264, 40),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var btnOpen = new Button
        {
            Text = $"Mở Hòm — {box.PriceCoins:N0} Xu",
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            BackColor = box.PriceCoins >= 10000 ? BattlefieldTheme.AccentBrassBtn : BattlefieldTheme.AccentOlive,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(244, 38),
            Location = new Point(20, 178),
            Cursor = Cursors.Hand
        };
        btnOpen.FlatAppearance.BorderSize = 1;
        btnOpen.FlatAppearance.BorderColor = box.AccentColor;
        BattlefieldTheme.MarkCustomSfx(btnOpen);
        btnOpen.Click += (_, _) => HandleOpenLootbox(box);

        card.Controls.AddRange(new Control[] { lblName, lblSub, lblRates, btnOpen });
        return card;
    }

    private void BuildSkinCards()
    {
        flowSkins.Controls.Clear();
        foreach (var skin in PieceSkinCatalog.All)
        {
            flowSkins.Controls.Add(CreateSkinCard(skin));
        }
    }

    private Panel CreateSkinCard(PieceSkinDef skin)
    {
        bool owned = InventoryService.Instance.IsOwned(skin.Id);
        bool equipped = InventoryService.Instance.EquippedSkinId == skin.Id;

        var card = new Panel
        {
            Size = new Size(210, 232),
            BackColor = BattlefieldTheme.BgPanel,
            Margin = new Padding(7)
        };

        card.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var topStrip = new SolidBrush(skin.RarityColor);
            g.FillRectangle(topStrip, 0, 0, card.Width, 3);

            // Live render Red Commander & Blue Tank with this skin
            _previewRed.DrawWithSkin(g, new Rectangle(42, 42, 54, 54), skin.Id);
            _previewBlue.DrawWithSkin(g, new Rectangle(114, 42, 54, 54), skin.Id);

            Color border = equipped ? BattlefieldTheme.AccentBrass : BattlefieldTheme.BorderSteel;
            using var pen = new Pen(border, equipped ? 2f : 1.2f);
            g.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var lblRarity = new Label
        {
            Text = skin.RarityLabel,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            ForeColor = skin.RarityColor,
            Location = new Point(10, 12),
            Size = new Size(190, 18),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblName = new Label
        {
            Text = skin.Name,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = BattlefieldTheme.TextPrimary,
            Location = new Point(10, 106),
            Size = new Size(190, 22),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblDesc = new Label
        {
            Text = skin.Description,
            Font = new Font("Segoe UI", 8F),
            ForeColor = BattlefieldTheme.TextSecondary,
            Location = new Point(10, 130),
            Size = new Size(190, 44),
            TextAlign = ContentAlignment.TopCenter
        };

        var btnAction = new Button
        {
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(178, 34),
            Location = new Point(16, 184),
            Cursor = Cursors.Hand
        };
        btnAction.FlatAppearance.BorderSize = 1;

        if (equipped)
        {
            btnAction.Text = "Đang trang bị";
            btnAction.Enabled = false;
            btnAction.BackColor = BattlefieldTheme.AccentSteelBtn;
            btnAction.ForeColor = BattlefieldTheme.AccentBrass;
            btnAction.FlatAppearance.BorderColor = BattlefieldTheme.AccentBrass;
        }
        else if (owned)
        {
            btnAction.Text = "Trang bị";
            btnAction.BackColor = BattlefieldTheme.AccentOlive;
            btnAction.ForeColor = Color.White;
            btnAction.FlatAppearance.BorderColor = Color.FromArgb(146, 204, 126);
            btnAction.Click += async (_, _) =>
            {
                SfxService.PlayClick();
                ShowLoading(true);
                bool ok = await GameApiService.Instance.EquipSkinAsync(skin.Id);
                ShowLoading(false);
                if (!ok)
                {
                    ShowError(GameApiService.Instance.LastError ?? "Không thể trang bị skin!");
                }
            };
        }
        else
        {
            btnAction.Text = $"Đổi {skin.TokenCost} Token";
            btnAction.BackColor = BattlefieldTheme.AccentBrassBtn;
            btnAction.ForeColor = Color.White;
            btnAction.FlatAppearance.BorderColor = BattlefieldTheme.AccentBrass;
            BattlefieldTheme.MarkCustomSfx(btnAction);
            btnAction.Click += async (_, _) =>
            {
                if (InventoryService.Instance.Tokens < skin.TokenCost)
                {
                    ShowError($"Bạn cần {skin.TokenCost} Token để đổi skin \"{skin.Name}\" (hiện có {InventoryService.Instance.Tokens} Token).");
                    return;
                }

                ShowLoading(true);
                bool ok = await GameApiService.Instance.BuySkinWithTokensAsync(skin.Id);
                ShowLoading(false);
                if (!ok)
                {
                    ShowError(GameApiService.Instance.LastError ?? "Không thể đổi skin!");
                }
                else
                {
                    SfxService.PlayBuy();
                    ShowSuccess($"Đã mở khóa và trang bị skin \"{skin.Name}\"!");
                }
            };
        }

        card.Controls.AddRange(new Control[] { lblRarity, lblName, lblDesc, btnAction });
        return card;
    }

    private async void HandleOpenLootbox(LootboxDef box)
    {
        var user = SessionService.Instance.CurrentUser;
        if (user == null)
        {
            ShowError("Vui lòng đăng nhập để mở hòm!");
            return;
        }

        if (user.Coins < box.PriceCoins)
        {
            ShowError($"Số dư không đủ! Bạn cần {box.PriceCoins:N0} Xu để mở {box.Name} (hiện có {user.Coins:N0} Xu).");
            return;
        }

        _suppressShopRefresh = true;
        try
        {
            ShowLoading(true);
            var reward = await GameApiService.Instance.OpenLootboxAsync(box.Id);
            ShowLoading(false);

            if (reward == null)
            {
                ShowError(GameApiService.Instance.LastError ?? "Không thể mở hòm trên máy chủ!");
                return;
            }

            SfxService.PlayBuy();
            await ShowRewardDialogAsync(box, reward);
        }
        finally
        {
            ShowLoading(false);
            _suppressShopRefresh = false;
            RefreshBalances();
            BuildSkinCards();
        }
    }

    private async Task ShowRewardDialogAsync(LootboxDef box, LootboxReward reward)
    {
        Rectangle coverBounds = new Rectangle(PointToScreen(Point.Empty), ClientSize);
        using var opener = new LootboxOpeningForm(box, reward, _previewRed, _previewBlue, coverBounds);
        opener.ShowDialog(this);

        if (opener.EquipSelected && reward.IsSkin && reward.Skin != null && !reward.IsDuplicate)
        {
            await GameApiService.Instance.EquipSkinAsync(reward.Skin.Id);
        }
    }
}

