using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

sealed partial class Launcher
{
    Timer pageMotion;
    PageTransition transition;
    readonly Stopwatch pageMotionClock = new Stopwatch();

    // A small accent fades at the top of the destination. No full-page bitmap,
    // hidden content, or capture of hundreds of grid cells during navigation.
    sealed class PageTransition : Control
    {
        public float Progress;
        public PageTransition()
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Height = 2;
            BackColor = Background;
            Enabled = false;
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            using(var brush = new SolidBrush(Blend(Accent,Background,Progress)))
                e.Graphics.FillRectangle(brush,27,0,Math.Min(180,Width),2);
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
        if (pageMotion == null)
        {
            pageMotion = new Timer { Interval = 20 };
            pageMotion.Tick += delegate {
                if (transition == null || transition.IsDisposed) { FinishPageMotion(); return; }
                transition.Progress = Math.Min(1,(float)pageMotionClock.Elapsed.TotalMilliseconds/150);
                if (transition.Progress >= 1) FinishPageMotion();
                else transition.Invalidate();
            };
            Disposed += delegate { FinishPageMotion(); pageMotion.Dispose(); };
            Resize += delegate { FinishPageMotion(); };
        }
        transition = new PageTransition { Width = page.Parent.ClientSize.Width };
        page.Parent.Controls.Add(transition);
        transition.BringToFront();
        pageMotionClock.Restart();
        pageMotion.Start();
    }
}

