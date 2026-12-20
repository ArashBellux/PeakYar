// PeakYar - window (powered by arashbellux | t.me/TheAr4sh)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("PeakYar")]
[assembly: AssemblyProduct("PeakYar for PEAK")]
[assembly: AssemblyCompany("arashbellux")]
[assembly: AssemblyVersion("2.6.0.0")]
[assembly: AssemblyFileVersion("2.6.0.0")]

namespace PeakYar
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        internal static byte[] Resource(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                byte[] b = new byte[s.Length]; int n = 0;
                while (n < b.Length) n += s.Read(b, n, b.Length - n);
                return b;
            }
        }

        [STAThread]
        static void Main()
        {
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object o, ResolveEventArgs e)
            {
                return e.Name.StartsWith("Mono.Cecil,") ? Assembly.Load(Resource("Mono.Cecil.dll")) : null;
            };
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.Run(new MainForm());
        }
    }

    class Text2 { public string En, Fa; public Text2(string en, string fa) { En = en; Fa = fa; } }

    class Row
    {
        public string Key; public Text2 Title, Sub; public string Chip = ""; public uint[] Keys; public bool On, InAll;
        public int KeyOk; // the hotkey that could be registered
        public Row(string key, bool inAll, string en, string fa, string enSub, string faSub, params uint[] keys)
        { Key = key; InAll = inAll; Title = new Text2(en, fa); Sub = new Text2(enSub, faSub); Keys = keys; }
    }

    // Pixel lettering (Handjet, SIL Open Font License) stored as ready-made shapes, so English and
    // Persian look the same on every computer without installing a font.
    // a short soft click, calculated here (a little higher for ON than for OFF)
    class ClickSound
    {
        readonly System.Media.SoundPlayer player;
        public ClickSound(double pitch)
        {
            const int Rate = 44100, N = Rate * 45 / 1000;
            MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m); Encoding a = Encoding.ASCII;
            w.Write(a.GetBytes("RIFF")); w.Write(36 + N * 2); w.Write(a.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(a.GetBytes("data")); w.Write(N * 2);
            for (int i = 0; i < N; i++)
            {
                double t = i / (double)Rate, v = Math.Sin(2 * Math.PI * pitch * t) * Math.Exp(-t * 170) + 0.35 * Math.Sin(2 * Math.PI * pitch * 2.7 * t) * Math.Exp(-t * 420);
                w.Write((short)(v * Math.Min(1, i / 22.0) * Math.Min(1, (N - i) / 200.0) * 9000));
            }
            m.Position = 0; player = new System.Media.SoundPlayer(m);
            try { player.Load(); } catch (Exception) { }
        }
        public void Play() { try { player.Play(); } catch (Exception) { } }
    }

    class Letters
    {
        class Word { public GraphicsPath Path; public int Width; }
        readonly int[] em = new int[4], cap = new int[4], space = new int[4];
        readonly Dictionary<string, Word>[] words = new Dictionary<string, Word>[4];

        public Letters(byte[] data)
        {
            BinaryReader b = new BinaryReader(new MemoryStream(data));
            for (int i = 0; i < 4; i++) { em[i] = b.ReadInt16(); cap[i] = b.ReadInt16(); space[i] = b.ReadInt16(); words[i] = new Dictionary<string, Word>(); }
            GraphicsPath[] glyph = new GraphicsPath[b.ReadInt32()];
            for (int i = 0; i < glyph.Length; i++)
            {
                GraphicsPath p = glyph[i] = new GraphicsPath(FillMode.Winding); PointF at = PointF.Empty;
                for (int n = b.ReadInt16(); n > 0; n--)
                {
                    int op = b.ReadByte();
                    if (op == 0) { p.StartFigure(); at = Pt(b); }
                    else if (op == 1) { PointF q = Pt(b); p.AddLine(at, q); at = q; }
                    else if (op == 2) { PointF a1 = Pt(b), a2 = Pt(b), q = Pt(b); p.AddBezier(at, a1, a2, q); at = q; }
                    else p.CloseFigure();
                }
            }
            for (int n = b.ReadInt32(); n > 0; n--)
            {
                int f = b.ReadByte(); string s = System.Text.Encoding.UTF8.GetString(b.ReadBytes(b.ReadByte()));
                Word w = new Word(); w.Width = b.ReadInt16(); w.Path = new GraphicsPath(FillMode.Winding);
                for (int c = b.ReadInt16(); c > 0; c--)
                {
                    int g = b.ReadInt16(), x = b.ReadInt16(), y = b.ReadInt16();
                    using (GraphicsPath p = (GraphicsPath)glyph[g].Clone())
                    using (Matrix m = new Matrix(1, 0, 0, 1, x, -y)) { p.Transform(m); w.Path.AddPath(p, false); }
                }
                words[f][s] = w;
            }
        }
        static PointF Pt(BinaryReader b) { float x = b.ReadInt16(); return new PointF(x, -b.ReadInt16()); }

        Word Find(string s, ref int font)
        {
            Word w;
            if (words[font].TryGetValue(s, out w)) return w;
            int other = font ^ 2; // a Persian word in an English line or the other way round
            if (words[other].TryGetValue(s, out w)) { font = other; return w; }
            return null;
        }

        public void Draw(Graphics g, string text, int font, float size, Color color, RectangleF r, StringAlignment al, bool wrap)
        {
            bool rtl = font >= 2; float k = size / em[font], gap = space[font] * k;
            List<List<string>> lines = new List<List<string>>(); List<float> widths = new List<float>();
            foreach (string s in text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int f = font; Word w = Find(s, ref f); float x = w == null ? 0 : w.Width * size / em[f];
                int last = lines.Count - 1;
                if (last < 0 || (wrap && widths[last] + gap + x > r.Width)) { lines.Add(new List<string>()); widths.Add(x); last++; }
                else widths[last] += gap + x;
                lines[last].Add(s);
            }
            float step = size * 1.12f, y = r.Y + r.Height / 2f - step * (lines.Count - 1) / 2f + (rtl ? 0.22f * size : cap[font] * k / 2f);
            using (SolidBrush b = new SolidBrush(color))
                for (int i = 0; i < lines.Count; i++, y += step)
                {
                    float left = al == StringAlignment.Center ? r.X + (r.Width - widths[i]) / 2f : rtl ? r.Right - widths[i] : r.X;
                    float x = rtl ? left + widths[i] : left;
                    foreach (string s in lines[i])
                    {
                        int f = font; Word w = Find(s, ref f); if (w == null) continue;
                        float q = size / em[f], wd = w.Width * q;
                        if (rtl) x -= wd;
                        GraphicsState keep = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(q, q); g.FillPath(b, w.Path); g.Restore(keep);
                        x += rtl ? -gap : wd + gap;
                    }
                }
        }
    }

    class MainForm : Form
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

        const int W = 822, H = 648, HotSpeed = 50;
        static readonly Color Ink = Color.FromArgb(24, 16, 34), Purple = Color.FromArgb(124, 10, 240), Grid = Color.FromArgb(176, 112, 255),
            Lav = Color.FromArgb(230, 205, 255), Lav2 = Color.FromArgb(188, 150, 232), Blue = Color.FromArgb(84, 52, 250), Pink = Color.FromArgb(255, 30, 208),
            Teal = Color.FromArgb(0, 168, 168), Orange = Color.FromArgb(255, 166, 20), Soft = Color.FromArgb(96, 66, 130);

        // F7, F6, F5: the first free one is used for flying
        readonly Row[] rows = {
            new Row("stamina", true, "INFINITE STAMINA", "استامینای بی‌نهایت", "Never get tired", "هیچ‌وقت خسته نمی‌شی", 0x77),
            new Row("god", true, "GOD MODE", "گاد مود", "No damage, hunger, cold or death", "آسیب، گرسنگی، سرما و مرگ نداری", 0x78),
            new Row("fly", false, "FLY MODE", "پرواز", "W: where you look, Space: up, Ctrl: down", "هر طرف نگاه کنی می‌ری، اسپیس بالا، کنترل پایین", 0x76, 0x75, 0x74),
            new Row("third", true, "THIRD PERSON", "دید سوم شخص", "See yourself from behind", "خودت رو از پشت می‌بینی", 0x7A),
            new Row("items", true, "ITEM PANEL", "پنل وسیله‌ها", "Press Insert inside the game", "وسط بازی این کلید رو بزن"),
            new Row("unlock", true, "ALL OUTFITS + HATS", "همهٔ لباس‌ها و کلاه‌ها", "Unlocked in the passport", "توی پاسپورت همه باز می‌شن"),
            new Row("host", false, "WHEN I AM THE HOST", "وقتی خودم هاستم", "Online, only in a room you created", "آنلاین، فقط توی اتاقی که خودت ساختی") };
        int speed = 1, lastSpeed = 4; bool speedKey;
        bool fa;

        readonly string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PeakYar");
        readonly string oldDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StaminaYar");
        string game; GameState state; bool busy;
        Text2 msg = new Text2("", ""); int mood; // 0 normal, 1 good, 2 warning
        float k = 1f, slide; int hover = -1;
        Bitmap back; readonly Image flag; readonly Timer anim = new Timer(), sync = new Timer();
        readonly Letters letters = new Letters(Program.Resource("text.bin"));

        static readonly Rectangle WMain = new Rectangle(24, 24, 506, 572), WFlag = new Rectangle(554, 24, 238, 190), WSpeed = new Rectangle(554, 238, 238, 124),
            WInfo = new Rectangle(554, 386, 238, 128), RLang = new Rectangle(573, 540, 200, 54), RAll = new Rectangle(42, 542, 220, 38), RUndo = new Rectangle(290, 542, 220, 38),
            RClose = new Rectangle(WFlag.Right - 33, WFlag.Y + 6, 24, 24), RMin = new Rectangle(WFlag.Right - 63, WFlag.Y + 6, 24, 24);

        readonly ClickSound clickOn = new ClickSound(1500), clickOff = new ClickSound(1050);
        void Tick(bool on) { (on ? clickOn : clickOff).Play(); }

        // ---------- "start the game" ----------
        static readonly Rectangle WRun = new Rectangle(201, 190, 420, 236), RRun = new Rectangle(227, 358, 176, 44), RLater = new Rectangle(419, 358, 176, 44),
            RStart = new Rectangle(WInfo.X + 24, WInfo.Y + 80, WInfo.Width - 48, 36);
        bool running, asked, runPage; int ticks; DateTime started;
        bool CanStart { get { return state == GameState.Ready && !running && (DateTime.Now - started).TotalSeconds > 12; } }

        void Watch()
        {
            if (waiting != null) { Continue(); return; }
            bool now = GameRunning();
            if (now == running) { if (!now && started != DateTime.MinValue && CanStart) { started = DateTime.MinValue; Invalidate(); } return; }
            running = now; started = DateTime.MinValue;
            if (now) { runPage = false; Say("The game is running, have fun", "بازی بازه، خوش بگذره", 1); } else Say("The game is closed", "بازی بسته‌ست", 0);
        }
        void StartGame()
        {
            runPage = false; hover = -1;
            try
            {
                if (Running() == Run.Stuck) foreach (Process old in GameProcesses()) using (old) { try { old.Kill(); old.WaitForExit(4000); } catch (Exception) { } }
                ProcessStartInfo p = new ProcessStartInfo(Path.Combine(game, "PEAK.exe")); p.WorkingDirectory = game; p.UseShellExecute = true;
                using (Process.Start(p)) { } started = DateTime.Now; Say("Starting the game", "داره بازی رو باز می‌کنه", 1);
            }
            catch (Exception) { Say("Could not start it, please open the game yourself", "باز نشد، خودت بازی رو باز کن", 2); }
        }
        void RunPage(Graphics g)
        {
            Paper(g); Window(g, WRun, Orange);
            Say2(g, new Text2("START THE GAME", "بازی رو اجرا کن"), true, 25, Ink, new RectangleF(WRun.X + 12, WRun.Y, WRun.Width - 24, 36), StringAlignment.Near);
            Say2(g, new Text2("The game is not open yet", "بازی هنوز باز نیست"), true, 28, Ink, new RectangleF(WRun.X, WRun.Y + 54, WRun.Width, 40), Mid);
            Say2(g, new Text2("Your choices are saved and work as soon as it starts", "انتخاب‌هات ذخیره شد، بازی که باز بشه کار می‌کنن"), false, 20, Soft, new RectangleF(WRun.X, WRun.Y + 98, WRun.Width, 34), Mid);
            Box(g, RRun, 8, hover == 50 ? Pink : Teal, 3); Say2(g, new Text2("START GAME", "اجرای بازی"), true, 25, Color.White, RRun, Mid);
            Box(g, RLater, 8, hover == 51 ? Lav2 : Color.White, 3); Say2(g, new Text2("LATER", "بعداً"), true, 23, Ink, RLater, Mid);
        }

        // ---------- donation (shown at start, USDT on the TON network) ----------
        // USDT on three networks; the QR codes in qr.txt are in the same order
        static readonly string[] Nets = new string[] { "TRC20", "TON", "ERC20" }, Wallets = new string[] {
            "TJ63xo38uMEerMA5TqUL5rPELPP7jQuX8i", "UQAW-d23sLQkinLd7-Ns2AXUYVrBUZCGnIw9R5u3Qfddz-Hy", "0x1E21308e980c47f59FFb2cc7633C05981c59fc8e" };
        int net;
        static Rectangle RNet(int i) { return new Rectangle(WGive.X + 26 + i * 136, WGive.Y + 80, 126, 36); }
        static readonly Rectangle WGive = new Rectangle(186, 34, 450, 566), RCopy = new Rectangle(212, 540, 190, 42), RGo = new Rectangle(420, 540, 190, 42),
            RGiveX = new Rectangle(WGive.Right - 33, WGive.Y + 6, 24, 24), RGive = new Rectangle(WMain.Right - 126, WMain.Y + 6, 116, 24);
        bool give = true, copied;
        readonly string[] qr = System.Text.Encoding.ASCII.GetString(Program.Resource("qr.txt")).Trim().Split('\n');

        void CopyWallet()
        {
            try { Clipboard.SetDataObject(Wallets[net], true, 5, 80); copied = true; }
            catch (ExternalException) { copied = false; }
            Invalidate();
        }
        static void Heart(Graphics g, float x, float y, float s, Color c)
        {
            using (GraphicsPath p = new GraphicsPath())
            using (SolidBrush b = new SolidBrush(c)) using (Pen n = new Pen(Ink, 1.6f))
            {
                p.AddBezier(x, y + s * 0.95f, x - s * 1.25f, y, x - s * 0.55f, y - s * 0.75f, x, y - s * 0.1f);
                p.AddBezier(x, y - s * 0.1f, x + s * 0.55f, y - s * 0.75f, x + s * 1.25f, y, x, y + s * 0.95f);
                p.CloseFigure(); g.FillPath(b, p); g.DrawPath(n, p);
            }
        }
        void Donate(Graphics g)
        {
            Paper(g); // a page of its own, nothing else behind it
            Window(g, WGive, Pink);
            Say2(g, new Text2("SUPPORT PEAKYAR", "حمایت از پیک‌یار"), true, 25, Color.White, new RectangleF(WGive.X + 12, WGive.Y, WGive.Width - 60, 36), StringAlignment.Near);
            Cross(g, RGiveX, hover == 42 ? Orange : Lav);
            float mid = WGive.X + WGive.Width / 2f;
            Say2(g, new Text2("If you like PeakYar, you can support me", "اگه از پیک‌یار خوشت اومد، می‌تونی ازم حمایت کنی"), true, 22, Ink, new RectangleF(WGive.X, WGive.Y + 48, WGive.Width, 30), Mid);
            for (int i = 0; i < 3; i++)
            {
                Box(g, RNet(i), 8, i == net ? Blue : hover == 44 + i ? Color.FromArgb(255, 240, 252) : Color.White, i == net ? 0 : 3);
                Write(g, Nets[i], false, true, 22, i == net ? Color.White : Ink, RNet(i), Mid, false);
            }
            string[] code = string.Join("\n", qr).Split(new string[] { "\n\n" }, StringSplitOptions.None)[net].Split('\n');
            int n = code.Length, box = 264; float q = (float)Math.Floor((box - 8) * k / (n + 8)) / k, size = q * (n + 8);
            float x = mid - size / 2f, y = WGive.Y + 128 + (256 - size) / 2f; x = (float)Math.Round(x * k) / k; y = (float)Math.Round(y * k) / k;
            Box(g, new RectangleF(x - 3, y - 3, size + 6, size + 6), 8, Color.White, 5);
            SmoothingMode old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                    if (code[r][c] == '1') g.FillRectangle(Brushes.Black, x + (c + 4) * q, y + (r + 4) * q, q, q);
            g.SmoothingMode = old;

            Text2 only = net == 0 ? new Text2("Send only USDT on the TRC20 network", "فقط تتر USDT روی شبکهٔ TRC20 بفرست")
                : net == 1 ? new Text2("Send only USDT on the TON network", "فقط تتر USDT روی شبکهٔ TON بفرست")
                : new Text2("Send only USDT on the ERC20 network", "فقط تتر USDT روی شبکهٔ ERC20 بفرست");
            Say2(g, only, true, 21, Color.FromArgb(200, 0, 110), new RectangleF(WGive.X, WGive.Y + 396, WGive.Width, 28), Mid);
            Box(g, new RectangleF(WGive.X + 26, WGive.Y + 426, WGive.Width - 52, 62), 8, Color.White, 0);
            using (Font f = new Font("Consolas", 20, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(Ink)) using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
            {
                sf.Alignment = Mid; sf.LineAlignment = Mid;
                string w = Wallets[net]; int cut = w.Length > 34 ? (w.Length + 1) / 2 : w.Length;
                g.DrawString(w.Substring(0, cut), f, b, new RectangleF(WGive.X, WGive.Y + (cut < w.Length ? 430 : 443), WGive.Width, 28), sf);
                if (cut < w.Length) g.DrawString(w.Substring(cut), f, b, new RectangleF(WGive.X, WGive.Y + 456, WGive.Width, 28), sf);
            }
            Box(g, RCopy, 8, copied ? Orange : Teal, 3); Say2(g, copied ? new Text2("COPIED!", "کپی شد") : new Text2("COPY ADDRESS", "کپی آدرس"), true, 23, copied ? Ink : Color.White, RCopy, Mid);
            Box(g, RGo, 8, hover == 41 ? Pink : Color.White, 3); Say2(g, new Text2("CONTINUE", "ادامه"), true, 23, Ink, RGo, Mid);
        }
        static void Cross(Graphics g, Rectangle r, Color c)
        {
            Box(g, r, 6, c, 0);
            using (Pen p = new Pen(Ink, 2.6f)) { g.DrawLine(p, r.X + 7, r.Y + 7, r.Right - 7, r.Bottom - 7); g.DrawLine(p, r.Right - 7, r.Y + 7, r.X + 7, r.Bottom - 7); }
        }
        protected override bool ProcessCmdKey(ref Message m, Keys key)
        {
            if (runPage && key == Keys.Escape) { Tick(false); runPage = false; Invalidate(); return true; }
            if (give && (key == Keys.Escape || key == Keys.Enter || key == Keys.Space)) { Tick(false); give = false; Invalidate(); return true; }
            return base.ProcessCmdKey(ref m, key);
        }

        public MainForm()
        {
            flag = Image.FromStream(new MemoryStream(Program.Resource("flag.png")));
            Directory.CreateDirectory(dir);
            using (Graphics g = CreateGraphics()) k = Math.Max(1f, g.DpiX / 96f);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            k = Math.Min(k, Math.Min(wa.Height * 0.95f / H, wa.Width * 0.95f / W));
            Text = "PeakYar"; FormBorderStyle = FormBorderStyle.None; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size((int)(W * k), (int)(H * k)); DoubleBuffered = true; KeyPreview = true; BackColor = Purple; Icon = MakeIcon();
            Load1(); slide = fa ? 1f : 0f; FindGame(); Reload(); Hello(); running = GameRunning();
            KeyPress += delegate(object o, KeyPressEventArgs e) { e.Handled = true; }; // no Windows "ding" for other keys
            sync.Interval = 300; sync.Tick += delegate { Sync(); if (++ticks % 4 == 0) Watch(); }; sync.Start();
            anim.Interval = 15;
            anim.Tick += delegate
            {
                float to = fa ? 1f : 0f; slide += (to - slide) * 0.28f;
                if (Math.Abs(to - slide) < 0.01f) { slide = to; anim.Stop(); }
                Invalidate();
            };
        }
        protected override CreateParams CreateParams
        {
            get { CreateParams c = base.CreateParams; c.Style |= 0x20000 | 0x80000; return c; } // minimise from the taskbar
        }

        // ---------- settings ----------
        string SettingsFile { get { return Path.Combine(dir, "settings.txt"); } }
        Row Get(string key) { foreach (Row r in rows) if (r.Key == key) return r; return null; }
        void Load1()
        {
            Get("items").On = Get("unlock").On = true;
            Get("stamina").On = File.Exists(Path.Combine(oldDir, "on"));
            ReadFile();
            Get("fly").On = false; // never start the game already flying
        }
        // the Insert panel inside the game changes the same file, so both windows always agree
        DateTime seen;
        void Sync()
        {
            try
            {
                if (busy || !File.Exists(SettingsFile) || File.GetLastWriteTimeUtc(SettingsFile) == seen) return;
                ReadFile(); if ((fa ? 1f : 0f) != slide) anim.Start(); Invalidate();
            }
            catch (IOException) { }
        }
        void ReadFile()
        {
            try
            {
                if (!File.Exists(SettingsFile)) return;
                DateTime t = File.GetLastWriteTimeUtc(SettingsFile);
                foreach (string line in File.ReadAllLines(SettingsFile))
                {
                    string[] p = line.Split('='); int v;
                    if (p.Length != 2 || !int.TryParse(p[1], out v)) continue;
                    if (p[0] == "speed") speed = Math.Max(1, Math.Min(4, v));
                    else if (p[0] == "lastspeed") lastSpeed = Math.Max(2, Math.Min(4, v));
                    else if (p[0] == "farsi") fa = v == 1;
                    else { Row r = Get(p[0]); if (r != null) r.On = v == 1; }
                }
                seen = t;
            }
            catch (IOException) { }
        }
        void Save()
        {
            List<string> l = new List<string>();
            foreach (Row r in rows) l.Add(r.Key + "=" + (r.On ? 1 : 0));
            l.Add("speed=" + speed); l.Add("lastspeed=" + lastSpeed); l.Add("farsi=" + (fa ? 1 : 0));
            l.Add("flykey=" + (Get("fly").KeyOk == 0 ? 0 : Get("fly").KeyOk - 0x6F));
            File.WriteAllLines(SettingsFile, l.ToArray()); seen = File.GetLastWriteTimeUtc(SettingsFile);
        }

        // ---------- hotkeys ----------
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            for (int i = 0; i < rows.Length; i++)
                for (int j = 0; j < rows[i].Keys.Length && rows[i].KeyOk == 0; j++)
                    try { if (RegisterHotKey(Handle, i + 1, 0x4000, rows[i].Keys[j])) { rows[i].KeyOk = (int)rows[i].Keys[j]; rows[i].Chip = "F" + (rows[i].KeyOk - 0x6F); } } catch { }
            Get("items").Chip = "Insert";
            try { speedKey = RegisterHotKey(Handle, HotSpeed, 0x4000, 0x79); } catch { }
        }
        protected override void OnHandleDestroyed(EventArgs e)
        {
            try { for (int i = 0; i < rows.Length; i++) if (rows[i].KeyOk != 0) UnregisterHotKey(Handle, i + 1); if (speedKey) UnregisterHotKey(Handle, HotSpeed); } catch { }
            base.OnHandleDestroyed(e);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312)
            {
                int i = (int)m.WParam;
                if (i == HotSpeed) SetSpeed(speed > 1 ? 1 : lastSpeed); else if (i >= 1 && i <= rows.Length) Toggle(i - 1);
            }
            base.WndProc(ref m);
        }

        // ---------- game ----------
        enum Run { No, Stuck, Yes }

        // Only PEAK.exe from the game's own folder counts. If it has no window (and is not just starting),
        // the game was closed but its process is stuck in the background.
        List<Process> GameProcesses()
        {
            List<Process> l = new List<Process>();
            foreach (Process p in Process.GetProcessesByName("PEAK"))
            {
                string path = null;
                try { path = p.MainModule.FileName; } catch (Exception) { } // no permission to look: assume it is the game
                if (path == null || game == null || path.StartsWith(game, StringComparison.OrdinalIgnoreCase)) l.Add(p); else p.Dispose();
            }
            return l;
        }
        Run Running()
        {
            Run r = Run.No;
            foreach (Process p in GameProcesses())
                using (p)
                    try
                    {
                        if (p.HasExited) continue;
                        bool fresh = true; try { fresh = (DateTime.Now - p.StartTime).TotalSeconds < 20; } catch (Exception) { }
                        if (p.MainWindowHandle != IntPtr.Zero || fresh) return Run.Yes;
                        r = Run.Stuck;
                    }
                    catch (InvalidOperationException) { } // it ended while we were looking
            return r;
        }
        bool GameRunning() { return Running() == Run.Yes; }

        // what the user wanted to do when the game was in the way; continues by itself once it is closed
        Action waiting;
        void AskClose(Action next)
        {
            waiting = next;
            if (Running() == Run.Stuck) Say("Stuck in the background", "بازی پشت صحنه گیر کرده", 2); else Say("The game is still open", "بازی هنوز بازه", 2);
        }
        void CloseGame()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                foreach (Process p in GameProcesses())
                    using (p)
                    {
                        if (p.HasExited) continue;
                        if (p.MainWindowHandle != IntPtr.Zero) { p.CloseMainWindow(); if (p.WaitForExit(4000)) continue; }
                        p.Kill(); p.WaitForExit(4000);
                    }
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { waiting = null; Say("Windows did not allow it, restart the computer once", "ویندوز اجازه نداد، یه بار کامپیوتر رو ریستارت کن", 2); return; }
            finally { Cursor = Cursors.Default; }
            Continue();
        }
        void Continue()
        {
            if (waiting == null || Running() != Run.No) return;
            Action a = waiting; waiting = null; a();
        }
        // every Steam library on this computer
        static void SteamFolders(List<string> t)
        {
            try
            {
                string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (string.IsNullOrEmpty(steam)) return;
                List<string> libs = new List<string>(); libs.Add(steam);
                string list = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(list))
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                foreach (string l in libs) t.Add(Path.Combine(l.Replace('/', '\\'), "steamapps", "common", "PEAK"));
            }
            catch (Exception) { }
        }

        void FindGame()
        {
            List<string> t = new List<string>();
            foreach (string d in new string[] { dir, oldDir })
                try { string f = Path.Combine(d, "game.txt"); if (File.Exists(f)) t.Add(File.ReadAllText(f).Trim()); } catch { }
            // next to PeakYar, or in a folder beside it
            DirectoryInfo up = new DirectoryInfo(Path.GetDirectoryName(Application.ExecutablePath));
            for (int i = 0; i < 4 && up != null; i++, up = up.Parent)
            {
                t.Add(up.FullName);
                try { foreach (DirectoryInfo d in up.GetDirectories()) t.Add(d.FullName); } catch (Exception) { }
            }
            SteamFolders(t);
            foreach (string d in t) if (Patcher.IsGameDir(d)) { game = d; return; }
        }
        void Reload() { try { state = Patcher.Check(game); } catch { state = GameState.Unsupported; } }

        void Hello()
        {
            if (state == GameState.Clean || state == GameState.Old) Say("First time: press any switch", "بار اول، یکی از دکمه‌ها رو بزن", 2);
            else if (state == GameState.Ready) Say("Ready", "آماده‌ست", 1);
            else if (state == GameState.NotFound) Say("Game not found. Press any switch to show me PEAK.exe", "بازی پیدا نشد، یه دکمه رو بزن و جاش رو نشونم بده", 2);
            else NoSupport();
        }
        void NoSupport() { Say("This game version is not supported", "این نسخهٔ بازی پشتیبانی نمی‌شه", 2); }

        bool Prepare(out bool first)
        {
            first = false;
            if (state == GameState.NotFound && !Pick()) return false;
            if (state == GameState.Ready) return true;
            if (state == GameState.Unsupported) { NoSupport(); return false; }
            if (Running() != Run.No) return false;
            Say("Please wait", "صبر کن", 0); Refresh();
            Patcher.Install(game, Program.Resource("PeakYar.Mod.dll"));
            try { File.Delete(Path.Combine(oldDir, "on")); } catch { }
            Reload(); first = true;
            return true;
        }
        // only used when the game is not in a known place
        bool Pick()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "PEAK.exe"; d.Filter = "PEAK.exe|PEAK.exe";
                if (d.ShowDialog(this) != DialogResult.OK) return false;
                string p = Path.GetDirectoryName(d.FileName);
                if (!Patcher.IsGameDir(p)) { Hello(); return false; }
                game = p;
                try { File.WriteAllText(Path.Combine(dir, "game.txt"), p); } catch { }
                Reload(); return true;
            }
        }
        void Change(Action change, string doneEn, string doneFa, bool on)
        {
            if (busy) return;
            Tick(on); Sync(); busy = true; Cursor = Cursors.WaitCursor;
            try
            {
                bool first;
                waiting = null;
                if (!Prepare(out first))
                {
                    if (state != GameState.NotFound && state != GameState.Unsupported) AskClose(delegate { Change(change, doneEn, doneFa, on); });
                    return;
                }
                change(); Save();
                if (first) Say("Done! Now start the game", "آماده‌ست، حالا بازی رو باز کن", 1); else Say(doneEn, doneFa, on ? 1 : 0);
                asked = asked || running; if (!running && !asked) { asked = true; runPage = true; hover = -1; }
            }
            catch (Exception ex) { Explain(ex); Reload(); }
            finally { busy = false; Cursor = Cursors.Default; Invalidate(); }
        }
        void Toggle(int i)
        {
            Sync(); Row r = rows[i]; bool to = state != GameState.Ready || !r.On;
            Change(delegate { r.On = to; }, r.Title.En + (to ? ": ON" : ": OFF"), r.Title.Fa + (to ? " روشن شد" : " خاموش شد"), to);
        }
        void SetSpeed(int v)
        {
            Change(delegate { speed = v; if (v > 1) lastSpeed = v; }, v == 1 ? "Normal speed" : "Speed: " + v + "x",
                v == 1 ? "سرعت معمولی شد" : "سرعت " + (v == 2 ? "دو" : v == 3 ? "سه" : "چهار") + " برابر شد", v > 1);
        }
        bool AllOn { get { if (state != GameState.Ready || speed == 1) return false; foreach (Row r in rows) if (r.InAll && !r.On) return false; return true; } }
        void All()
        {
            Sync(); bool to = !AllOn;
            Change(delegate { foreach (Row r in rows) if (r.InAll) r.On = to; if (!to) Get("fly").On = false; speed = to ? lastSpeed : 1; },
                to ? "Everything is ON" : "Everything is OFF", to ? "همه روشن شدن" : "همه خاموش شدن", to);
        }
        void Undo()
        {
            if (state == GameState.Clean) { Say("The game is already original", "بازی همین الان هم دست‌نخورده‌ست", 0); return; }
            if (state != GameState.Ready && state != GameState.Old) { Hello(); return; }
            if (Running() != Run.No) { AskClose(Undo); return; }
            try { Patcher.Restore(game); Reload(); Say("Original game file is back", "فایل اصلی بازی برگشت سر جاش", 1); }
            catch (Exception ex) { Explain(ex); Reload(); }
            Invalidate();
        }
        void Explain(Exception ex)
        {
            if (ex is NotSupportedException) NoSupport();
            else if (ex is UnauthorizedAccessException) Say("Windows did not allow changing the game file", "ویندوز اجازهٔ تغییر فایل بازی رو نداد", 2);
            else if (ex is FileNotFoundException) Say("Backup file not found", "نسخهٔ پشتیبان پیدا نشد", 2);
            else if (ex is IOException) Say("Game file is busy. Close the game", "فایل بازی مشغوله، بازی رو ببند", 2);
            else Say("Something went wrong, try again", "یه خطا پیش اومد، دوباره امتحان کن", 2);
        }
        void Say(string e, string f, int m) { msg = new Text2(e, f); mood = m; Invalidate(); }

        // ---------- input ----------
        static Rectangle RowRect(int i) { return new Rectangle(WMain.X + 12, WMain.Y + 46 + i * 66, WMain.Width - 24, 60); }
        static Rectangle Dot(int v) { return new Rectangle(WSpeed.X + 16 + (v - 1) * 52, WSpeed.Y + 50, 50, 64); }
        int Hit(Point p)
        {
            Point q = new Point((int)(p.X / k), (int)(p.Y / k));
            if (give) return RCopy.Contains(q) ? 40 : RGo.Contains(q) ? 41 : RGiveX.Contains(q) ? 42 : RNet(0).Contains(q) ? 44 : RNet(1).Contains(q) ? 45 : RNet(2).Contains(q) ? 46 : -1;
            if (runPage) return RRun.Contains(q) ? 50 : RLater.Contains(q) ? 51 : -1;
            if (waiting != null && RStart.Contains(q)) return 52;
            if (waiting == null && CanStart && mood != 2 && RStart.Contains(q)) return 50;
            if (RGive.Contains(q)) return 43;
            if (RClose.Contains(q)) return 30; if (RMin.Contains(q)) return 31; if (RLang.Contains(q)) return 12;
            if (RAll.Contains(q)) return 10; if (RUndo.Contains(q)) return 11;
            for (int v = 1; v <= 4; v++) if (Dot(v).Contains(q)) return 20 + v;
            for (int i = 0; i < rows.Length; i++) if (RowRect(i).Contains(q)) return i;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = Hit(e.Location);
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int h = Hit(e.Location);
            if (h < 0) { try { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } catch { } return; } // drag the window
            if (h >= 31 || h == 12) Tick(h != 41 && h != 42 && h != 51);
            if (h == 50) StartGame(); else if (h == 52) CloseGame(); else if (h == 51) { runPage = false; hover = -1; Invalidate(); }
            else if (h == 40) CopyWallet(); else if (h >= 44 && h <= 46) { net = h - 44; copied = false; Invalidate(); } else if (h == 41 || h == 42) { give = false; hover = -1; Invalidate(); } else if (h == 43) { give = true; copied = false; hover = -1; Invalidate(); }
            else if (h == 30) Close(); else if (h == 31) WindowState = FormWindowState.Minimized;
            else if (h == 12) { Sync(); fa = !fa; try { Save(); } catch (IOException) { } anim.Start(); Invalidate(); }
            else if (h == 10) All(); else if (h == 11) { Tick(false); Undo(); } else if (h > 20) SetSpeed(h - 20); else Toggle(h);
        }

        // ---------- drawing ----------
        static GraphicsPath Round(RectangleF r, float d)
        {
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        static void Box(Graphics g, RectangleF r, float d, Color c, float shadow)
        {
            if (shadow > 0)
                using (GraphicsPath p = Round(new RectangleF(r.X + shadow, r.Y + shadow, r.Width, r.Height), d))
                using (SolidBrush b = new SolidBrush(Ink)) g.FillPath(b, p);
            using (GraphicsPath p = Round(r, d))
            using (SolidBrush b = new SolidBrush(c))
            using (Pen n = new Pen(Ink, 2f)) { g.FillPath(b, p); g.DrawPath(n, p); }
        }
        static void Window(Graphics g, Rectangle r, Color bar)
        {
            Box(g, r, 10, bar, 7);
            Box(g, new RectangleF(r.X + 4, r.Y + 36, r.Width - 8, r.Height - 40), 8, Lav, 0);
        }
        void Write(Graphics g, string s, bool farsi, bool bold, float size, Color c, RectangleF r, StringAlignment al, bool wrap)
        {
            letters.Draw(g, s, (farsi ? 2 : 0) + (bold ? 1 : 0), size, c, r, al, wrap);
        }
        void Say2(Graphics g, Text2 t, bool bold, float size, Color c, RectangleF r, StringAlignment al) { Write(g, fa ? t.Fa : t.En, fa, bold, size, c, r, al, false); }
        const StringAlignment Mid = StringAlignment.Center, Start = StringAlignment.Near;

        static void Paper(Graphics b)
        {
            b.Clear(Purple);
            using (Pen p = new Pen(Grid, 1.4f))
            {
                for (int x = 34; x < W; x += 76) b.DrawLine(p, x, 0, x, H);
                for (int y = 34; y < H; y += 76) b.DrawLine(p, 0, y, W, y);
            }
        }

        void Background(Graphics b)
        {
            Paper(b);
            Window(b, WMain, Blue); Window(b, WFlag, Teal); Window(b, WSpeed, Pink); Window(b, WInfo, Orange);
            Write(b, "PEAKYAR.EXE", false, true, 26, Color.White, new RectangleF(WMain.X + 12, WMain.Y, 300, 36), Start, false);
            // flag
            RectangleF f = new RectangleF(WFlag.X + 49, WFlag.Y + 50, 140, 80);
            using (SolidBrush s = new SolidBrush(Ink)) b.FillRectangle(s, f.X + 5, f.Y + 5, f.Width, f.Height);
            b.InterpolationMode = InterpolationMode.HighQualityBicubic; b.DrawImage(flag, f);
            using (Pen p = new Pen(Ink, 2f)) b.DrawRectangle(p, f.X, f.Y, f.Width, f.Height);
            Write(b, "MADE IN IRAN", false, true, 25, Ink, new RectangleF(WFlag.X, WFlag.Y + 143, WFlag.Width, 34), Mid, false);
            Write(b, "powered by arashbellux  |  Telegram: @TheAr4sh", false, true, 19, Color.White, new RectangleF(0, H - 32, W, 26), Mid, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (back == null)
            {
                back = new Bitmap(ClientSize.Width, ClientSize.Height);
                using (Graphics b = Graphics.FromImage(back)) { Prepare(b); Background(b); }
            }
            Graphics g = e.Graphics;
            if (give) { Prepare(g); Donate(g); return; }
            if (runPage) { Prepare(g); RunPage(g); return; }
            g.DrawImageUnscaled(back, 0, 0); Prepare(g);
            bool ready = state == GameState.Ready;

            foreach (int w in new int[] { 30, 31 })
            {
                Rectangle r = w == 30 ? RClose : RMin; Box(g, r, 6, hover == w ? Pink : Lav, 0);
                using (Pen p = new Pen(Ink, 2.6f))
                    if (w == 30) { g.DrawLine(p, r.X + 7, r.Y + 7, r.Right - 7, r.Bottom - 7); g.DrawLine(p, r.Right - 7, r.Y + 7, r.X + 7, r.Bottom - 7); }
                    else g.DrawLine(p, r.X + 6, r.Bottom - 7, r.Right - 6, r.Bottom - 7);
            }

            for (int i = 0; i < rows.Length; i++)
            {
                Row r = rows[i]; Rectangle c = RowRect(i); bool live = r.On && ready;
                Box(g, c, 8, hover == i ? Color.FromArgb(255, 240, 252) : Color.White, 0);
                // switch
                float sx = fa ? c.X + 14 : c.Right - 78; RectangleF sw = new RectangleF(sx, c.Y + 16, 64, 28);
                Box(g, sw, 27, live ? Pink : Lav2, 0);
                using (SolidBrush b = new SolidBrush(live ? Color.FromArgb(190, 0, 150) : Color.FromArgb(146, 106, 196)))
                    for (int n = 0; n < 3; n++) g.FillEllipse(b, sw.X + 13 + n * 15, sw.Y + 10, 8, 8);
                Box(g, new RectangleF(live ? sw.Right - 27 : sw.X + 1, sw.Y + 1, 26, 26), 25, live ? Color.White : Lav, 0);
                // hotkey
                if (r.Chip.Length > 0)
                {
                    int cw = r.Chip.Length > 3 ? 62 : 36; RectangleF q = new RectangleF(fa ? c.X + 92 : c.Right - 92 - cw, c.Y + 18, cw, 24);
                    Box(g, q, 6, Lav, 2); Write(g, r.Chip, false, true, 19, Ink, q, Mid, false);
                }
                RectangleF t = fa ? new RectangleF(c.X + 130, c.Y + 4, c.Width - 142, 30) : new RectangleF(c.X + 12, c.Y + 5, 300, 30);
                Say2(g, r.Title, true, fa ? 24 : 25, Ink, t, Start);
                t.Y += 26; t.Height = 26; if (fa) { t.X -= 40; t.Width += 40; } else t.Width += 30;
                Say2(g, r.Sub, false, 18, Soft, t, Start);
            }

            // speed
            Say2(g, new Text2("SPEED", "سرعت"), true, 25, Color.White, new RectangleF(WSpeed.X + 10, WSpeed.Y, WSpeed.Width - 20, 36), Start);
            if (speedKey) { RectangleF q = new RectangleF(fa ? WSpeed.X + 12 : WSpeed.Right - 54, WSpeed.Y + 6, 42, 23); Box(g, q, 6, Lav, 0); Write(g, "F10", false, true, 18, Ink, q, Mid, false); }
            RectangleF track = new RectangleF(WSpeed.X + 18, WSpeed.Y + 54, WSpeed.Width - 36, 30); Box(g, track, 29, Lav2, 0);
            int cur = ready ? speed : 1;
            for (int v = 1; v <= 4; v++)
            {
                Rectangle d = Dot(v); float cx = d.X + d.Width / 2f;
                if (v == cur) Box(g, new RectangleF(cx - 15, track.Y, 30, 30), 29, Pink, 0);
                else using (SolidBrush b = new SolidBrush(hover == 20 + v ? Pink : Color.FromArgb(110, 70, 160))) g.FillEllipse(b, cx - 6, track.Y + 9, 12, 12);
                Write(g, v + "x", false, true, 21, v == cur ? Color.FromArgb(200, 0, 150) : Ink, new RectangleF(d.X, track.Bottom + 3, d.Width, 24), Mid, false);
            }

            // message
            Say2(g, mood == 2 ? new Text2("WARNING", "توجه") : new Text2("STATUS", "وضعیت"), true, 25, Ink, new RectangleF(WInfo.X + 10, WInfo.Y, WInfo.Width - 20, 36), Start);
            Color mc = mood == 2 ? Color.FromArgb(200, 0, 110) : mood == 1 ? Color.FromArgb(0, 116, 116) : Ink;
            if (waiting != null || (CanStart && mood != 2))
            {
                Write(g, fa ? msg.Fa : msg.En, fa, true, 19, mc, new RectangleF(WInfo.X + 8, WInfo.Y + 42, WInfo.Width - 16, 34), Mid, false);
                Box(g, RStart, 8, hover == 50 || hover == 52 ? Orange : waiting != null ? Pink : Teal, 3); Say2(g, waiting != null ? new Text2("CLOSE THE GAME", "بستن بازی") : new Text2("START GAME", "اجرای بازی"), true, 23, Color.White, RStart, Mid);
            }
            else Write(g, fa ? msg.Fa : msg.En, fa, true, 22, mc, new RectangleF(WInfo.X + 12, WInfo.Y + 40, WInfo.Width - 24, WInfo.Height - 46), Mid, true);

            // buttons
            Box(g, RAll, 8, hover == 10 ? Pink : Teal, 3); Say2(g, AllOn ? new Text2("ALL OFF", "همه خاموش") : new Text2("ALL ON", "همه روشن"), true, 23, Color.White, RAll, Mid);
            Box(g, RUndo, 8, hover == 11 ? Orange : Color.White, 3); Say2(g, new Text2("RESTORE GAME", "برگشت بازی به حالت اصلی"), true, 21, Ink, RUndo, Mid);

            Language(g);

            Box(g, RGive, 6, hover == 43 ? Orange : Lav, 0); Heart(g, RGive.X + (fa ? 98 : 18), RGive.Y + 12, 9, Pink);
            Say2(g, new Text2("DONATE", "حمایت"), true, 19, Ink, new RectangleF(RGive.X + (fa ? 4 : 30), RGive.Y, 84, 24), Mid);
        }

        // sliding EN / FA button with a slanted divider
        void Language(Graphics g)
        {
            RectangleF r = RLang; float mid = r.X + r.Width / 2f, s = 14f, t = slide * slide * (3 - 2 * slide);
            Box(g, r, 10, Color.White, 6);
            float lt = r.X + (mid + s - r.X) * t, lb = r.X + (mid - s - r.X) * t, rt = mid + s + (r.Right - mid - s) * t, rb = mid - s + (r.Right - mid + s) * t;
            GraphicsState keep = g.Save();
            using (GraphicsPath clip = Round(r, 10))
            using (SolidBrush b = new SolidBrush(Pink))
            using (Pen p = new Pen(Ink, 2.4f))
            {
                g.SetClip(clip, CombineMode.Intersect);
                g.FillPolygon(b, new PointF[] { new PointF(lt, r.Y), new PointF(rt, r.Y), new PointF(rb, r.Bottom), new PointF(lb, r.Bottom) });
                g.DrawLine(p, lt, r.Y, lb, r.Bottom); g.DrawLine(p, rt, r.Y, rb, r.Bottom);
            }
            g.Restore(keep);
            using (GraphicsPath o = Round(r, 10)) using (Pen p = new Pen(Ink, 2.4f)) g.DrawPath(p, o);
            Write(g, "EN", false, true, 34, slide < 0.5f ? Color.White : Ink, new RectangleF(r.X, r.Y, r.Width / 2 - 6, r.Height), Mid, false);
            Color fc = slide < 0.5f ? Ink : Color.White;
            Write(g, "FA", false, true, 28, fc, new RectangleF(mid + 8, r.Y + 1, r.Width / 2 - 8, 30), Mid, false);
            Write(g, "فارسی", true, true, 20, fc, new RectangleF(mid + 2, r.Y + 26, r.Width / 2 - 8, 26), Mid, false);
        }

        void Prepare(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.ScaleTransform(k, k); }

        static Icon MakeIcon()
        {
            using (Bitmap b = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(b))
                using (SolidBrush p = new SolidBrush(Purple)) using (SolidBrush m = new SolidBrush(Pink)) using (SolidBrush i = new SolidBrush(Ink))
                {
                    g.FillRectangle(i, 0, 0, 32, 32); g.FillRectangle(p, 2, 2, 28, 28);
                    g.FillPolygon(m, new Point[] { new Point(4, 27), new Point(13, 8), new Point(18, 16), new Point(21, 12), new Point(28, 27) });
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }
    }
}
