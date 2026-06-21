using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using FishToDishMods.Core;

namespace FishToDishMods.Windows
{
    /// <summary>
    /// Auto-fishing that drives the game's OWN fisherman (the cat) via the dispatch methods
    /// Gamer.GoPutBait(pole,bait) / Gamer.GoGetFish(pole). Those run the real animation pipeline,
    /// so fish, weight, money and notifications are all correct. Calling the completion methods
    /// (OnPutBait/OnGetFish) directly instead desyncs the FUI (frozen flying fish, weight 0) and
    /// produces no real catch — so we don't.
    ///
    /// There is ONE cat, so catches are sequential by design. We issue exactly one cat action at a
    /// time and wait for the rod to leave its current state before issuing the next — this paces us
    /// to the cat's true speed (cranked high via the speed fields) with no thrash.
    /// EFishPoleState: 0 idle | 1 fishing | 2 hooked.
    /// </summary>
    public class FishingWindow : IModWindow
    {
        public string Title => "Fishing & Dave";
        public bool Visible { get; set; }
        public Rect DefaultRect => new Rect(40f, 100f, 320f, 320f);

        public static bool AutoFish;
        public static bool InstantBite; // read by FishingPatches (FishPole.FishingDuration -> 0)
        public static bool DebugLog;

        public static bool Turbo;
        public static int TurboMult = 5;

        private string _status = "";
        private int _amount = 50;
        private float _timer;
        private float _logTimer;

        // single in-flight cat action: wait until pole _busyUid leaves state _busyState
        private int _busyUid;
        private int _busyState = -1;
        private float _busyStart;
        private int _rr;            // round-robin start so every rod gets caught, not just the first hooked

        private static void Log(string m) { if (DebugLog) MelonLogger.Msg("[Fishing] " + m); }

        public void OnUpdate()
        {
            Time.timeScale = Turbo ? Mathf.Clamp(TurboMult, 1, 100) : 1f;  // speeds cat + animations + idle game

            if (!AutoFish) return;
            InstantBite = true;
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.1f;

            GameReflection.TrySetProperty("IsAutoAddBait", true);   // game keeps bait stocked
            GameReflection.TrySetField("autoAddBait", true);
            GameReflection.TryInvoke("CheckAutoBuyBait", out _);
            BoostFishermanSpeed();

            DriveCat();

            if (DebugLog) { _logTimer -= 0.1f; if (_logTimer <= 0f) { _logTimer = 1f; LogState(); GamerDiag(); } }
        }

        public void DrawContents()
        {
            Gui.Header("Automation");
            bool af = Gui.Toggle("Auto-fish (drive fisherman: cast → instant bite → catch)", AutoFish);
            if (af != AutoFish) { AutoFish = af; if (af) InstantBite = true; _busyUid = 0; _busyState = -1; _status = "Auto-fish " + (af ? "ON" : "OFF"); }
            bool ib = Gui.Toggle("Instant bite (FishingDuration = 0)", InstantBite);
            if (ib != InstantBite) { InstantBite = ib; _status = "Instant bite " + (ib ? "ON" : "OFF"); }
            bool dl = Gui.Toggle("Debug log (writes to MelonLoader log)", DebugLog);
            if (dl != DebugLog) { DebugLog = dl; if (dl) LogState(); _status = "Debug log " + (dl ? "ON" : "OFF"); }

            GUILayout.Label("One cat = one rod at a time, but sped up. True parallel-instant");
            GUILayout.Label("catch desyncs the game, so it's intentionally not used.");

            Gui.Header("Turbo (whole game speed)");
            bool tb = Gui.Toggle("Turbo ON (x" + TurboMult + " — cat, animations, idle income)", Turbo);
            if (tb != Turbo) { Turbo = tb; _status = "Turbo " + (tb ? "ON x" + TurboMult : "OFF"); }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Speed x", GUILayout.Width(56f));
            int.TryParse(GUILayout.TextField(TurboMult.ToString(), GUILayout.Width(56f)), out TurboMult);
            if (TurboMult < 1) TurboMult = 1;
            GUILayout.EndHorizontal();

            Gui.Header("One-off");
            Gui.Button("Boost fisherman speed", () => { BoostFishermanSpeed(); _status = "fisherman speed -> 9000"; }, ref _status);
            Gui.Button("Raise rod cap (=99)", () => { GameReflection.TrySetField("MaxFishPoleCount", 99); _status = "rod cap -> 99"; }, ref _status);
            Gui.Button("Instant breed (all fry)", () => Report("breed", GameReflection.InvokeOnEntities("FishpondController", "GmAllMakeFry")), ref _status);
            Gui.Button("Dave: resurface now (skip dive cooldown)", DaveResurface, ref _status);

            Gui.Header("Speed boosts (x" + _amount + ")");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Amount", GUILayout.Width(56f));
            int.TryParse(GUILayout.TextField(_amount.ToString(), GUILayout.Width(56f)), out _amount);
            GUILayout.EndHorizontal();
            Gui.Button("Add fishing speed (rods)", () => Report("fishSpd", GameReflection.InvokeOnEntities("FishPole", "AddFishingSpeed", _amount)), ref _status);
            Gui.Button("Add fish-speed count", () => Report("fishCnt", GameReflection.InvokeOnEntities("FishingController", "AddFishSpeedCount", _amount)), ref _status);

            GUILayout.Space(4f);
            Gui.Status("Rods: " + Count("FishPole"));
            Gui.Status(_status);
        }

        // ---- hybrid: instant cast (OnPutBait, no walk) + real fast catch (GoGetFish) --------------
        // Diagnosis showed GoPutBait walks to the bait box = 2–4s (ignores timeScale), while GoGetFish
        // is ~90ms and banks money correctly. So we cast via the completion OnPutBait (instant, all rods
        // at once) and only the catch goes through the cat's real path, paced one at a time.

        private void DriveCat()
        {
            var poleT = GameReflection.FindType("FishPole", "LGame.FishPole");
            var gamerT = GameReflection.FindType("Gamer", "LGame.Gamer");
            if (poleT == null || gamerT == null) return;
            var gamer = GameReflection.ResolveInstance(gamerT);
            if (gamer == null) return;

            var stateProp = poleT.GetProperty("State");
            var serProp = poleT.GetProperty("SerializeData");
            var onPutBait = gamerT.GetMethod("OnPutBait", Type.EmptyTypes);  // instant cast, no walk
            var goGet = gamerT.GetMethod("GoGetFish", new[] { poleT });      // real catch (~90ms, money)
            if (stateProp == null || onPutBait == null || goGet == null) { Log("DriveCat: missing methods"); return; }

            var poles = GameReflection.AllEntitiesOfType(poleT);

            // wait for an in-flight catch to finish (hooked -> idle) before touching the gamer again.
            if (_busyUid != 0)
            {
                bool stillBusy = false;
                foreach (var p in poles)
                {
                    if (GetPoleUid(p, serProp) != _busyUid) continue;
                    if (Convert.ToInt32(stateProp.GetValue(p, null)) == 2) stillBusy = true;
                    break;
                }
                if (stillBusy) return;
                Log("GoGetFish uid=" + _busyUid + " DONE in " + Mathf.RoundToInt((Time.realtimeSinceStartup - _busyStart) * 1000f) + "ms");
                _busyUid = 0;
            }

            // 1) instant-cast EVERY idle rod via OnPutBait (sets gamer's op fields then completes the put).
            object ser = GetSerData(gamer, gamerT);
            Type serT = ser != null ? ser.GetType() : null;
            if (ser != null)
            {
                foreach (var p in poles)
                {
                    if (Convert.ToInt32(stateProp.GetValue(p, null)) != 0) continue;
                    int uid = GetPoleUid(p, serProp);
                    SetIntMember(ser, serT, "PickUpBaitId", RandomBait());
                    if (!SetIntMember(ser, serT, "OpFishPoleId", uid)) continue;
                    try { onPutBait.Invoke(gamer, null); Log("OnPutBait uid=" + uid + " (instant cast)"); }
                    catch (Exception e) { Log("cast err: " + (e.InnerException != null ? e.InnerException.Message : e.Message)); }
                }
            }

            // 2) catch ONE hooked rod via the real path (banks money + notification).
            //    Round-robin the start so rods 3/4 aren't starved by 1/2 being re-hooked instantly.
            object hooked = null; int hookedUid = 0;
            int n = poles.Count;
            for (int k = 0; k < n; k++)
            {
                var p = poles[(_rr + k) % n];
                if (Convert.ToInt32(stateProp.GetValue(p, null)) == 2)
                {
                    hooked = p; hookedUid = GetPoleUid(p, serProp);
                    _rr = (_rr + k + 1) % n;   // next cycle starts after the rod we just took
                    break;
                }
            }
            if (hooked == null) return;

            try
            {
                goGet.Invoke(gamer, new object[] { hooked });
                _busyUid = hookedUid; _busyState = 2; _busyStart = Time.realtimeSinceStartup;
                Log("GoGetFish uid=" + hookedUid + " -> issued");
            }
            catch (Exception e) { Log("catch err: " + (e.InnerException != null ? e.InnerException.Message : e.Message)); }
        }

        /// <summary>Gamer.SerializeData (holds opFishPoleId/pickUpBaitId fields).</summary>
        private static object GetSerData(object gamer, Type gamerT)
        {
            const System.Reflection.BindingFlags inst =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var p = gamerT.GetProperty("SerializeData");
            if (p != null) { try { var v = p.GetValue(gamer, null); if (v != null) return v; } catch { } }
            var f = gamerT.GetField("<SerializeData>k__BackingField", inst);
            if (f != null) { try { return f.GetValue(gamer); } catch { } }
            return null;
        }

        /// <summary>Set an int member even if the property is get-only (writes the private backing field).</summary>
        private static bool SetIntMember(object obj, Type t, string name, int value)
        {
            const System.Reflection.BindingFlags inst =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var p = t.GetProperty(name);
            if (p != null && p.CanWrite) { try { p.SetValue(obj, value, null); return true; } catch { } }
            var f = t.GetField("<" + name + ">k__BackingField", inst)
                 ?? t.GetField(name, inst)
                 ?? t.GetField(char.ToLower(name[0]) + name.Substring(1), inst);   // private 'opFishPoleId'
            if (f != null) { try { f.SetValue(obj, value); return true; } catch { } }
            return false;
        }

        private static int GetPoleUid(object pole, System.Reflection.PropertyInfo serProp)
        {
            var sd = serProp != null ? serProp.GetValue(pole, null) : null;
            if (sd == null) return 0;
            var f = sd.GetType().GetField("uid",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f != null) { try { return Convert.ToInt32(f.GetValue(sd)); } catch { } }
            return 0;
        }

        private static int RandomBait()
        {
            if (GameReflection.TryInvoke("RandomABait", out var rb) && rb != null)
                try { int v = Convert.ToInt32(rb); if (v > 0) return v; } catch { }
            return 1;
        }

        /// <summary>
        /// Slam the cat's timing config (cfg.ConstId static ints) so the ONE cat does cast/pull/catch
        /// near-instantly — these are the unscaled delays Time.timeScale doesn't affect (bait, pull,
        /// fly animation, hook time). Fast cat ≈ parallel, without the desync of cloning/bypassing.
        /// </summary>
        private static void BoostFishermanSpeed()
        {
            var c = GameReflection.FindType("cfg.ConstId", "ConstId");
            // move fast
            SetConst(c, "SmallCatMoveSpeed", 9000);
            SetConst(c, "BigCatMoveSpeed", 9000);
            SetConst(c, "MoveSpeed", 9000);
            SetConst(c, "PetCatchFishMoveSpeed", 9000);
            // zero the per-action delays (1ms, never 0 — avoid divide/skip glitches)
            SetConst(c, "CatHandResetTime", 1);
            SetConst(c, "PullFishTimeParam", 1);
            SetConst(c, "PullFishPressSubTime", 1);
            SetConst(c, "HarvestFishFlyParam", 1);
            SetConst(c, "PickUpFishShowParam", 1);
            SetConst(c, "SmallCatSpecialIdleSpace", 1);
            SetConst(c, "BigCatSpecialIdleSpace", 1);
            SetConst(c, "PetCatchFishSpace", 1);
            // legacy fallbacks (separate statics on other types)
            GameReflection.TrySetField("_CatMoveSpeed", 9000);
            GameReflection.TrySetField("CookerMoveSpeed", 9000);
            GameReflection.TrySetField("CustomerMoveSpeed", 9000);

            // THE walking fisherman: per-instance MoveSpeed on the live FUIGamer view (config
            // doesn't reach it). This is what makes putting/getting bait slow.
            BoostGamerView();

            // FUIFishPole has its OWN static copies of the pull timing (the "?" -> fish flies up
            // catch animation, via WaitPullFish). cfg.ConstId doesn't reach these — set them directly.
            var fp = GameReflection.FindType("FUIFishPole", "LGame.FUIFishPole");
            SetConst(fp, "PullFishTimeParam", 1);       // pull duration -> ~0
            SetConst(fp, "PullFishPressSubTime", 9000); // each "press" eats the whole bar
            SetConst(fp, "AddFishingSpeed", 9000);
        }

        private static void BoostGamerView()
        {
            var v = GameReflection.GetFuiView("FUIGamer");
            if (v == null) return;
            var t = v.GetType();
            SetFloatProp(t, v, "MoveSpeed", 9000f);
            SetFloatProp(t, v, "AddSpeedExt", 9000f);
            var ias = t.GetProperty("IsAddSpeed");
            if (ias != null && ias.CanWrite) { try { ias.SetValue(v, true, null); } catch { } }
            var m = t.GetMethod("_RefreshAnimatorSpeed",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (m != null) { try { m.Invoke(v, null); } catch { } }
        }

        private static void SetFloatProp(Type t, object obj, string name, float v)
        {
            var p = t.GetProperty(name);
            if (p != null && p.CanWrite) { try { p.SetValue(obj, v, null); return; } catch { } }
            var f = t.GetField(name, System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                 ?? t.GetField("<" + name + ">k__BackingField", System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f != null) { try { f.SetValue(obj, v); } catch { } }
        }

        private static void SetConst(Type t, string name, int v)
        {
            if (t == null) return;
            var f = t.GetField(name, System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(int)) { try { f.SetValue(null, v); } catch { } }
        }

        private static void LogState()
        {
            var poleT = GameReflection.FindType("FishPole", "LGame.FishPole");
            int idle = 0, fishing = 0, hooked = 0, other = 0;
            if (poleT != null)
            {
                var sp = poleT.GetProperty("State");
                foreach (var pole in GameReflection.AllEntitiesOfType(poleT))
                {
                    int st = sp != null ? Convert.ToInt32(sp.GetValue(pole, null)) : -1;
                    if (st == 0) idle++; else if (st == 1) fishing++; else if (st == 2) hooked++; else other++;
                }
            }
            MelonLogger.Msg("[Fishing] poles idle=" + idle + " fishing=" + fishing + " hooked=" + hooked + " other=" + other
                + " | instantBitePatched=" + (GameReflection.FindMethods("get_FishingDuration").Count > 0));
        }

        /// <summary>Read back the live fisherman + gamer state so we can see WHERE the time goes.</summary>
        private static void GamerDiag()
        {
            var v = GameReflection.GetFuiView("FUIGamer");
            string g;
            if (v == null) g = "FUIGamer=NOT FOUND (wrong view?)";
            else
            {
                var t = v.GetType();
                g = "FUIGamer move=" + Read(t, v, "MoveSpeed")
                  + " addExt=" + Read(t, v, "AddSpeedExt")
                  + " isAdd=" + Read(t, v, "IsAddSpeed")
                  + " moving=" + Read(t, v, "IsMoving")
                  + " anim=" + Read(t, v, "CurrentAnim");
            }

            var gamerT = GameReflection.FindType("Gamer", "LGame.Gamer");
            var gamer = gamerT != null ? GameReflection.ResolveInstance(gamerT) : null;
            string gs = gamer == null ? "gamer=null"
                : "gamerState=" + Read(gamerT, gamer, "State") + " roleState=" + Read(gamerT, gamer, "RoleState");

            MelonLogger.Msg("[Fishing] " + g + " | " + gs + " | timeScale=" + Time.timeScale);
        }

        private static string Read(Type t, object o, string name)
        {
            var p = t.GetProperty(name);
            if (p != null) { try { var v = p.GetValue(o, null); return v == null ? "null" : v.ToString(); } catch { } }
            var f = t.GetField(name, System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f != null) { try { var v = f.GetValue(o); return v == null ? "null" : v.ToString(); } catch { } }
            return "?";
        }

        /// <summary>
        /// Dave's dive cooldown is a real-clock timer (DaveControllerSerializeData.startTime + duration),
        /// so Turbo can't speed it. Shove startTime far into the past and zero the Dave duration consts,
        /// then poke the controller to re-check.
        /// </summary>
        private void DaveResurface()
        {
            var t = GameReflection.FindType("DaveController", "LGame.DaveController");
            if (t == null) { _status = "DaveController type not found"; return; }
            var es = GameReflection.AllEntitiesOfType(t);
            if (es.Count == 0) { _status = "no live Dave (enter the Dave/diver area first)"; return; }

            // drop every Dave time/cooldown constant
            var c = GameReflection.FindType("cfg.ConstId", "ConstId");
            foreach (var n in new[] {
                "DaveSleepTime","DaveAwakeTime","DaveToBelugaTime","DaveBelugaLeaveTime","DaveBelugaShowWaitTime",
                "DaveHarvestFishCD","DaveHarvestFishWaitTime","DaveAiEnterWaterWaitTime","DaveFishCheckCD",
                "DaveFishMaxCountRandomCD","DaveAiPickUpTime","DaveAiPickUpWaitTime","DaveAiKillWaitTime",
                "DaveAiPullFishTime","DaveAiPullFishDelay","DaveAiShootTotalTime","DaveAiAttackCD",
                "DaveAttackPrevTime","FishingDaveRotTime" })
                SetConst(c, n, 1);

            const System.Reflection.BindingFlags inst =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            int n2 = 0;
            foreach (var dave in es)
            {
                var sd = GetSerData(dave, t);
                if (sd != null)
                {
                    var f = sd.GetType().GetField("startTime", inst);
                    if (f != null)
                    {
                        try { long old = Convert.ToInt64(f.GetValue(sd)); f.SetValue(sd, 1L); Log("Dave startTime was " + old + " -> 1"); n2++; }
                        catch { }
                    }
                }
                foreach (var m in new[] { "CheckOpenDaveView", "OpenDave", "_RefreshAttr" })
                {
                    var mi = t.GetMethod(m, Type.EmptyTypes);
                    if (mi != null) { try { mi.Invoke(dave, null); } catch { } }
                }
            }
            _status = n2 > 0 ? "Dave resurface triggered (startTime reset on " + n2 + ")" : "Dave found but no startTime field";
        }

        private void Report(string label, int n) =>
            _status = n > 0 ? label + ": " + n : label + ": no live target (enter that area first)";

        private static int Count(string typeName)
        {
            var t = GameReflection.FindType(typeName, "LGame." + typeName);
            return t == null ? 0 : GameReflection.AllEntitiesOfType(t).Count;
        }
    }
}
