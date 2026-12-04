using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed partial class Launcher
{
    sealed class DetailCards : TableLayoutPanel
    {
        bool arranging;
        public DetailCards()
        {
            Dock = DockStyle.Top;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Margin = Padding.Empty;
            ColumnCount = 1;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            SizeChanged += delegate { ArrangeCards(); };
            Layout += delegate { ArrangeCards(); };
        }
        public void ArrangeCards()
        {
            if (arranging || Controls.Count != 2) return;
            bool wide = Width >= 850;
            if (ColumnCount == (wide ? 2 : 1) && RowCount == (wide ? 1 : 2) && GetCellPosition(Controls[1]).Column == (wide ? 1 : 0) && GetCellPosition(Controls[1]).Row == (wide ? 0 : 1)) return;
            arranging = true;
            SuspendLayout();
            try
            {
                ColumnCount = wide ? 2 : 1;
                ColumnStyles.Clear();
                ColumnStyles.Add(new ColumnStyle(SizeType.Percent,wide ? 55 : 100));
                if (wide) ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
                SetCellPosition(Controls[0],new TableLayoutPanelCellPosition(0,0));
                SetCellPosition(Controls[1],new TableLayoutPanelCellPosition(wide ? 1 : 0,wide ? 0 : 1));
                RowCount = wide ? 1 : 2;
                RowStyles.Clear();
                for (int i=0;i<RowCount;i++) RowStyles.Add(new RowStyle(SizeType.AutoSize));
                Controls[0].Margin = new Padding(2,7,wide ? 8 : 2,15);
                Controls[1].Margin = new Padding(wide ? 8 : 2,7,2,15);
            }
            finally { ResumeLayout(true); arranging = false; }
        }
    }
    sealed class InputFrame : Panel
    {
        readonly TextBox editor;
        public InputFrame(TextBox input)
        {
            editor = input;
            Dock = DockStyle.Top;
            Margin = new Padding(4,0,4,12);
            Height = input.PreferredHeight + 18;
            BackColor = InputSurface;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
            input.BorderStyle = BorderStyle.None;
            input.Dock = DockStyle.None;
            input.Margin = Padding.Empty;
            Controls.Add(input);
            input.Enter += delegate { Invalidate(); };
            input.Leave += delegate { Invalidate(); };
            input.EnabledChanged += delegate { Invalidate(); };
        }
        public void SetMultilineHeight(int height) { Height = height + 18; PerformLayout(); }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (editor == null) return;
            int innerHeight = editor.Multiline ? Math.Max(1,Height-18) : editor.PreferredHeight;
            editor.SetBounds(11,Math.Max(5,(Height-innerHeight)/2),Math.Max(1,Width-22),innerHeight);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? Background : Parent.BackColor);
            if (Width < 4 || Height < 4) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundedPath(new Rectangle(1,1,Width-3,Height-3),8))
            using (var fill = new SolidBrush(InputSurface))
            using (var pen = new Pen(editor.Focused ? Accent : Border))
            { e.Graphics.FillPath(fill,path); e.Graphics.DrawPath(pen,path); }
        }
    }

    // Small, original line icons keep navigation legible without external fonts.
    static void DrawNavigationIcon(Graphics graphics,Point origin,int icon,Color color)
    {
        var state = graphics.Save();
        graphics.TranslateTransform(origin.X,origin.Y);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(color,1.4f))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            switch (icon)
            {
                case 0:
                    graphics.DrawRectangle(pen,1,2,16,6); graphics.DrawRectangle(pen,1,11,16,6);
                    graphics.DrawLine(pen,4,5,5,5); graphics.DrawLine(pen,4,14,5,14); break;
                case 1:
                    for (int i=0;i<3;i++) { int y=3+i*6,x=i==1?12:5; graphics.DrawLine(pen,1,y,x-2,y); graphics.DrawLine(pen,x+2,y,17,y); graphics.DrawEllipse(pen,x-2,y-2,4,4); } break;
                case 2:
                    graphics.DrawEllipse(pen,1,1,16,16); graphics.DrawEllipse(pen,5,1,8,16); graphics.DrawLine(pen,1,9,17,9); break;
                case 3:
                    graphics.DrawRectangle(pen,1,1,6,6); graphics.DrawRectangle(pen,11,1,6,6); graphics.DrawRectangle(pen,1,11,6,6); graphics.DrawRectangle(pen,11,11,6,6); break;
                case 4:
                    graphics.DrawRectangle(pen,6,1,6,5); graphics.DrawLine(pen,9,6,9,10); graphics.DrawLine(pen,3,10,15,10);
                    graphics.DrawLine(pen,3,10,3,13); graphics.DrawLine(pen,15,10,15,13); graphics.DrawRectangle(pen,0,13,6,4); graphics.DrawRectangle(pen,12,13,6,4); break;
                case 5:
                    graphics.DrawLines(pen,new[]{new Point(1,16),new Point(1,3),new Point(7,3),new Point(9,6),new Point(17,6),new Point(17,16),new Point(1,16)}); break;
                case 6:
                    graphics.DrawEllipse(pen,3,1,6,6); graphics.DrawArc(pen,0,9,12,12,180,180); graphics.DrawArc(pen,10,2,6,6,260,180); graphics.DrawArc(pen,10,10,7,10,270,90); break;
                default:
                    graphics.DrawRectangle(pen,0,1,18,16); graphics.DrawLines(pen,new[]{new Point(4,6),new Point(7,9),new Point(4,12)}); graphics.DrawLine(pen,10,12,14,12); break;
            }
        }
        graphics.Restore(state);
    }
}

