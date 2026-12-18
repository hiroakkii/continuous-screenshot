using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ContinuousScreenshot;

/// <summary>
/// 撮影直後の画面を固定表示し、その場で撮影範囲を選ばせる全画面オーバーレイ。
///   ドラッグ          … 範囲選択
///   クリック          … クリックしたモニター全体
///   Enter / Space     … 全モニター
///   Esc / 右クリック  … キャンセル
/// </summary>
internal sealed class CaptureOverlayForm : Form
{
    private const int DragThreshold = 4;
    private const string HelpText = "ドラッグ: 範囲選択　／　クリック: この画面全体　／　Enter: 全モニター　／　Esc: キャンセル";

    private readonly Bitmap _screen;
    private readonly Bitmap _dimmed;
    private readonly Rectangle _virtualBounds;
    private readonly Rectangle[] _monitors; // フォームの座標系に変換したモニター範囲
    private readonly Font _font;

    private Point _dragStart;
    private bool _mouseDown;
    private bool _dragging;
    private Rectangle _selection;
    private Rectangle _hoverMonitor;

    /// <summary>選ばれた範囲（撮影画像の座標系）。キャンセル時は null。</summary>
    public Rectangle? SelectedRegion { get; private set; }

    public CaptureOverlayForm(Bitmap screen, Rectangle virtualBounds)
    {
        _screen = screen;
        _virtualBounds = virtualBounds;
        _monitors = Screen.AllScreens
            .Select(s => new Rectangle(s.Bounds.X - virtualBounds.X, s.Bounds.Y - virtualBounds.Y, s.Bounds.Width, s.Bounds.Height))
            .ToArray();

        _dimmed = new Bitmap(screen);
        using (var g = Graphics.FromImage(_dimmed))
        using (var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
        {
            g.FillRectangle(shade, 0, 0, _dimmed.Width, _dimmed.Height);
        }

        _font = new Font("Yu Gothic UI", 11f, FontStyle.Bold);

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = virtualBounds;
        TopMost = true;
        ShowInTaskbar = false;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _hoverMonitor = MonitorAt(PointToClientFromScreen(Cursor.Position));
    }

    private Point PointToClientFromScreen(Point screenPoint) =>
        new(screenPoint.X - _virtualBounds.X, screenPoint.Y - _virtualBounds.Y);

    private Rectangle MonitorAt(Point clientPoint)
    {
        foreach (var monitor in _monitors)
        {
            if (monitor.Contains(clientPoint)) return monitor;
        }
        return _monitors.Length > 0 ? _monitors[0] : new Rectangle(Point.Empty, _screen.Size);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = _virtualBounds; // DPI の異なるモニターをまたぐ場合に備えて再設定
        NativeMethods.ForceForeground(Handle);
        Activate();
    }

    protected override void WndProc(ref Message m)
    {
        // 複数 DPI のモニターをまたぐと Windows がウィンドウを拡大縮小しようとするので無視する
        if (m.Msg == NativeMethods.WM_DPICHANGED) return;
        base.WndProc(ref m);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right)
        {
            Cancel();
            return;
        }
        if (e.Button != MouseButtons.Left) return;

        _mouseDown = true;
        _dragging = false;
        _dragStart = e.Location;
        _selection = Rectangle.Empty;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_mouseDown)
        {
            if (!_dragging &&
                (Math.Abs(e.X - _dragStart.X) >= DragThreshold || Math.Abs(e.Y - _dragStart.Y) >= DragThreshold))
            {
                _dragging = true;
                Invalidate(); // モニターのハイライトを消す
            }

            if (_dragging)
            {
                var old = _selection;
                _selection = Normalize(_dragStart, e.Location);
                var dirty = Rectangle.Union(old.IsEmpty ? _selection : old, _selection);
                dirty.Inflate(220, 60);
                Invalidate(dirty);
            }
            return;
        }

        var monitor = MonitorAt(e.Location);
        if (monitor != _hoverMonitor)
        {
            _hoverMonitor = monitor;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || !_mouseDown) return;
        _mouseDown = false;

        if (_dragging && _selection.Width >= 2 && _selection.Height >= 2)
        {
            Complete(_selection);
        }
        else
        {
            // ほとんど動かさずに離した = クリック → そのモニター全体
            Complete(MonitorAt(e.Location));
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.KeyCode)
        {
            case Keys.Escape:
                Cancel();
                break;
            case Keys.Enter:
            case Keys.Space:
                Complete(new Rectangle(Point.Empty, _screen.Size));
                break;
        }
    }

    private void Complete(Rectangle region)
    {
        SelectedRegion = region;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void Cancel()
    {
        SelectedRegion = null;
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private static Rectangle Normalize(Point a, Point b) =>
        Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1);

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // OnPaint ですべて描くので背景の塗りつぶしは不要（ちらつき防止）
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.CompositingMode = CompositingMode.SourceCopy;

        // 画像の DPI 情報で拡大縮小されないよう、必ずピクセル単位で 1:1 描画する
        var clip = Rectangle.Intersect(e.ClipRectangle, new Rectangle(Point.Empty, _screen.Size));
        g.DrawImage(_dimmed, clip, clip, GraphicsUnit.Pixel);

        var bright = _dragging ? _selection : (_mouseDown ? Rectangle.Empty : _hoverMonitor);
        if (!bright.IsEmpty)
        {
            g.DrawImage(_screen, bright, bright, GraphicsUnit.Pixel);
        }

        g.CompositingMode = CompositingMode.SourceOver;
        g.PixelOffsetMode = PixelOffsetMode.Default;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        if (!bright.IsEmpty)
        {
            using var pen = new Pen(Color.FromArgb(0, 150, 255), 2f) { Alignment = PenAlignment.Inset };
            g.DrawRectangle(pen, bright);
        }

        if (_dragging)
        {
            DrawLabel(g, $"{_selection.Width} × {_selection.Height}", _selection, placeAbove: true);
        }
        else
        {
            DrawHelp(g, _hoverMonitor);
        }
    }

    private void DrawHelp(Graphics g, Rectangle monitor)
    {
        var size = g.MeasureString(HelpText, _font);
        var box = new RectangleF(
            monitor.X + (monitor.Width - size.Width) / 2 - 16,
            monitor.Y + 32,
            size.Width + 32,
            size.Height + 16);
        using var bg = new SolidBrush(Color.FromArgb(200, 20, 20, 20));
        g.FillRectangle(bg, box);
        g.DrawString(HelpText, _font, Brushes.White, box.X + 16, box.Y + 8);
    }

    private void DrawLabel(Graphics g, string text, Rectangle anchor, bool placeAbove)
    {
        var size = g.MeasureString(text, _font);
        float x = anchor.X;
        float y = placeAbove ? anchor.Y - size.Height - 10 : anchor.Bottom + 6;
        if (y < 0) y = anchor.Y + 6; // 画面上端では範囲の内側に表示
        var box = new RectangleF(x, y, size.Width + 12, size.Height + 4);
        using var bg = new SolidBrush(Color.FromArgb(200, 20, 20, 20));
        g.FillRectangle(bg, box);
        g.DrawString(text, _font, Brushes.White, box.X + 6, box.Y + 2);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dimmed.Dispose();
            _font.Dispose();
        }
        base.Dispose(disposing);
    }
}
