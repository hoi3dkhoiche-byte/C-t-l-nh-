using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClientAPP;

public partial class ShopForm : BaseForm
{
    private readonly PieceView _previewRed = new() { Kind = PieceKind.Commander, Side = "red", DisplayName = "Tư Lệnh" };
    private readonly PieceView _previewBlue = new() { Kind = PieceKind.Tank, Side = "blue", DisplayName = "Xe Tăng" };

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
            btnAction.Click += (_, _) =>
            {
                SfxService.PlayClick();
                InventoryService.Instance.EquipSkin(skin.Id);
            };
        }
        else
        {
            btnAction.Text = $"Đổi {skin.TokenCost} Token";
            btnAction.BackColor = BattlefieldTheme.AccentBrassBtn;
            btnAction.ForeColor = Color.White;
            btnAction.FlatAppearance.BorderColor = BattlefieldTheme.AccentBrass;
            btnAction.Click += (_, _) =>
            {
                SfxService.PlayClick();
                if (!InventoryService.Instance.TryBuySkinWithTokens(skin.Id))
                {
                    ShowError($"Bạn cần {skin.TokenCost} Token để đổi skin \"{skin.Name}\" (hiện có {InventoryService.Instance.Tokens} Token).");
                }
                else
                {
                    SfxService.PlayCapture();
                    ShowSuccess($"Đã mở khóa và trang bị skin \"{skin.Name}\"!");
                }
            };
        }

        card.Controls.AddRange(new Control[] { lblRarity, lblName, lblDesc, btnAction });
        return card;
    }

    private void HandleOpenLootbox(LootboxDef box)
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

        SessionService.Instance.UpdateCoins(user.Coins - box.PriceCoins);
        var reward = LootboxCatalog.Roll(box);
        SfxService.PlayCapture();
        ShowRewardDialog(box, reward);
    }

    private void ShowRewardDialog(LootboxDef box, LootboxReward reward)
    {
        using var dlg = new Form
        {
            Text = $"Kết quả mở {box.Name}",
            Size = new Size(420, 320),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = BattlefieldTheme.BgDark,
            ForeColor = BattlefieldTheme.TextPrimary
        };

        var pnlPreview = new Panel
        {
            Location = new Point(30, 20),
            Size = new Size(344, 110),
            BackColor = BattlefieldTheme.BgPanel
        };
        pnlPreview.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color accent = reward.IsSkin && reward.Skin != null ? reward.Skin.RarityColor : BattlefieldTheme.AccentBrass;
            using var pen = new Pen(accent, 1.5f);
            g.DrawRectangle(pen, 0, 0, pnlPreview.Width - 1, pnlPreview.Height - 1);

            if (reward.IsSkin && reward.Skin != null)
            {
                _previewRed.DrawWithSkin(g, new Rectangle(96, 24, 62, 62), reward.Skin.Id);
                _previewBlue.DrawWithSkin(g, new Rectangle(186, 24, 62, 62), reward.Skin.Id);
            }
            else
            {
                using var coinFill = new SolidBrush(BattlefieldTheme.AccentBrass);
                using var coinRim = new Pen(Color.FromArgb(254, 240, 158), 2.5f);
                g.FillEllipse(coinFill, 142, 24, 60, 60);
                g.DrawEllipse(coinRim, 142, 24, 60, 60);
            }
        };

        string headline = reward.IsSkin && reward.Skin != null
            ? (reward.IsDuplicate
                ? $"Trùng Skin: {reward.Skin.Name}"
                : $"Mở khóa Skin: {reward.Skin.Name}")
            : $"Nhận được +{reward.TokensGranted} Token";

        string detail = reward.IsSkin && reward.Skin != null
            ? (reward.IsDuplicate
                ? $"Bạn đã sở hữu skin này — quy đổi thành +{reward.TokensGranted} Token!"
                : $"Phẩm chất: {reward.Skin.RarityLabel}\nSkin đã được thêm vào Kho Skin Quân Cờ.")
            : $"Token dùng để đổi trực tiếp skin quân cờ trong Kho Skin.";

        var lblHeadline = new Label
        {
            Text = headline,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = reward.IsSkin && reward.Skin != null ? reward.Skin.RarityColor : BattlefieldTheme.AccentBrass,
            Location = new Point(20, 144),
            Size = new Size(364, 28),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblDetail = new Label
        {
            Text = detail,
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = BattlefieldTheme.TextSecondary,
            Location = new Point(20, 176),
            Size = new Size(364, 44),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var btnOk = new Button
        {
            Text = reward.IsSkin && reward.Skin != null && !reward.IsDuplicate ? "Trang bị ngay" : "Xác nhận",
            DialogResult = DialogResult.OK,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            BackColor = BattlefieldTheme.AccentOlive,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(160, 38),
            Location = new Point(122, 232),
            Cursor = Cursors.Hand
        };
        btnOk.FlatAppearance.BorderSize = 1;
        btnOk.FlatAppearance.BorderColor = Color.FromArgb(146, 204, 126);

        dlg.Controls.AddRange(new Control[] { pnlPreview, lblHeadline, lblDetail, btnOk });
        dlg.AcceptButton = btnOk;
        dlg.ShowDialog(this);

        if (reward.IsSkin && reward.Skin != null && !reward.IsDuplicate)
        {
            InventoryService.Instance.EquipSkin(reward.Skin.Id);
        }
    }
}

