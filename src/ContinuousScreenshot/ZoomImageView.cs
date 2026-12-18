using System.Drawing.Drawing2D;

namespace ContinuousScreenshot;

/// <summary>
/// 拡大・縮小・移動ができる画像ビュー。
///   マウスホイール      … カーソル位置を中心に拡大 / 縮小
///   ドラッグ            … 表示位置の移動
///   ダブルクリック      … 全体表示 ⇔ 100%（クリック位置を中心に）
/// </summary>
internal sealed class ZoomImageView : Control
{
    private const float MinZoom = 0.05f;
    private const float MaxZoom = 16f;
    private const float Step = 1.25f;

    private Image? _image;
    private float _zoom = 1f;
    private PointF _offset; // 画像の左上がコントロール上のどこにあるか
    private bool _fitMode = true;
    private bool _panning;
    private Point _panStart;
    private PointF _panStartOffset;

    /// <summary>倍率が変わったときに発生する。</summary>
    public event EventHandler? ZoomChanged;

    public ZoomImageView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(48, 48, 48);
        TabStop = true;
    }

    public Image? Image
    {
        get => _image;
        set
        {
            _image = value;
            ZoomToFit();
        }
    }

    /// <summary>現在の倍率（1 = 100%）。</summary>
    public float Zoom => _zoom;

    /// <summary>全体表示モードか。</summary>
    public bool IsFitMode => _fitMode;

    private float FitZoom
    {
        get
        {
            if (_image == null || ClientSize.Width <= 0 || ClientSize.Height <= 0) return 1f;
            // 小さい画像はぼやけないよう 100% より大きくしない
            return Math.Min(1f, Math.Min((float)ClientSize.Width / _image.Width, (float)ClientSize.Height / _image.Height));
        }
    }

    public void ZoomToFit()
    {
        _fitMode = true;
        _zoom = FitZoom;
        ClampOffset();
        Invalidate();
        ZoomChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ZoomActualSize() => ZoomAt(CenterPoint, 1f);

    public void ZoomIn() => ZoomAt(CenterPoint, _zoom * Step);

    public void ZoomOut() => ZoomAt(CenterPoint, _zoom / Step);

    private PointF CenterPoint => new(ClientSize.Width / 2f, ClientSize.Height / 2f);

    /// <summary>コントロール上の点 <paramref name="anchor"/> の位置を固定したまま倍率を変える。</summary>
    private void ZoomAt(PointF anchor, float newZoom)
    {
        if (_image == null) return;
        newZoom = Math.Clamp(newZoom, Math.Min(MinZoom, FitZoom), MaxZoom);

        // 画面上の anchor に写っている画像上の点
        var imageX = (anchor.X - _offset.X) / _zoom;
        var imageY = (anchor.Y - _offset.Y) / _zoom;

        _zoom = newZoom;
        _offset = new PointF(anchor.X - imageX * _zoom, anchor.Y - imageY * _zoom);
        _fitMode = Math.Abs(_zoom - FitZoom) < 0.0001f;
        ClampOffset();
        Invalidate();
        ZoomChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>画像が表示領域より小さい方向は中央に寄せ、大きい方向は端に余白ができないようにする。</summary>
    private void ClampOffset()
    {
        if (_image == null) return;
        float w = _image.Width * _zoom;
        float h = _image.Height * _zoom;

        float x = w <= ClientSize.Width ? (ClientSize.Width - w) / 2f : Math.Clamp(_offset.X, ClientSize.Width - w, 0f);
        float y = h <= ClientSize.Height ? (ClientSize.Height - h) / 2f : Math.Clamp(_offset.Y, ClientSize.Height - h, 0f);
        _offset = new PointF(x, y);
    }

    private bool CanPan =>
        _image != null && (_image.Width * _zoom > ClientSize.Width + 0.5f || _image.Height * _zoom > ClientSize.Height + 0.5f);

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_fitMode)
        {
            _zoom = FitZoom;
            ZoomChanged?.Invoke(this, EventArgs.Empty);
        }
        ClampOffset();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_image == null || e.Delta == 0) return;
        var factor = e.Delta > 0 ? Step : 1f / Step;
        ZoomAt(e.Location, _zoom * factor);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Left && CanPan)
        {
            _panning = true;
            _panStart = e.Location;
            _panStartOffset = _offset;
            Cursor = Cursors.SizeAll;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_panning)
        {
            _offset = new PointF(_panStartOffset.X + e.X - _panStart.X, _panStartOffset.Y + e.Y - _panStart.Y);
            ClampOffset();
            Invalidate();
        }
        else
        {
            Cursor = CanPan ? Cursors.Hand : Cursors.Default;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_panning)
        {
            _panning = false;
            Cursor = CanPan ? Cursors.Hand : Cursors.Default;
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (_fitMode && FitZoom < 1f)
            ZoomAt(e.Location, 1f);
        else
            ZoomToFit();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_image == null) return;

        var g = e.Graphics;
        // 拡大時はピクセルがくっきり見えるように、縮小時はなめらかに
        g.InterpolationMode = _zoom >= 1f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        var dest = new RectangleF(_offset.X, _offset.Y, _image.Width * _zoom, _image.Height * _zoom);
        g.DrawImage(_image, dest, new RectangleF(0, 0, _image.Width, _image.Height), GraphicsUnit.Pixel);
    }
}
