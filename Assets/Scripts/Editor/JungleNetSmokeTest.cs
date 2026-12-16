using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Headless check of the Level 8 stone-ship net (StoneNetLauncher / StoneNet):
//   Unity.exe -batchmode -projectPath <proj> -executeMethod JungleNetSmokeTest.Run -logFile Logs/batch_net.log
// (no -quit, no -nographics.)
// 1. Natural play: AI on, player parked: nets come every 10–15 s, a parked player is caught, slowed
//    for 3 s, then free again.
// 2. Real input: W held on a virtual keyboard — distance covered in 1 s caught vs. free.
// 3. Forced shots at a player crossing in front at 20 u/s, 30 units away: holding course is caught;
//    braking / reversing / turning hard 0.35 s after the shot (reaction time) are reported.
// Writes Logs/jungle_net_smoke.log and Screenshots/level8_net_*.png; exit code 0 = pass.
[InitializeOnLoad]
public static class JungleNetSmokeTest
{
    const string ActiveKey = "JungleNet_Active";
    const string PrevKey   = "JungleNet_PrevLevel";
    const string DoneKey   = "JungleNet_Done";
    const string ErrKey    = "JungleNet_Errors";
    const string ShipKey   = "JungleNet_PrevShip";
    const string GalleryKey = "JungleNet_Gallery";      // "-netGallery": only catch every ship once + screenshots
    static readonly string[] GalleryShips = { "blue", "yellow", "yellowred", "pirat", "white", "shark", "kraken" };   // optional "-netShip <id>" selects the player ship for the run

    static readonly string Root       = Path.GetDirectoryName(Application.dataPath);
    static readonly string ReportPath = Path.Combine(Root, "Logs", "jungle_net_smoke.log");
    static readonly string ShotDir    = Path.Combine(Root, "Screenshots");

    static BotShip ship;
    static StoneNetLauncher launcher;
    static PlayerShip player;
    static IEnumerator script;
    static bool started;
    static Keyboard kb;

    static JungleNetSmokeTest()
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        SessionState.SetBool(ActiveKey, true);
        SessionState.SetBool(DoneKey, false);
        SessionState.SetInt(ErrKey, 0);
        SessionState.SetInt(PrevKey, PlayerPrefs.GetInt("CurrentLevel", 1));
        PlayerPrefs.SetInt("CurrentLevel", 8);
        SessionState.SetString(ShipKey, PlayerPrefs.GetString("SelectedShip", "blue"));
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-netShip") PlayerPrefs.SetString("SelectedShip", args[i + 1]);
        SessionState.SetBool(GalleryKey, System.Array.IndexOf(args, "-netGallery") >= 0);
        PlayerPrefs.Save();
        File.WriteAllText(ReportPath, "[JungleNet] start " + System.DateTime.Now.ToString("o") +
                          " ship " + PlayerPrefs.GetString("SelectedShip", "blue") + "\n");
        EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
        if (msg.Contains("[JungleNet]")) return;
        Error("console: " + msg + "\n" + stack);
    }

    static void Write(string line)
    {
        File.AppendAllText(ReportPath, line + "\n");
        Debug.Log("[JungleNet] " + line);
    }

    static void Error(string msg)
    {
        SessionState.SetInt(ErrKey, SessionState.GetInt(ErrKey, 0) + 1);
        Write("FAIL: " + msg);
    }

    static void Check(bool ok, string what)
    {
        if (ok) Write("  ok   " + what);
        else Error(what);
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying)
        {
            if (SessionState.GetBool(DoneKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                Finish();
            return;
        }
        if (!started)
        {
            ship     = Object.FindFirstObjectByType<BotShip>();
            launcher = ship != null ? ship.GetComponent<StoneNetLauncher>() : null;
            var pg   = GameObject.FindWithTag("Player");
            player   = pg != null ? pg.GetComponent<PlayerShip>() : null;
            if (ship == null || launcher == null || player == null)
            {
                if (Time.realtimeSinceStartup > 60f) Abort("stone ship / StoneNetLauncher / player not found");
                return;
            }
            started = true;
            script  = SessionState.GetBool(GalleryKey, false) ? Gallery() : Script();
        }
        if (script == null) return;   // finished, waiting for play mode to exit
        // keep the player alive whatever happens (refs are null for a moment while the gallery reloads)
        if (player != null && player.CurrentHP < player.MaxHP) player.TakeDamage(-(player.MaxHP - player.CurrentHP));
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) { Abort("game over during the test"); return; }
        try
        {
            if (!Step()) Done();
        }
        catch (System.Exception e)
        {
            Abort("exception in test script: " + e);
        }
    }

    // runs the script one tick; a yielded IEnumerator is run as a nested step (Wait …)
    static readonly Stack<IEnumerator> nested = new Stack<IEnumerator>();
    static bool Step()
    {
        while (true)
        {
            var top = nested.Count > 0 ? nested.Peek() : script;
            if (top.MoveNext())
            {
                if (top.Current is IEnumerator inner) { nested.Push(inner); continue; }
                return true;
            }
            if (nested.Count == 0) return false;
            nested.Pop();
        }
    }

    static IEnumerator Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) yield return null;
    }

    static IEnumerator Script()
    {
        Write($"play mode up: level {GameManager.Instance.PlayingLevel}, first net due in {launcher.NextFireTime - Time.time:F1}s");
        Check(launcher.NextFireTime - Time.time >= StoneNetLauncher.MinInterval - 0.5f &&
              launcher.NextFireTime - Time.time <= StoneNetLauncher.MaxInterval + 0.5f,
              "first net scheduled 10–15 s after the start");

        // ---- 1. natural play, player parked in open water ----
        Write("-- natural play (AI on, player parked at (30, 0, -60))");
        player.transform.SetPositionAndRotation(new Vector3(30f, 0f, -60f), Quaternion.identity);
        Time.timeScale = 2f;
        var fireTimes = new List<float>();
        int seen = 0;
        float caughtAt = -1f, freedAt = -1f;
        bool wasSlowed = false;
        float end = Time.time + 48f;
        bool flightShot = false;
        float nextDiag = 0f;
        while (Time.time < end)
        {
            player.transform.position = new Vector3(30f, 0f, -60f);
            if (launcher.Fired > seen)
            {
                seen = launcher.Fired;
                fireTimes.Add(launcher.LastFireTime);
                Write($"  net #{seen} fired at t={launcher.LastFireTime:F1}s, distance {Vector3.Distance(ship.transform.position, player.transform.position):F1}");
                flightShot = false;
            }
            if (!flightShot && launcher.LastNet != null && Time.time - launcher.LastFireTime > 0.5f)
            {
                flightShot = true;
                if (seen == 1) Shot("flight", launcher.LastNet.transform.position);
            }
            if (player.IsSlowed && !wasSlowed && caughtAt < 0f) caughtAt = Time.time;
            if (!player.IsSlowed && wasSlowed && freedAt < 0f) freedAt = Time.time;
            if (player.IsSlowed && caughtAt > 0f && Time.time - caughtAt > 0.4f && Time.time - caughtAt < 0.5f)
                Shot("caught", player.transform.position);
            wasSlowed = player.IsSlowed;
            if (Time.time >= nextDiag)
            {
                nextDiag = Time.time + 2f;
                Vector3 to = player.transform.position - ship.transform.position; to.y = 0f;
                Write($"    diag t={Time.time:F1} ship {ship.transform.position} dist {to.magnitude:F1} " +
                      $"bowAngle {Vector3.Angle(ship.transform.forward, to):F0} next {launcher.NextFireTime:F1} " +
                      $"inArc {launcher.InBowArc()} slowed {player.SlowTimeLeft:F1}");
            }
            yield return null;
        }
        Time.timeScale = 1f;
        Check(fireTimes.Count >= 2, $"natural play: {fireTimes.Count} nets in 48 s");
        for (int i = 1; i < fireTimes.Count; i++)
        {
            float gap = fireTimes[i] - fireTimes[i - 1];
            Check(gap >= StoneNetLauncher.MinInterval - 0.05f && gap <= StoneNetLauncher.MaxInterval + 3f,
                  $"natural play: gap {gap:F1}s between nets #{i} and #{i + 1} (10–15 s, + turning onto the player)");
        }
        Check(caughtAt > 0f, "natural play: the parked player was caught");
        Check(freedAt > 0f && Mathf.Abs(freedAt - caughtAt - StoneNet.SlowDuration) < 0.15f,
              $"natural play: slowed for {freedAt - caughtAt:F2}s (3 s)");

        // ---- 2. real input: W held, caught vs free ----
        ship.enabled = false;   // AI off from here on
        ship.transform.SetPositionAndRotation(new Vector3(-70f, 0f, 60f), Quaternion.identity);   // out of the way
        yield return Wait(3.5f);   // any net still on the ship slides off
        Write("-- real input (virtual keyboard, W held 1 s)");
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        kb = InputSystem.AddDevice<Keyboard>();
        kb.MakeCurrent();
        float free = 0f, slowed = 0f;
        for (int pass = 0; pass < 2; pass++)
        {
            player.transform.SetPositionAndRotation(new Vector3(0f, 0f, -70f), Quaternion.Euler(0f, 90f, 0f));
            if (pass == 1) player.ApplySlow(StoneNet.SlowFactor, 3f);
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.W));
            yield return null;
            Vector3 a = player.transform.position;
            float t0 = Time.time;
            yield return Wait(1f);
            float d = Vector3.Distance(a, player.transform.position) / (Time.time - t0);
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return Wait(0.2f);
            if (pass == 0) free = d; else slowed = d;
        }
        Write($"  speed free {free:F1} u/s, caught {slowed:F1} u/s");
        Check(free > 15f, $"W moves the ship (free speed {free:F1})");
        Check(slowed > 0f && Mathf.Abs(slowed / free - StoneNet.SlowFactor) < 0.08f,
              $"caught ship moves at {slowed / Mathf.Max(free, 0.01f) * 100f:F0}% speed (40%)");
        InputSystem.RemoveDevice(kb);
        kb = null;
        yield return Wait(3.2f);
        Check(!player.IsSlowed, $"slow wears off (left {player.SlowTimeLeft:F2}, t={Time.time:F1}, fired {launcher.Fired})");

        // ---- 3. dodging: forced shots at a crossing player ----
        Write("-- dodging (ship at (0,0,-35) facing −Z, player crossing at z=-65, 20 u/s, reaction 0.25 / 0.4 / 0.55 s)");
        string[] moves = { "hold course", "brake", "reverse", "hard turn" };
        float[] reactions = { 0.25f, 0.4f, 0.55f };
        int caughtHold = 0, holdRuns = 0;
        var dodgedBy = new Dictionary<float, int>();
        bool hitShot = false;
        foreach (float react in reactions)
        for (int m = 0; m < moves.Length; m++)
        {
            if (m == 0 && react != reactions[0] && react != reactions[reactions.Length - 1]) continue;
            yield return Wait(3.3f);   // previous net gone, slow over
            ship.transform.SetPositionAndRotation(new Vector3(0f, 0f, -35f), Quaternion.Euler(0f, 180f, 0f));
            Vector3 pos = new Vector3(-14f, 0f, -65f);
            float yaw = 90f;   // heading +X
            float speed = 20f;
            float last = Time.time;
            float fireAt = Time.time + 1f;
            float shotAt = -1f;
            StoneNet net = null;
            while (true)
            {
                float dt = Time.time - last; last = Time.time;
                if (shotAt > 0f && Time.time - shotAt >= react)
                {
                    if (moves[m] == "brake")     speed = 0f;
                    if (moves[m] == "reverse")   speed = -20f;
                    if (moves[m] == "hard turn") yaw += player.rotationSpeed * dt;   // turn away from the ship
                }
                float mult = player.SpeedMultiplier;
                Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                pos += fwd * speed * mult * dt;
                player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                if (shotAt < 0f && Time.time >= fireAt) { net = launcher.Fire(); shotAt = Time.time; }
                if (net != null && (net.Hit || net.Finished)) break;
                if (shotAt > 0f && Time.time - shotAt > 3f) break;
                yield return null;
            }
            bool hit = net != null && net.Hit;
            Write($"  reaction {react:F2}s {moves[m],-12}: {(hit ? "CAUGHT" : "dodged")}  (landing {net?.LandingPoint}, player {player.transform.position})");
            if (m == 0) { holdRuns++; if (hit) caughtHold++; }
            else if (!hit) dodgedBy[react] = (dodgedBy.TryGetValue(react, out int c) ? c : 0) + 1;
            if (m == 0 && hit && !hitShot) { hitShot = true; Shot("hit_moving", player.transform.position); }
        }
        Check(caughtHold == holdRuns, $"holding course at 20 u/s is always caught (lead aim) — {caughtHold}/{holdRuns}");
        foreach (float r in reactions)
            Write($"  reaction {r:F2}s: dodged {(dodgedBy.TryGetValue(r, out int n) ? n : 0)} of 3 manoeuvres");
        int fast = dodgedBy.TryGetValue(reactions[0], out int f) ? f : 0;
        int slow = dodgedBy.TryGetValue(reactions[reactions.Length - 1], out int sl) ? sl : 0;
        Check(fast >= 2, $"dodging is possible: {fast}/3 manoeuvres escape with a 0.25 s reaction");
        Check(slow <= 1, $"dodging is hard: {slow}/3 manoeuvres escape with a 0.55 s reaction");
    }

    // Every player ship once: reload the scene with it selected, catch it with a net, check the net
    // covers it and take chase / side / front screenshots.
    static IEnumerator Gallery()
    {
        foreach (string id in GalleryShips)
        {
            PlayerPrefs.SetString("SelectedShip", id);
            UnityEngine.SceneManagement.SceneManager.LoadScene("GameScene");
            ship = null; launcher = null; player = null;
            yield return null;
            yield return null;
            float give = Time.realtimeSinceStartup + 20f;
            while (player == null || launcher == null)
            {
                ship     = Object.FindFirstObjectByType<BotShip>();
                launcher = ship != null ? ship.GetComponent<StoneNetLauncher>() : null;
                var pg   = GameObject.FindWithTag("Player");
                player   = pg != null ? pg.GetComponent<PlayerShip>() : null;
                if (Time.realtimeSinceStartup > give) { Error($"{id}: scene objects not found"); yield break; }
                yield return null;
            }
            yield return Wait(0.5f);
            Write($"-- {id}");
            ship.enabled = false;
            ship.transform.SetPositionAndRotation(new Vector3(0f, 0f, -35f), Quaternion.Euler(0f, 180f, 0f));
            player.transform.SetPositionAndRotation(new Vector3(0f, 0f, -62f), Quaternion.Euler(0f, 90f, 0f));
            yield return Wait(1f);
            var net = launcher.Fire();
            float until = Time.time + 3f;
            while (net != null && !net.Hit && !net.Finished && Time.time < until) yield return null;
            Check(net != null && net.Hit, $"{id}: parked ship caught");
            if (net == null || !net.Hit) continue;
            yield return Wait(0.6f);

            Bounds sb = RendererBounds(player.gameObject, true);
            Bounds nb = RendererBounds(net.gameObject, false);
            Write($"   ship bounds {sb.min:F1}…{sb.max:F1}  net bounds {nb.min:F1}…{nb.max:F1}");
            Check(nb.max.y >= Mathf.Min(sb.max.y, 7f) - 0.3f,
                  $"{id}: net on top of the ship (net top {nb.max.y:F2}, ship top {sb.max.y:F2}, tall masts above 7 poke through)");
            Check(nb.min.y <= 1.0f && nb.min.y > -0.8f,
                  $"{id}: net rim hangs down to the water, stones not stretched (lowest {nb.min.y:F2})");
            float nLong = Mathf.Max(nb.size.x, nb.size.z), nShort = Mathf.Min(nb.size.x, nb.size.z);
            float sLong = Mathf.Max(sb.size.x, sb.size.z), sShort = Mathf.Min(sb.size.x, sb.size.z);
            Check(nLong >= Mathf.Min(sLong, 15f) * 0.95f && nShort >= Mathf.Min(sShort, 9f) * 0.95f
                  && nLong <= 18f && nShort <= 12f,
                  $"{id}: net covers the hull footprint, not oversized (net {nb.size.x:F1}×{nb.size.z:F1}, ship {sb.size.x:F1}×{sb.size.z:F1})");

            Vector3 c = player.transform.position + Vector3.up * 2f;
            Shot("chase", c);
            RenderCam(id + "_side",  c + player.transform.right * 17f + Vector3.up * 7f, c);
            RenderCam(id + "_front", c + player.transform.forward * 16f + player.transform.right * 6f + Vector3.up * 9f, c);
            yield return Wait(3f);   // net slides off
        }
    }

    // world bounds of the visible meshes of go; withoutNets skips StoneNet children
    static Bounds RendererBounds(GameObject go, bool withoutNets)
    {
        bool any = false;
        var b = new Bounds();
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled) continue;
            if (withoutNets && r.GetComponentInParent<StoneNet>() != null) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static void RenderCam(string name, Vector3 pos, Vector3 look)
    {
        var go = new GameObject("NetShotCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 50f;
        go.transform.position = pos;
        go.transform.LookAt(look);
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        Directory.CreateDirectory(ShotDir);
        File.WriteAllBytes(Path.Combine(ShotDir, "level8_net_" + name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }

    static void Shot(string name, Vector3 lookAt)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Directory.CreateDirectory(ShotDir);
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(ShotDir, "level8_net_" + PlayerPrefs.GetString("SelectedShip", "blue") + "_" + name + ".png"),
                           tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    static void Abort(string msg)
    {
        Error(msg);
        Done();
    }

    static void Done()
    {
        script = null;
        started = true;
        SessionState.SetBool(DoneKey, true);
        Time.timeScale = 1f;
        if (kb != null) { InputSystem.RemoveDevice(kb); kb = null; }
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        else Finish();
    }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        PlayerPrefs.SetInt("CurrentLevel", SessionState.GetInt(PrevKey, 1));
        PlayerPrefs.SetString("SelectedShip", SessionState.GetString(ShipKey, "blue"));
        PlayerPrefs.Save();
        int errs = SessionState.GetInt(ErrKey, 0);
        File.AppendAllText(ReportPath, $"[JungleNet] finished: {errs} error(s). CurrentLevel restored to {SessionState.GetInt(PrevKey, 1)}\n");
        SessionState.EraseBool(ActiveKey);
        if (Application.isBatchMode) EditorApplication.Exit(errs > 0 ? 1 : 0);
    }
}
