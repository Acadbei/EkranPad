// EkranPad — pastki sensorli ekranni klaviatura + touchpad + musiqa pleyeriga aylantiradi ("Oq neumorf" dizayn).
// Ochish/yopish: pastki ekranda 3 barmoq bilan 2 marta tegish, Ctrl+Alt+K yoki ish stolidagi "Klaviatura" belgisi.
// Tillar: EN / RU / UZ (yangi o'zbek lotin alifbosi: Ğ Ö Ş Ç ʼ — o/g/s/c ni bosib turing). Tepada so'z takliflari.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace EkranPad
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--make-icon") { IconMaker.WriteIco(args[1]); return; }
            // Kompyuter yonganda tizim to'liq tayyor bo'lishini kutamiz (aks holda dastur osilib qolishi mumkin)
            if (Array.IndexOf(args, "--boot") >= 0) Thread.Sleep(15000);
            bool created;
            using (Mutex m = new Mutex(true, "EkranPad_SingleInstance_v1", out created))
            {
                if (!created)
                {
                    IntPtr h = FindWindow(null, "EkranPad");
                    if (h != IntPtr.Zero && args.Length > 0)
                    {
                        string a = args[0].ToLowerInvariant();
                        if (a == "--calibrate") PostMessage(h, 0x8001, IntPtr.Zero, IntPtr.Zero);
                        else if (a == "--toggle") PostMessage(h, 0x8002, IntPtr.Zero, IntPtr.Zero);
                        else if (a == "--touch-calibrate") PostMessage(h, 0x8003, IntPtr.Zero, IntPtr.Zero);
                    }
                    return;
                }
                try { if (!SetProcessDpiAwarenessContext(new IntPtr(-4))) SetProcessDPIAware(); }
                catch { try { SetProcessDPIAware(); } catch { } }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                bool show = Array.IndexOf(args, "--toggle") >= 0;
                PadForm f = new PadForm(show);
                if (Array.IndexOf(args, "--touch-calibrate") >= 0) f.BeginInvoke(new MethodInvoker(f.StartSysCalPublic));
                Application.Run();
                GC.KeepAlive(f);
            }
        }
    }

    // ---------------- Ikonka ----------------
    static class IconMaker
    {
        public static Bitmap Make(int s)
        {
            Bitmap b = new Bitmap(s, s, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float p = Math.Max(1f, s * 0.04f);
                RectangleF bg = new RectangleF(p, p, s - 2 * p, s - 2 * p);
                using (GraphicsPath gp = PadForm.Round(bg, s * 0.22f))
                using (LinearGradientBrush lg = new LinearGradientBrush(bg, Color.FromArgb(110, 176, 246), Color.FromArgb(40, 104, 206), 60f))
                    g.FillPath(lg, gp);
                RectangleF body = new RectangleF(s * 0.14f, s * 0.29f, s * 0.72f, s * 0.44f);
                using (GraphicsPath gp = PadForm.Round(body, s * 0.08f))
                using (SolidBrush w = new SolidBrush(Color.FromArgb(245, 255, 255, 255))) g.FillPath(w, gp);
                using (SolidBrush k = new SolidBrush(Color.FromArgb(47, 104, 200)))
                {
                    float kw = body.Width / 6.2f, kh = body.Height / 4.6f, gx = kw * 0.22f;
                    for (int r = 0; r < 2; r++)
                        for (int c = 0; c < 5; c++)
                            g.FillRectangle(k, body.X + gx + c * (kw + gx * 0.55f) + (r == 1 ? kw * 0.4f : 0), body.Y + kh * 0.5f + r * kh * 1.25f, kw * 0.82f, kh * 0.85f);
                    g.FillRectangle(k, body.X + body.Width * 0.26f, body.Y + body.Height * 0.72f, body.Width * 0.48f, kh * 0.7f);
                }
            }
            return b;
        }

        public static void WriteIco(string path)
        {
            int[] sizes = { 256, 64, 48, 32, 24, 16 };
            List<byte[]> pngs = new List<byte[]>();
            foreach (int s in sizes)
                using (Bitmap b = Make(s))
                using (MemoryStream ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }
            using (FileStream fs = new FileStream(path, FileMode.Create))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int off = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(off); off += pngs[i].Length;
                }
                foreach (byte[] p in pngs) w.Write(p);
            }
        }
    }

    // ---------------- Ikkala sensorni sozlash oynasi ----------------
    class SysCalForm : Form
    {
        readonly PadForm owner;
        public SysCalForm(PadForm o)
        {
            owner = o;
            Rectangle all = Rectangle.Empty;
            foreach (Screen s in Screen.AllScreens) all = all.IsEmpty ? s.Bounds : Rectangle.Union(all, s.Bounds);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = all;
            TopMost = true; ShowInTaskbar = false; BackColor = Color.FromArgb(230, 244, 241); DoubleBuffered = true; KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) owner.CancelSysCal(); };
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg >= 0x245 && m.Msg <= 0x247) { m.Result = IntPtr.Zero; return; } // Windows tegishlarini e'tiborsiz qoldiramiz
            base.WndProc(ref m);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PointF sp;
            string t = owner.SysCalText(out sp);
            if (t.Length == 0) return;
            PointF p = PointToClient(Point.Round(sp));
            foreach (Screen s in Screen.AllScreens)
            {
                Rectangle r = RectangleToClient(s.Bounds);
                using (Font f = new Font("Segoe UI", 34, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                using (SolidBrush b = new SolidBrush(Color.FromArgb(58, 66, 80)))
                {
                    sf.Alignment = StringAlignment.Center;
                    g.DrawString(t, f, b, new RectangleF(r.X, r.Y + r.Height * 0.42f, r.Width, 140), sf);
                }
            }
            float rr = 40;
            using (Pen pen = new Pen(Color.FromArgb(226, 75, 74), 5))
            {
                g.DrawEllipse(pen, p.X - rr, p.Y - rr, 2 * rr, 2 * rr);
                g.DrawLine(pen, p.X - rr - 20, p.Y, p.X + rr + 20, p.Y);
                g.DrawLine(pen, p.X, p.Y - rr - 20, p.X, p.Y + rr + 20);
            }
            using (SolidBrush b = new SolidBrush(Color.FromArgb(226, 75, 74))) g.FillEllipse(b, p.X - 6, p.Y - 6, 12, 12);
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public InputUnion u; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint mapType);
        [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool GetPointerType(uint id, out int type);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
        [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr LoadKeyboardLayout(string id, uint flags);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
        [DllImport("user32.dll")] public static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint headerSize);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, IntPtr data, ref uint size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplayDevices(string dev, uint i, ref DISPLAY_DEVICE dd, uint flags);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr pp, byte[] caps);
        [DllImport("hid.dll")] public static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort len, IntPtr pp);
        [DllImport("hid.dll")] public static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr pp, byte[] report, uint len);
        [DllImport("hid.dll")] public static extern int HidP_GetUsages(int type, ushort page, ushort link, ushort[] list, ref uint len, IntPtr pp, byte[] report, uint reportLen);
        [DllImport("winmm.dll")] public static extern bool PlaySound(IntPtr sound, IntPtr hmod, uint flags);

        // Tegish injeksiyasi (sensorni to'g'ri joyga qayta yuborish)
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)]
        public struct POINTER_INFO
        {
            public int pointerType; public uint pointerId, frameId, pointerFlags;
            public IntPtr sourceDevice, hwndTarget;
            public POINT ptPixelLocation, ptHimetricLocation, ptPixelLocationRaw, ptHimetricLocationRaw;
            public uint dwTime, historyCount; public int InputData; public uint dwKeyStates;
            public ulong PerformanceCount; public int ButtonChangeType;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct POINTER_TOUCH_INFO { public POINTER_INFO pointerInfo; public uint touchFlags, touchMask; public RECT rcContact, rcContactRaw; public uint orientation, pressure; }
        [StructLayout(LayoutKind.Sequential)]
        public struct POINTER_PEN_INFO { public POINTER_INFO pointerInfo; public uint penFlags, penMask, pressure, rotation; public int tiltX, tiltY; }
        [StructLayout(LayoutKind.Sequential, Size = 152)] public struct PTI_PEN { public int type; public POINTER_PEN_INFO pen; }
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr CreateSyntheticPointerDevice(int type, uint max, int mode);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool InjectSyntheticPointerInput(IntPtr dev, [In] PTI_PEN[] info, uint count);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool InitializeTouchInjection(uint max, uint mode);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool InjectTouchInput(uint count, [In] POINTER_TOUCH_INFO[] contacts);
        [DllImport("user32.dll")] public static extern bool SetWindowFeedbackSetting(IntPtr h, int type, uint flags, uint size, ref int config);

        public const int HIDP_OK = 0x00110000;
    }

    // ---------------- Tizim ovozi (Core Audio) ----------------
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCo { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
        [PreserveSig] int GetChannelCount(out uint c);
        [PreserveSig] int SetMasterVolumeLevel(float l, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float l, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float l);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float l);
        [PreserveSig] int SetChannelVolumeLevel(uint ch, float l, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float l, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint ch, out float l);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float l);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    static class SysVolume
    {
        static IAudioEndpointVolume ep;
        static Guid ctx = Guid.Empty;
        static IAudioEndpointVolume Ep()
        {
            if (ep != null) return ep;
            IMMDeviceEnumerator en = (IMMDeviceEnumerator)(new MMDeviceEnumeratorCo());
            IMMDevice dev;
            if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return null;
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object o;
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return null;
            ep = (IAudioEndpointVolume)o;
            return ep;
        }
        public static bool Get(out float vol, out bool mute)
        {
            vol = 0; mute = false;
            try
            {
                IAudioEndpointVolume e = Ep(); if (e == null) return false;
                if (e.GetMasterVolumeLevelScalar(out vol) != 0) { ep = null; return false; }
                e.GetMute(out mute);
                return true;
            }
            catch { ep = null; return false; }
        }
        public static void Set(float v)
        {
            try { IAudioEndpointVolume e = Ep(); if (e != null) { e.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(1, v)), ref ctx); e.SetMute(false, ref ctx); } }
            catch { ep = null; }
        }
        public static void ToggleMute()
        {
            try { IAudioEndpointVolume e = Ep(); bool m; if (e != null && e.GetMute(out m) == 0) e.SetMute(!m, ref ctx); }
            catch { ep = null; }
        }
        public static void Reset() { ep = null; }
    }

    // ---------------- Ekran yorqinligi (WMI, tepadagi ekran) ----------------
    static class Brightness
    {
        static int pending = -1; static Thread worker;
        public static int Get()
        {
            try
            {
                using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (System.Management.ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch { }
            return -1;
        }
        public static void Set(int v)
        {
            Interlocked.Exchange(ref pending, Math.Max(0, Math.Min(100, v)));
            if (worker == null) { worker = new Thread(Loop); worker.IsBackground = true; worker.Start(); }
        }
        static void Loop()
        {
            while (true)
            {
                int v = Interlocked.Exchange(ref pending, -1);
                if (v >= 0)
                {
                    try
                    {
                        using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                            foreach (System.Management.ManagementObject o in s.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)v });
                    }
                    catch { }
                }
                Thread.Sleep(40);
            }
        }
    }

    // ---------------- Chertish ovozi ----------------
    static class ClickSound
    {
        static byte[] wav; static GCHandle h;
        static void Build()
        {
            int sr = 44100, n = (int)(sr * 0.028);
            wav = new byte[44 + n * 2];
            using (MemoryStream ms = new MemoryStream(wav))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(sr); w.Write(sr * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
                Random r = new Random(7);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / sr;
                    double v = 0.55 * Math.Sin(2 * Math.PI * 1350 * t) * Math.Exp(-t / 0.0045)
                             + 0.30 * Math.Sin(2 * Math.PI * 2900 * t) * Math.Exp(-t / 0.0018)
                             + 0.18 * (r.NextDouble() * 2 - 1) * Math.Exp(-t / 0.0012);
                    double attack = Math.Min(1.0, t / 0.0004);
                    w.Write((short)(v * attack * 32767 * 0.32));
                }
            }
            h = GCHandle.Alloc(wav, GCHandleType.Pinned);
        }
        public static void Play()
        {
            try
            {
                if (wav == null) Build();
                Native.PlaySound(h.AddrOfPinnedObject(), IntPtr.Zero, 0x0004 | 0x0001 | 0x0002); // MEMORY | ASYNC | NODEFAULT
            }
            catch { }
        }
    }

    // ---------------- So'z takliflari ----------------
    class WordModel
    {
        public static readonly string[] Builtin = {
            // EN
            "the and you to it is that for this with have not are was what can will thanks thank hello yes no please good great ok okay time today tomorrow work file send email meeting call message know think need want make get see would could should there here about from just like more also when where why because sorry sure right new help love",
            // RU
            "и в не на я что это с как а по но он она мы вы они да нет так все уже еще когда где почему привет спасибо пожалуйста хорошо сегодня завтра вчера сейчас можно нужно надо время день работа файл сообщение знаю думаю хочу буду есть был была будет очень тоже только если потому ладно давай конечно здравствуйте извините понятно",
            // UZ (yangi lotin alifbosi)
            "va bu bilan uçun men sen biz siz ular u ham emas bor yöq salom assalomu alaykum rahmat yaxşi qanday nima qayerda qaçon nega kerak mumkin albatta hozir keyin bugun ertaga keça uy iş vaqt kun odam bola ota ona aka opa döst kitob maktab kompyuter telefon xabar yozish öqiş köriş bilaman bilmayman iltimos keçirasiz xayr yaxşimisiz ha balki juda köp oz katta kiçik yangi eski birinçi oxirgi Toşkent Özbekiston özbek ğoya toğ boğ oğir soğ çiroyli çoy şahar şu şoir ölkam til savol javob maʼlumot dastur fayl rasm musiqa ovoz ekran klaviatura tayyor boşlash davom yordam qilaman qildim böladi bölmaydi tezroq sekin endi yana faqat lekin çunki agar şuning keladi boraman kelaman qiling bering ayting yuboring"
        };
        readonly Dictionary<string, int>[] learned = { new Dictionary<string, int>(), new Dictionary<string, int>(), new Dictionary<string, int>() };
        readonly List<string>[] base_ = { new List<string>(), new List<string>(), new List<string>() };
        readonly string dir; bool dirty;
        static readonly string[] names = { "en", "ru", "uz" };

        public WordModel(string dataDir)
        {
            dir = dataDir;
            for (int l = 0; l < 3; l++)
            {
                base_[l].AddRange(Builtin[l].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
                string f = Path.Combine(dir, "sozlar-" + names[l] + ".txt");
                if (!File.Exists(f)) continue;
                foreach (string line in File.ReadAllLines(f, Encoding.UTF8))
                {
                    string[] p = line.Split('\t'); int c;
                    if (p.Length == 2 && int.TryParse(p[1], out c) && p[0].Length > 0) learned[l][p[0]] = c;
                }
            }
        }

        public void Learn(int lang, string w)
        {
            if (w == null || w.Length < 2) return;
            string k = w.ToLowerInvariant();
            int c; learned[lang].TryGetValue(k, out c);
            learned[lang][k] = c + 1; dirty = true;
        }

        public void Save()
        {
            if (!dirty) return;
            try
            {
                for (int l = 0; l < 3; l++)
                {
                    List<string> lines = new List<string>();
                    foreach (KeyValuePair<string, int> kv in learned[l]) lines.Add(kv.Key + "\t" + kv.Value);
                    File.WriteAllLines(Path.Combine(dir, "sozlar-" + names[l] + ".txt"), lines.ToArray(), Encoding.UTF8);
                }
                dirty = false;
            }
            catch { }
        }

        public List<string> Suggest(int lang, string prefix, int max)
        {
            string p = (prefix ?? "").ToLowerInvariant();
            Dictionary<string, int> score = new Dictionary<string, int>();
            for (int i = 0; i < base_[lang].Count; i++)
            {
                string w = base_[lang][i], lw = w.ToLowerInvariant();
                if (lw.StartsWith(p) && lw != p) score[w] = 1000 - i;
            }
            foreach (KeyValuePair<string, int> kv in learned[lang])
                if (kv.Key.StartsWith(p) && kv.Key != p)
                {
                    int s; score.TryGetValue(kv.Key, out s);
                    score[kv.Key] = Math.Max(s, 0) + 2000 + kv.Value * 50;
                }
            List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>(score);
            list.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return b.Value.CompareTo(a.Value); });
            List<string> res = new List<string>();
            foreach (KeyValuePair<string, int> kv in list)
            {
                string w = kv.Key;
                if (prefix.Length > 0 && char.IsUpper(prefix[0])) w = char.ToUpper(w[0]) + w.Substring(1);
                bool dup = false; foreach (string r in res) if (string.Equals(r, w, StringComparison.OrdinalIgnoreCase)) dup = true;
                if (!dup) res.Add(w);
                if (res.Count >= max) break;
            }
            return res;
        }
    }

    // ---------------- Musiqa (Windows media sessiyasi) ----------------
    class MediaInfo
    {
        public bool HasSession, Playing;
        public string Title = "", Artist = "", App = "";
        public double Pos, Dur; public DateTime PosAtUtc;
        public Bitmap Art;
    }

    class MediaWatcher
    {
        public volatile MediaInfo Info = new MediaInfo();
        public volatile bool Available = true;
        public Action Changed;

        public void Start()
        {
            Thread t = new Thread(delegate() { try { Run(); } catch { Available = false; } });
            t.IsBackground = true;
            t.Start();
        }

        static T W<T>(IAsyncOperation<T> op)
        {
            int n = 0;
            while (op.Status == AsyncStatus.Started && n++ < 1000) Thread.Sleep(5);
            return op.GetResults();
        }

        static string AppName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            string s = id;
            int i = s.LastIndexOf('!'); if (i >= 0) s = s.Substring(i + 1);
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
            string l = s.ToLowerInvariant();
            if (l.Contains("msedge")) return "Microsoft Edge";
            if (l.Contains("chrome")) return "Google Chrome";
            if (l.Contains("firefox")) return "Firefox";
            if (l.Contains("spotify")) return "Spotify";
            if (l.Contains("zunemusic") || l.Contains("mediaplayer")) return "Media Player";
            if (l.Contains("telegram")) return "Telegram";
            if (l.Contains("yandex")) return "Yandex";
            int dot = s.LastIndexOf('.'); if (dot > 0 && dot < s.Length - 1) s = s.Substring(dot + 1);
            return s;
        }

        static Bitmap LoadArt(GlobalSystemMediaTransportControlsSessionMediaProperties p)
        {
            try
            {
                if (p.Thumbnail == null) return null;
                IRandomAccessStreamWithContentType st = W(p.Thumbnail.OpenReadAsync());
                if (st.Size == 0 || st.Size > 20 * 1024 * 1024) return null;
                DataReader dr = new DataReader(st.GetInputStreamAt(0));
                uint n = W(dr.LoadAsync((uint)st.Size));
                byte[] b = new byte[n];
                dr.ReadBytes(b);
                using (MemoryStream ms = new MemoryStream(b))
                using (Image img = Image.FromStream(ms))
                    return new Bitmap(img);
            }
            catch { return null; }
        }

        void Run()
        {
            GlobalSystemMediaTransportControlsSessionManager mgr = W(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            string lastKey = null; Bitmap art = null; string lastSig = null;
            while (true)
            {
                try
                {
                    MediaInfo mi = new MediaInfo();
                    GlobalSystemMediaTransportControlsSession s = mgr.GetCurrentSession();
                    if (s != null)
                    {
                        GlobalSystemMediaTransportControlsSessionMediaProperties p = W(s.TryGetMediaPropertiesAsync());
                        mi.HasSession = true;
                        mi.Title = p.Title ?? ""; mi.Artist = p.Artist ?? "";
                        if (mi.Artist.Length == 0 && !string.IsNullOrEmpty(p.AlbumArtist)) mi.Artist = p.AlbumArtist;
                        mi.App = AppName(s.SourceAppUserModelId);
                        mi.Playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                        GlobalSystemMediaTransportControlsSessionTimelineProperties t = s.GetTimelineProperties();
                        mi.Pos = t.Position.TotalSeconds;
                        mi.Dur = (t.EndTime - t.StartTime).TotalSeconds;
                        mi.PosAtUtc = t.LastUpdatedTime.UtcDateTime;
                        string key = mi.Title + "|" + mi.Artist + "|" + mi.App;
                        if (key != lastKey) { lastKey = key; art = LoadArt(p); }
                        mi.Art = art;
                    }
                    else { lastKey = null; art = null; }
                    Info = mi;
                    string sig = mi.HasSession + "|" + mi.Title + "|" + mi.Artist + "|" + mi.Playing + "|" + (int)mi.Pos + "|" + (int)mi.Dur;
                    if (sig != lastSig) { lastSig = sig; Action h = Changed; if (h != null) h(); }
                }
                catch { }
                Thread.Sleep(1000);
            }
        }
    }

    // ---------------- Tugmalar ----------------
    class Key
    {
        public string L, S, R, Uz, Alt; // asosiy, Shift belgisi, ruscha, o'zbekcha, bosib turilganda chiqadigan harf
        public ushort Vk; public bool Ext; public float W;
        public int Kind;               // 0 oddiy, 1 modifikator, 2 til
        public int Half;               // 1 = yuqori yarim (↑), 2 = pastki yarim (↓)
        public int Style;              // 0 harf, 1 F qatori, 2 maxsus (Tab, Caps, Shift...), 3 urg'u (Enter)
        public string Glyph;           // maxsus tugma belgisi
        public bool Num; public float NC, NR, NH = 1; // raqamlar bloki: ustun, qator, bo'yi
        public bool Letter;
        public RectangleF Rc;
        public int Down, Mod; public bool Used;
    }

    class Btn
    {
        public RectangleF Rc; public string Glyph, Label; public bool Repeat, Round; public int Down;
        public Action Act;
    }

    // ---------------- Raw HID ----------------
    class Slot { public ushort Link; public bool HasId, HasX, HasY; public int MinX, MaxX = 1, MinY, MaxY = 1, BitsX = 16, BitsY = 16; }
    class RawPt { public float U, V, Uw, PrevU; public int T, RX, RY; }
    class TouchDev
    {
        public IntPtr Handle; public string Name = ""; public IntPtr Pp = IntPtr.Zero;
        public List<Slot> Slots = new List<Slot>();
        public bool HasCount; public ushort CountLink; public int Remaining;
        public Dictionary<uint, RawPt> Pts = new Dictionary<uint, RawPt>();
        public bool IsTarget;
        // 3 barmoq tegish
        public bool TapOn; public int TapT0, TapMax; public float TapMoved;
        public Dictionary<uint, PointF> TapStart = new Dictionary<uint, PointF>();
        public int LastTriple = -100000;
    }

    class Contact
    {
        public uint Id; public int Zone; public int Idx = -1; public bool Ignore;
        public PointF Start, Last; public int T0, TLast; public float Moved; public int RepeatAt;
        public bool Pending, LongShown; public int LongAt;
    }

    class Fx { public RectangleF R; public int T0; }

    class PadForm : Form
    {
        const int Z_NONE = 0, Z_KEY = 1, Z_PAD = 2, Z_BL = 3, Z_BR = 4, Z_BTN = 5, Z_SUG = 6, Z_SLIDER = 7, Z_BRIGHT = 8;
        const int WM_INPUT = 0xFF, WM_MOUSEACTIVATE = 0x21, WM_POINTERUPDATE = 0x245, WM_POINTERDOWN = 0x246,
                  WM_POINTERUP = 0x247, WM_POINTERACTIVATE = 0x24B, WM_POINTERCAPTURECHANGED = 0x24C,
                  WM_HOTKEY = 0x312, WM_DISPLAYCHANGE = 0x7E;
        const uint RAW_BASE = 0x10000;
        const int LANG_EN = 0, LANG_RU = 1, LANG_UZ = 2;
        static readonly string[] LangName = { "EN", "RU", "UZ" };

        readonly string dataDir, logPath, cfgPath;
        float cfgSpeed = 1.0f, cfgScreenCm = 30f, cfgWrap = 0.8f; bool cfgRaw, cfgAny, cfgSound = true;
        double[] cal;

        readonly List<Key> keys = new List<Key>();
        readonly List<Btn> btns = new List<Btn>();
        readonly Dictionary<uint, Contact> contacts = new Dictionary<uint, Contact>();
        readonly Dictionary<IntPtr, TouchDev> devs = new Dictionary<IntPtr, TouchDev>();
        HashSet<string> targetHid;
        RectangleF padRect, btnL, btnR, musicRect, sideRect, artRect, titleRect, progRect, sliderRect, sugRect, brightRect, brightIcon, brightTrack;
        int curBright = -1, lastSecond = -1;
        RectangleF clockRect, dateRect;
        static readonly string[] OyKatta = { "Yanvar", "Fevral", "Mart", "Aprel", "May", "Iyun", "Iyul", "Avgust", "Sentabr", "Oktabr", "Noyabr", "Dekabr" };
        static readonly string[] HaftaKuni = { "Yakshanba", "Dushanba", "Seshanba", "Chorshanba", "Payshanba", "Juma", "Shanba" };
        readonly List<RectangleF> sugSlots = new List<RectangleF>();
        List<string> sugWords = new List<string>();
        bool shown, pressL, pressR;
        float scale = 1f;
        Screen overlayScreen;
        Bitmap bgCache;

        int padCount, padMax, padT0, lastTapT = -100000; float padMoved; PointF lastTapP; bool padDragging;
        float remX, remY, scrollX, scrollY;

        int lang = LANG_EN;
        readonly StringBuilder curWord = new StringBuilder();
        readonly WordModel words;
        float curVol = 0.5f; bool curMute;

        bool calMode; int calIdx; readonly List<PointF> calRaw = new List<PointF>(); string calMsg = "";
        static readonly float[] calFx = { 0.1f, 0.9f, 0.9f, 0.1f, 0.5f };
        static readonly float[] calFy = { 0.3f, 0.3f, 0.75f, 0.75f, 0.52f };
        uint calContact = uint.MaxValue; PointF calLast;

        NotifyIcon tray; ToolStripMenuItem miAuto, miSound;
        System.Windows.Forms.Timer timer; int tickN;
        readonly MediaWatcher media = new MediaWatcher();

        // "Oq neumorf" ranglari
        static readonly Color cBg = Color.FromArgb(230, 244, 241), cFaceHi = Color.FromArgb(215, 255, 255, 255), cFaceLo = Color.FromArgb(190, 240, 250, 248),
            cShadow = Color.FromArgb(146, 178, 172), cText = Color.FromArgb(15, 23, 42), cSub = Color.FromArgb(100, 116, 139),
            cAccent = Color.FromArgb(36, 92, 84), cAccentDk = Color.FromArgb(22, 58, 54);

        public PadForm(bool showAtStart)
        {
            dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EkranPad");
            Directory.CreateDirectory(dataDir);
            logPath = Path.Combine(dataDir, "ekranpad.log");
            cfgPath = Path.Combine(dataDir, "config.ini");
            bool firstRun = !File.Exists(Path.Combine(dataDir, ".installed"));
            LoadConfig();
            words = new WordModel(dataDir);

            Text = "EkranPad";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = cBg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BuildKeys();
            BuildButtons();
            CreateHandle();

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 30;
            timer.Tick += OnTick;
            timer.Start();

            media.Changed = delegate { try { if (IsHandleCreated) BeginInvoke(new MethodInvoker(delegate { if (shown) InvalidateR(musicRect); })); } catch { } };
            media.Start();

            SetupTray();
            if (firstRun)
            {
                SetAutostart(true);
                try { File.WriteAllText(Path.Combine(dataDir, ".installed"), DateTime.Now.ToString("s")); } catch { }
            }
            miAuto.Checked = IsAutostart();
            if (showAtStart) ShowOverlay();
            else tray.ShowBalloonTip(3000, "EkranPad", "Klaviatura: pastki ekranda 3 barmoq bilan 2 marta teging yoki Ctrl+Alt+K.", ToolTipIcon.Info);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; // NOACTIVATE | TOOLWINDOW | TOPMOST
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RAWINPUTDEVICE[] rid = new Native.RAWINPUTDEVICE[1];
            rid[0].UsagePage = 0x0D; rid[0].Usage = 0x04; rid[0].Flags = 0x100; rid[0].Target = Handle;
            bool ok = Native.RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE)));
            bool hk = Native.RegisterHotKey(Handle, 1, 0x1 | 0x2 | 0x4000, (uint)'K');
            Native.RegisterHotKey(Handle, 2, 0x1 | 0x2 | 0x4000, (uint)'L');
            // Windows'ning tegish doirachalari va vizual effektlarini shu oynada o'chiramiz
            try { int off = 0; for (int t = 1; t <= 12; t++) Native.SetWindowFeedbackSetting(Handle, t, 0, 4, ref off); } catch { }
            Log("Ishga tushdi (neumorf). RawInput=" + ok + " Hotkey=" + hk + " RawTouch=" + cfgRaw);
            ComputeTarget();
            SetupFixer();
        }

        // ================= Sozlamalar =================
        void LoadConfig()
        {
            if (!File.Exists(cfgPath)) File.WriteAllText(cfgPath, "; EkranPad sozlamalari\r\n");
            List<string> lines = new List<string>(File.ReadAllLines(cfgPath));
            string[] defaults = { "Speed=1.0", "ScreenWidthCm=30", "RawTouch=0", "AnyScreen=0", "WrapU=0.8", "Sound=1", "Lang=EN" };
            bool changed = false;
            foreach (string d in defaults)
            {
                string k = d.Substring(0, d.IndexOf('=') + 1);
                bool has = false;
                foreach (string l in lines) if (l.Trim().StartsWith(k, StringComparison.OrdinalIgnoreCase)) has = true;
                if (!has) { lines.Add(d); changed = true; }
            }
            if (changed) File.WriteAllLines(cfgPath, lines.ToArray());
            foreach (string line in lines)
            {
                string l = line.Trim();
                if (l.Length == 0 || l.StartsWith(";")) continue;
                int i = l.IndexOf('=');
                if (i < 0) continue;
                string k = l.Substring(0, i).Trim().ToLowerInvariant(), v = l.Substring(i + 1).Trim();
                float f;
                if (k == "speed" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) cfgSpeed = f;
                else if (k == "screenwidthcm" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) cfgScreenCm = Math.Max(10, f);
                else if (k == "wrapu" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) cfgWrap = f;
                else if (k == "rawtouch") cfgRaw = v == "1";
                else if (k == "anyscreen") cfgAny = v == "1";
                else if (k == "sound") cfgSound = v == "1";
                else if (k == "lang") { int x = Array.IndexOf(LangName, v.ToUpperInvariant()); if (x >= 0) lang = x; }
                else if (k == "touchfix") cfgTouchFix = v == "1";
                if (k.StartsWith("touchmap_") || k.StartsWith("touchfix_")) cfgMap[k] = v;
                else if (k == "calibration")
                {
                    string[] p = v.Split(',');
                    if (p.Length == 6)
                    {
                        double[] c = new double[6]; bool good = true;
                        for (int j = 0; j < 6; j++) if (!double.TryParse(p[j], NumberStyles.Float, CultureInfo.InvariantCulture, out c[j])) good = false;
                        if (good) cal = c;
                    }
                }
            }
        }

        void SaveCfg(string key, string value)
        {
            try
            {
                List<string> lines = new List<string>(File.ReadAllLines(cfgPath));
                bool done = false;
                for (int i = 0; i < lines.Count; i++)
                    if (lines[i].Trim().StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) { lines[i] = key + "=" + value; done = true; }
                if (!done) lines.Add(key + "=" + value);
                File.WriteAllLines(cfgPath, lines.ToArray());
            }
            catch { }
        }

        void Log(string s)
        {
            try
            {
                FileInfo fi = new FileInfo(logPath);
                if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();
                File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + s + "\r\n");
            }
            catch { }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        bool IsAutostart()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue("EkranPad") != null;
        }
        void SetAutostart(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue("EkranPad", "\"" + Application.ExecutablePath + "\" --boot");
                else if (k.GetValue("EkranPad") != null) k.DeleteValue("EkranPad");
            }
        }

        // ================= Tray =================
        void SetupTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Klaviaturani ochish / yopish  (Ctrl+Alt+K)", null, delegate { Toggle(); });
            miSound = new ToolStripMenuItem("Tegishda chertish ovozi");
            miSound.Checked = cfgSound;
            miSound.Click += delegate { cfgSound = !cfgSound; miSound.Checked = cfgSound; SaveCfg("Sound", cfgSound ? "1" : "0"); };
            menu.Items.Add(miSound);
            miAuto = new ToolStripMenuItem("Windows bilan birga ishga tushirish");
            miAuto.Click += delegate { SetAutostart(!IsAutostart()); miAuto.Checked = IsAutostart(); };
            menu.Items.Add(miAuto);
            menu.Items.Add("Ikkala sensorni sozlash (8 nuqta)", null, delegate { StartSysCal(); });
            menu.Items.Add("Sozlamalar faylini ochish", null, delegate { try { System.Diagnostics.Process.Start("notepad.exe", "\"" + cfgPath + "\""); } catch { } });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Chiqish", null, delegate { HideOverlay(); words.Save(); tray.Visible = false; Application.Exit(); });
            tray = new NotifyIcon();
            using (Bitmap b = IconMaker.Make(32)) tray.Icon = Icon.FromHandle(b.GetHicon());
            tray.Text = "EkranPad — klaviatura";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Toggle(); };
        }

        // ================= Ekranlar =================
        Screen TargetScreen()
        {
            foreach (Screen s in Screen.AllScreens) if (!s.Primary) return s;
            return Screen.PrimaryScreen;
        }

        void ComputeTarget()
        {
            targetHid = null;
            Screen s = TargetScreen();
            try
            {
                List<string> monIds = new List<string>();
                Native.DISPLAY_DEVICE dd = new Native.DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                for (uint i = 0; Native.EnumDisplayDevices(s.DeviceName, i, ref dd, 1); i++)
                {
                    if (!string.IsNullOrEmpty(dd.DeviceID)) monIds.Add(dd.DeviceID.ToLowerInvariant());
                    dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                }
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Wisp\Pen\Digimon"))
                {
                    if (k != null)
                    {
                        HashSet<string> set = new HashSet<string>();
                        foreach (string n in k.GetValueNames())
                        {
                            string v = (k.GetValue(n) as string ?? "").ToLowerInvariant();
                            if (!monIds.Contains(v)) continue;
                            string hid = n; int ix = hid.IndexOf('-');
                            if (ix >= 0 && ix < 5) hid = hid.Substring(ix + 1);
                            set.Add(hid.ToLowerInvariant());
                        }
                        if (set.Count > 0) targetHid = set;
                    }
                }
                Log("Maqsad ekran: " + s.DeviceName + " " + s.Bounds + " sensor=" + (targetHid == null ? "(aniqlanmadi)" : string.Join(";", new List<string>(targetHid).ToArray())));
            }
            catch (Exception ex) { Log("ComputeTarget xato: " + ex.Message); }
            foreach (TouchDev d in devs.Values) d.IsTarget = IsTargetDev(d.Name);
        }

        bool IsTargetDev(string name)
        {
            if (cfgAny || targetHid == null) return true;
            return targetHid.Contains(name.ToLowerInvariant());
        }

        bool RawMode { get { return cfgRaw && targetHid != null && (cal != null || calMode); } }

        PointF RawToClient(float u, float v)
        {
            return new PointF((float)(cal[0] * u + cal[1] * v + cal[2]), (float)(cal[3] * u + cal[4] * v + cal[5]));
        }

        // ================= Ko'rsatish / yashirish =================
        void Toggle() { if (shown) HideOverlay(); else ShowOverlay(); }

        void ShowOverlay()
        {
            overlayScreen = TargetScreen();
            Rectangle b = overlayScreen.Bounds;
            Bounds = b;
            if (!Visible) Show();
            Native.SetWindowPos(Handle, new IntPtr(-1), b.X, b.Y, b.Width, b.Height, 0x0010 | 0x0040);
            shown = true;
            uint dpi = 96;
            try { dpi = Native.GetDpiForWindow(Handle); } catch { }
            scale = Math.Max(1f, dpi / 96f);
            SyncLang(true);
            SysVolume.Reset();
            SysVolume.Get(out curVol, out curMute);
            RefreshBrightness();
            DoLayout();
            RenderStatic();
            UpdateSuggestions();
            Invalidate();
            Log("Ko'rsatildi: " + b);
        }

        void HideOverlay()
        {
            if (!shown) return;
            ReleaseEverything();
            calMode = false;
            Hide();
            shown = false;
            words.Save();
            Log("Yashirildi");
        }

        void ReleaseEverything()
        {
            foreach (Contact c in contacts.Values)
                if (c.Zone == Z_KEY && c.Idx >= 0 && keys[c.Idx].Kind == 0 && !(lang == LANG_UZ && keys[c.Idx].Uz != null)) SendKey(keys[c.Idx], true);
            contacts.Clear();
            foreach (Key k in keys)
            {
                if (k.Kind == 1 && k.Mod != 0) SendKey(k, true);
                k.Mod = 0; k.Down = 0;
            }
            foreach (Btn b in btns) b.Down = 0;
            if (pressL) Mouse(0x4, 0); if (pressR) Mouse(0x10, 0);
            if (padDragging) Mouse(0x4, 0);
            pressL = pressR = padDragging = false;
            padCount = 0;
        }

        // ================= Til =================
        void SetLang(int l)
        {
            lang = l;
            string id = l == LANG_RU ? "00000419" : "00000409";
            try
            {
                IntPtr hkl = Native.LoadKeyboardLayout(id, 0);
                IntPtr fg = Native.GetForegroundWindow();
                if (fg != IntPtr.Zero && fg != Handle) Native.PostMessage(fg, 0x0050, IntPtr.Zero, hkl); // WM_INPUTLANGCHANGEREQUEST
            }
            catch { }
            SaveCfg("Lang", LangName[l]);
            curWord.Length = 0;
            UpdateSuggestions();
            Invalidate();
        }

        // Faol oynadagi Windows tilini kuzatib, tugmalardagi harflarni moslaymiz
        void SyncLang(bool force)
        {
            try
            {
                IntPtr fg = Native.GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == Handle) return;
                int langId = (int)((long)Native.GetKeyboardLayout(Native.GetWindowThreadProcessId(fg, IntPtr.Zero)) & 0xFFFF);
                int want = lang;
                if (langId == 0x0419) want = LANG_RU;
                else if (lang == LANG_RU) want = LANG_EN;
                if (want != lang) { lang = want; curWord.Length = 0; UpdateSuggestions(); if (shown) Invalidate(); }
            }
            catch { }
        }

        // ================= Kalibrlash (xom rejim uchun) =================
        void StartCalibration()
        {
            if (targetHid == null) { tray.ShowBalloonTip(3000, "EkranPad", "Pastki ekran sensori aniqlanmadi.", ToolTipIcon.Warning); return; }
            if (!shown) ShowOverlay();
            ReleaseEverything();
            calMode = true; calIdx = 0; calRaw.Clear(); calContact = uint.MaxValue; calMsg = "";
            Invalidate();
        }

        void CalTouch(uint id, float u, float v, bool down, bool up)
        {
            if (down && calContact == uint.MaxValue) { calContact = id; calLast = new PointF(u, v); return; }
            if (id != calContact) return;
            if (!up) { calLast = new PointF(u, v); return; }
            calContact = uint.MaxValue;
            calRaw.Add(calLast);
            calIdx++;
            if (calIdx >= calFx.Length) FinishCalibration();
            Invalidate();
        }

        static double[] Solve3(double[,] m, double[] r)
        {
            Func<double[,], double> det = delegate(double[,] a)
            {
                return a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0]) + a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]);
            };
            double d = det(m);
            if (Math.Abs(d) < 1e-12) return null;
            double[] res = new double[3];
            for (int c = 0; c < 3; c++)
            {
                double[,] t = (double[,])m.Clone();
                for (int r0 = 0; r0 < 3; r0++) t[r0, c] = r[r0];
                res[c] = det(t) / d;
            }
            return res;
        }

        void FinishCalibration()
        {
            float W = ClientSize.Width, H = ClientSize.Height;
            double[,] m = new double[3, 3]; double[] rx = new double[3], ry = new double[3];
            for (int i = 0; i < calRaw.Count; i++)
            {
                double[] a = { calRaw[i].X, calRaw[i].Y, 1 };
                double X = calFx[i] * W, Y = calFy[i] * H;
                for (int r = 0; r < 3; r++)
                {
                    for (int c = 0; c < 3; c++) m[r, c] += a[r] * a[c];
                    rx[r] += a[r] * X; ry[r] += a[r] * Y;
                }
            }
            double[] cx = Solve3(m, rx), cy = Solve3(m, ry);
            double err = double.MaxValue;
            if (cx != null && cy != null)
            {
                err = 0;
                for (int i = 0; i < calRaw.Count; i++)
                {
                    double px = cx[0] * calRaw[i].X + cx[1] * calRaw[i].Y + cx[2], py = cy[0] * calRaw[i].X + cy[1] * calRaw[i].Y + cy[2];
                    err = Math.Max(err, Math.Sqrt((px - calFx[i] * W) * (px - calFx[i] * W) + (py - calFy[i] * H) * (py - calFy[i] * H)));
                }
            }
            if (err > W * 0.05) { calIdx = 0; calRaw.Clear(); calMsg = "Nuqtalar mos kelmadi, qaytadan bosing"; return; }
            cal = new double[] { cx[0], cx[1], cx[2], cy[0], cy[1], cy[2] };
            SaveCfg("Calibration", string.Join(",", Array.ConvertAll(cal, delegate(double x) { return x.ToString("R", CultureInfo.InvariantCulture); })));
            calMode = false;
            Invalidate();
        }

        // ================= Tugmalar joylashuvi =================
        Key AddKey(string l, ushort vk, float w) { Key k = new Key(); k.L = l; k.Vk = vk; k.W = w; keys.Add(k); return k; }
        Key AddSym(string l, string s, string r, string uz, ushort vk) { Key k = AddKey(l, vk, 1); k.S = s; k.R = r; k.Uz = uz; return k; }
        Key AddMod(string l, ushort vk, float w, bool ext) { Key k = AddKey(l, vk, w); k.Kind = 1; k.Ext = ext; return k; }
        Key AddExt(string l, ushort vk, float w) { Key k = AddKey(l, vk, w); k.Ext = true; return k; }
        void AddLetters(string en, string ru)
        {
            for (int i = 0; i < en.Length; i++)
            {
                Key k = AddKey(en[i].ToString(), (ushort)char.ToUpperInvariant(en[i]), 1);
                k.Letter = true; k.R = ru[i].ToString();
            }
        }

        readonly List<int> rowStart = new List<int>();

        void BuildKeys()
        {
            float fw = 15f / 20f;
            rowStart.Add(keys.Count);
            AddKey("Esc", 0x1B, fw);
            for (int i = 1; i <= 12; i++) AddKey("F" + i, (ushort)(0x6F + i), fw);
            AddKey("PrtSc", 0x2C, fw); AddExt("Ins", 0x2D, fw); AddExt("Del", 0x2E, fw);
            AddExt("Home", 0x24, fw); AddExt("End", 0x23, fw); AddExt("PgUp", 0x21, fw); AddExt("PgDn", 0x22, fw);

            rowStart.Add(keys.Count);
            AddSym("`", "~", "ё", "ʼ", 0xC0);
            string digS = "!@#$%^&*()";
            for (int i = 1; i <= 10; i++) AddSym((i % 10).ToString(), digS[i - 1].ToString(), null, null, (ushort)('0' + (i % 10)));
            AddSym("-", "_", null, null, 0xBD);
            AddSym("=", "+", null, null, 0xBB);
            AddKey("Backspace", 0x08, 2);

            rowStart.Add(keys.Count);
            AddKey("Tab", 0x09, 1.5f);
            AddLetters("qwertyuiop", "йцукенгшщз");
            AddSym("[", "{", "х", null, 0xDB);
            AddSym("]", "}", "ъ", null, 0xDD);
            Key bs = AddSym("\\", "|", null, null, 0xDC); bs.W = 1.5f;

            rowStart.Add(keys.Count);
            AddKey("Caps", 0x14, 1.75f);
            AddLetters("asdfghjkl", "фывапролд");
            AddSym(";", ":", "ж", null, 0xBA);
            AddSym("'", "\"", "э", null, 0xDE);
            AddKey("Enter", 0x0D, 2.25f);

            rowStart.Add(keys.Count);
            AddMod("Shift", 0xA0, 2.25f, false);
            AddLetters("zxcvbnm", "ячсмить");
            AddSym(",", "<", "б", null, 0xBC);
            AddSym(".", ">", "ю", null, 0xBE);
            AddSym("/", "?", ".", null, 0xBF);
            AddMod("Shift", 0xA1, 2.75f, false);

            rowStart.Add(keys.Count);
            AddMod("Ctrl", 0xA2, 1.25f, false);
            AddMod("Win", 0x5B, 1.25f, true);
            AddMod("Alt", 0xA4, 1.25f, false);
            Key lk = AddKey("Til", 0, 1.25f); lk.Kind = 2;
            AddKey("", 0x20, 5f);
            AddMod("Alt", 0xA5, 1f, true);
            AddMod("Ctrl", 0xA3, 1f, true);
            AddExt("←", 0x25, 1);
            Key up = AddExt("↑", 0x26, 1); up.Half = 1;
            Key dn = AddExt("↓", 0x28, 1); dn.Half = 2;
            AddExt("→", 0x27, 1);
            rowStart.Add(keys.Count);

            // Yangi alifbo harflari: tugmani bosib turing
            foreach (Key k in keys)
                if (k.Letter)
                {
                    if (k.L == "o") k.Alt = "ö"; else if (k.L == "g") k.Alt = "ğ";
                    else if (k.L == "s") k.Alt = "ş"; else if (k.L == "c") k.Alt = "ç";
                }
            // Tugma turlari: rang va belgi
            for (int i = 0; i < keys.Count; i++)
            {
                Key k = keys[i];
                if (i < rowStart[1]) k.Style = 1;
                if (k.Kind == 1 || k.Kind == 2 || k.Vk == 0x09 || k.Vk == 0x14 || k.Vk == 0x08 || (k.Vk >= 0x25 && k.Vk <= 0x28)) k.Style = 2;
                if (k.Vk == 0x0D) k.Style = 3;
                if (k.Vk == 0x09) k.Glyph = "⇥";
                else if (k.Vk == 0x14) k.Glyph = "⇪";
                else if (k.Vk == 0xA0 || k.Vk == 0xA1) k.Glyph = "⇧";
                else if (k.Vk == 0x0D) k.Glyph = "↵";
                else if (k.Vk == 0x08) k.Glyph = "⌫";
                if (k.Num && (k.Vk == 0x6F || k.Vk == 0x6A || k.Vk == 0x6D || k.Vk == 0x6B)) k.Style = 2;
            }
        }

        Key AddNum(string l, ushort vk, float col, float row, float w, float h, bool ext)
        {
            Key k = AddKey(l, vk, w); k.Num = true; k.NC = col; k.NR = row; k.NH = h; k.Ext = ext;
            return k;
        }

        static readonly Color[] styleHi = { Color.FromArgb(215, 255, 255, 255), Color.FromArgb(205, 226, 242, 238), Color.FromArgb(205, 208, 230, 224), Color.FromArgb(240, 62, 132, 120) };
        static readonly Color[] styleLo = { Color.FromArgb(190, 240, 250, 248), Color.FromArgb(185, 206, 228, 222), Color.FromArgb(190, 184, 212, 205), Color.FromArgb(240, 36, 92, 84) };
        static readonly Color[] styleText = { Color.FromArgb(15, 23, 42), Color.FromArgb(36, 92, 84), Color.FromArgb(51, 65, 85), Color.White };
        static readonly Color[] styleDown = { Color.FromArgb(218, 236, 232), Color.FromArgb(198, 222, 216), Color.FromArgb(176, 204, 197), Color.FromArgb(26, 72, 66) };

        void DrawWinLogo(Graphics g, RectangleF r, Color c)
        {
            float s = Math.Min(r.Width, r.Height) * 0.34f, gap = s * 0.08f, q = (s - gap) / 2f;
            float x = r.X + (r.Width - s) / 2f, y = r.Y + (r.Height - s) / 2f;
            using (SolidBrush b = new SolidBrush(c))
            {
                g.FillRectangle(b, x, y, q, q); g.FillRectangle(b, x + q + gap, y, q, q);
                g.FillRectangle(b, x, y + q + gap, q, q); g.FillRectangle(b, x + q + gap, y + q + gap, q, q);
            }
        }

        Btn AddBtn(string glyph, string label, bool repeat, bool round, Action act) { Btn b = new Btn(); b.Glyph = glyph; b.Label = label; b.Repeat = repeat; b.Round = round; b.Act = act; btns.Add(b); return b; }
        Btn bPrev, bPlay, bNext, bMute, bUndo, bCopy, bPaste, bAll, bHide;

        void BuildButtons()
        {
            bPrev = AddBtn("", null, false, true, delegate { Tap(0xB1, true); });
            bPlay = AddBtn("", null, false, true, delegate { Tap(0xB3, true); });
            bNext = AddBtn("", null, false, true, delegate { Tap(0xB0, true); });
            bMute = AddBtn("", null, false, true, delegate { SysVolume.ToggleMute(); SysVolume.Get(out curVol, out curMute); InvalidateR(musicRect); });
            bUndo = AddBtn("", "Bekor", false, false, delegate { Combo(0x5A); });
            bCopy = AddBtn("", "Nusxa", false, false, delegate { Combo(0x43); });
            bPaste = AddBtn("", "Qo'yish", false, false, delegate { Combo(0x56); });
            bAll = AddBtn("", "Hammasi", false, false, delegate { Combo(0x41); });
            bHide = AddBtn("", "Yopish", false, false, delegate { HideOverlay(); });
        }

        void DoLayout()
        {
            float W = ClientSize.Width, H = ClientSize.Height;
            float cm = W / cfgScreenCm;
            float m = Math.Max(8f, cm * 0.3f), gap = Math.Max(5f, cm * 0.16f);
            int rows = rowStart.Count - 1;
            float fRow = 0.72f;
            // Klaviatura ekran kengligini to'liq egallaydi
            const float numGap = 0f;
            float units = 15f;
            float pitch = (W - 2 * m + gap) / units;
            float bRow = 0.62f;
            float rowH = Math.Min(pitch, H * 0.6f / (rows - 1 + fRow + bRow));
            float kbW = pitch * units;
            float x0 = (W - kbW) / 2f + gap / 2f, y = m;

            // Tepada: yorqinlik slayderi (so'z takliflari o'rnida)
            sugRect = RectangleF.Empty;
            sugSlots.Clear();
            brightRect = new RectangleF(x0, y, kbW - gap, rowH * bRow - gap);
            float bi = brightRect.Height;
            brightIcon = new RectangleF(brightRect.X + bi * 0.25f, brightRect.Y, bi * 1.1f, bi);
            // Chap uchdan bir qism: yorqinlik; o'rta: soat; o'ng: sana
            float third = brightRect.Width / 3f;
            brightTrack = new RectangleF(brightIcon.Right + bi * 0.3f, brightRect.Y + bi * 0.36f, brightRect.X + third - brightIcon.Right - bi * 0.9f, bi * 0.28f);
            clockRect = new RectangleF(brightRect.X + third, brightRect.Y, third, brightRect.Height);
            dateRect = new RectangleF(brightRect.X + 2 * third, brightRect.Y, third - bi * 0.5f, brightRect.Height);
            y += rowH * bRow;

            float[] rowTop = new float[rows], rowHt = new float[rows];
            for (int r = 0; r < rows; r++)
            {
                float h = (r == 0 ? rowH * fRow : rowH);
                rowTop[r] = y; rowHt[r] = h;
                float x = x0;
                int cnt = rowStart[r + 1] - rowStart[r];
                for (int i = rowStart[r]; i < rowStart[r + 1]; i++)
                {
                    Key k = keys[i];
                    float kw = (r == 0 ? units / cnt : k.W) * pitch; // F qatori butun kenglik bo'ylab
                    float kh = h - gap;
                    if (k.Half == 1) { k.Rc = new RectangleF(x, y, kw - gap, (kh - gap * 0.5f) / 2f); continue; }
                    if (k.Half == 2) { k.Rc = new RectangleF(x, y + (kh + gap * 0.5f) / 2f, kw - gap, (kh - gap * 0.5f) / 2f); x += kw; continue; }
                    k.Rc = new RectangleF(x, y, kw - gap, kh);
                    x += kw;
                }
                y += h;
            }
            // Raqamlar bloki asosiy blokning 1–5-qatorlari bilan bir tekisda
            float nx0 = x0 + (15f + numGap) * pitch;
            for (int i = rowStart[rows]; i < keys.Count; i++)
            {
                Key k = keys[i];
                if (!k.Num) continue;
                int r = 1 + (int)k.NR;
                float top0 = rowTop[r], bot = (r + (int)k.NH - 1 < rows) ? rowTop[r + (int)k.NH - 1] + rowHt[r + (int)k.NH - 1] : y;
                k.Rc = new RectangleF(nx0 + k.NC * pitch, top0, k.W * pitch - gap, bot - top0 - gap);
            }

            // Pastki qism: o'rtada touchpad (12 x 7 sm)
            float top = y + gap, bottom = H - m, areaH = bottom - top;
            float padW = Math.Min(cm * 12f, W * 0.42f), padTotalH = Math.Min(cm * 7.2f, areaH);
            float px = (W - padW) / 2f, py = top + (areaH - padTotalH) / 2f;
            float bh = Math.Min(cm * 1.25f, padTotalH * 0.2f);
            padRect = new RectangleF(px, py, padW, padTotalH - bh - gap);
            float bw = (padW - gap) / 2;
            btnL = new RectangleF(px, padRect.Bottom + gap, bw, bh);
            btnR = new RectangleF(px + bw + gap, padRect.Bottom + gap, bw, bh);

            // O'ng: musiqa
            float sideW = px - x0 - 2 * m;
            float rightX = padRect.Right + 2 * m, rightW = x0 + kbW - gap - rightX;
            musicRect = new RectangleF(rightX, top, Math.Max(10, rightW), areaH);
            float ip = Math.Max(10f, musicRect.Height * 0.06f);
            float art = Math.Min(musicRect.Height * 0.36f, musicRect.Width * 0.3f);
            artRect = new RectangleF(musicRect.X + ip, musicRect.Y + ip, art, art);
            titleRect = new RectangleF(artRect.Right + ip, artRect.Y, musicRect.Right - artRect.Right - 2 * ip, art);
            progRect = new RectangleF(musicRect.X + ip, artRect.Bottom + ip * 0.8f, musicRect.Width - 2 * ip, Math.Max(6f, cm * 0.1f));
            float ctlTop = progRect.Bottom + ip * 1.5f;
            float ctlH = Math.Min(cm * 1.2f, (musicRect.Bottom - ip - ctlTop - gap * 2) * 0.55f);
            float cx = musicRect.X + musicRect.Width / 2f;
            float bd = ctlH;
            bPrev.Rc = new RectangleF(cx - bd * 2.1f, ctlTop + bd * 0.1f, bd * 0.8f, bd * 0.8f);
            bPlay.Rc = new RectangleF(cx - bd / 2f, ctlTop, bd, bd);
            bNext.Rc = new RectangleF(cx + bd * 1.3f, ctlTop + bd * 0.1f, bd * 0.8f, bd * 0.8f);
            float vy = ctlTop + bd + gap * 2.2f, vh = Math.Min(musicRect.Bottom - ip - vy, cm * 0.8f);
            bMute.Rc = new RectangleF(musicRect.X + ip, vy, vh, vh);
            sliderRect = new RectangleF(bMute.Rc.Right + ip, vy + vh * 0.32f, musicRect.Right - ip - bMute.Rc.Right - ip, vh * 0.36f);

            // Chap: tezkor tugmalar
            sideRect = new RectangleF(x0, top, Math.Max(10, sideW), areaH);
            float s2 = (sideRect.Width - gap) / 2f, sh = (sideRect.Height - 2 * gap) / 3f;
            bUndo.Rc = new RectangleF(sideRect.X, sideRect.Y, s2, sh);
            bCopy.Rc = new RectangleF(sideRect.X + s2 + gap, sideRect.Y, s2, sh);
            bAll.Rc = new RectangleF(sideRect.X, sideRect.Y + sh + gap, s2, sh);
            bPaste.Rc = new RectangleF(sideRect.X + s2 + gap, sideRect.Y + sh + gap, s2, sh);
            bHide.Rc = new RectangleF(sideRect.X, sideRect.Y + 2 * (sh + gap), sideRect.Width, sh);
        }

        // ================= Neumorf chizish =================
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Max(1f, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // Bo'rtib chiqqan (raised) neumorf element
        void Raised(Graphics g, RectangleF r, float rad, float depth) { Raised(g, r, rad, depth, cFaceHi, cFaceLo); }

        void Raised(Graphics g, RectangleF r, float rad, float depth, Color hi, Color lo)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            int steps = 7;
            for (int i = steps; i >= 1; i--)
            {
                float s = depth * i / steps;
                RectangleF dr = RectangleF.Inflate(r, s * 0.9f, s * 0.9f); dr.Offset(depth * 0.55f, depth * 0.55f);
                using (GraphicsPath p = Round(dr, rad + s)) using (SolidBrush b = new SolidBrush(Color.FromArgb(14, cShadow))) g.FillPath(b, p);
                RectangleF lr = RectangleF.Inflate(r, s * 0.9f, s * 0.9f); lr.Offset(-depth * 0.55f, -depth * 0.55f);
                using (GraphicsPath p = Round(lr, rad + s)) using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillPath(b, p);
            }
            using (GraphicsPath p = Round(r, rad))
            {
                using (LinearGradientBrush lg = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), hi, lo, 45f)) g.FillPath(lg, p);
                // Liquid glass: yuqori yarmida yaltiroq yorug'lik, pastki chetda ichki nur
                GraphicsState gs = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                RectangleF top = new RectangleF(r.X, r.Y, r.Width, r.Height * 0.52f);
                using (LinearGradientBrush gl = new LinearGradientBrush(RectangleF.Inflate(top, 0, 1), Color.FromArgb(150, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                using (GraphicsPath tp = Round(new RectangleF(r.X + r.Width * 0.04f, r.Y + r.Height * 0.04f, r.Width * 0.92f, r.Height * 0.48f), rad * 0.8f))
                    g.FillPath(gl, tp);
                RectangleF bot = new RectangleF(r.X, r.Bottom - r.Height * 0.3f, r.Width, r.Height * 0.3f);
                using (LinearGradientBrush bl = new LinearGradientBrush(RectangleF.Inflate(bot, 0, 1), Color.FromArgb(0, 255, 236, 200), Color.FromArgb(70, 255, 236, 200), 90f))
                    g.FillRectangle(bl, bot);
                g.Restore(gs);
                using (Pen pen = new Pen(Color.FromArgb(210, 255, 255, 255), Math.Max(1f, scale * 0.9f))) g.DrawPath(pen, p);
            }
        }

        // Ichiga botgan (inset) neumorf element
        void Inset(Graphics g, RectangleF r, float rad, float depth, Color face)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (GraphicsPath p = Round(r, rad))
            {
                using (SolidBrush b = new SolidBrush(face)) g.FillPath(b, p);
                GraphicsState st = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                for (int i = 1; i <= 5; i++)
                {
                    float w = depth * i / 2.5f;
                    RectangleF dr = r; dr.Offset(depth * 0.5f, depth * 0.5f);
                    using (GraphicsPath sp = Round(dr, rad)) using (Pen pen = new Pen(Color.FromArgb(16, cShadow), w)) g.DrawPath(pen, sp);
                    RectangleF lr = r; lr.Offset(-depth * 0.5f, -depth * 0.5f);
                    using (GraphicsPath lp = Round(lr, rad)) using (Pen pen = new Pen(Color.FromArgb(26, 255, 255, 255), w)) g.DrawPath(pen, lp);
                }
                g.Restore(st);
            }
        }

        void DrawTxt(Graphics g, string s, RectangleF r, float px, Color c, StringAlignment ha, StringAlignment va)
        {
            DrawTxt(g, s, r, px, c, ha, va, "Segoe UI", FontStyle.Regular, true);
        }

        void DrawTxt(Graphics g, string s, RectangleF r, float px, Color c, StringAlignment ha, StringAlignment va, string font, FontStyle st, bool noWrap)
        {
            if (string.IsNullOrEmpty(s) || r.Width <= 0) return;
            using (Font f = new Font(font, Math.Max(6f, px), st, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = ha; sf.LineAlignment = va; sf.Trimming = StringTrimming.EllipsisCharacter;
                if (noWrap) sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(s, f, b, r, sf);
            }
        }

        float Depth(RectangleF r) { return Math.Max(2f, Math.Min(r.Width, r.Height) * 0.07f); }
        float Rad(RectangleF r) { return Math.Min(r.Width, r.Height) * 0.22f; }

        // Bosilmagan holatdagi barcha shakllarni bir marta rasmga chizib qo'yamiz (tez chizish uchun)
        void RenderStatic()
        {
            if (ClientSize.Width <= 0) return;
            if (bgCache != null) bgCache.Dispose();
            bgCache = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bgCache))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(cBg);
                PaintBlobs(g, ClientSize.Width, ClientSize.Height);
                Raised(g, brightRect, brightRect.Height * 0.5f, Depth(brightRect) * 0.8f);
                Inset(g, brightTrack, brightTrack.Height / 2, Math.Max(2f, brightTrack.Height * 0.2f), Color.FromArgb(160, 214, 232, 228));
                foreach (Key k in keys) Raised(g, k.Rc, Rad(k.Rc), Depth(k.Rc), styleHi[k.Style], styleLo[k.Style]);
                Raised(g, musicRect, scale * 18, scale * 6, Color.FromArgb(205, 222, 238, 234), Color.FromArgb(195, 200, 224, 218));
                Inset(g, padRect, scale * 20, scale * 5, Color.FromArgb(150, 236, 246, 243));
                Raised(g, btnL, Rad(btnL) * 0.6f, Depth(btnL));
                Raised(g, btnR, Rad(btnR) * 0.6f, Depth(btnR));
                foreach (Btn b in btns) Raised(g, b.Rc, b.Round ? Math.Min(b.Rc.Width, b.Rc.Height) / 2f : Rad(b.Rc) * 0.7f, Depth(b.Rc));
                Inset(g, progRect, progRect.Height / 2, 2, Color.FromArgb(160, 208, 226, 221));
                Inset(g, sliderRect, sliderRect.Height / 2, Math.Max(2f, sliderRect.Height * 0.2f), Color.FromArgb(160, 208, 226, 221));
            }
        }

        // Liquid glass foni: krem ustida yumshoq rangli "suyuq" dog'lar (shisha tugmalar orqasidan ko'rinadi)
        void PaintBlobs(Graphics g, float W, float H)
        {
            float[,] b = {
                { 0.10f, 0.20f, 0.34f, 141, 214, 201 },  // yalpiz
                { 0.88f, 0.12f, 0.30f, 150, 214, 232 },  // moviy-feruza
                { 0.50f, 0.48f, 0.36f, 95, 200, 182 },   // feruza
                { 0.22f, 0.88f, 0.30f, 110, 220, 170 },  // zumrad
                { 0.80f, 0.80f, 0.32f, 170, 190, 220 },  // och ko'k
                { 0.62f, 0.10f, 0.22f, 240, 200, 90 }    // oltin
            };
            for (int i = 0; i < b.GetLength(0); i++)
            {
                float r = b[i, 2] * Math.Max(W, H) * 0.6f;
                RectangleF e = new RectangleF(b[i, 0] * W - r, b[i, 1] * H - r * 0.75f, 2 * r, 1.5f * r);
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(e);
                    using (PathGradientBrush pb = new PathGradientBrush(gp))
                    {
                        pb.CenterColor = Color.FromArgb(150, (int)b[i, 3], (int)b[i, 4], (int)b[i, 5]);
                        pb.SurroundColors = new Color[] { Color.FromArgb(0, (int)b[i, 3], (int)b[i, 4], (int)b[i, 5]) };
                        g.FillPath(pb, gp);
                    }
                }
            }
        }

        bool ShiftOn() { foreach (Key k in keys) if (k.Kind == 1 && (k.Vk == 0xA0 || k.Vk == 0xA1) && k.Mod != 0) return true; return false; }

        static string Fmt(double s)
        {
            if (s < 0 || double.IsNaN(s)) s = 0;
            int t = (int)s;
            return t >= 3600 ? string.Format("{0}:{1:00}:{2:00}", t / 3600, (t / 60) % 60, t % 60) : string.Format("{0}:{1:00}", t / 60, t % 60);
        }

        string KeyMain(Key k, bool shift, bool caps)
        {
            bool up = shift ^ caps;
            if (k.Letter) { string s = lang == LANG_RU ? k.R : k.L; return up ? s.ToUpperInvariant() : s; }
            if (lang == LANG_UZ && k.Uz != null) return up ? k.Uz.ToUpperInvariant() : k.Uz;
            if (lang == LANG_RU && k.R != null) return up ? k.R.ToUpperInvariant() : k.R;
            if (k.S != null) return shift ? k.S : k.L;
            return k.L;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (calMode) { g.Clear(cBg); PaintCalibration(g); return; }
            if (bgCache == null) { g.Clear(cBg); return; }
            g.DrawImage(bgCache, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            bool shift = ShiftOn();
            bool caps = (Native.GetKeyState(0x14) & 1) != 0;

            // Yorqinlik slayderi
            if (brightRect.Width > 0 && e.ClipRectangle.IntersectsWith(Rectangle.Round(RectangleF.Inflate(brightRect, 10, 10))))
            {
                DrawTxt(g, "", brightIcon, brightIcon.Height * 0.52f, Color.FromArgb(196, 150, 40), StringAlignment.Center, StringAlignment.Center, "Segoe MDL2 Assets", FontStyle.Regular, true);
                float bv = Math.Max(0, curBright) / 100f;
                RectangleF bf = new RectangleF(brightTrack.X, brightTrack.Y, Math.Max(brightTrack.Height, brightTrack.Width * bv), brightTrack.Height);
                using (GraphicsPath p = Round(bf, brightTrack.Height / 2))
                using (LinearGradientBrush lg = new LinearGradientBrush(RectangleF.Inflate(bf, 1, 1), Color.FromArgb(246, 216, 128), Color.FromArgb(240, 200, 90), 0f)) g.FillPath(lg, p);
                float kd = brightTrack.Height * 2.3f;
                RectangleF knob = new RectangleF(brightTrack.X + brightTrack.Width * bv - kd / 2, brightTrack.Y + brightTrack.Height / 2 - kd / 2, kd, kd);
                Raised(g, knob, kd / 2, kd * 0.1f);
                DrawTxt(g, curBright < 0 ? "–" : curBright.ToString(), knob, kd * 0.34f, Color.FromArgb(133, 79, 11), StringAlignment.Center, StringAlignment.Center);
                // O'rtada soat (sekundlar bilan), o'ngda sana
                DateTime now = DateTime.Now;
                DrawTxt(g, now.ToString("HH:mm:ss"), clockRect, clockRect.Height * 0.62f, cText, StringAlignment.Center, StringAlignment.Center, "Segoe UI Semibold", FontStyle.Regular, true);
                string sana = OyKatta[now.Month - 1] + "ning " + now.Day + "-kuni, " + HaftaKuni[(int)now.DayOfWeek];
                DrawTxt(g, sana, dateRect, dateRect.Height * 0.4f, cSub, StringAlignment.Far, StringAlignment.Center);
            }

            // Takliflar
            for (int i = 0; i < sugSlots.Count; i++)
            {
                RectangleF r = sugSlots[i];
                if (i >= sugWords.Count || !e.ClipRectangle.IntersectsWith(Rectangle.Round(r))) continue;
                bool down = false; foreach (Contact c in contacts.Values) if (c.Zone == Z_SUG && c.Idx == i) down = true;
                if (down) Inset(g, r, r.Height / 2, Depth(r), cFaceLo); else Raised(g, r, r.Height / 2, Depth(r) * 0.8f);
                DrawTxt(g, sugWords[i], r, r.Height * 0.42f, i == 0 && curWord.Length > 0 ? cAccentDk : cText, StringAlignment.Center, StringAlignment.Center);
            }

            foreach (Key k in keys)
            {
                if (!e.ClipRectangle.IntersectsWith(Rectangle.Round(RectangleF.Inflate(k.Rc, 4, 4)))) continue;
                bool active = k.Down > 0 || (k.Kind == 1 && k.Mod != 0) || (k.Vk == 0x14 && caps);
                if (active) Inset(g, k.Rc, Rad(k.Rc), Depth(k.Rc), styleDown[k.Style]);
                Color tc = k.Style == 3 ? Color.White : (active ? cAccentDk : styleText[k.Style]);
                float fs = Math.Min(k.Rc.Height, k.Rc.Width * 1.4f) * 0.34f;
                RectangleF inner = RectangleF.Inflate(k.Rc, -k.Rc.Height * 0.13f, -k.Rc.Height * 0.09f);
                if (k.Kind == 2)
                {
                    RectangleF gr = new RectangleF(k.Rc.X, k.Rc.Y, k.Rc.Width * 0.42f, k.Rc.Height);
                    DrawTxt(g, "", RectangleF.Inflate(gr, -2, 0), fs * 0.9f, cSub, StringAlignment.Far, StringAlignment.Center, "Segoe MDL2 Assets", FontStyle.Regular, true);
                    DrawTxt(g, LangName[lang], new RectangleF(k.Rc.X + k.Rc.Width * 0.45f, k.Rc.Y, k.Rc.Width * 0.55f, k.Rc.Height), fs * 0.95f, cAccentDk, StringAlignment.Near, StringAlignment.Center, "Segoe UI Semibold", FontStyle.Regular, true);
                    continue;
                }
                if (k.Vk == 0x5B) { DrawWinLogo(g, k.Rc, active ? Color.FromArgb(0, 90, 170) : Color.FromArgb(0, 120, 212)); continue; }
                if (k.Glyph != null)
                {
                    DrawTxt(g, k.Glyph + "  " + k.L, k.Rc, fs * 0.8f, tc, StringAlignment.Center, StringAlignment.Center, "Segoe UI Symbol", FontStyle.Regular, true);
                    if (k.Vk == 0x14 && caps)
                        using (SolidBrush b = new SolidBrush(cAccent)) g.FillEllipse(b, inner.X, inner.Y, fs * 0.28f, fs * 0.28f);
                    continue;
                }
                string main = KeyMain(k, shift, caps);
                bool big = k.Num || k.Letter || (k.Uz != null && lang == LANG_UZ) || (k.R != null && lang == LANG_RU) || k.S != null || k.Half > 0 || k.Vk == 0x25 || k.Vk == 0x27;
                float mfs = big ? (k.Half > 0 ? k.Rc.Height * 0.62f : fs * 1.12f) : (main.Length > 4 ? fs * 0.72f : fs * 0.82f);
                DrawTxt(g, main, k.Rc, mfs, tc, StringAlignment.Center, StringAlignment.Center);
                // yordamchi kichik belgilar
                if (k.Letter && lang == LANG_RU) DrawTxt(g, k.L.ToUpperInvariant(), inner, fs * 0.5f, cSub, StringAlignment.Far, StringAlignment.Near);
                else if (k.Letter && lang == LANG_EN) DrawTxt(g, k.R, inner, fs * 0.5f, cSub, StringAlignment.Far, StringAlignment.Near);
                if (k.Alt != null && lang != LANG_RU)
                    DrawTxt(g, (shift ^ caps) ? k.Alt.ToUpperInvariant() : k.Alt, inner, fs * 0.55f, cAccent, StringAlignment.Near, StringAlignment.Near);
                else if (!k.Letter && k.S != null)
                {
                    bool replaced = (lang == LANG_UZ && k.Uz != null) || (lang == LANG_RU && k.R != null);
                    if (replaced) DrawTxt(g, k.L, inner, fs * 0.5f, cSub, StringAlignment.Near, StringAlignment.Near);
                    else DrawTxt(g, shift ? k.L : k.S, inner, fs * 0.5f, cSub, StringAlignment.Near, StringAlignment.Near);
                }
                if ((k.Vk == 0x14 && caps) || (k.Vk == 0x90 && (Native.GetKeyState(0x90) & 1) != 0))
                    using (SolidBrush b = new SolidBrush(cAccent)) g.FillEllipse(b, inner.X, inner.Y, fs * 0.28f, fs * 0.28f);
            }

            // Touchpad
            if (e.ClipRectangle.IntersectsWith(Rectangle.Round(padRect)))
            {
                RectangleF hint = RectangleF.Inflate(padRect, -padRect.Height * 0.06f, -padRect.Height * 0.06f);
                DrawTxt(g, "1 barmoq — kursor · teging — chap tugma\n2 barmoq — aylantirish · 2 barmoq teging — o'ng tugma\n3 barmoq bilan 2 marta teging — klaviaturani yopish",
                    hint, Math.Min(padRect.Height * 0.05f, 14 * scale), Color.FromArgb(120, 144, 152), StringAlignment.Center, StringAlignment.Far, "Segoe UI", FontStyle.Regular, false);
            }
            if (pressL) Inset(g, btnL, Rad(btnL) * 0.6f, Depth(btnL), cFaceLo);
            if (pressR) Inset(g, btnR, Rad(btnR) * 0.6f, Depth(btnR), cFaceLo);

            if (e.ClipRectangle.IntersectsWith(Rectangle.Round(musicRect))) PaintMusic(g);

            foreach (Btn b in new Btn[] { bUndo, bCopy, bPaste, bAll, bHide })
            {
                if (!e.ClipRectangle.IntersectsWith(Rectangle.Round(b.Rc))) continue;
                if (b.Down > 0) Inset(g, b.Rc, Rad(b.Rc) * 0.7f, Depth(b.Rc), cFaceLo);
                RectangleF ic = new RectangleF(b.Rc.X, b.Rc.Y + b.Rc.Height * 0.08f, b.Rc.Width, b.Rc.Height * 0.55f);
                RectangleF lb = new RectangleF(b.Rc.X, b.Rc.Y + b.Rc.Height * 0.58f, b.Rc.Width, b.Rc.Height * 0.34f);
                DrawTxt(g, b.Glyph, ic, b.Rc.Height * 0.26f, b == bHide ? cAccentDk : cText, StringAlignment.Center, StringAlignment.Center, "Segoe MDL2 Assets", FontStyle.Regular, true);
                DrawTxt(g, b.Label, lb, Math.Min(b.Rc.Height * 0.15f, 15 * scale), cSub, StringAlignment.Center, StringAlignment.Center);
            }
            PaintEffects(g, shift, caps);
        }

        void PaintMusic(Graphics g)
        {
            MediaInfo mi = media.Info;
            float rad = scale * 12;
            if (mi.Art != null)
            {
                using (GraphicsPath p = Round(artRect, rad))
                {
                    GraphicsState gs = g.Save();
                    g.SetClip(p);
                    try { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(mi.Art, artRect); } catch { }
                    g.Restore(gs);
                }
            }
            else
            {
                Inset(g, artRect, rad, scale * 3, Color.FromArgb(170, 214, 236, 231));
                DrawTxt(g, "", artRect, artRect.Height * 0.38f, cAccent, StringAlignment.Center, StringAlignment.Center, "Segoe MDL2 Assets", FontStyle.Regular, true);
            }
            float th = titleRect.Height;
            if (mi.HasSession && (mi.Title.Length > 0 || mi.Artist.Length > 0))
            {
                DrawTxt(g, mi.Title, new RectangleF(titleRect.X, titleRect.Y + th * 0.06f, titleRect.Width, th * 0.44f), th * 0.15f, cText, StringAlignment.Near, StringAlignment.Near, "Segoe UI Semibold", FontStyle.Regular, false);
                DrawTxt(g, mi.Artist, new RectangleF(titleRect.X, titleRect.Y + th * 0.52f, titleRect.Width, th * 0.22f), th * 0.12f, cSub, StringAlignment.Near, StringAlignment.Near);
                DrawTxt(g, mi.App, new RectangleF(titleRect.X, titleRect.Y + th * 0.76f, titleRect.Width, th * 0.2f), th * 0.1f, cAccent, StringAlignment.Near, StringAlignment.Near);
            }
            else
            {
                DrawTxt(g, "Musiqa", new RectangleF(titleRect.X, titleRect.Y + th * 0.15f, titleRect.Width, th * 0.3f), th * 0.15f, cText, StringAlignment.Near, StringAlignment.Near, "Segoe UI Semibold", FontStyle.Regular, true);
                DrawTxt(g, "Hozir hech narsa ijro etilmayapti", new RectangleF(titleRect.X, titleRect.Y + th * 0.5f, titleRect.Width, th * 0.4f), th * 0.1f, cSub, StringAlignment.Near, StringAlignment.Near, "Segoe UI", FontStyle.Regular, false);
            }
            if (mi.HasSession && mi.Dur > 1)
            {
                double pos = mi.Pos + (mi.Playing ? (DateTime.UtcNow - mi.PosAtUtc).TotalSeconds : 0);
                pos = Math.Max(0, Math.Min(mi.Dur, pos));
                RectangleF done = new RectangleF(progRect.X, progRect.Y, Math.Max(progRect.Height, (float)(progRect.Width * pos / mi.Dur)), progRect.Height);
                using (GraphicsPath p = Round(done, progRect.Height / 2)) using (SolidBrush b = new SolidBrush(cAccent)) g.FillPath(b, p);
                RectangleF tr = new RectangleF(progRect.X, progRect.Bottom + 3, progRect.Width, progRect.Height * 5);
                DrawTxt(g, Fmt(pos), tr, Math.Min(progRect.Height * 2.4f, 13 * scale), cSub, StringAlignment.Near, StringAlignment.Near);
                DrawTxt(g, Fmt(mi.Dur), tr, Math.Min(progRect.Height * 2.4f, 13 * scale), cSub, StringAlignment.Far, StringAlignment.Near);
            }
            bPlay.Glyph = mi.Playing ? "" : "";
            bMute.Glyph = curMute ? "" : (curVol < 0.34f ? "" : (curVol < 0.67f ? "" : ""));
            foreach (Btn b in new Btn[] { bPrev, bPlay, bNext, bMute })
            {
                if (b.Down > 0) Inset(g, b.Rc, Math.Min(b.Rc.Width, b.Rc.Height) / 2f, Depth(b.Rc), cFaceLo);
                DrawTxt(g, b.Glyph, b.Rc, b.Rc.Height * (b == bPlay ? 0.36f : 0.34f), b == bPlay ? cAccentDk : cText, StringAlignment.Center, StringAlignment.Center, "Segoe MDL2 Assets", FontStyle.Regular, true);
            }
            // Ovoz slayderi
            float v = curMute ? 0 : curVol;
            RectangleF fill = new RectangleF(sliderRect.X, sliderRect.Y, Math.Max(sliderRect.Height, sliderRect.Width * v), sliderRect.Height);
            using (GraphicsPath p = Round(fill, sliderRect.Height / 2))
            using (LinearGradientBrush lg = new LinearGradientBrush(RectangleF.Inflate(fill, 1, 1), Color.FromArgb(95, 200, 182), cAccent, 0f)) g.FillPath(lg, p);
            float kd = sliderRect.Height * 2.4f;
            RectangleF knob = new RectangleF(sliderRect.X + sliderRect.Width * v - kd / 2, sliderRect.Y + sliderRect.Height / 2 - kd / 2, kd, kd);
            Raised(g, knob, kd / 2, kd * 0.12f);
            DrawTxt(g, ((int)Math.Round(v * 100)).ToString(), knob, kd * 0.34f, cAccentDk, StringAlignment.Center, StringAlignment.Center);
        }

        void PaintCalibration(Graphics g)
        {
            float W = ClientSize.Width, H = ClientSize.Height;
            RectangleF tr = new RectangleF(0, H * 0.02f, W, H * 0.2f);
            string txt = "Sensorni sozlash: qizil nishonga bitta barmoq bilan bosing (" + Math.Min(calIdx + 1, calFx.Length) + "/" + calFx.Length + ")";
            if (calMsg.Length > 0) txt += "\n" + calMsg;
            DrawTxt(g, txt, tr, Math.Max(20f, H * 0.024f), cText, StringAlignment.Center, StringAlignment.Center, "Segoe UI", FontStyle.Regular, false);
            if (calIdx >= calFx.Length) return;
            float x = calFx[calIdx] * W, y = calFy[calIdx] * H, r = Math.Max(30f, H * 0.03f);
            using (Pen pen = new Pen(Color.FromArgb(226, 75, 74), Math.Max(3f, scale * 2)))
            {
                g.DrawEllipse(pen, x - r, y - r, 2 * r, 2 * r);
                g.DrawLine(pen, x - r * 1.6f, y, x + r * 1.6f, y);
                g.DrawLine(pen, x, y - r * 1.6f, x, y + r * 1.6f);
            }
        }

        void InvalidateR(RectangleF r) { Invalidate(Rectangle.Round(RectangleF.Inflate(r, 12 * scale, 12 * scale))); }

        // ================= Kiritish yuborish =================
        static void Send(Native.INPUT[] arr) { Native.SendInput((uint)arr.Length, arr, Marshal.SizeOf(typeof(Native.INPUT))); }

        static Native.INPUT KeyIn(ushort vk, bool up, bool ext)
        {
            Native.INPUT i = new Native.INPUT();
            i.type = 1;
            i.u.ki.wVk = vk;
            i.u.ki.wScan = (ushort)Native.MapVirtualKey(vk, 0);
            i.u.ki.dwFlags = (up ? 2u : 0u) | (ext ? 1u : 0u);
            return i;
        }

        static void SendText(string s)
        {
            List<Native.INPUT> l = new List<Native.INPUT>();
            foreach (char ch in s)
            {
                for (int u = 0; u < 2; u++)
                {
                    Native.INPUT i = new Native.INPUT();
                    i.type = 1; i.u.ki.wVk = 0; i.u.ki.wScan = ch; i.u.ki.dwFlags = 0x0004u | (u == 1 ? 2u : 0u); // KEYEVENTF_UNICODE
                    l.Add(i);
                }
            }
            if (l.Count > 0) Send(l.ToArray());
        }

        static void SendKey(Key k, bool up) { Send(new Native.INPUT[] { KeyIn(k.Vk, up, k.Ext) }); }
        static void Tap(ushort vk, bool ext) { Send(new Native.INPUT[] { KeyIn(vk, false, ext), KeyIn(vk, true, ext) }); }
        static void Combo(ushort vk) { Send(new Native.INPUT[] { KeyIn(0xA2, false, false), KeyIn(vk, false, false), KeyIn(vk, true, false), KeyIn(0xA2, true, false) }); }

        static void Mouse(uint flags, int data)
        {
            Native.INPUT i = new Native.INPUT();
            i.type = 0; i.u.mi.dwFlags = flags; i.u.mi.mouseData = (uint)data;
            Send(new Native.INPUT[] { i });
        }

        void MoveCursor(float dx, float dy, int dt)
        {
            float v = (float)Math.Sqrt(dx * dx + dy * dy) / Math.Max(1, dt) / scale;
            float gain = cfgSpeed * (1.1f + Math.Min(v, 3f) * 1.0f);
            remX += dx * gain; remY += dy * gain;
            int ix = (int)remX, iy = (int)remY;
            remX -= ix; remY -= iy;
            if (ix == 0 && iy == 0) { KeepCursor(); return; }
            Native.POINT cp; Native.GetCursorPos(out cp);
            int nx = cp.X + ix, ny = cp.Y + iy;
            List<Rectangle> allowed = new List<Rectangle>();
            foreach (Screen s in Screen.AllScreens)
                if (!shown || overlayScreen == null || s.DeviceName != overlayScreen.DeviceName) allowed.Add(s.Bounds);
            if (allowed.Count == 0) foreach (Screen s in Screen.AllScreens) allowed.Add(s.Bounds);
            bool inside = false;
            foreach (Rectangle r in allowed) if (r.Contains(nx, ny)) { inside = true; break; }
            if (!inside)
            {
                Rectangle home = allowed[0];
                foreach (Rectangle r in allowed) if (r.Contains(cp.X, cp.Y)) { home = r; break; }
                nx = Math.Max(home.Left, Math.Min(home.Right - 1, nx));
                ny = Math.Max(home.Top, Math.Min(home.Bottom - 1, ny));
            }
            int vx = Native.GetSystemMetrics(76), vy = Native.GetSystemMetrics(77);
            int vw = Native.GetSystemMetrics(78), vh = Native.GetSystemMetrics(79);
            Native.INPUT i = new Native.INPUT();
            i.type = 0;
            i.u.mi.dx = (int)Math.Round((nx - vx) * 65535.0 / Math.Max(1, vw - 1));
            i.u.mi.dy = (int)Math.Round((ny - vy) * 65535.0 / Math.Max(1, vh - 1));
            i.u.mi.dwFlags = 0x0001 | 0x8000 | 0x4000;
            Send(new Native.INPUT[] { i });
        }

        // Ekranga tegilganda Windows kursorni yashiradi; bo'sh sichqoncha hodisasi uni darhol qaytaradi (pirpirashsiz)
        static void KeepCursor()
        {
            Native.INPUT i = new Native.INPUT();
            i.type = 0; i.u.mi.dwFlags = 0x0001; // MOVE, 0,0
            Send(new Native.INPUT[] { i });
        }

        void DoScroll(float dx, float dy)
        {
            scrollY += dy / scale * 4f;
            scrollX += dx / scale * 4f;
            if (Math.Abs(scrollY) >= 30) { int d = (int)scrollY; scrollY -= d; Mouse(0x0800, d); }
            if (Math.Abs(scrollX) >= 30) { int d = (int)scrollX; scrollX -= d; Mouse(0x1000, -d); }
        }

        // ================= Xabarlar =================
        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_MOUSEACTIVATE:
                case WM_POINTERACTIVATE:
                    m.Result = (IntPtr)3;
                    return;
                case WM_POINTERDOWN:
                case WM_POINTERUPDATE:
                case WM_POINTERUP:
                case WM_POINTERCAPTURECHANGED:
                    try { HandlePointer(m); } catch (Exception ex) { Log("Pointer xato: " + ex); }
                    m.Result = IntPtr.Zero;
                    return;
                case WM_INPUT:
                    try { HandleRawInput(m.LParam); } catch (Exception ex) { Log("RawInput xato: " + ex.Message); }
                    break;
                case 0x8001: StartCalibration(); return;
                case 0x8002: Toggle(); return;
                case 0x8003: StartSysCal(); return;
                case WM_HOTKEY:
                    if (m.WParam.ToInt64() == 2) StartCalibration(); else Toggle();
                    return;
                case WM_DISPLAYCHANGE:
                    BeginInvoke(new MethodInvoker(delegate { ComputeTarget(); if (shown) { HideOverlay(); ShowOverlay(); } }));
                    break;
            }
            base.WndProc(ref m);
        }

        void HandlePointer(Message m)
        {
            long wp = m.WParam.ToInt64(), lp = m.LParam.ToInt64();
            uint id = (uint)(wp & 0xFFFF);
            int ptype = 2;
            Native.GetPointerType(id, out ptype);
            if (ptype == 2 && (RawMode || calMode)) return;
            Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            if (m.Msg == WM_POINTERDOWN) PDown(id, p, ptype);
            else if (m.Msg == WM_POINTERUPDATE) { if (((wp >> 16) & 0x4) != 0) PMove(id, p); }
            else PUp(id);
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && !calMode) PDown(0xFFFF0, e.Location, 4); }
        protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) PMove(0xFFFF0, e.Location); }
        protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Left) PUp(0xFFFF0); }

        int HitKey(PointF p)
        {
            for (int i = 0; i < keys.Count; i++) if (keys[i].Rc.Contains(p)) return i;
            RectangleF kb = keys[0].Rc;
            foreach (Key k in keys) kb = RectangleF.Union(kb, k.Rc);
            if (!RectangleF.Inflate(kb, 4 * scale, 4 * scale).Contains(p)) return -1;
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < keys.Count; i++)
            {
                RectangleF r = keys[i].Rc;
                float dx = Math.Max(Math.Max(r.Left - p.X, 0), p.X - r.Right);
                float dy = Math.Max(Math.Max(r.Top - p.Y, 0), p.Y - r.Bottom);
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        void Sound() { if (cfgSound) ClickSound.Play(); }

        void PDown(uint id, PointF pt, int ptype)
        {
            if (!shown || calMode) return;
            if (contacts.ContainsKey(id)) PUp(id);
            int now = Environment.TickCount;
            Contact c = new Contact();
            c.Id = id; c.Start = pt; c.Last = pt; c.T0 = now; c.TLast = now;
            contacts[id] = c;
            if (brightRect.Contains(pt) && brightTrack.Width > 0 && pt.X <= brightTrack.Right + brightTrack.Height * 2) { c.Zone = Z_BRIGHT; BrightAt(pt.X); return; }
            for (int i = 0; i < sugSlots.Count; i++)
                if (sugSlots[i].Contains(pt) && i < sugWords.Count) { c.Zone = Z_SUG; c.Idx = i; Sound(); InvalidateR(sugSlots[i]); return; }
            int ki = HitKey(pt);
            if (ki >= 0) { c.Zone = Z_KEY; c.Idx = ki; Sound(); if (keys[ki].Kind != 0) AddEffect(keys[ki].Rc); KeyPressDown(c); return; }
            if (btnL.Contains(pt)) { c.Zone = Z_BL; Sound(); if (!pressL) Mouse(0x2, 0); pressL = true; InvalidateR(btnL); return; }
            if (btnR.Contains(pt)) { c.Zone = Z_BR; Sound(); if (!pressR) Mouse(0x8, 0); pressR = true; InvalidateR(btnR); return; }
            if (RectangleF.Inflate(sliderRect, 0, sliderRect.Height * 1.5f).Contains(pt)) { c.Zone = Z_SLIDER; SliderAt(pt.X); return; }
            for (int i = 0; i < btns.Count; i++)
                if (btns[i].Rc.Contains(pt))
                {
                    c.Zone = Z_BTN; c.Idx = i; btns[i].Down++; Sound(); AddEffect(btns[i].Rc);
                    if (btns[i].Repeat) { btns[i].Act(); c.RepeatAt = now + 450; }
                    InvalidateR(btns[i].Rc);
                    return;
                }
            if (padRect.Contains(pt) && ptype != 4) { c.Zone = Z_PAD; PadDown(c); return; }
            c.Zone = Z_NONE;
        }

        void BrightAt(float x)
        {
            int v = (int)Math.Round((x - brightTrack.X) / Math.Max(1, brightTrack.Width) * 100);
            v = Math.Max(0, Math.Min(100, v));
            if (v == curBright) return;
            curBright = v;
            Brightness.Set(v);
            InvalidateR(brightRect);
        }

        void RefreshBrightness()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                int b = Brightness.Get();
                try { BeginInvoke(new MethodInvoker(delegate { if (b >= 0 && b != curBright && !AnyZone(Z_BRIGHT)) { curBright = b; if (shown) InvalidateR(brightRect); } })); } catch { }
            });
        }

        void SliderAt(float x)
        {
            float v = (x - sliderRect.X) / Math.Max(1, sliderRect.Width);
            v = Math.Max(0, Math.Min(1, v));
            SysVolume.Set(v);
            curVol = v; curMute = false;
            InvalidateR(new RectangleF(bMute.Rc.X, sliderRect.Y - sliderRect.Height * 2, sliderRect.Right - bMute.Rc.X, sliderRect.Height * 5));
        }

        void PMove(uint id, PointF pt)
        {
            Contact c;
            if (!contacts.TryGetValue(id, out c)) return;
            int now = Environment.TickCount;
            float dx = pt.X - c.Last.X, dy = pt.Y - c.Last.Y;
            if (dx == 0 && dy == 0) { if (c.Zone == Z_PAD) KeepCursor(); return; }
            int dt = now - c.TLast;
            c.Moved += (float)Math.Sqrt(dx * dx + dy * dy);
            if (c.Zone == Z_PAD)
            {
                padMoved = Math.Max(padMoved, c.Moved);
                if (padCount == 1) MoveCursor(dx, dy, dt);
                else if (padCount == 2) DoScroll(dx / 2f, dy / 2f);
            }
            else if (c.Zone == Z_SLIDER) SliderAt(pt.X);
            else if (c.Zone == Z_BRIGHT) BrightAt(pt.X);
            c.Last = pt; c.TLast = now;
        }

        void PUp(uint id)
        {
            Contact c;
            if (!contacts.TryGetValue(id, out c)) return;
            contacts.Remove(id);
            switch (c.Zone)
            {
                case Z_KEY: KeyPressUp(c); break;
                case Z_PAD: PadUp(c); break;
                case Z_BL:
                    if (!AnyZone(Z_BL)) { Mouse(0x4, 0); pressL = false; InvalidateR(btnL); }
                    break;
                case Z_BR:
                    if (!AnyZone(Z_BR)) { Mouse(0x10, 0); pressR = false; InvalidateR(btnR); }
                    break;
                case Z_SUG:
                    InvalidateR(c.Idx < sugSlots.Count ? sugSlots[c.Idx] : sugRect);
                    if (c.Idx < sugWords.Count && c.Idx < sugSlots.Count && sugSlots[c.Idx].Contains(c.Last)) AcceptSuggestion(sugWords[c.Idx]);
                    break;
                case Z_BTN:
                    Btn b = btns[c.Idx];
                    b.Down = Math.Max(0, b.Down - 1);
                    InvalidateR(b.Rc);
                    if (!b.Repeat && b.Rc.Contains(c.Last)) b.Act();
                    break;
            }
        }

        bool AnyZone(int z) { foreach (Contact c in contacts.Values) if (c.Zone == z) return true; return false; }

        // ---- So'z takliflari ----
        void UpdateSuggestions()
        {
            sugWords = words.Suggest(lang, curWord.ToString(), 6);
            if (shown) InvalidateR(sugRect);
        }

        void AcceptSuggestion(string w)
        {
            int n = curWord.Length;
            List<Native.INPUT> l = new List<Native.INPUT>();
            for (int i = 0; i < n; i++) { l.Add(KeyIn(0x08, false, false)); l.Add(KeyIn(0x08, true, false)); }
            if (l.Count > 0) Send(l.ToArray());
            SendText(w + " ");
            words.Learn(lang, w);
            curWord.Length = 0;
            UpdateSuggestions();
        }

        void CommitWord()
        {
            if (curWord.Length >= 2) words.Learn(lang, curWord.ToString());
            curWord.Length = 0;
        }

        // Tugma qaysi harfni yozishini aniqlaymiz (so'z kuzatish uchun)
        string TypedChar(Key k)
        {
            bool shift = ShiftOn(), caps = (Native.GetKeyState(0x14) & 1) != 0;
            bool up = shift ^ caps;
            if (k.Letter) { string s = lang == LANG_RU ? k.R : k.L; return up ? s.ToUpperInvariant() : s; }
            if (lang == LANG_UZ && k.Uz != null) return up ? k.Uz.ToUpperInvariant() : k.Uz;
            if (lang == LANG_RU && k.R != null && k.Vk != 0xBF) return up ? k.R.ToUpperInvariant() : k.R;
            if (k.Vk >= 0x30 && k.Vk <= 0x39 && !shift) return ((char)k.Vk).ToString();
            if (k.Vk == 0xBD && !shift) return "-";
            if (k.Vk >= 0x60 && k.Vk <= 0x69 && (Native.GetKeyState(0x90) & 1) != 0) return ((char)('0' + (k.Vk - 0x60))).ToString();
            return null;
        }

        // ---- Touchpad ----
        void PadDown(Contact c)
        {
            int now = Environment.TickCount;
            if (padCount == 0)
            {
                padMax = 0; padT0 = now; padMoved = 0; padDragging = false; scrollX = scrollY = 0; remX = remY = 0;
                float dx = c.Start.X - lastTapP.X, dy = c.Start.Y - lastTapP.Y;
                if (now - lastTapT < 300 && dx * dx + dy * dy < 3600 * scale * scale) { padDragging = true; Mouse(0x2, 0); }
                if (curWord.Length > 0) { curWord.Length = 0; UpdateSuggestions(); }
            }
            padCount++;
            padMax = Math.Max(padMax, padCount);
            KeepCursor();
        }

        void PadUp(Contact c)
        {
            padCount = Math.Max(0, padCount - 1);
            if (padCount > 0) return;
            int now = Environment.TickCount;
            if (padDragging) { Mouse(0x4, 0); padDragging = false; lastTapT = -100000; return; }
            if (now - padT0 < 260 && padMoved < 14 * scale)
            {
                if (padMax == 1) { Mouse(0x2, 0); Mouse(0x4, 0); lastTapT = now; lastTapP = c.Start; }
                else if (padMax == 2) { Mouse(0x8, 0); Mouse(0x10, 0); lastTapT = -100000; }
            }
        }

        // ---- Klaviatura ----
        void KeyPressDown(Contact c)
        {
            Key k = keys[c.Idx];
            k.Down++;
            if (k.Kind == 1)
            {
                if (k.Mod == 2) { SendKey(k, true); k.Mod = 0; c.Ignore = true; }
                else if (k.Mod == 0) { SendKey(k, false); k.Mod = 1; k.Used = false; }
                else c.Ignore = true;
                Invalidate();
                return;
            }
            if (k.Kind == 2) { InvalidateR(k.Rc); return; }
            foreach (Key mk in keys) if (mk.Kind == 1 && mk.Mod == 1) mk.Used = true;
            bool ctrlAlt = false; foreach (Key mk in keys) if (mk.Kind == 1 && mk.Mod != 0 && mk.Vk != 0xA0 && mk.Vk != 0xA1) ctrlAlt = true;
            AddEffect(k.Rc);
            InvalidateR(BubbleRect(k));

            // o / g / s / c: qo'yib yuborilganda yoziladi; bosib turilsa — ö ğ ş ç
            if (k.Alt != null && lang != LANG_RU && !ctrlAlt)
            {
                c.Pending = true; c.LongAt = Environment.TickCount + 380; c.RepeatAt = 0;
                InvalidateR(k.Rc);
                return;
            }

            // So'zni kuzatish
            if (!ctrlAlt)
            {
                string ch = TypedChar(k);
                if (ch != null) curWord.Append(ch);
                else if (k.Vk == 0x08) { if (curWord.Length > 0) curWord.Length--; }
                else CommitWord();
                UpdateSuggestions();
            }

            if (lang == LANG_UZ && k.Uz != null && !ctrlAlt)
            {
                bool up = ShiftOn() ^ ((Native.GetKeyState(0x14) & 1) != 0);
                // Shift bosilgan bo'lsa ham to'g'ri harf chiqishi uchun Unicode yuboramiz
                SendText(up ? k.Uz.ToUpperInvariant() : k.Uz);
            }
            else SendKey(k, false);
            c.RepeatAt = Environment.TickCount + 450;
            InvalidateR(k.Rc);
        }

        void KeyPressUp(Contact c)
        {
            Key k = keys[c.Idx];
            k.Down = Math.Max(0, k.Down - 1);
            if (k.Kind == 1)
            {
                if (!c.Ignore && k.Mod == 1) { if (k.Used) { SendKey(k, true); k.Mod = 0; } else k.Mod = 2; }
                Invalidate();
                return;
            }
            if (k.Kind == 2)
            {
                InvalidateR(k.Rc);
                if (k.Rc.Contains(c.Last)) SetLang((lang + 1) % 3);
                return;
            }
            InvalidateR(BubbleRect(k));
            if (c.Pending)
            {
                bool upc = ShiftOn() ^ ((Native.GetKeyState(0x14) & 1) != 0);
                string s = c.LongShown ? k.Alt : k.L;
                if (upc) s = s.ToUpperInvariant();
                SendText(s);
                curWord.Append(s);
                UpdateSuggestions();
            }
            else if (!(lang == LANG_UZ && k.Uz != null)) SendKey(k, true);
            bool any = false;
            foreach (Key mk in keys) if (mk.Kind == 1 && mk.Mod == 2) { SendKey(mk, true); mk.Mod = 0; any = true; }
            if (any || k.Vk == 0x14) Invalidate(); else InvalidateR(k.Rc);
        }

        void OnTick(object sender, EventArgs e)
        {
            int now = Environment.TickCount;
            tickN++;
            foreach (Contact c in contacts.Values)
            {
                if (c.Pending && !c.LongShown && now - c.LongAt >= 0 && c.Zone == Z_KEY)
                {
                    c.LongShown = true;
                    if (cfgSound) ClickSound.Play();
                    InvalidateR(BubbleRect(keys[c.Idx]));
                }
                if (c.RepeatAt == 0 || now - c.RepeatAt < 0) continue;
                if (c.Zone == Z_KEY && keys[c.Idx].Kind == 0)
                {
                    Key k = keys[c.Idx];
                    if (lang == LANG_UZ && k.Uz != null) SendText(ShiftOn() ? k.Uz.ToUpperInvariant() : k.Uz); else SendKey(k, false);
                    if (k.Vk == 0x08 && curWord.Length > 0) { curWord.Length--; UpdateSuggestions(); }
                    c.RepeatAt = now + 45;
                }
                else if (c.Zone == Z_BTN && btns[c.Idx].Repeat) { btns[c.Idx].Act(); c.RepeatAt = now + 120; }
            }
            foreach (TouchDev d in devs.Values)
            {
                if (d.Pts.Count == 0) continue;
                List<uint> stale = null;
                foreach (KeyValuePair<uint, RawPt> kv in d.Pts) if (now - kv.Value.T > 400) { if (stale == null) stale = new List<uint>(); stale.Add(kv.Key); }
                if (stale != null)
                {
                    foreach (uint s in stale) { RawPt p = d.Pts[s]; d.Pts.Remove(s); RawContact(d, s, p, false, true); }
                    Gesture(d, now);
                }
            }
            if (shown && !calMode)
            {
                if (tickN % 10 == 0) SyncLang(false);
                if (tickN % 17 == 0)
                {
                    float v; bool mu;
                    if (SysVolume.Get(out v, out mu) && (Math.Abs(v - curVol) > 0.005f || mu != curMute))
                    {
                        bool dragging = AnyZone(Z_SLIDER);
                        if (!dragging) { curVol = v; curMute = mu; InvalidateR(musicRect); }
                    }
                }
                if (tickN % 33 == 0 && media.Info.Playing) InvalidateR(musicRect);
                if (tickN % 100 == 0) RefreshBrightness();
                int sec = DateTime.Now.Second;
                if (sec != lastSecond) { lastSecond = sec; Invalidate(Rectangle.Round(RectangleF.Inflate(clockRect, 0, 2))); if (sec == 0) Invalidate(Rectangle.Round(dateRect)); }
            }
            if (tickN % 1000 == 0) words.Save();
            // Sensor tuzatuvchi: barmoq qimirlamasa ham tegishni "tirik" ushlab turamiz
            if (fixActive && now - lastInject > 50) { bool any = false; foreach (Inj s in inj) if (s.Used) any = true; if (any) { injDirty = true; FlushInject(); } }
            // bosish effekti animatsiyasi
            if (effects.Count > 0)
            {
                for (int i = effects.Count - 1; i >= 0; i--)
                {
                    Fx f = effects[i];
                    Invalidate(Rectangle.Round(RectangleF.Inflate(f.R, f.R.Height * 0.5f + 6, f.R.Height * 0.5f + 6)));
                    if (now - f.T0 > FxMs + 40) effects.RemoveAt(i);
                }
            }
        }

        // ================= Bosish effekti =================
        const int FxMs = 300;
        readonly List<Fx> effects = new List<Fx>();
        void AddEffect(RectangleF r) { Fx f = new Fx(); f.R = r; f.T0 = Environment.TickCount; effects.Add(f); }

        RectangleF BubbleRect(Key k)
        {
            float w = k.Rc.Width * (k.Alt != null ? 2.1f : 1.3f), h = k.Rc.Height * 1.05f;
            float x = k.Rc.X + k.Rc.Width / 2f - w / 2f;
            x = Math.Max(4, Math.Min(ClientSize.Width - w - 4, x));
            return new RectangleF(x, k.Rc.Y - h - k.Rc.Height * 0.12f, w, h);
        }

        void PaintEffects(Graphics g, bool shift, bool caps)
        {
            int now = Environment.TickCount;
            foreach (Fx f in effects)
            {
                float p = (now - f.T0) / (float)FxMs;
                if (p < 0 || p > 1) continue;
                // Yumshoq ko'k yorug'lik: tugma atrofida nur tarqaladi va tugma yuzi bir lahza yonadi
                float fade = (1 - p) * (1 - p);
                for (int j = 4; j >= 1; j--)
                {
                    float gw = f.R.Height * 0.09f * j * (0.5f + p);
                    RectangleF gr = RectangleF.Inflate(f.R, gw, gw);
                    using (GraphicsPath gp = Round(gr, Rad(f.R) + gw))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(34 * fade), 95, 200, 182))) g.FillPath(b, gp);
                }
                using (GraphicsPath gp = Round(f.R, Rad(f.R)))
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(85 * fade), 141, 214, 201))) g.FillPath(b, gp);
                    using (Pen pen = new Pen(Color.FromArgb((int)(210 * fade), 36, 140, 126), Math.Max(1.5f, scale * 1.6f))) g.DrawPath(pen, gp);
                }
            }
            // bosilgan harf tugma ustida kattalashib ko'rinadi
            foreach (Contact c in contacts.Values)
            {
                if (c.Zone != Z_KEY || c.Idx < 0) continue;
                Key k = keys[c.Idx];
                if (k.Kind != 0) continue;
                string main = KeyMain(k, shift, caps);
                if (main.Length != 1) continue;
                RectangleF br = BubbleRect(k);
                Raised(g, br, br.Height * 0.28f, Depth(br) * 0.7f);
                bool upc = shift ^ caps;
                if (k.Alt != null && c.Pending)
                {
                    RectangleF left = new RectangleF(br.X, br.Y, br.Width / 2f, br.Height), right = new RectangleF(br.X + br.Width / 2f, br.Y, br.Width / 2f, br.Height);
                    string alt = upc ? k.Alt.ToUpperInvariant() : k.Alt;
                    if (c.LongShown) Inset(g, RectangleF.Inflate(right, -br.Height * 0.1f, -br.Height * 0.1f), br.Height * 0.22f, Depth(br) * 0.5f, Color.FromArgb(200, 236, 228));
                    DrawTxt(g, main, left, br.Height * 0.48f, c.LongShown ? cSub : cText, StringAlignment.Center, StringAlignment.Center);
                    DrawTxt(g, alt, right, br.Height * 0.48f, c.LongShown ? cAccentDk : cSub, StringAlignment.Center, StringAlignment.Center);
                }
                else DrawTxt(g, main, br, br.Height * 0.52f, cAccentDk, StringAlignment.Center, StringAlignment.Center);
            }
        }

        // ================= Raw HID =================
        void HandleRawInput(IntPtr hRaw)
        {
            uint hs = (uint)(8 + IntPtr.Size * 2);
            uint size = 0;
            Native.GetRawInputData(hRaw, 0x10000003, IntPtr.Zero, ref size, hs);
            if (size == 0) return;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (Native.GetRawInputData(hRaw, 0x10000003, buf, ref size, hs) == uint.MaxValue) return;
                if (Marshal.ReadInt32(buf, 0) != 2) return;
                IntPtr hDev = Marshal.ReadIntPtr(buf, 8);
                TouchDev d = GetDev(hDev);
                if (d == null || d.Slots.Count == 0) return;
                int off = (int)hs;
                int sizeHid = Marshal.ReadInt32(buf, off), count = Marshal.ReadInt32(buf, off + 4);
                if (sizeHid <= 0) return;
                byte[] rep = new byte[sizeHid];
                int now = Environment.TickCount;
                for (int i = 0; i < count; i++)
                {
                    Marshal.Copy(IntPtr.Add(buf, off + 8 + i * sizeHid), rep, 0, sizeHid);
                    ProcessReport(d, rep, now);
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        TouchDev GetDev(IntPtr h)
        {
            TouchDev d;
            if (devs.TryGetValue(h, out d)) return d;
            d = new TouchDev();
            d.Handle = h;
            devs[h] = d;
            try
            {
                uint n = 0;
                Native.GetRawInputDeviceInfo(h, 0x20000007, IntPtr.Zero, ref n);
                if (n > 0)
                {
                    IntPtr nb = Marshal.AllocHGlobal((int)n * 2 + 2);
                    try { if (Native.GetRawInputDeviceInfo(h, 0x20000007, nb, ref n) != uint.MaxValue) d.Name = Marshal.PtrToStringUni(nb) ?? ""; }
                    finally { Marshal.FreeHGlobal(nb); }
                }
                uint ps = 0;
                Native.GetRawInputDeviceInfo(h, 0x20000005, IntPtr.Zero, ref ps);
                if (ps == 0) return d;
                d.Pp = Marshal.AllocHGlobal((int)ps);
                if (Native.GetRawInputDeviceInfo(h, 0x20000005, d.Pp, ref ps) == uint.MaxValue) return d;
                byte[] caps = new byte[64];
                if (Native.HidP_GetCaps(d.Pp, caps) != Native.HIDP_OK) return d;
                ushort nv = BitConverter.ToUInt16(caps, 48);
                byte[] vc = new byte[72 * Math.Max(1, (int)nv)];
                if (Native.HidP_GetValueCaps(0, vc, ref nv, d.Pp) != Native.HIDP_OK) return d;
                Dictionary<ushort, Slot> byLink = new Dictionary<ushort, Slot>();
                for (int i = 0; i < nv; i++)
                {
                    int o = i * 72;
                    ushort page = BitConverter.ToUInt16(vc, o), link = BitConverter.ToUInt16(vc, o + 6);
                    bool isRange = vc[o + 12] != 0;
                    ushort usage = BitConverter.ToUInt16(vc, o + 56), usageMax = BitConverter.ToUInt16(vc, o + 58);
                    int lmin = BitConverter.ToInt32(vc, o + 40), lmax = BitConverter.ToInt32(vc, o + 44);
                    Slot s;
                    if (!byLink.TryGetValue(link, out s)) { s = new Slot(); s.Link = link; byLink[link] = s; }
                    Func<ushort, bool> has = delegate(ushort u) { return isRange ? (u >= usage && u <= usageMax) : u == usage; };
                    if (page == 0x0D && has(0x51)) s.HasId = true;
                    if (page == 0x0D && has(0x54)) { d.HasCount = true; d.CountLink = link; }
                    if (page == 0x01 && has(0x30)) { s.HasX = true; s.MinX = lmin; s.MaxX = lmax; s.BitsX = BitConverter.ToUInt16(vc, o + 18); }
                    if (page == 0x01 && has(0x31)) { s.HasY = true; s.MinY = lmin; s.MaxY = lmax; s.BitsY = BitConverter.ToUInt16(vc, o + 18); }
                }
                List<ushort> links = new List<ushort>(byLink.Keys);
                links.Sort();
                foreach (ushort l in links) { Slot s = byLink[l]; if (s.HasId && s.HasX && s.HasY) d.Slots.Add(s); }
                d.IsTarget = IsTargetDev(d.Name);
                Log("Sensor qurilma: " + d.Name + " slotlar=" + d.Slots.Count + " maqsad=" + d.IsTarget);
            }
            catch (Exception ex) { Log("GetDev xato: " + ex.Message); }
            return d;
        }

        readonly ushort[] usageBuf = new ushort[64];

        static int SignExt(uint v, int bits, int max)
        {
            if (bits <= 0 || bits >= 32) return (int)v;
            long full = 1L << bits;
            if (v > (uint)Math.Max(0, max) && v >= (ulong)(full / 2)) return (int)(v - full);
            return (int)v;
        }

        void ProcessReport(TouchDev d, byte[] rep, int now)
        {
            uint len = (uint)rep.Length;
            int valid = d.Slots.Count;
            if (d.HasCount)
            {
                uint cnt;
                if (Native.HidP_GetUsageValue(0, 0x0D, d.CountLink, 0x54, out cnt, d.Pp, rep, len) != Native.HIDP_OK) return;
                if (cnt > 0) d.Remaining = (int)cnt;
                valid = Math.Min(d.Slots.Count, d.Remaining);
                d.Remaining -= valid;
            }
            for (int i = 0; i < valid; i++)
            {
                Slot s = d.Slots[i];
                uint cid, x, y;
                if (Native.HidP_GetUsageValue(0, 0x0D, s.Link, 0x51, out cid, d.Pp, rep, len) != Native.HIDP_OK) continue;
                if (Native.HidP_GetUsageValue(0, 0x01, s.Link, 0x30, out x, d.Pp, rep, len) != Native.HIDP_OK) continue;
                if (Native.HidP_GetUsageValue(0, 0x01, s.Link, 0x31, out y, d.Pp, rep, len) != Native.HIDP_OK) continue;
                uint ul = (uint)usageBuf.Length;
                bool tip = false;
                if (Native.HidP_GetUsages(0, 0x0D, s.Link, usageBuf, ref ul, d.Pp, rep, len) == Native.HIDP_OK)
                    for (int j = 0; j < ul; j++) if (usageBuf[j] == 0x42) { tip = true; break; }
                RawPt p;
                bool existed = d.Pts.TryGetValue(cid, out p);
                if (tip)
                {
                    if (!existed) { p = new RawPt(); d.Pts[cid] = p; }
                    int ix = SignExt(x, s.BitsX, s.MaxX), iy = SignExt(y, s.BitsY, s.MaxY);
                    p.RX = ix; p.RY = iy;
                    float nu = (float)(ix - s.MinX) / Math.Max(1, s.MaxX - s.MinX);
                    if (!existed) p.Uw = (cfgRaw && d.IsTarget && cfgWrap > 0 && nu > cfgWrap) ? nu - 1f : nu;
                    else
                    {
                        float du = nu - p.PrevU;
                        if (du > 0.5f) du -= 1f; else if (du < -0.5f) du += 1f;
                        p.Uw += du;
                    }
                    p.PrevU = nu;
                    p.U = nu;
                    p.V = (float)(iy - s.MinY) / Math.Max(1, s.MaxY - s.MinY);
                    p.T = now;
                    RawContact(d, cid, p, !existed, false);
                }
                else if (existed)
                {
                    d.Pts.Remove(cid);
                    RawContact(d, cid, p, false, true);
                }
            }
            Gesture(d, now);
            if (fixActive) FlushInject();
        }

        void RawContact(TouchDev d, uint cid, RawPt p, bool down, bool up)
        {
            if (sysCal) { SysCalTouch(d, p, up); return; }
            if (fixActive)
            {
                Screen fs; double[] fm;
                if (!DevMap(d, out fs, out fm)) return;
                // Klaviatura ochiq bo'lsa, pastki ekran tegishlari to'g'ridan-to'g'ri klaviaturaga (ko'p barmoqli)
                if (shown && overlayScreen != null && fs.DeviceName == overlayScreen.DeviceName && !calMode)
                {
                    uint oid = RAW_BASE + cid;
                    if (up) { PUp(oid); return; }
                    PointF lp = new PointF((float)(fm[0] * p.U + fm[1] * p.V + fm[2]), (float)(fm[3] * p.U + fm[4] * p.V + fm[5]));
                    if (down) PDown(oid, lp, 2); else PMove(oid, lp);
                    return;
                }
                FixContact(d, cid, p, down, up);
                return;
            }
            if (!d.IsTarget || !shown || !RawMode) return;
            if (calMode) { CalTouch(cid, p.Uw, p.V, down, up); return; }
            uint id = RAW_BASE + cid;
            if (up) { PUp(id); return; }
            PointF pt = RawToClient(p.Uw, p.V);
            if (down) PDown(id, pt, 2); else PMove(id, pt);
        }

        // 3 barmoq bilan 2 marta tegish — klaviaturani ochish/yopish
        void Gesture(TouchDev d, int now)
        {
            if (!d.IsTarget || calMode) return;
            int n = d.Pts.Count;
            if (n > 0)
            {
                if (!d.TapOn) { d.TapOn = true; d.TapT0 = now; d.TapMax = 0; d.TapMoved = 0; d.TapStart.Clear(); }
                d.TapMax = Math.Max(d.TapMax, n);
                foreach (KeyValuePair<uint, RawPt> kv in d.Pts)
                {
                    PointF st;
                    if (!d.TapStart.TryGetValue(kv.Key, out st)) d.TapStart[kv.Key] = new PointF(kv.Value.U, kv.Value.V);
                    else d.TapMoved = Math.Max(d.TapMoved, Math.Abs(kv.Value.U - st.X) + Math.Abs(kv.Value.V - st.Y));
                }
                return;
            }
            if (!d.TapOn) return;
            d.TapOn = false;
            int dur = now - d.TapT0;
            if (d.TapMax != 3 || dur > 450 || d.TapMoved > 0.05f) { if (d.TapMax >= 2) d.LastTriple = -100000; return; }
            if (now - d.LastTriple < 700)
            {
                d.LastTriple = -100000;
                Log("3 barmoq bilan 2 marta tegish");
                ReleaseAfterGesture();
                Toggle();
            }
            else d.LastTriple = now;
        }

        // ================= SENSOR TUZATUVCHI (butun kompyuter uchun) =================
        // Windows'ning o'z tegishi o'chirilgan bo'lsa (HKLM\...\Wisp\Touch\TouchGate=0), ikkala sensorni xom o'qib,
        // har biriga o'z tuzatishini qo'llab, tegishni Windows'ga to'g'ri joyda qayta yuboramiz.
        class Inj { public bool Used, IsNew, Up; public TouchDev Dev; public uint Cid; public int X, Y; }
        readonly Inj[] inj = { new Inj(), new Inj(), new Inj(), new Inj(), new Inj(), new Inj(), new Inj(), new Inj(), new Inj(), new Inj() };
        bool cfgTouchFix = true, fixActive, injDirty; int lastInject, injOk, injFail, injLastErr, injStatT;
        readonly Dictionary<string, string> cfgMap = new Dictionary<string, string>();
        readonly Dictionary<string, Screen> hidScreen = new Dictionary<string, Screen>();
        readonly Dictionary<string, string> hidUid = new Dictionary<string, string>();
        readonly Dictionary<string, double[]> uidMap = new Dictionary<string, double[]>();

        void SetupFixer()
        {
            int gate = 1;
            try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Wisp\Touch")) if (k != null) gate = Convert.ToInt32(k.GetValue("TouchGate", 1)); } catch { }
            BuildDevScreens();
            // Foydalanuvchi aytgan holat: tepadagi ekran 180° aylangan, pastkisida chap-o'ng almashgan
            if (!cfgMap.ContainsKey("touchfix_uid8388688")) { cfgMap["touchfix_uid8388688"] = "rot180"; SaveCfg("TouchFix_UID8388688", "rot180"); }
            if (!cfgMap.ContainsKey("touchfix_uid4161")) { cfgMap["touchfix_uid4161"] = "mirrorx"; SaveCfg("TouchFix_UID4161", "mirrorx"); }
            BuildUidMaps();
            // Registr qayta yuklangandan keyin kuchga kiradi, shuning uchun haqiqiy holatni sinab aniqlaymiz
            bool gateOff = ProbeTouchGateOff();
            fixActive = cfgTouchFix && gateOff;
            Log("TouchFix: sinov — Windows tegishi haqiqatda o'chiq=" + gateOff + " (registr TouchGate=" + gate + ")");
            if (fixActive)
            {
                // TouchGate=0 sun'iy "touch"ni ham o'chiradi, shuning uchun sun'iy qalam (pen) ishlatamiz
                penDev = Native.CreateSyntheticPointerDevice(3, 1, 1);
                if (penDev == IntPtr.Zero) { Log("TouchFix: qalam qurilmasi yaratilmadi " + Marshal.GetLastWin32Error()); fixActive = false; }
            }
            Log("TouchFix: TouchGate=" + gate + " faol=" + fixActive + " sensorlar=" + hidScreen.Count);
        }

        // O'zimizning kichik oynamizga sun'iy "touch" yuboramiz: Windows tegishi o'chiq bo'lsa, yangilanish vaqt tugashi (1460) bilan rad etiladi
        bool ProbeTouchGateOff()
        {
            Form probe = null;
            try
            {
                Rectangle vs = SystemInformation.VirtualScreen;
                probe = new Form();
                probe.FormBorderStyle = FormBorderStyle.None; probe.ShowInTaskbar = false; probe.StartPosition = FormStartPosition.Manual;
                probe.Bounds = new Rectangle(vs.X, vs.Y, 24, 24); probe.TopMost = true; probe.BackColor = cBg; probe.Opacity = 0.02;
                probe.Show(); Application.DoEvents();
                Native.InitializeTouchInjection(1, 1);
                int x = vs.X + 12, y = vs.Y + 12;
                Native.POINTER_TOUCH_INFO t = new Native.POINTER_TOUCH_INFO();
                t.pointerInfo.pointerType = 2; t.pointerInfo.pointerId = 0; t.pointerInfo.ptPixelLocation.X = x; t.pointerInfo.ptPixelLocation.Y = y;
                t.touchMask = 0x7; t.rcContact.L = x - 2; t.rcContact.R = x + 2; t.rcContact.T = y - 2; t.rcContact.B = y + 2; t.orientation = 90; t.pressure = 512;
                t.pointerInfo.pointerFlags = 0x2 | 0x4 | 0x10000;
                Native.InjectTouchInput(1, new Native.POINTER_TOUCH_INFO[] { t });
                Thread.Sleep(20); Application.DoEvents();
                t.pointerInfo.pointerFlags = 0x2 | 0x4 | 0x20000;
                bool upd = Native.InjectTouchInput(1, new Native.POINTER_TOUCH_INFO[] { t });
                int err = Marshal.GetLastWin32Error();
                t.pointerInfo.pointerFlags = 0x40000;
                Native.InjectTouchInput(1, new Native.POINTER_TOUCH_INFO[] { t });
                Application.DoEvents();
                return !upd && (err == 1460 || err == 87);
            }
            catch (Exception ex) { Log("Probe xato: " + ex.Message); return false; }
            finally { if (probe != null) probe.Close(); }
        }

        void BuildDevScreens()
        {
            hidScreen.Clear(); hidUid.Clear();
            try
            {
                Dictionary<string, Screen> monScreen = new Dictionary<string, Screen>();
                foreach (Screen s in Screen.AllScreens)
                {
                    Native.DISPLAY_DEVICE dd = new Native.DISPLAY_DEVICE();
                    dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                    for (uint i = 0; Native.EnumDisplayDevices(s.DeviceName, i, ref dd, 1); i++)
                    {
                        if (!string.IsNullOrEmpty(dd.DeviceID)) monScreen[dd.DeviceID.ToLowerInvariant()] = s;
                        dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                    }
                }
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Wisp\Pen\Digimon"))
                {
                    if (k == null) return;
                    foreach (string n in k.GetValueNames())
                    {
                        string mon = (k.GetValue(n) as string ?? "").ToLowerInvariant();
                        Screen s; if (!monScreen.TryGetValue(mon, out s)) continue;
                        string hid = n; int ix = hid.IndexOf('-'); if (ix >= 0 && ix < 5) hid = hid.Substring(ix + 1);
                        hid = hid.ToLowerInvariant();
                        hidScreen[hid] = s;
                        int u = mon.IndexOf("uid"); string uid = "";
                        if (u >= 0) { int e = u + 3; while (e < mon.Length && char.IsDigit(mon[e])) e++; uid = mon.Substring(u, e - u); }
                        hidUid[hid] = uid;
                    }
                }
            }
            catch (Exception ex) { Log("BuildDevScreens xato: " + ex.Message); }
        }

        // Har bir ekran uchun: ekran(x) = a*u + b*v + c ; ekran(y) = d*u + e*v + f  (ekran ichidagi piksel)
        void BuildUidMaps()
        {
            uidMap.Clear();
            foreach (Screen s in Screen.AllScreens)
            {
                foreach (KeyValuePair<string, string> hu in hidUid)
                {
                    if (hidScreen[hu.Key].DeviceName != s.DeviceName || uidMap.ContainsKey(hu.Value)) continue;
                    float W = s.Bounds.Width, H = s.Bounds.Height;
                    string mk = "touchmap_" + hu.Value, fk = "touchfix_" + hu.Value, v;
                    double[] m = null;
                    if (cfgMap.TryGetValue(mk, out v))
                    {
                        string[] p = v.Split(',');
                        if (p.Length == 6)
                        {
                            m = new double[6];
                            for (int i = 0; i < 6; i++) if (!double.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out m[i])) m = null;
                            if (m == null) { }
                        }
                    }
                    if (m == null)
                    {
                        string preset = cfgMap.TryGetValue(fk, out v) ? v.ToLowerInvariant() : "none";
                        if (preset == "rot180") m = new double[] { -W, 0, W, 0, -H, H };
                        else if (preset == "mirrorx") m = new double[] { -W, 0, W, 0, H, 0 };
                        else if (preset == "mirrory") m = new double[] { W, 0, 0, 0, -H, H };
                        else m = new double[] { W, 0, 0, 0, H, 0 };
                    }
                    uidMap[hu.Value] = m;
                }
            }
        }

        bool DevMap(TouchDev d, out Screen s, out double[] m)
        {
            s = null; m = null;
            string key = d.Name.ToLowerInvariant(), uid;
            if (!hidScreen.TryGetValue(key, out s) || !hidUid.TryGetValue(key, out uid)) return false;
            return uidMap.TryGetValue(uid, out m);
        }

        void FixContact(TouchDev d, uint cid, RawPt p, bool down, bool up)
        {
            if (sysCal) { SysCalTouch(d, p, up); return; }
            Screen s; double[] m;
            if (!DevMap(d, out s, out m)) return;
            Inj slot = null;
            foreach (Inj x in inj) if (x.Used && x.Dev == d && x.Cid == cid) { slot = x; break; }
            if (slot == null)
            {
                if (up) return;
                foreach (Inj x in inj) if (!x.Used) { slot = x; break; }
                if (slot == null) return;
                slot.Used = true; slot.IsNew = true; slot.Up = false; slot.Dev = d; slot.Cid = cid;
            }
            if (up) slot.Up = true;
            else
            {
                Rectangle b = s.Bounds;
                double lx = m[0] * p.U + m[1] * p.V + m[2], ly = m[3] * p.U + m[4] * p.V + m[5];
                slot.X = b.X + (int)Math.Round(Math.Max(0, Math.Min(b.Width - 1, lx)));
                slot.Y = b.Y + (int)Math.Round(Math.Max(0, Math.Min(b.Height - 1, ly)));
            }
            injDirty = true;
        }

        IntPtr penDev; bool penDown, multiMode, avgValid; int penX, penY; PointF prevAvg; float wheelAcc, hwheelAcc;

        bool PenInject(int x, int y, uint flags)
        {
            Native.PTI_PEN p = new Native.PTI_PEN();
            p.type = 3;
            p.pen.pointerInfo.pointerType = 3;
            p.pen.pointerInfo.pointerId = 0;
            p.pen.pointerInfo.pointerFlags = flags;
            p.pen.pointerInfo.ptPixelLocation.X = x; p.pen.pointerInfo.ptPixelLocation.Y = y;
            p.pen.penMask = 0x1; p.pen.pressure = (flags & 0x4) != 0 ? 512u : 0u; // PEN_MASK_PRESSURE
            bool ok = Native.InjectSyntheticPointerInput(penDev, new Native.PTI_PEN[] { p }, 1);
            if (ok) injOk++; else { injFail++; injLastErr = Marshal.GetLastWin32Error(); }
            return ok;
        }

        void FlushInject()
        {
            if (!injDirty) return;
            injDirty = false;
            List<Inj> active = new List<Inj>();
            foreach (Inj x in inj) if (x.Used && !x.Up) active.Add(x);

            if (active.Count >= 2 || (multiMode && active.Count > 0))
            {
                // Ikki barmoq: qalamni ko'taramiz va surishni sichqoncha g'ildiragiga aylantiramiz
                if (penDown) { PenInject(penX, penY, 0x2 | 0x40000); penDown = false; }
                multiMode = true;
                float ax = 0, ay = 0; foreach (Inj x in active) { ax += x.X; ay += x.Y; }
                PointF avg = new PointF(ax / active.Count, ay / active.Count);
                if (avgValid)
                {
                    wheelAcc += (avg.Y - prevAvg.Y) * 3f / scale;
                    hwheelAcc += (avg.X - prevAvg.X) * 3f / scale;
                    Native.SetCursorPos((int)avg.X, (int)avg.Y);
                    if (Math.Abs(wheelAcc) >= 20) { int dd = (int)wheelAcc; wheelAcc -= dd; Mouse(0x0800, dd); }
                    if (Math.Abs(hwheelAcc) >= 20) { int dd = (int)hwheelAcc; hwheelAcc -= dd; Mouse(0x1000, -dd); }
                }
                prevAvg = avg; avgValid = true;
            }
            else if (active.Count == 1)
            {
                Inj x = active[0];
                penX = x.X; penY = x.Y;
                if (!penDown) { penDown = PenInject(penX, penY, 0x2 | 0x4 | 0x10000); }
                else PenInject(penX, penY, 0x2 | 0x4 | 0x20000);
            }
            else
            {
                if (penDown) { PenInject(penX, penY, 0x2 | 0x40000); PenInject(penX, penY, 0x20000); penDown = false; } // ko'tarish, keyin "uzoqlashish"
                multiMode = false; avgValid = false; wheelAcc = hwheelAcc = 0;
            }
            foreach (Inj x in inj) { x.IsNew = false; if (x.Up) { x.Used = false; x.Dev = null; x.Up = false; } }
            lastInject = Environment.TickCount;
            if (Environment.TickCount - injStatT > 5000 && (injOk + injFail) > 0)
            {
                Log("TouchFix statistika: yuborildi=" + injOk + " xato=" + injFail + (injFail > 0 ? " (oxirgi kod " + injLastErr + ")" : ""));
                injOk = injFail = 0; injStatT = Environment.TickCount;
            }
        }

        // ---- Ikkala sensorni 8 nuqtada sozlash ----
        bool sysCal; int sysIdx; SysCalForm sysForm;
        readonly List<Screen> sysScreens = new List<Screen>();
        readonly List<PointF> sysTargets = new List<PointF>(); // ekran ichida ulush
        readonly List<int> sysTargetScreen = new List<int>();
        readonly Dictionary<string, List<PointF>> sysRaw = new Dictionary<string, List<PointF>>();
        readonly Dictionary<string, List<PointF>> sysWant = new Dictionary<string, List<PointF>>();

        public void StartSysCalPublic() { StartSysCal(); }

        void StartSysCal()
        {
            BuildDevScreens();
            if (hidScreen.Count == 0) { tray.ShowBalloonTip(3000, "EkranPad", "Sensorlar topilmadi.", ToolTipIcon.Warning); return; }
            if (shown) HideOverlay();
            sysScreens.Clear(); sysTargets.Clear(); sysTargetScreen.Clear(); sysRaw.Clear(); sysWant.Clear();
            List<Screen> sc = new List<Screen>(Screen.AllScreens);
            sc.Sort(delegate(Screen a, Screen b) { return a.Bounds.Y.CompareTo(b.Bounds.Y); });
            float[] fx = { 0.15f, 0.85f, 0.85f, 0.15f }, fy = { 0.2f, 0.2f, 0.8f, 0.8f };
            for (int s = 0; s < sc.Count; s++)
            {
                sysScreens.Add(sc[s]);
                for (int i = 0; i < 4; i++) { sysTargets.Add(new PointF(fx[i], fy[i])); sysTargetScreen.Add(s); }
            }
            sysIdx = 0; sysCal = true;
            if (sysForm != null) sysForm.Close();
            sysForm = new SysCalForm(this);
            sysForm.Show();
            Log("Ikkala sensorni sozlash boshlandi");
        }

        public string SysCalText(out PointF screenPt)
        {
            screenPt = PointF.Empty;
            if (sysIdx >= sysTargets.Count) return "";
            Screen s = sysScreens[sysTargetScreen[sysIdx]];
            screenPt = new PointF(s.Bounds.X + sysTargets[sysIdx].X * s.Bounds.Width, s.Bounds.Y + sysTargets[sysIdx].Y * s.Bounds.Height);
            return (sysTargetScreen[sysIdx] == 0 ? "TEPADAGI" : "PASTKI") + " ekran: qizil nishon markaziga bitta barmoq bilan teging (" + (sysIdx + 1) + "/" + sysTargets.Count + ")\nBekor qilish: Esc";
        }

        public void CancelSysCal() { sysCal = false; if (sysForm != null) { sysForm.Close(); sysForm = null; } Log("Sozlash bekor qilindi"); }

        void SysCalTouch(TouchDev d, RawPt p, bool up)
        {
            if (!up || sysIdx >= sysTargets.Count) return;
            Screen s; string key = d.Name.ToLowerInvariant(), uid;
            if (!hidScreen.TryGetValue(key, out s) || !hidUid.TryGetValue(key, out uid)) return;
            Screen want = sysScreens[sysTargetScreen[sysIdx]];
            if (s.DeviceName != want.DeviceName) return; // boshqa ekranga tegildi — e'tiborsiz
            if (!sysRaw.ContainsKey(uid)) { sysRaw[uid] = new List<PointF>(); sysWant[uid] = new List<PointF>(); }
            sysRaw[uid].Add(new PointF(p.U, p.V));
            sysWant[uid].Add(new PointF(sysTargets[sysIdx].X * s.Bounds.Width, sysTargets[sysIdx].Y * s.Bounds.Height));
            sysIdx++;
            if (cfgSound) ClickSound.Play();
            if (sysIdx >= sysTargets.Count) FinishSysCal();
            else if (sysForm != null) sysForm.Invalidate();
        }

        void FinishSysCal()
        {
            List<string> res = new List<string>();
            foreach (KeyValuePair<string, List<PointF>> kv in sysRaw)
            {
                List<PointF> r = kv.Value, w = sysWant[kv.Key];
                double[,] mm = new double[3, 3]; double[] rx = new double[3], ry = new double[3];
                for (int i = 0; i < r.Count; i++)
                {
                    double[] a = { r[i].X, r[i].Y, 1 };
                    for (int x = 0; x < 3; x++) { for (int y = 0; y < 3; y++) mm[x, y] += a[x] * a[y]; rx[x] += a[x] * w[i].X; ry[x] += a[x] * w[i].Y; }
                }
                double[] cx = Solve3(mm, rx), cy = Solve3(mm, ry);
                if (cx == null || cy == null) { res.Add(kv.Key + ": hisoblab bo'lmadi"); continue; }
                double err = 0;
                for (int i = 0; i < r.Count; i++)
                {
                    double px = cx[0] * r[i].X + cx[1] * r[i].Y + cx[2], py = cy[0] * r[i].X + cy[1] * r[i].Y + cy[2];
                    err = Math.Max(err, Math.Sqrt((px - w[i].X) * (px - w[i].X) + (py - w[i].Y) * (py - w[i].Y)));
                }
                double[] m = { cx[0], cx[1], cx[2], cy[0], cy[1], cy[2] };
                string val = string.Join(",", Array.ConvertAll(m, delegate(double q) { return q.ToString("R", CultureInfo.InvariantCulture); }));
                cfgMap["touchmap_" + kv.Key] = val;
                SaveCfg("TouchMap_" + kv.Key.ToUpperInvariant(), val);
                res.Add(kv.Key + ": xato " + err.ToString("0") + " px");
            }
            sysCal = false;
            if (sysForm != null) { sysForm.Close(); sysForm = null; }
            BuildUidMaps();
            string msg = string.Join("; ", res.ToArray());
            Log("Sozlash tugadi: " + msg);
            tray.ShowBalloonTip(4000, "Sensorlar sozlandi", msg + (fixActive ? "" : "\n(Tuzatish TouchGate=0 bo'lganda ishlaydi)"), ToolTipIcon.Info);
        }

        // Ochiq paytda 3 barmoq tugmalarga tegib qolgan bo'lsa, ularni bo'shatamiz
        void ReleaseAfterGesture()
        {
            if (!shown) return;
            List<uint> ids = new List<uint>(contacts.Keys);
            foreach (uint id in ids) PUp(id);
        }
    }
}
