// PeakYar - the window that Insert opens inside the game (drawing only).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace PeakYar
{
    public class Panel
    {
        public class Entry { public int Id; public string Name, Code; public Texture Icon; }

        public Func<string, int> Get; public Action<string, int> Set; public Action<Entry, bool> Spawn; public Action Close;
        public List<Entry> All; public bool Usable;

        static readonly string[] Keys = { "stamina", "god", "fly", "third", "items", "unlock", "host" };
        static readonly string[] Hot = { "F8", "F9", "F", "F11", "", "", "" };
        readonly List<Entry> shown = new List<Entry>();
        string search = "", applied = null, note = ""; float noteUntil; bool toHand, focus;
        Vector2 scroll;
        Texture2D atlas; readonly Dictionary<string, Rect> labels = new Dictionary<string, Rect>();
        GUIStyle sShadow, sPanel, sBar, sBar2, sCard, sTile, sBtn, sTeal, sOn, sOff, sKnob, sDot, sDotOn, sField, sText, sSmall, sNone;
        static readonly Color Ink = new Color(0.09f, 0.06f, 0.13f), Soft = new Color(0.38f, 0.26f, 0.51f), White = new Color(1f, 1f, 1f);

        public void Opened() { focus = true; applied = null; }
        public void Note(string s) { note = s; noteUntil = Time.unscaledTime + 2.5f; }

        public void Draw()
        {
            if (sPanel == null) Styles();
            bool fa = Get("farsi") == 1;
            float s = Mathf.Max(0.5f, Screen.height / 1080f), sw = Screen.width / s;
            Matrix4x4 old = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Mathf.Min(1480f, sw - 40f), h = 850f, x = (sw - w) / 2f, y = (1080f - h) / 2f;
            Options(new Rect(x, y, 400f, h), fa);
            Entry pick = Items(new Rect(x + 424f, y, w - 424f, h), fa);
            GUI.matrix = old;
            if (pick != null) Spawn(pick, toHand);
        }

        static void Window(Rect r, GUIStyle bar, GUIStyle shadow, GUIStyle body)
        {
            GUI.Box(new Rect(r.x + 10, r.y + 10, r.width, r.height), GUIContent.none, shadow);
            GUI.Box(r, GUIContent.none, body);
            GUI.Box(new Rect(r.x, r.y, r.width, 70), GUIContent.none, bar);
        }

        void Options(Rect r, bool fa)
        {
            Window(r, sBar2, sShadow, sPanel);
            Label("options", fa, new Rect(r.x + 22, r.y, r.width - 44, 70), fa ? 1 : -1, White);
            if (GUI.Button(new Rect(fa ? r.x + 18 : r.xMax - 98, r.y + 14, 80, 42), GUIContent.none, sBtn)) Set("farsi", fa ? 0 : 1);
            Label("lang", fa, new Rect(fa ? r.x + 18 : r.xMax - 98, r.y + 14, 80, 42), 0, Ink);

            for (int i = 0; i < Keys.Length; i++)
            {
                Rect c = new Rect(r.x + 18, r.y + 88 + i * 82, r.width - 36, 72);
                bool on = Get(Keys[i]) == 1;
                if (GUI.Button(c, GUIContent.none, sCard)) Set(Keys[i], on ? 0 : 1);
                Rect k = new Rect(fa ? c.x + 14 : c.xMax - 82, c.y + 20, 68, 32);
                GUI.Box(k, GUIContent.none, on ? sOn : sOff);
                GUI.Box(new Rect(on ? k.xMax - 32 : k.x, k.y, 32, 32), GUIContent.none, sKnob);
                Rect t = new Rect(fa ? c.x + 92 : c.x + 16, c.y, c.width - 108, c.height);
                string hot = Hot[i] == "F" ? (Get("flykey") > 0 ? "F" + Get("flykey") : "") : Hot[i];
                if (hot.Length > 0) { t.height = 46; GUI.Label(new Rect(t.x, c.y + 42, t.width, 22), hot, fa ? sSmallRight : sSmallLeft); }
                Label(Keys[i], fa, t, fa ? 1 : -1, Ink);
            }

            Rect b = new Rect(r.x + 18, r.y + 88 + Keys.Length * 82, r.width - 36, 150);
            GUI.Box(b, GUIContent.none, sPanel);
            Label("speed", fa, new Rect(b.x + 16, b.y + 8, b.width - 32, 42), fa ? 1 : -1, Ink);
            int speed = Get("speed"); float step = (b.width - 32) / 4f;
            GUI.Box(new Rect(b.x + 16, b.y + 58, b.width - 32, 36), GUIContent.none, sOff);
            for (int v = 1; v <= 4; v++)
            {
                Rect c = new Rect(b.x + 16 + (v - 1) * step, b.y + 52, step, 90);
                if (GUI.Button(c, GUIContent.none, sNone)) Set("speed", v);
                float cx = c.x + step / 2f, d = v == speed ? 36 : 14;
                GUI.Box(new Rect(cx - d / 2, b.y + 76 - d / 2, d, d), GUIContent.none, v == speed ? sDotOn : sDot);
                GUI.Label(new Rect(c.x, b.y + 102, step, 32), v + "x", sText);
            }
        }

        Entry Items(Rect r, bool fa)
        {
            Window(r, sBar, sShadow, sPanel);
            Label("list", fa, new Rect(r.x + 22, r.y, 190, 70), fa ? 1 : -1, White);
            if (GUI.Button(new Rect(r.xMax - 64, r.y + 14, 44, 42), "X", sBtn)) Close();

            string stop = !Usable ? "needhost" : Get("items") != 1 ? "off" : null;
            if (stop != null) { Label(stop, fa, new Rect(r.x, r.y + 70, r.width, r.height - 70), 0, Soft); return null; }

            Rect f = new Rect(r.x + 226, r.y + 12, r.width - 226 - 384, 46);
            GUI.SetNextControlName("peakyar_search");
            search = GUI.TextField(f, search, 40, sField);
            if (search.Length == 0) Label("search", fa, new Rect(f.x + 16, f.y, f.width - 32, f.height), -1, Soft);
            if (focus && Event.current.type == EventType.Repaint) { GUI.FocusControl("peakyar_search"); focus = false; }
            Rect g = new Rect(r.xMax - 368, r.y + 12, 288, 46);
            if (GUI.Button(g, GUIContent.none, toHand ? sTeal : sBtn)) toHand = !toHand;
            Label(toHand ? "hand" : "front", fa, g, 0, toHand ? White : Ink);

            if (All == null) return null;
            if (applied != search)
            {
                applied = search; shown.Clear(); scroll = Vector2.zero;
                foreach (Entry e in All)
                    if (search.Length == 0 || e.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                        || e.Code.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) shown.Add(e);
            }
            const float T = 150f, G = 14f;
            Rect view = new Rect(r.x + 24, r.y + 88, r.width - 38, r.height - 146);
            int cols = Mathf.Max(1, Mathf.FloorToInt((view.width - 20 + G) / (T + G))), rows = (shown.Count + cols - 1) / cols;
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, view.width - 20, rows * (T + G)));
            Entry pick = null;
            for (int i = 0; i < shown.Count; i++)
            {
                Rect c = new Rect(i % cols * (T + G), i / cols * (T + G), T, T);
                if (c.yMax < scroll.y || c.y > scroll.y + view.height) continue;
                if (GUI.Button(c, GUIContent.none, sTile)) pick = shown[i];
                if (shown[i].Icon != null) GUI.DrawTexture(new Rect(c.x + 32, c.y + 10, 86, 86), shown[i].Icon, ScaleMode.ScaleToFit, true);
                GUI.Label(new Rect(c.x + 6, c.y + 98, T - 12, 46), shown[i].Name, sSmall);
            }
            GUI.EndScrollView();
            if (shown.Count == 0) Label("none", fa, view, 0, Soft);
            Rect n = new Rect(r.x + 24, r.yMax - 52, r.width - 48, 44);
            if (Time.unscaledTime < noteUntil) GUI.Label(n, note, sText); else Label("hint", fa, n, 0, Soft);
            return pick;
        }

        // ---------- ready-made labels (English + Persian pixel lettering) ----------
        void Label(string key, bool fa, Rect r, int align, Color c)
        {
            Rect a;
            if (atlas == null || !labels.TryGetValue(key + (fa ? ".fa" : ".en"), out a)) return;
            float w = a.width / 2f, h = a.height / 2f, k = Mathf.Min(1f, r.width / w); w *= k; h *= k;
            float x = align < 0 ? r.x : align > 0 ? r.xMax - w : r.x + (r.width - w) / 2f;
            Color old = GUI.color; GUI.color = c;
            GUI.DrawTextureWithTexCoords(new Rect(x, r.y + (r.height - h) / 2f, w, h), atlas,
                new Rect(a.x / atlas.width, 1f - a.yMax / atlas.height, a.width / atlas.width, a.height / atlas.height), true);
            GUI.color = old;
        }

        void LoadLabels()
        {
            using (Stream z = Assembly.GetExecutingAssembly().GetManifestResourceStream("atlas.bin"))
            using (GZipStream u = new GZipStream(z, CompressionMode.Decompress))
            using (BinaryReader b = new BinaryReader(u))
            {
                int w = b.ReadInt32(), h = b.ReadInt32();
                for (int n = b.ReadInt32(); n > 0; n--)
                {
                    string k = Encoding.UTF8.GetString(b.ReadBytes(b.ReadByte()));
                    float x = b.ReadInt16(), y = b.ReadInt16(), cw = b.ReadInt16(), ch = b.ReadInt16();
                    labels[k] = new Rect(x, y, cw, ch);
                }
                Color32[] px = new Color32[w * h];
                for (int y = h - 1; y >= 0; y--)
                {
                    byte[] row = b.ReadBytes(w);
                    for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, row[x]);
                }
                Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.hideFlags = HideFlags.HideAndDontSave; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
                t.SetPixels32(px); t.Apply(); atlas = t;
            }
        }

        // ---------- look ----------
        GUIStyle sSmallLeft, sSmallRight;

        static Texture2D Tex(int n)
        {
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.hideFlags = HideFlags.HideAndDontSave; t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }
        static Texture2D Flat(Color fill, Color light)
        {
            const int N = 16; Texture2D t = Tex(N); t.filterMode = FilterMode.Point;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int ex = Math.Min(x, N - 1 - x), ey = Math.Min(y, N - 1 - y);
                    t.SetPixel(x, y, ex + ey < 2 ? new Color(0, 0, 0, 0) : ex < 2 || ey < 2 || ex + ey < 5 ? Ink : y >= N - 4 ? light : fill);
                }
            t.Apply(); return t;
        }
        static Texture2D Disc(Color fill) // round, used for knobs and as the ends of the sliders
        {
            const int N = 64; Texture2D t = Tex(N); t.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = 31.5f - Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
                    Color c = Color.Lerp(Ink, fill, Mathf.Clamp01(d - 3.5f)); c.a = Mathf.Clamp01(d + 0.5f); t.SetPixel(x, y, c);
                }
            t.Apply(); return t;
        }
        static Texture2D Pill(Color fill, int h) // drawn at its real height, so the round ends stay round
        {
            Texture2D t = Tex(h); t.filterMode = FilterMode.Bilinear; float m = (h - 1) / 2f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < h; x++)
                {
                    float d = m - Mathf.Sqrt((x - m) * (x - m) + (y - m) * (y - m));
                    Color c = Color.Lerp(Ink, fill, Mathf.Clamp01(d - 1.5f)); c.a = Mathf.Clamp01(d + 0.5f); t.SetPixel(x, y, c);
                }
            t.Apply(); return t;
        }
        static GUIStyle Make(Texture2D n, Texture2D h, int size, Color text, int border, TextAnchor at)
        {
            GUIStyle g = new GUIStyle();
            g.border = new RectOffset(border, border, border, border);
            g.normal.background = n; g.hover.background = h; g.active.background = h; g.focused.background = h;
            g.normal.textColor = g.hover.textColor = g.active.textColor = g.focused.textColor = text;
            g.fontSize = size; g.alignment = at;
            return g;
        }

        void Styles()
        {
            Color lav = new Color(0.9f, 0.8f, 1f), lav2 = new Color(0.74f, 0.59f, 0.91f), pink = new Color(1f, 0.12f, 0.82f), teal = new Color(0f, 0.66f, 0.66f);
            TextAnchor mid = TextAnchor.MiddleCenter;
            Texture2D white = Flat(White, White), hot = Flat(new Color(1f, 0.72f, 0.25f), new Color(1f, 0.85f, 0.5f)), soft = Flat(new Color(1f, 0.93f, 0.99f), White);
            sShadow = Make(Flat(Ink, Ink), null, 20, Ink, 5, mid);
            sBar = Make(Flat(pink, new Color(1f, 0.55f, 0.92f)), null, 20, Ink, 5, mid);
            sBar2 = Make(Flat(new Color(0.33f, 0.2f, 0.98f), new Color(0.55f, 0.45f, 1f)), null, 20, Ink, 5, mid);
            sCard = Make(white, soft, 20, Ink, 5, mid); sTile = Make(white, hot, 16, Ink, 5, mid);
            sBtn = Make(Flat(lav, White), hot, 22, Ink, 5, mid); sBtn.fontStyle = FontStyle.Bold;
            sTeal = Make(Flat(teal, new Color(0.45f, 0.88f, 0.88f)), hot, 20, White, 5, mid);
            Texture2D pOn = Pill(pink, 34), pOff = Pill(lav2, 34);
            sOn = Make(pOn, pOn, 10, Ink, 16, mid); sOff = Make(pOff, pOff, 10, Ink, 16, mid);
            Texture2D knob = Disc(White), dot = Disc(new Color(0.43f, 0.27f, 0.63f)), dotOn = Disc(pink);
            sKnob = Make(knob, knob, 10, Ink, 0, mid); sDot = Make(dot, dot, 10, Ink, 0, mid); sDotOn = Make(dotOn, dotOn, 10, Ink, 0, mid);
            sField = Make(white, white, 22, Ink, 5, TextAnchor.MiddleLeft); sField.padding = new RectOffset(16, 16, 0, 0); sField.clipping = TextClipping.Clip;
            sText = Make(null, null, 22, Ink, 0, mid); sText.fontStyle = FontStyle.Bold;
            sSmall = Make(null, null, 16, Ink, 0, mid); sSmall.wordWrap = true; sSmall.clipping = TextClipping.Clip;
            sSmallLeft = Make(null, null, 16, Soft, 0, TextAnchor.MiddleLeft); sSmallRight = Make(null, null, 16, Soft, 0, TextAnchor.MiddleRight);
            sNone = Make(null, null, 10, Ink, 0, mid);
            try { LoadLabels(); } catch (Exception e) { Debug.LogWarning("PeakYar labels: " + e.Message); }
            sPanel = Make(Flat(lav, lav), null, 20, Ink, 5, mid);
        }
    }
}
