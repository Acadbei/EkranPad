// Sensorli ekran testi. Ishlatish: TouchTest.exe <natija.txt> [all|2] [sarlavha]
// Har bir nishonga bosilgan joyni yozadi. 45 soniya bosilmasa — "TIMEOUT" yozib yopiladi.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class TouchTest : Form
{
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] static extern bool GetPointerType(uint id, out int type);

    readonly List<Point> targets = new List<Point>();
    readonly List<int> targetScreen = new List<int>();
    readonly List<string> lines = new List<string>();
    int idx;
    readonly Screen[] screens;
    readonly string outPath, label;
    readonly Timer timeout = new Timer();
    bool finished;

    [STAThread]
    static void Main(string[] args)
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
        Application.EnableVisualStyles();
        Application.Run(new TouchTest(args.Length > 0 ? args[0] : "touchtest.txt", args.Length > 1 ? args[1] : "all", args.Length > 2 ? args[2] : ""));
    }

    TouchTest(string outFile, string mode, string lbl)
    {
        outPath = outFile; label = lbl;
        screens = Screen.AllScreens;
        Array.Sort(screens, delegate(Screen a, Screen b) { return a.Primary == b.Primary ? 0 : (a.Primary ? -1 : 1); });
        Rectangle all = Rectangle.Empty;
        for (int s = 0; s < screens.Length; s++)
        {
            Rectangle b = screens[s].Bounds;
            all = s == 0 ? b : Rectangle.Union(all, b);
            if (mode == "2" && screens[s].Primary && screens.Length > 1) continue;
            if (mode == "1" && !screens[s].Primary) continue;
            float[] fx = { 0.15f, 0.85f, 0.85f, 0.15f }, fy = { 0.2f, 0.2f, 0.8f, 0.8f };
            for (int i = 0; i < 4; i++) { targets.Add(new Point(b.X + (int)(b.Width * fx[i]), b.Y + (int)(b.Height * fy[i]))); targetScreen.Add(s); }
        }
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = all;
        TopMost = true;
        BackColor = Color.FromArgb(20, 20, 24);
        DoubleBuffered = true;
        KeyPreview = true;
        KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { lines.Add("BEKOR"); Finish(); } };
        timeout.Interval = 45000;
        timeout.Tick += delegate { lines.Add("TIMEOUT"); Finish(); };
        timeout.Start();
        foreach (Screen s in screens) lines.Add("ekran " + s.DeviceName + " primary=" + s.Primary + " " + s.Bounds);
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x246) // WM_POINTERDOWN
        {
            uint id = (uint)(m.WParam.ToInt64() & 0xFFFF);
            int t; GetPointerType(id, out t);
            long lp = m.LParam.ToInt64();
            Point p = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
            if (t == 2 && idx < targets.Count)
            {
                Point tg = targets[idx];
                lines.Add(string.Format("nuqta {0} ekran{1}: kerak=({2},{3}) bosildi=({4},{5}) farq=({6},{7})",
                    idx + 1, targetScreen[idx] + 1, tg.X, tg.Y, p.X, p.Y, p.X - tg.X, p.Y - tg.Y));
                idx++;
                timeout.Stop(); timeout.Start();
                Invalidate();
                if (idx >= targets.Count) Finish();
            }
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        timeout.Stop();
        try { File.WriteAllLines(outPath, lines.ToArray()); } catch { }
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (idx >= targets.Count) return;
        Point tg = PointToClient(targets[idx]);
        Rectangle sc = RectangleToClient(screens[targetScreen[idx]].Bounds);
        using (Font f = new Font("Segoe UI", 34, FontStyle.Bold, GraphicsUnit.Pixel))
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center;
            g.DrawString(string.Format("{0}\n{1}-ekran: qizil nishon markaziga barmoq bilan bosing  ({2}/{3})\nSensor ishlamasa — 45 soniyada o'zi keyingisiga o'tadi.  Esc — to'xtatish",
                label, targetScreen[idx] + 1, idx + 1, targets.Count), f, Brushes.White, new RectangleF(sc.X, sc.Y + sc.Height * 0.36f, sc.Width, 200), sf);
        }
        int r = 40;
        using (Pen pen = new Pen(Color.Red, 5))
        {
            g.DrawEllipse(pen, tg.X - r, tg.Y - r, 2 * r, 2 * r);
            g.DrawLine(pen, tg.X - r - 20, tg.Y, tg.X + r + 20, tg.Y);
            g.DrawLine(pen, tg.X, tg.Y - r - 20, tg.X, tg.Y + r + 20);
        }
        g.FillEllipse(Brushes.Red, tg.X - 6, tg.Y - 6, 12, 12);
    }
}
