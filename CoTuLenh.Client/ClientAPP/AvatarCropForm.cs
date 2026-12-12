using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ClientAPP;

public sealed class AvatarCropForm : BaseForm
{
    private readonly AvatarCropCanvas _canvas;
    private readonly TrackBar _trackZoom;
    private readonly Label _lblZoomValue;
    private readonly Button _btnZoomOut;
    private readonly Button _btnZoomIn;
    private readonly Button _btnRotateLeft;
    private readonly Button _btnReset;
    private readonly Button _btnCancel;
    private readonly Button _btnSave;

    private bool _syncingZoom;

    public byte[]? CroppedPngBytes { get; private set; }

    public AvatarCropForm(Bitmap sourceImage)
    {
        Text = "Căn chỉnh ảnh đại diện";
        ClientSize = new Size(440, 560);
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
            Text = "CĂN CHỈNH ẢNH ĐẠI DIỆN",
            Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
            ForeColor = BattlefieldTheme.AccentBrass,
            Location = new Point(20, 15),
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblTitle);

        _canvas = new AvatarCropCanvas(sourceImage)
        {
            Location = new Point(30, 68),
            Size = new Size(380, 350)
        };
        _canvas.ZoomChanged += OnCanvasZoomChanged;

        var lblHint = new Label
        {
            Text = "Kéo để căn vị trí • Cuộn chuột hoặc kéo thanh để thu phóng",
            Font = new Font("Segoe UI", 8.8F),
            ForeColor = BattlefieldTheme.TextSecondary,
            Location = new Point(30, 422),
            Size = new Size(380, 20),
            TextAlign = ContentAlignment.MiddleCenter
        };

        _btnZoomOut = new Button
        {
            Text = "−",
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            Location = new Point(30, 448),
            Size = new Size(34, 30)
        };
        _btnZoomOut.Click += (_, _) => _canvas.SetZoom(_canvas.Zoom - 0.15f);

        _trackZoom = new TrackBar
        {
            Minimum = 100,
            Maximum = 400,
            Value = 100,
            TickFrequency = 50,
            SmallChange = 5,
            LargeChange = 25,
            Location = new Point(70, 446),
            Size = new Size(256, 36),
            BackColor = BattlefieldTheme.BgDark
        };
        _trackZoom.ValueChanged += (_, _) =>
        {
            if (_syncingZoom) return;
            _canvas.SetZoom(_trackZoom.Value / 100f);
        };

        _btnZoomIn = new Button
        {
            Text = "+",
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            Location = new Point(332, 448),
            Size = new Size(34, 30)
        };
        _btnZoomIn.Click += (_, _) => _canvas.SetZoom(_canvas.Zoom + 0.15f);

        _lblZoomValue = new Label
        {
            Text = "100%",
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = BattlefieldTheme.AccentBrass,
            Location = new Point(368, 452),
            Size = new Size(48, 24),
            TextAlign = ContentAlignment.MiddleRight
        };

        _btnRotateLeft = new Button
        {
            Text = "↺ Xoay trái 90°",
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Location = new Point(30, 492),
            Size = new Size(138, 36)
        };
        _btnRotateLeft.Click += (_, _) => _canvas.RotateLeft90();

        _btnReset = new Button
        {
            Text = "Đặt lại",
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(176, 492),
            Size = new Size(78, 36)
        };
        _btnReset.Click += (_, _) => _canvas.ResetTransform();

        _btnCancel = new Button
        {
            Text = "Hủy",
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(262, 492),
            Size = new Size(68, 36),
            DialogResult = DialogResult.Cancel
        };

        _btnSave = new Button
        {
            Text = "Lưu ảnh",
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            BackColor = Color.FromArgb(243, 114, 44),
            ForeColor = Color.White,
            Location = new Point(336, 492),
            Size = new Size(74, 36)
        };
        _btnSave.Click += BtnSave_Click;

        Controls.Add(pnlHeader);
        Controls.Add(_canvas);
        Controls.Add(lblHint);
        Controls.Add(_btnZoomOut);
        Controls.Add(_trackZoom);
        Controls.Add(_btnZoomIn);
        Controls.Add(_lblZoomValue);
        Controls.Add(_btnRotateLeft);
        Controls.Add(_btnReset);
        Controls.Add(_btnCancel);
        Controls.Add(_btnSave);

        CancelButton = _btnCancel;
        AcceptButton = _btnSave;
    }

    private void OnCanvasZoomChanged(float zoom)
    {
        int pct = Math.Clamp((int)MathF.Round(zoom * 100f), _trackZoom.Minimum, _trackZoom.Maximum);
        _syncingZoom = true;
        _trackZoom.Value = pct;
        _syncingZoom = false;
        _lblZoomValue.Text = $"{pct}%";
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        try
        {
            CroppedPngBytes = _canvas.RenderCroppedPng(256);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            ShowError($"Không thể xử lý ảnh: {ex.Message}");
        }
    }

    private sealed class AvatarCropCanvas : Control
    {
        private const int CropSize = 260;
        private Bitmap _image;
        private float _zoom = 1.0f;
        private float _offsetX;
        private float _offsetY;
        private bool _dragging;
        private Point _lastMouse;

        public float Zoom => _zoom;
        public event Action<float>? ZoomChanged;

        public AvatarCropCanvas(Bitmap sourceImage)
        {
            _image = new Bitmap(sourceImage);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.SizeAll;
        }

        private Rectangle CropRect => new(
            (Width - CropSize) / 2,
            (Height - CropSize) / 2,
            CropSize,
            CropSize);

        private float BaseScale => Math.Max(
            (float)CropSize / Math.Max(1, _image.Width),
            (float)CropSize / Math.Max(1, _image.Height));

        private float EffectiveScale => BaseScale * _zoom;

        public void SetZoom(float newZoom)
        {
            float clamped = Math.Clamp(newZoom, 1.0f, 4.0f);
            if (Math.Abs(clamped - _zoom) < 0.001f) return;
            _zoom = clamped;
            ClampOffsets();
            ZoomChanged?.Invoke(_zoom);
            Invalidate();
        }

        public void RotateLeft90()
        {
            _image.RotateFlip(RotateFlipType.Rotate270FlipNone);
            _offsetX = 0f;
            _offsetY = 0f;
            ClampOffsets();
            Invalidate();
        }

        public void ResetTransform()
        {
            _zoom = 1.0f;
            _offsetX = 0f;
            _offsetY = 0f;
            ClampOffsets();
            ZoomChanged?.Invoke(_zoom);
            Invalidate();
        }

        public byte[] RenderCroppedPng(int outputSize = 256)
        {
            float scale = EffectiveScale;
            float drawW = _image.Width * scale;
            float drawH = _image.Height * scale;
            Rectangle crop = CropRect;

            float imgLeft = crop.X + (crop.Width - drawW) / 2f + _offsetX;
            float imgTop = crop.Y + (crop.Height - drawH) / 2f + _offsetY;

            float srcX = (crop.X - imgLeft) / scale;
            float srcY = (crop.Y - imgTop) / scale;
            float srcW = crop.Width / scale;
            float srcH = crop.Height / scale;

            using var output = new Bitmap(outputSize, outputSize, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(output))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(Color.Black);

                var destRect = new RectangleF(0, 0, outputSize, outputSize);
                var srcRect = new RectangleF(srcX, srcY, srcW, srcH);
                g.DrawImage(_image, destRect, srcRect, GraphicsUnit.Pixel);
            }

            using var ms = new MemoryStream();
            output.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }

        private void ClampOffsets()
        {
            float scale = EffectiveScale;
            float drawW = _image.Width * scale;
            float drawH = _image.Height * scale;
            float maxOffsetX = Math.Max(0f, (drawW - CropSize) / 2f);
            float maxOffsetY = Math.Max(0f, (drawH - CropSize) / 2f);
            _offsetX = Math.Clamp(_offsetX, -maxOffsetX, maxOffsetX);
            _offsetY = Math.Clamp(_offsetY, -maxOffsetY, maxOffsetY);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _lastMouse = e.Location;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                _offsetX += e.X - _lastMouse.X;
                _offsetY += e.Y - _lastMouse.Y;
                _lastMouse = e.Location;
                ClampOffsets();
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && _dragging)
            {
                _dragging = false;
                Capture = false;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            float delta = e.Delta > 0 ? 0.1f : -0.1f;
            SetZoom(_zoom + delta);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.Clear(Color.FromArgb(14, 16, 18));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            Rectangle crop = CropRect;
            float scale = EffectiveScale;
            float drawW = _image.Width * scale;
            float drawH = _image.Height * scale;
            float imgLeft = crop.X + (crop.Width - drawW) / 2f + _offsetX;
            float imgTop = crop.Y + (crop.Height - drawH) / 2f + _offsetY;

            g.DrawImage(_image, imgLeft, imgTop, drawW, drawH);

            // Darken outside the 1:1 crop square
            using (var maskBrush = new SolidBrush(Color.FromArgb(155, 0, 0, 0)))
            {
                g.FillRectangle(maskBrush, 0, 0, Width, crop.Top);
                g.FillRectangle(maskBrush, 0, crop.Bottom, Width, Height - crop.Bottom);
                g.FillRectangle(maskBrush, 0, crop.Top, crop.Left, crop.Height);
                g.FillRectangle(maskBrush, crop.Right, crop.Top, Width - crop.Right, crop.Height);
            }

            // Subtle 3x3 rule-of-thirds grid inside 1:1 frame
            using (var gridPen = new Pen(Color.FromArgb(75, 255, 255, 255), 1f))
            {
                float third = crop.Width / 3f;
                g.DrawLine(gridPen, crop.Left + third, crop.Top, crop.Left + third, crop.Bottom);
                g.DrawLine(gridPen, crop.Left + third * 2f, crop.Top, crop.Left + third * 2f, crop.Bottom);
                g.DrawLine(gridPen, crop.Left, crop.Top + third, crop.Right, crop.Top + third);
                g.DrawLine(gridPen, crop.Left, crop.Top + third * 2f, crop.Right, crop.Top + third * 2f);
            }

            // Subtle circular preview guide (lobby shows circular avatar)
            using (var circlePen = new Pen(Color.FromArgb(120, 234, 194, 88), 1.2f) { DashStyle = DashStyle.Dash })
            {
                g.DrawEllipse(circlePen, crop.X + 1, crop.Y + 1, crop.Width - 2, crop.Height - 2);
            }

            // Crisp 1:1 brass border
            using (var borderPen = new Pen(BattlefieldTheme.AccentBrass, 2f))
            {
                g.DrawRectangle(borderPen, crop);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
