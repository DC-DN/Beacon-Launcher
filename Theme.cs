using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed partial class Launcher
{
    static GraphicsPath RoundedPath(Rectangle bounds,int radius)
    {
        var path = new GraphicsPath();
        int diameter = Math.Min(radius * 2,Math.Min(bounds.Width,bounds.Height));
        if (diameter <= 0) return path;
        path.AddArc(bounds.Left,bounds.Top,diameter,diameter,180,90);
        path.AddArc(bounds.Right-diameter,bounds.Top,diameter,diameter,270,90);
        path.AddArc(bounds.Right-diameter,bounds.Bottom-diameter,diameter,diameter,0,90);
        path.AddArc(bounds.Left,bounds.Bottom-diameter,diameter,diameter,90,90);
        path.CloseFigure();
        return path;
    }

    static Color Blend(Color start,Color end,float amount)
    {
        return Color.FromArgb((int)(start.R + (end.R-start.R)*amount),
            (int)(start.G + (end.G-start.G)*amount),(int)(start.B + (end.B-start.B)*amount));
    }

    sealed class SurfaceCard : TableLayoutPanel
    {
        public bool Hero { get; set; }
        public SurfaceCard()
        {
            BackColor = Surface;
            AutoSize = false;
            ColumnCount = 1;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Dock = DockStyle.Top;

            Margin = new Padding(2,7,2,15);
            Padding = new Padding(20,15,20,20);
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
        }
        bool fitting;
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (fitting || Width < 40) return;
            fitting = true;
            try
            {
                int height = Padding.Vertical;
                foreach (Control child in Controls)
                {
                    int width = Math.Max(1,ClientSize.Width-Padding.Horizontal-child.Margin.Horizontal);
                    int desired = child.AutoSize ? child.GetPreferredSize(new Size(width,0)).Height : child.Height;
                    height += desired+child.Margin.Vertical;
                }
                if (Height != height) Height = height;
            }
            finally { fitting = false; }
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? Background : Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var frame = new Rectangle(1,1,Width-3,Height-3);
            using (var outline = RoundedPath(frame,15))
            using (Brush fill = new SolidBrush(BackColor))
            using (var pen = new Pen(Border))
            {
                e.Graphics.FillPath(fill,outline);
                e.Graphics.DrawPath(pen,outline);
            }
        }
    }

    static TableLayoutPanel AddCard(TableLayoutPanel parent,string title,int height)
    {
        var card = new SurfaceCard { Height = height };
        AddRow(parent,card);
        Section(card,title);
        return card;
    }

    sealed class HeaderPanel : Panel
    {
        public HeaderPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var bounds = ClientRectangle;
            if (bounds.Width == 0 || bounds.Height == 0) return;
            e.Graphics.Clear(BackColor);
            using (var border = new Pen(Border))
                e.Graphics.DrawLine(border,0,Height-1,Width,Height-1);
        }
    }
    sealed class SoftButton : Button
    {
        readonly Timer animation = new Timer { Interval = 15 };
        float hoverAmount;
        readonly System.Diagnostics.Stopwatch shineClock = new System.Diagnostics.Stopwatch();
        bool pointerInside, pressed;
        public bool Selected { get; set; }
        public bool NavigationItem { get; set; }
        public int NavigationIcon { get; set; }

        public SoftButton()
        {
            FlatStyle = FlatStyle.Flat;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,true);
            animation.Tick += delegate {
                if (shineClock.IsRunning && shineClock.ElapsedMilliseconds >= 520) shineClock.Reset();
                float target = pointerInside && Enabled ? 1 : 0;
                hoverAmount += (target-hoverAmount)*0.28f;
                if (Math.Abs(target-hoverAmount) < 0.025f) { hoverAmount = target; if (!shineClock.IsRunning) animation.Stop(); }
                Invalidate();
            };
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); pointerInside = true; if (Enabled && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast) shineClock.Restart(); animation.Start(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); pointerInside = pressed = false; shineClock.Reset(); hoverAmount = 0; animation.Stop(); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = e.Button == MouseButtons.Left; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); pressed = false; if (!Enabled) { shineClock.Reset(); hoverAmount = 0; animation.Stop(); } Invalidate(); }
        protected override void Dispose(bool disposing) { if (disposing) animation.Dispose(); base.Dispose(disposing); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? Background : Parent.BackColor);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color backdrop = Parent == null ? Background : Parent.BackColor;
            e.Graphics.Clear(backdrop);
            Color fill = Enabled ? Blend(BackColor,FlatAppearance.MouseOverBackColor,hoverAmount) : Blend(backdrop,Surface,0.55f);
            if (pressed && Enabled) fill = Blend(fill,backdrop,0.22f);
            using (var outline = RoundedPath(new Rectangle(1,1,Width-3,Height-3),10))
            using (var brush = new SolidBrush(fill))
            {
                e.Graphics.FillPath(brush,outline);
                if (Enabled && shineClock.IsRunning)
                {
                    float progress = Math.Min(1f,shineClock.ElapsedMilliseconds/520f);
                    int band = Math.Max(32,Width/3);
                    var sweep = new Rectangle((int)((Width+band)*progress)-band,0,band,Height);
                    var state = e.Graphics.Save();
                    e.Graphics.SetClip(outline);
                    using (var glow = new LinearGradientBrush(sweep,Color.Transparent,Color.Transparent,0f))
                    {
                        glow.InterpolationColors = new ColorBlend {
                            Colors = new[] { Color.FromArgb(0,Accent),Color.FromArgb(27,Accent),Color.FromArgb(0,Accent) },
                            Positions = new[] { 0f,0.5f,1f } };
                        e.Graphics.FillRectangle(glow,sweep);
                    }
                    e.Graphics.Restore(state);
                }
                if (Focused && ShowFocusCues || Selected || FlatAppearance.BorderSize > 0)
                {
                    Color line = Focused && ShowFocusCues ? Accent : Selected ? Blend(fill,Accent,0.35f) : Blend(fill,FlatAppearance.BorderColor,0.70f);
                    using (var pen = new Pen(line)) e.Graphics.DrawPath(pen,outline);
                }
            }
            if (Selected && NavigationItem)
            {
                using (var stripe = RoundedPath(new Rectangle(7,Height/2-7,3,14),2))
                using (var paint = new SolidBrush(Accent)) e.Graphics.FillPath(paint,stripe);
            }
            int textLeft = Padding.Left;
            if (NavigationItem)
            {
                DrawNavigationIcon(e.Graphics,new Point(textLeft,Height/2-9),NavigationIcon,Selected ? Accent : ForeColor);
                textLeft += 29;
            }
            if (Image != null)
            {
                e.Graphics.DrawImageUnscaled(Image,textLeft,(Height-Image.Height)/2);
                textLeft += Image.Width+7;
            }
            var bounds = new Rectangle(textLeft,0,Math.Max(0,Width-textLeft-Padding.Right),Height);
            using (var brush = new SolidBrush(Enabled ? ForeColor : Color.FromArgb(132,122,111)))
            using (var format = new StringFormat { Alignment = TextAlign == ContentAlignment.MiddleLeft ? StringAlignment.Near : StringAlignment.Center,
                LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                e.Graphics.DrawString(Text,Font,brush,bounds,format);
        }
    }

    sealed class StatusPill : Label
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? Chrome : Parent.BackColor);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = RoundedPath(new Rectangle(0,0,Width-1,Height-1),Height/2))
            using (var brush = new SolidBrush(BackColor)) e.Graphics.FillPath(brush,shape);
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    sealed class DarkMenuColors : ProfessionalColorTable
    {
        public override Color MenuBorder { get { return Border; } }
        public override Color MenuItemBorder { get { return Border; } }
        public override Color MenuItemSelected { get { return Selection; } }
        public override Color ToolStripDropDownBackground { get { return Surface; } }
        public override Color ImageMarginGradientBegin { get { return Surface; } }
        public override Color ImageMarginGradientMiddle { get { return Surface; } }
        public override Color ImageMarginGradientEnd { get { return Surface; } }
    }

    static void ShowDarkChoices(Control owner,Point location,System.Collections.Generic.IEnumerable<string> choices,Action<int> choose,Image[] images = null)
    {
        var menu = new ContextMenuStrip { BackColor = Surface, ForeColor = Ink, ShowImageMargin = images != null,
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()) { RoundedEdges = false } };
        int index = 0;
        foreach (string text in choices)
        {
            int current = index++;
            var item = new ToolStripMenuItem(text.Replace("&","&&")) { ForeColor = Ink };
            if (images != null && current < images.Length)
            {
                item.Image = images[current];
                item.ImageScaling = ToolStripItemImageScaling.None;
            }
            item.Click += delegate { choose(current); };
            menu.Items.Add(item);
        }
        menu.Closed += delegate {
            if (owner.IsHandleCreated && !owner.IsDisposed) owner.BeginInvoke(new Action(menu.Dispose));
            else menu.Dispose();
        };
        menu.Show(owner,location);
    }

    sealed class SandboxChoiceCell : DataGridViewTextBoxCell
    {
        protected override void Paint(Graphics g,Rectangle clip,Rectangle rect,int row,DataGridViewElementStates state,
            object value,object formatted,string error,DataGridViewCellStyle style,DataGridViewAdvancedBorderStyle border,
            DataGridViewPaintParts parts)
        {
            base.Paint(g,clip,rect,row,state,value,formatted,error,style,border,parts & ~DataGridViewPaintParts.ContentForeground);
            if ((parts & DataGridViewPaintParts.ContentForeground) == 0) return;
            var setting = DataGridView.Rows[row].Tag as SandboxDocument.Setting;
            string text = Convert.ToString(value), label;
            if (setting != null && setting.Choices.TryGetValue(text,out label)) text = label;
            var textBounds = new Rectangle(rect.X+7,rect.Y,Math.Max(0,rect.Width-27),rect.Height);
            TextRenderer.DrawText(g,text,style.Font,textBounds,Ink,TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            int x = rect.Right-13, y = rect.Top+rect.Height/2;
            using (var pen = new Pen(Muted,1.5f))
                g.DrawLines(pen,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});
        }
    }

    [System.Runtime.InteropServices.DllImport("uxtheme.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr window,string appName,string idList);

    static void DarkScrollbars(Control control)
    {
        if (control is ScrollBar || control is TextBox || control is ListBox || control is ScrollableControl)
        {
            Action apply = () => SetWindowTheme(control.Handle,"DarkMode_Explorer",null);
            control.HandleCreated += delegate { apply(); };
            if (control.IsHandleCreated) apply();
        }
        foreach (Control child in control.Controls) DarkScrollbars(child);
    }

    sealed class GridScrollTrack : Control
    {
        readonly DataGridView grid;
        int dragOffset = -1;
        int PageRows { get { return Math.Max(1,grid.DisplayedRowCount(false)); } }
        int LastRow { get { return Math.Max(0,grid.Rows.Count-PageRows); } }
        int FirstRow { get { return Math.Max(0,grid.FirstDisplayedScrollingRowIndex); } }
        Rectangle Thumb
        {
            get
            {
                int height = Math.Min(Height,Math.Max(22,Height*PageRows/Math.Max(1,grid.Rows.Count)));
                return new Rectangle(3,LastRow == 0 ? 0 : (Height-height)*FirstRow/LastRow,Math.Max(1,Width-6),height);
            }
        }
        public GridScrollTrack(DataGridView grid)
        {
            this.grid = grid;
            Dock = DockStyle.Right;
            Width = 14;
            BackColor = Chrome;
            Cursor = Cursors.Hand;
            TabStop = false;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
            grid.Scroll += delegate { RefreshTrack(); };
            grid.RowsAdded += delegate { RefreshTrack(); };
            grid.RowsRemoved += delegate { RefreshTrack(); };
            grid.SizeChanged += delegate { RefreshTrack(); };
            grid.MouseWheel += (sender,e) => {
                MoveTo(FirstRow - Math.Sign(e.Delta)*Math.Max(1,SystemInformation.MouseWheelScrollLines));
                var handled = e as HandledMouseEventArgs;
                if (handled != null) handled.Handled = true;
            };
        }
        void RefreshTrack() { Invalidate(); }
        void MoveTo(int index)
        {
            if (grid.Rows.Count == 0) return;
            int target = Math.Min(LastRow,Math.Max(0,index));
            if (grid.FirstDisplayedScrollingRowIndex != target) grid.FirstDisplayedScrollingRowIndex = target;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Chrome);
            if (LastRow == 0) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = RoundedPath(Thumb,5))
            using (var fill = new SolidBrush(Border)) e.Graphics.FillPath(fill,shape);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || LastRow == 0) return;
            var thumb = Thumb;
            if (e.Y < thumb.Top) MoveTo(FirstRow-PageRows);
            else if (e.Y >= thumb.Bottom) MoveTo(FirstRow+PageRows);
            else { dragOffset = e.Y-thumb.Top; Capture = true; }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragOffset >= 0) MoveTo((e.Y-dragOffset)*LastRow/Math.Max(1,Height-Thumb.Height));
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) dragOffset = -1;
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Capture = false; }
    }

    static void SelectPill(Button button,bool selected)
    {
        var pill = (SoftButton)button;
        pill.Selected = selected;
        pill.BackColor = selected ? Selection : Chrome;
        pill.ForeColor = selected ? Accent : Muted;
        pill.FlatAppearance.MouseOverBackColor = selected ? Blend(Selection,Accent,0.12f) : Hover;
        pill.Invalidate();
    }
}












