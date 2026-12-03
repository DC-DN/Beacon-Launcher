using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

sealed partial class Launcher
{
    Timer pageMotion;
    PageTransition transition;
    readonly Stopwatch pageMotionClock = new Stopwatch();

    sealed class PageTransition : Control
    {
        public Bitmap Frame;
        public float Progress;
        public PageTransition()
        {
            Dock = DockStyle.Fill;
            BackColor = Background;
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            if (Frame == null) return;
            float eased = 1-(float)Math.Pow(1-Progress,3);
            using (var attributes = new ImageAttributes()) {
                var matrix = new ColorMatrix();
                matrix.Matrix33 = 0.65f+0.35f*eased;
                attributes.SetColorMatrix(matrix);
                e.Graphics.DrawImage(Frame,new Rectangle((int)Math.Round(8*(1-eased)),0,Width,Height),
                    0,0,Frame.Width,Frame.Height,GraphicsUnit.Pixel,attributes);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && Frame != null) { Frame.Dispose(); Frame = null; }
            base.Dispose(disposing);
        }
    }

    void FinishPageMotion()
    {
        if (pageMotion != null) pageMotion.Stop();
        pageMotionClock.Reset();
        if (transition != null) { transition.Dispose(); transition = null; }
    }

    void AnimatePage(Panel page)
    {
        FinishPageMotion();
        if (!Visible || !page.IsHandleCreated || !SystemInformation.IsMenuAnimationEnabled || SystemInformation.HighContrast) return;
        if (pageMotion == null) {
            pageMotion = new Timer { Interval = 15 };
            pageMotion.Tick += delegate {
                if (transition == null || transition.IsDisposed || !transition.Visible) { FinishPageMotion(); return; }
                transition.Progress = Math.Min(1,(float)pageMotionClock.Elapsed.TotalMilliseconds/180);
                if (transition.Progress >= 1) FinishPageMotion();
                else transition.Invalidate();
            };
            Disposed += delegate { FinishPageMotion(); pageMotion.Dispose(); };
            Resize += delegate { FinishPageMotion(); };
        }
        // Keep live controls docked and stationary. Only a temporary image moves,
        // after queued scrollbar/layout work has finished.
        var surface = new PageTransition();
        transition = surface;
        page.Parent.Controls.Add(surface);
        surface.BringToFront();
        page.BeginInvoke((Action)(() => {
            if (transition != surface || surface.IsDisposed || page.IsDisposed) return;
            try {
                if (!page.Visible || page.Width <= 0 || page.Height <= 0) { FinishPageMotion(); return; }
                surface.Frame = new Bitmap(page.Width,page.Height);
                page.DrawToBitmap(surface.Frame,new Rectangle(Point.Empty,page.Size));
                pageMotionClock.Restart();
                pageMotion.Start();
                surface.Invalidate();
            } catch (Exception) {
                // Animation is optional; a capture failure must not block navigation.
                FinishPageMotion();
            }
        }));
    }
}
