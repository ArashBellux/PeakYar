// PeakYar - the part that runs inside the game. Works only in offline solo mode, or (if switched on)
// in a room that YOU created and still host. Never in other people's rooms.
// No network code. Reads one small settings file written by PeakYar.exe.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Zorro.Core;

[assembly: AssemblyVersion("2.0.0.0")]

namespace PeakYar
{
    public static class Mod
    {
        static bool stamina, god, third, items, unlock, host, fly, farsi, firstRead = true;
        static float speed = 1f; static int flyKey = 7;
        static int nextRead;
        static bool readOnce;
        static DateTime stamp;
        static string file;

        // ---------- settings ----------
        static void Refresh()
        {
            int now = Environment.TickCount;
            if (readOnce && now - nextRead < 0) return;
            readOnce = true; nextRead = now + 250;
            try
            {
                if (file == null) file = Path.Combine(Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), "PeakYar"), "settings.txt");
                if (!File.Exists(file)) { stamina = god = third = items = unlock = host = fly = false; speed = 1f; return; }
                DateTime t = File.GetLastWriteTimeUtc(file);
                if (t == stamp) return;
                string[] lines = File.ReadAllLines(file);
                stamp = t;
                foreach (string line in lines)
                {
                    string[] p = line.Split('=');
                    if (p.Length != 2) continue;
                    int v; if (!int.TryParse(p[1].Trim(), out v)) continue;
                    Apply(p[0].Trim(), v);
                }
                if (firstRead) { firstRead = false; if (fly) Set("fly", 0); } // never start the game already flying
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static bool Allowed { get { Refresh(); return PhotonNetwork.OfflineMode || (host && MyRoom); } }
        // online: my own room only. Actor 1 = the player who created the room, so becoming
        // host later in somebody else's room does not count.
        static bool MyRoom
        {
            get
            {
                return PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient
                    && PhotonNetwork.LocalPlayer != null && PhotonNetwork.LocalPlayer.ActorNumber == 1;
            }
        }
        // the panel itself may be opened in my own room to switch "host" on; it never opens as a guest
        internal static bool PanelAllowed { get { Refresh(); return PhotonNetwork.OfflineMode || MyRoom; } }
        internal static bool Usable { get { return Allowed; } }

        internal static int Get(string key)
        {
            switch (key)
            {
                case "stamina": return stamina ? 1 : 0; case "god": return god ? 1 : 0; case "fly": return fly ? 1 : 0;
                case "third": return third ? 1 : 0; case "items": return items ? 1 : 0; case "unlock": return unlock ? 1 : 0;
                case "host": return host ? 1 : 0; case "speed": return (int)speed; case "farsi": return farsi ? 1 : 0; case "flykey": return flyKey;
            }
            return 0;
        }
        static void Apply(string key, int v)
        {
            switch (key)
            {
                case "stamina": stamina = v == 1; break;
                case "god": god = v == 1; break;
                case "fly": fly = v == 1; break;
                case "third": third = v == 1; break;
                case "items": items = v == 1; break;
                case "unlock": unlock = v == 1; break;
                case "host": host = v == 1; break;
                case "farsi": farsi = v == 1; break;
                case "flykey": flyKey = v; break;
                case "speed": speed = Math.Max(1, Math.Min(4, v)); break;
            }
        }
        // a switch was changed inside the game: remember it in the same file PeakYar.exe uses
        internal static void Set(string key, int v)
        {
            Apply(key, v);
            try
            {
                List<string> l = new List<string>(File.Exists(file) ? File.ReadAllLines(file) : new string[0]);
                Put(l, key, v); if (key == "speed" && v > 1) Put(l, "lastspeed", v);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file, l.ToArray());
                stamp = File.GetLastWriteTimeUtc(file);
            }
            catch (Exception e) { Log(e); }
        }
        static void Put(List<string> l, string key, int v)
        {
            int i = l.FindIndex(delegate(string x) { return x.StartsWith(key + "="); });
            if (i < 0) l.Add(key + "=" + v); else l[i] = key + "=" + v;
        }

        static bool Me(Character c) { return (object)c != null && c.IsLocal && Allowed; }
        static bool ThirdOn { get { return Allowed && third; } }
        internal static bool ItemsOn { get { return Allowed && items; } }
        internal static bool UnlockOn { get { return Allowed && unlock; } }

        // ---------- called from the game code ----------
        public static bool Stamina(Character c)
        {
            if (!Me(c) || !stamina) return false;
            c.AddStamina(1f);
            return true;
        }

        public static bool God(Character c) { return Me(c) && god; }

        // death/pass-out messages may only be ignored when nobody else is in the game,
        // otherwise friends would see a different state than you do
        public static bool GodSolo(Character c) { return God(c) && PhotonNetwork.OfflineMode; }

        public static float Status(Character c, float amount) { return amount > 0f && God(c) ? 0f : amount; }

        public static float Speed(float value, Character c) { return Me(c) && speed > 1f ? value * speed : value; }

        // Shift while climbing = a leap. The slide slows down by itself, so to leap 2/3/4 times as FAR
        // the starting push only has to grow this much:
        static readonly float[] Leap = { 1f, 1f, 1.56f, 2.05f, 2.5f };
        public static float Lunge(float value, Character c)
        {
            if (!Me(c) || speed <= 1f) return value;
            float v = value * Leap[(int)speed];
            return c.input.movementInput.y < -0.3f ? Mathf.Min(v, 14f) : v; // a faster leap DOWN would hurt on landing
        }

        // ---------- flying ----------
        static bool flew; static Vector3 flyVel;
        const float FlySpeed = 9f;

        static bool Flying(Character c)
        {
            return Me(c) && fly && c.data != null && !c.data.dead && !c.data.passedOut && !c.data.fullyPassedOut
                && !c.data.isCarried && !c.data.isClimbingAnything && c.data.currentClimbHandle == null;
        }
        public static float Walk(float value, Character c) { return Flying(c) ? 0f : Speed(value, c); }
        public static Vector3 Gravity(Vector3 value, Character c) { return Flying(c) ? Vector3.zero : value; }

        public static void FlyTick(Character c)
        {
            try
            {
                if (!Me(c)) return;
                if (!fly) { flew = false; return; }
                if (!flew) { flew = true; flyVel = Vector3.zero; if (c.data.isClimbingAnything) c.refs.climbing.StopAnyClimbing(); }
                if (!Flying(c)) { flyVel = Vector3.zero; return; } // holding a wall or rope works as usual
                List<Bodypart> parts = c.refs.ragdoll.partList;
                if (parts == null || parts.Count == 0) return;

                Vector2 m = c.input.movementInput;
                Vector3 want = c.data.lookDirection * m.y + c.data.lookDirection_Right * m.x;
                if (c.input.jumpIsPressed) want += Vector3.up;
                if (c.input.crouchIsPressed) want -= Vector3.up;
                want = Vector3.ClampMagnitude(want, 1f) * (FlySpeed * Mathf.Max(1f, speed));

                // do not fly through the mountain: slide along it
                for (int i = 0; i < 2 && want.sqrMagnitude > 0.01f; i++)
                {
                    Vector3 from = c.Center, step = want.normalized * (0.9f + want.magnitude * 0.05f);
                    RaycastHit hit = HelperFunctions.LineCheck(from, from + step, HelperFunctions.LayerType.TerrainMap, 0.3f);
                    if (hit.transform == null) break;
                    if (Vector3.Dot(want, hit.normal) < 0f) want = Vector3.ProjectOnPlane(want, hit.normal);
                    if (i == 1) want = Vector3.zero;
                    flyVel = Vector3.ProjectOnPlane(flyVel, hit.normal);
                }
                flyVel = Vector3.Lerp(flyVel, want, 0.14f);

                Vector3 avg = Vector3.zero; int n = 0;
                foreach (Bodypart b in parts) if (b != null && b.Rig != null && !b.Rig.isKinematic) { avg += b.Rig.linearVelocity; n++; }
                if (n == 0) return;
                Vector3 add = flyVel / Mathf.Max(0.3f, c.refs.movement.drag) - avg / n;
                foreach (Bodypart b in parts) if (b != null && b.Rig != null && !b.Rig.isKinematic) b.Rig.linearVelocity += add;
                Item held = c.data.currentItem;
                if (held != null && held.rig != null && !held.rig.isKinematic) held.rig.linearVelocity += add;
                c.data.sinceGrounded = 0f; // no falling, so no fall damage when you stop
            }
            catch (Exception e) { Log(e); }
        }

        public static bool HideBody(bool isLocal) { return isLocal && !ThirdOn; }

        public static bool PanelOpen() { return Helper.Open; }

        internal static void ClearStatuses()
        {
            Character c = Character.localCharacter;
            if (c == null || !God(c) || c.refs == null || c.refs.afflictions == null) return;
            CharacterAfflictions a = c.refs.afflictions;
            if (a.currentStatuses == null) return;
            for (int i = 0; i < a.currentStatuses.Length; i++)
                if (a.currentStatuses[i] > 0f) a.SetStatus((CharacterAfflictions.STATUSTYPE)i, 0f, true);
        }

        // ---------- third person: the camera is moved only while the picture is drawn, ----------
        // ---------- so grabbing, climbing and picking things up still aim from the head ----------
        static Camera cam; static Transform camT;
        static int tickFrame = -1;
        static bool moved, subscribed, bodyShown;
        static Vector3 savedPos; static Quaternion savedRot;
        static float dist = 1f, aim = 20f;
        const float Back = 3.4f, Up = 0.7f;

        public static void CameraTick(MainCameraMovement m)
        {
            try
            {
                Helper.Ensure();
                if (cam == null) { cam = m.GetComponent<Camera>(); camT = m.transform; moved = false; }
                PutBack();
                bool on = ThirdOn;
                if (on != bodyShown) { bodyShown = on; ShowExtras(on); }
                if (!on) return;
                if (!subscribed)
                {
                    subscribed = true;
                    RenderPipelineManager.beginCameraRendering += Begin;
                    RenderPipelineManager.endCameraRendering += End;
                }
                tickFrame = Time.frameCount;
            }
            catch (Exception e) { Log(e); }
        }

        static void Begin(ScriptableRenderContext ctx, Camera c)
        {
            if (moved || tickFrame != Time.frameCount || (object)c != (object)cam) return;
            try
            {
                Vector3 head = camT.position, fwd = camT.forward;
                Vector3 want = head - fwd * Back + Vector3.up * Up, dir = want - head;
                float full = dir.magnitude, dt = Time.unscaledDeltaTime * 6f;
                RaycastHit hit = HelperFunctions.LineCheck(head, want, HelperFunctions.LayerType.TerrainMap, 0.2f);
                float free = hit.transform != null ? Mathf.Max(hit.distance - 0.05f, 0.1f) : full;
                dist = free < dist ? free : Mathf.Lerp(dist, free, dt);
                RaycastHit look = HelperFunctions.LineCheck(head, head + fwd * 30f, HelperFunctions.LayerType.TerrainMap);
                aim = Mathf.Lerp(aim, look.transform != null ? Mathf.Max(look.distance, 1.5f) : 30f, dt);

                savedPos = head; savedRot = camT.rotation; moved = true;
                Vector3 pos = head + dir / full * dist;
                camT.position = pos;
                camT.rotation = Quaternion.LookRotation(head + fwd * aim - pos, savedRot * Vector3.up);
            }
            catch (Exception e) { PutBack(); Log(e); }
        }

        static void End(ScriptableRenderContext ctx, Camera c) { if ((object)c == (object)cam) PutBack(); }

        static void PutBack()
        {
            if (!moved) return;
            moved = false;
            if (camT != null) { camT.position = savedPos; camT.rotation = savedRot; }
        }

        static void ShowExtras(bool show)
        {
            Character c = Character.localCharacter;
            if (c == null) return;
            foreach (LocalPlayerRenderer r in c.GetComponentsInChildren<LocalPlayerRenderer>(true))
            {
                MeshRenderer mr = r.GetComponent<MeshRenderer>();
                if (mr != null) mr.shadowCastingMode = show ? ShadowCastingMode.On : r.renderMode;
            }
        }

        static int logged;
        internal static void Log(Exception e) { if (logged++ < 5) Debug.LogWarning("PeakYar: " + e); }
    }

    // ---------- in-game helper object: Insert panel + outfits ----------
    public class Helper : MonoBehaviour
    {
        internal static bool Open;
        static Helper self;
        readonly Panel panel = new Panel();
        List<Item> prefabs;

        internal static void Ensure()
        {
            if (self != null) return;
            GameObject g = new GameObject("PeakYar");
            DontDestroyOnLoad(g);
            self = g.AddComponent<Helper>();
            self.panel.Get = Mod.Get; self.panel.Set = Mod.Set; self.panel.Spawn = self.Spawn; self.panel.Close = delegate { Open = false; };
        }

        void Update()
        {
            try { Mod.ClearStatuses(); } catch (Exception e) { Mod.Log(e); }
            try
            {
                if (PassportManager.instance != null) PassportManager.instance.testUnlockAll = Mod.UnlockOn;
                if (Character.localCharacter == null || !Mod.PanelAllowed) { Open = false; return; }
                Keyboard k = Keyboard.current;
                if (k != null && k.insertKey.wasPressedThisFrame)
                {
                    Open = !Open;
                    if (Open) { panel.Opened(); if (prefabs == null) Load(); }
                }
                panel.Usable = Mod.Usable;
            }
            catch (Exception e) { Mod.Log(e); }
        }

        void Load()
        {
            List<Panel.Entry> all = new List<Panel.Entry>(); prefabs = new List<Item>();
            HashSet<string> used = new HashSet<string>();
            foreach (Item it in SingletonAsset<ItemDatabase>.Instance.Objects)
            {
                if (it == null || it.UIData == null) continue;
                string n = null;
                try { n = it.GetName(); } catch { }
                if (string.IsNullOrEmpty(n) || n.StartsWith("LOC") || !used.Add(n)) n = it.name;
                used.Add(n);
                Texture icon = null;
                try { icon = it.UIData.GetIcon(); } catch { }
                all.Add(new Panel.Entry { Id = prefabs.Count, Name = n, Code = it.name, Icon = icon });
                prefabs.Add(it);
            }
            all.Sort(delegate(Panel.Entry a, Panel.Entry b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            panel.All = all;
        }

        void Spawn(Panel.Entry e, bool toHand)
        {
            try
            {
                if (!Mod.ItemsOn) return;
                Transform t = MainCamera.instance.transform;
                Vector3 from = t.position, to = from + t.forward * 1.6f;
                RaycastHit hit = HelperFunctions.LineCheck(from, to, HelperFunctions.LayerType.TerrainMap);
                Vector3 p = hit.transform != null ? hit.point + hit.normal * 0.35f : to;
                GameObject g = PhotonNetwork.Instantiate("0_Items/" + prefabs[e.Id].name, p, Quaternion.identity, 0);
                if (g == null) { panel.Note("Can't spawn " + e.Name); return; }
                if (toHand) g.GetComponent<Item>().RequestPickup(Character.localCharacter.GetComponent<PhotonView>());
                panel.Note("Spawned: " + e.Name);
            }
            catch (Exception x) { panel.Note("Can't spawn " + e.Name); Mod.Log(x); }
        }

        void OnGUI()
        {
            if (!Open) return;
            try { panel.Draw(); } catch (ExitGUIException) { throw; } catch (Exception e) { Mod.Log(e); Open = false; }
        }
    }
}
