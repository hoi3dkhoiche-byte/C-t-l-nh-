using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClientAPP;

public sealed class AvatarPickerForm : BaseForm
{
    private readonly List<AvatarSlotControl> _presetSlots = new();
    private readonly AvatarSlotControl _uploadSlot;
    private readonly Button _btnCancel;
    private readonly Button _btnApply;
    private readonly Label _lblStatus;

    private string? _selectedPresetId;
    private bool _isBusy;

    public AvatarPickerForm()
    {
        Text = "Đổi ảnh đại diện";
        ClientSize = new Size(440, 412);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 54
        };
        var lblTitle = new Label
        {
            Text = "ĐỔI ẢNH ĐẠI DIỆN",
            Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
            ForeColor = BattlefieldTheme.AccentBrass,
            Location = new Point(20, 15),
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblTitle);

        var lblSubtitle = new Label
        {
            Text = "Chọn tải ảnh từ thiết bị hoặc chọn 1 trong 5 ảnh đại diện có sẵn:",
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = BattlefieldTheme.TextSecondary,
            Location = new Point(28, 66),
            Size = new Size(384, 22)
        };

        const int tileSize = 116;
        const int gap = 18;
        const int startX = 28;
        const int startY = 98;

        // Slot 0: Upload from device
        _uploadSlot = new AvatarSlotControl(isUploadTile: true, presetId: null, image: null)
        {
            Location = new Point(startX, startY),
            Size = new Size(tileSize, tileSize)
        };
        _uploadSlot.Click += UploadSlot_Click;
        Controls.Add(_uploadSlot);

        var currentUser = SessionService.Instance.CurrentUser;
        string? activePreset = string.IsNullOrWhiteSpace(currentUser?.AvatarUrl)
            ? currentUser?.AvatarId
            : null;
        if (!string.IsNullOrWhiteSpace(activePreset) && AvatarService.PresetIds.Contains(activePreset))
        {
            _selectedPresetId = activePreset;
        }

        // Slots 1..5: 5 preset avatars from ./res/img/
        for (int i = 0; i < AvatarService.PresetIds.Length; i++)
        {
            string presetId = AvatarService.PresetIds[i];
            int cellIndex = i + 1;
            int col = cellIndex % 3;
            int row = cellIndex / 3;

            var bmp = AvatarService.LoadPresetBitmap(presetId);
            var slot = new AvatarSlotControl(isUploadTile: false, presetId: presetId, image: bmp)
            {
                Location = new Point(startX + col * (tileSize + gap), startY + row * (tileSize + gap)),
                Size = new Size(tileSize, tileSize),
                IsSelected = string.Equals(_selectedPresetId, presetId, StringComparison.OrdinalIgnoreCase)
            };

            slot.Click += (_, _) => SelectPresetSlot(presetId);
            slot.DoubleClick += async (_, _) =>
            {
                SelectPresetSlot(presetId);
                await ApplySelectedPresetAsync();
            };

            _presetSlots.Add(slot);
            Controls.Add(slot);
        }

        _lblStatus = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 9F),
            ForeColor = BattlefieldTheme.AccentBrass,
            Location = new Point(28, 354),
            Size = new Size(200, 36),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _btnCancel = new Button
        {
            Text = "Hủy",
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(242, 354),
            Size = new Size(80, 36),
            DialogResult = DialogResult.Cancel
        };

        _btnApply = new Button
        {
            Text = "Áp dụng",
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            BackColor = Color.FromArgb(243, 114, 44),
            ForeColor = Color.White,
            Location = new Point(330, 354),
            Size = new Size(82, 36),
            Enabled = !string.IsNullOrEmpty(_selectedPresetId)
        };
        _btnApply.Click += async (_, _) => await ApplySelectedPresetAsync();

        Controls.Add(pnlHeader);
        Controls.Add(lblSubtitle);
        Controls.Add(_lblStatus);
        Controls.Add(_btnCancel);
        Controls.Add(_btnApply);

        CancelButton = _btnCancel;
    }

    private void SelectPresetSlot(string presetId)
    {
        if (_isBusy) return;
        _selectedPresetId = presetId;
        foreach (var slot in _presetSlots)
        {
            slot.IsSelected = string.Equals(slot.PresetId, presetId, StringComparison.OrdinalIgnoreCase);
        }
        _btnApply.Enabled = true;
    }

    private async void UploadSlot_Click(object? sender, EventArgs e)
    {
        if (_isBusy) return;

        using var ofd = new OpenFileDialog
        {
            Title = "Chọn ảnh đại diện",
            Filter = "Ảnh (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
        };

        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        Bitmap? sourceBitmap = null;
        try
        {
            sourceBitmap = AvatarService.LoadBitmapWithExifOrientation(ofd.FileName);
        }
        catch (Exception ex)
        {
            ShowError($"Không thể mở ảnh: {ex.Message}");
            return;
        }

        using (sourceBitmap)
        using (var cropForm = new AvatarCropForm(sourceBitmap))
        {
            if (cropForm.ShowDialog(this) != DialogResult.OK || cropForm.CroppedPngBytes == null)
            {
                return;
            }

            SetBusy(true, "Đang tải ảnh lên...");
            try
            {
                var updatedUser = await GameApiService.Instance.UploadAvatarAsync(cropForm.CroppedPngBytes);
                if (updatedUser == null)
                {
                    ShowError(GameApiService.Instance.LastError ?? "Không thể tải ảnh đại diện lên máy chủ.");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(updatedUser.AvatarUrl))
                {
                    AvatarService.CacheUploadedAvatar(updatedUser.AvatarUrl, cropForm.CroppedPngBytes);
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            finally
            {
                SetBusy(false, "");
            }
        }
    }

    private async Task ApplySelectedPresetAsync()
    {
        if (_isBusy || string.IsNullOrWhiteSpace(_selectedPresetId)) return;

        SetBusy(true, "Đang lưu avatar...");
        try
        {
            var updatedUser = await GameApiService.Instance.SelectPresetAvatarAsync(_selectedPresetId);
            if (updatedUser == null)
            {
                ShowError(GameApiService.Instance.LastError ?? "Không thể cập nhật ảnh đại diện.");
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        finally
        {
            SetBusy(false, "");
        }
    }

    private void SetBusy(bool busy, string statusText)
    {
        _isBusy = busy;
        _lblStatus.Text = statusText;
        _uploadSlot.Enabled = !busy;
        foreach (var slot in _presetSlots)
        {
            slot.Enabled = !busy;
        }
        _btnCancel.Enabled = !busy;
        _btnApply.Enabled = !busy && !string.IsNullOrEmpty(_selectedPresetId);
        ShowLoading(busy);
    }

    private sealed class AvatarSlotControl : Control
    {
        private readonly bool _isUploadTile;
        private readonly Bitmap? _image;
        private bool _hovered;
        private bool _selected;

        public string? PresetId { get; }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool IsSelected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                Invalidate();
            }
        }

        public AvatarSlotControl(bool isUploadTile, string? presetId, Bitmap? image)
        {
            _isUploadTile = isUploadTile;
            PresetId = presetId;
            _image = image;
            Cursor = Cursors.Hand;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            Color bg = _hovered ? Color.FromArgb(42, 48, 54) : BattlefieldTheme.BgInput;
            using (var bgBrush = new SolidBrush(bg))
            {
                g.FillRectangle(bgBrush, rect);
            }

            if (_isUploadTile)
            {
                using var dashPen = new Pen(
                    _hovered ? BattlefieldTheme.AccentBrass : BattlefieldTheme.BorderSteel,
                    2f)
                {
                    DashStyle = DashStyle.Dash
                };
                g.DrawRectangle(dashPen, rect);

                Color iconColor = _hovered ? BattlefieldTheme.AccentBrass : BattlefieldTheme.TextPrimary;
                using var iconPen = new Pen(iconColor, 2.6f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };

                float cx = Width / 2f;
                float cy = Height / 2f - 10f;
                // Arrow up
                g.DrawLine(iconPen, cx, cy + 12f, cx, cy - 12f);
                g.DrawLine(iconPen, cx - 9f, cy - 3f, cx, cy - 12f);
                g.DrawLine(iconPen, cx + 9f, cy - 3f, cx, cy - 12f);
                // Tray
                g.DrawLine(iconPen, cx - 16f, cy + 12f, cx - 16f, cy + 19f);
                g.DrawLine(iconPen, cx - 16f, cy + 19f, cx + 16f, cy + 19f);
                g.DrawLine(iconPen, cx + 16f, cy + 19f, cx + 16f, cy + 12f);

                using var font = new Font("Segoe UI", 9F, FontStyle.Bold);
                using var textBrush = new SolidBrush(iconColor);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("Tải ảnh lên", font, textBrush, new RectangleF(4, Height - 34, Width - 8, 24), sf);
                return;
            }

            if (_image != null)
            {
                var imgRect = new Rectangle(4, 4, Width - 8, Height - 8);
                g.DrawImage(_image, imgRect);
            }

            Color borderColor = _selected
                ? BattlefieldTheme.AccentBrass
                : (_hovered ? Color.FromArgb(165, 175, 185) : BattlefieldTheme.BorderSteel);
            float borderWidth = _selected ? 3f : 1.5f;
            using (var borderPen = new Pen(borderColor, borderWidth))
            {
                g.DrawRectangle(borderPen, rect);
            }

            if (_selected)
            {
                var badgeRect = new Rectangle(Width - 26, 6, 20, 20);
                using var badgeBrush = new SolidBrush(BattlefieldTheme.AccentBrass);
                g.FillEllipse(badgeBrush, badgeRect);
                using var checkPen = new Pen(BattlefieldTheme.BgDark, 2.2f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };
                g.DrawLines(checkPen, new[]
                {
                    new Point(badgeRect.X + 5, badgeRect.Y + 10),
                    new Point(badgeRect.X + 9, badgeRect.Y + 14),
                    new Point(badgeRect.X + 15, badgeRect.Y + 6)
                });
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _image?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
