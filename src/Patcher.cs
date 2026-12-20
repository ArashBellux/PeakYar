// PeakYar - installer part. Adds small calls to PeakYar.Mod.dll at a few places in the
// game code (Assembly-CSharp.dll). The original file is backed up and can be restored.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PeakYar
{
    public enum GameState { NotFound, Clean, Ready, Old, Unsupported }

    public static class Patcher
    {
        const string BackupExt = ".original", ModFile = "PeakYar.Mod.dll";
        const string Any = "StaminaYar", Mark = "StaminaYar/PeakYar 2.3"; // "StaminaYar" = also recognised by the older app

        public static string DllPath(string dir) { return Path.Combine(dir, "PEAK_Data", "Managed", "Assembly-CSharp.dll"); }

        public static bool IsGameDir(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "PEAK.exe")) && File.Exists(DllPath(dir));
        }

        static ModuleDefinition Open(string dll)
        {
            DefaultAssemblyResolver res = new DefaultAssemblyResolver();
            res.AddSearchDirectory(Path.GetDirectoryName(dll));
            return ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = res, InMemory = true });
        }

        static MethodDefinition Find(ModuleDefinition m, string type, string name)
        {
            TypeDefinition t = m.GetType(type);
            MethodDefinition d = t == null ? null : t.Methods.FirstOrDefault(x => x.Name == name && x.HasBody);
            if (d == null) throw new NotSupportedException(type + "." + name);
            return d;
        }

        static string ReadMark(ModuleDefinition m)
        {
            Instruction i = Find(m, "Character", "UseStamina").Body.Instructions.Take(12).FirstOrDefault(
                x => x.OpCode == OpCodes.Ldstr && ((string)x.Operand).Contains(Any));
            return i == null ? null : (string)i.Operand;
        }

        static GameState CheckFile(string dll)
        {
            using (ModuleDefinition m = Open(dll))
            {
                string mark;
                try { mark = ReadMark(m); } catch (NotSupportedException) { return GameState.Unsupported; }
                return mark == null ? GameState.Clean : mark == Mark ? GameState.Ready : GameState.Old;
            }
        }

        public static GameState Check(string dir)
        {
            if (!IsGameDir(dir)) return GameState.NotFound;
            GameState s = CheckFile(DllPath(dir));
            if (s == GameState.Ready && !File.Exists(Path.Combine(Path.GetDirectoryName(DllPath(dir)), ModFile))) return GameState.Old;
            return s;
        }

        // ---------- editing helpers ----------
        class Hooks
        {
            readonly ModuleDefinition m; readonly TypeReference mod;
            public Hooks(ModuleDefinition module)
            {
                m = module;
                AssemblyNameReference a = new AssemblyNameReference("PeakYar.Mod", new Version(2, 0, 0, 0));
                m.AssemblyReferences.Add(a);
                mod = new TypeReference("PeakYar", "Mod", m, a);
            }
            MethodReference Call(string name, TypeReference ret, params TypeReference[] args)
            {
                MethodReference r = new MethodReference(name, ret, mod);
                foreach (TypeReference t in args) r.Parameters.Add(new ParameterDefinition(t));
                return r;
            }
            TypeReference Ch { get { return m.GetType("Character"); } }

            public static void Prefix(MethodDefinition d, params Instruction[] code)
            {
                ILProcessor il = d.Body.GetILProcessor();
                Instruction first = d.Body.Instructions[0];
                foreach (Instruction i in code)
                {
                    if (i.OpCode == OpCodes.Brfalse) i.Operand = first;
                    il.InsertBefore(first, i);
                }
            }
            static Instruction Skip() { return Instruction.Create(OpCodes.Brfalse, Instruction.Create(OpCodes.Nop)); }
            static Instruction I(OpCode o) { return Instruction.Create(o); }

            static FieldDefinition CharField(MethodDefinition d)
            {
                FieldDefinition f = d.DeclaringType.Fields.FirstOrDefault(x => x.Name == "character" && x.FieldType.FullName == "Character");
                if (f == null) throw new NotSupportedException(d.FullName);
                return f;
            }

            // if (Mod.<test>(this or this.character)) return [value];
            public void ReturnIf(MethodDefinition d, string test, int? value)
            {
                List<Instruction> c = new List<Instruction>();
                c.Add(I(OpCodes.Ldarg_0));
                if (d.DeclaringType.Name != "Character") c.Add(Instruction.Create(OpCodes.Ldfld, CharField(d)));
                c.Add(Instruction.Create(OpCodes.Call, Call(test, m.TypeSystem.Boolean, Ch)));
                c.Add(Skip());
                if (value.HasValue) c.Add(I(value.Value == 1 ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0));
                c.Add(I(OpCodes.Ret));
                Prefix(d, c.ToArray());
            }
            public void FilterAmount(MethodDefinition d)
            {
                ParameterDefinition p = d.Parameters.First(x => x.Name == "amount");
                Prefix(d, I(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, CharField(d)), Instruction.Create(OpCodes.Ldarg, p),
                    Instruction.Create(OpCodes.Call, Call("Status", m.TypeSystem.Single, Ch, m.TypeSystem.Single)),
                    Instruction.Create(OpCodes.Starg, p));
            }
            // every read of <field> becomes Mod.Speed(<field>, this.character)
            public void Scale(MethodDefinition d, string field, int expected, string via = "Speed")
            {
                ILProcessor il = d.Body.GetILProcessor();
                Instruction[] reads = d.Body.Instructions.Where(x => x.OpCode == OpCodes.Ldfld && ((FieldReference)x.Operand).Name == field).ToArray();
                if (reads.Length != expected) throw new NotSupportedException(d.FullName + " " + reads.Length);
                foreach (Instruction r in reads)
                {
                    Instruction a = I(OpCodes.Ldarg_0), b = Instruction.Create(OpCodes.Ldfld, CharField(d)),
                        c = Instruction.Create(OpCodes.Call, Call(via, m.TypeSystem.Single, m.TypeSystem.Single, Ch));
                    il.InsertAfter(r, a); il.InsertAfter(a, b); il.InsertAfter(b, c);
                }
            }
            public void ScaleConst(MethodDefinition d, float value, string via)
            {
                Instruction[] hit = d.Body.Instructions.Where(x => x.OpCode == OpCodes.Ldc_R4 && (float)x.Operand == value).ToArray();
                if (hit.Length != 1) throw new NotSupportedException(d.FullName);
                ILProcessor il = d.Body.GetILProcessor();
                Instruction a = I(OpCodes.Ldarg_0), b = Instruction.Create(OpCodes.Ldfld, CharField(d)),
                    c = Instruction.Create(OpCodes.Call, Call(via, m.TypeSystem.Single, m.TypeSystem.Single, Ch));
                il.InsertAfter(hit[0], a); il.InsertAfter(a, b); il.InsertAfter(b, c);
            }
            public void FilterResult(MethodDefinition d, string via)
            {
                ILProcessor il = d.Body.GetILProcessor();
                foreach (Instruction r in d.Body.Instructions.Where(x => x.OpCode == OpCodes.Ret).ToArray())
                {
                    r.OpCode = OpCodes.Ldarg_0; // keeps jumps to the old "ret" valid
                    Instruction b = Instruction.Create(OpCodes.Ldfld, CharField(d)),
                        c = Instruction.Create(OpCodes.Call, Call(via, d.ReturnType, d.ReturnType, Ch)), e = I(OpCodes.Ret);
                    il.InsertAfter(r, b); il.InsertAfter(b, c); il.InsertAfter(c, e);
                }
            }
            public void Tick(MethodDefinition d, string name)
            {
                Prefix(d, I(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, CharField(d)), Instruction.Create(OpCodes.Call, Call(name, m.TypeSystem.Void, Ch)));
            }
            public void Camera(MethodDefinition d)
            {
                Prefix(d, I(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Call, Call("CameraTick", m.TypeSystem.Void, d.DeclaringType)));
            }
            public void Body(MethodDefinition d)
            {
                Instruction r = d.Body.Instructions.FirstOrDefault(x => (x.OpCode == OpCodes.Callvirt || x.OpCode == OpCodes.Call)
                    && ((MethodReference)x.Operand).Name == "get_IsLocal");
                if (r == null) throw new NotSupportedException(d.FullName);
                d.Body.GetILProcessor().InsertAfter(r, Instruction.Create(OpCodes.Call, Call("HideBody", m.TypeSystem.Boolean, m.TypeSystem.Boolean)));
            }
            public void OrPanel(MethodDefinition d)
            {
                Prefix(d, Instruction.Create(OpCodes.Call, Call("PanelOpen", m.TypeSystem.Boolean)), Skip(), I(OpCodes.Ldc_I4_1), I(OpCodes.Ret));
            }
        }

        static void Edit(ModuleDefinition m)
        {
            Hooks h = new Hooks(m);
            MethodDefinition use = Find(m, "Character", "UseStamina");
            h.ReturnIf(use, "Stamina", 1);
            Hooks.Prefix(use, Instruction.Create(OpCodes.Ldstr, Mark), Instruction.Create(OpCodes.Pop));

            foreach (string n in new string[] { "DieInstantly", "PassOutInstantly", "Fall" }) h.ReturnIf(Find(m, "Character", n), "God", null);
            foreach (string n in new string[] { "RPCA_Die", "RPCA_PassOut" }) h.ReturnIf(Find(m, "Character", n), "GodSolo", null);
            h.ReturnIf(Find(m, "CharacterAfflictions", "AddStatus"), "God", 0);
            h.FilterAmount(Find(m, "CharacterAfflictions", "SetStatus"));

            h.Scale(Find(m, "CharacterMovement", "GetMovementForce"), "movementModifier", 1, "Walk");
            h.ScaleConst(Find(m, "CharacterClimbing", "RPCA_ClimbJump"), 8f, "Lunge");
            h.FilterResult(Find(m, "CharacterMovement", "GetGravityForce"), "Gravity");
            h.Tick(Find(m, "CharacterMovement", "FixedUpdate"), "FlyTick");
            h.Scale(Find(m, "CharacterClimbing", "GetRequestedPostition"), "staminaMod", 2);
            h.Scale(Find(m, "CharacterRopeHandling", "Update"), "climbSpeedMod", 1);
            h.Scale(Find(m, "CharacterVineClimbing", "FixedUpdate"), "climbSpeedMod", 1);

            h.Camera(Find(m, "MainCameraMovement", "CharacterCam"));
            h.Body(Find(m, "HideTheBody", "Update"));
            h.OrPanel(Find(m, "GUIManager", "get_windowShowingCursor"));
            h.OrPanel(Find(m, "GUIManager", "get_windowBlockingInput"));
        }

        public static void Install(string dir, byte[] mod)
        {
            string dll = DllPath(dir), backup = dll + BackupExt, temp = dll + ".new";
            GameState s = Check(dir);
            if (s == GameState.Old) { Restore(dir); s = Check(dir); }
            if (s == GameState.Ready) return;
            if (s != GameState.Clean) throw new NotSupportedException("game");
            try
            {
                using (ModuleDefinition m = Open(dll)) { Edit(m); m.Write(temp); }
                if (CheckFile(temp) != GameState.Ready) throw new InvalidOperationException("verify");
                File.Copy(dll, backup, true);
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(dll), ModFile), mod);
                File.Copy(temp, dll, true);
            }
            finally { try { File.Delete(temp); } catch { } }
        }

        public static void Restore(string dir)
        {
            string dll = DllPath(dir), backup = dll + BackupExt;
            if (!File.Exists(backup) || CheckFile(backup) != GameState.Clean) throw new FileNotFoundException("backup");
            File.Copy(backup, dll, true);
            File.Delete(backup);
            string mod = Path.Combine(Path.GetDirectoryName(dll), ModFile);
            if (File.Exists(mod)) File.Delete(mod);
        }
    }
}
