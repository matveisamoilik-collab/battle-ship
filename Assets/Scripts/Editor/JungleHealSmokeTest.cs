using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Headless check of the Level 8 statue heal beam (no input needed):
//   Unity.exe -batchmode -projectPath <proj> -executeMethod JungleHealSmokeTest.Run -logFile Logs/batch_jungle.log
// (no -quit: the test exits Unity itself; no -nographics: it renders screenshots.)
// The stone ship's AI is switched off and the ship is parked at several spots around the island with
// 1 HP; for each spot the test checks that the stone head turns to face it, the beam comes on and the
// HP goes up. Then the ship circles the island while healing (the head must keep tracking it), and
// finally it is set to full HP (beam off, head back to facing −Z).
// Writes Logs/jungle_heal_smoke.log and Screenshots/level8_heal_*.png; exit code 0 = pass.
// CurrentLevel is set to 8 for the run and restored afterwards.
[InitializeOnLoad]
public static class JungleHealSmokeTest
{
    const string ActiveKey = "JungleHeal_Active";
    const string PrevKey   = "JungleHeal_PrevLevel";
    const string DoneKey   = "JungleHeal_Done";
    const string ErrKey    = "JungleHeal_Errors";

    static readonly string Root       = Path.GetDirectoryName(Application.dataPath);
    static readonly string ReportPath = Path.Combine(Root, "Logs", "jungle_heal_smoke.log");
    static readonly string ShotDir    = Path.Combine(Root, "Screenshots");

    // ship parking spots: angle around the island (0 = −Z, toward the player spawn; + = toward +X)
    static readonly float[] Spots = { 0f, 50f, 100f, -70f, 150f, -140f };
    const float SpotRadius = 42f;
    const float SettleTime = 4.5f;   // 180° at 60°/s = 3 s, plus the beam start

    static BotShip ship;
    static StatueHealBeam heal;
    static PlayerShip player;
    static Transform head;
    static float playStart = -1f;
    static int   step;
    static float stepTime;
    static float hpAtBeam;
    static bool  beamSeen;
    static bool  stepInit;   // false on the first tick of a step
    static float maxTrackError;

    static JungleHealSmokeTest()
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
        PlayerPrefs.Save();
        File.WriteAllText(ReportPath, "[JungleHeal] start " + System.DateTime.Now.ToString("o") + "\n");
        EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
        if (msg.Contains("[JungleHeal]")) return;
        Error("console: " + msg + "\n" + stack);
    }

    static void Write(string line)
    {
        File.AppendAllText(ReportPath, line + "\n");
        Debug.Log("[JungleHeal] " + line);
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

    static Vector3 SpotPos(float angleDeg)
    {
        float a = angleDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)) * SpotRadius;
    }

    static void Park(Vector3 pos)
    {
        // bow tangent to the island, like a ship passing by
        Vector3 tangent = Vector3.Cross(Vector3.up, pos.normalized);
        ship.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(tangent));
    }

    static void SetShipHP(float hp) => ship.TakeDamage(ship.CurrentHP - hp);   // negative damage heals

    static void Tick()
    {
        if (!EditorApplication.isPlaying)
        {
            if (SessionState.GetBool(DoneKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                Finish();
            return;
        }
        if (playStart < 0f)
        {
            ship   = Object.FindFirstObjectByType<BotShip>();
            heal   = ship != null ? ship.GetComponent<StatueHealBeam>() : null;
            var pg = GameObject.FindWithTag("Player");
            player = pg != null ? pg.GetComponent<PlayerShip>() : null;
            var island = GameObject.Find("JungleIsland");
            head   = island != null ? island.transform.Find("StoneHead") : null;
            if (ship == null || heal == null || player == null)
            {
                if (Time.realtimeSinceStartup > 60f) Abort("stone ship / StatueHealBeam / player not found — is Level 8 active?");
                return;
            }
            Write($"play mode up: level {GameManager.Instance.PlayingLevel}, ship HP {ship.CurrentHP}");
            Check(head != null, "JungleIsland/StoneHead pivot exists");
            Check(head != null && head.Find("Eye") != null, "StoneHead/Eye exists");
            Check(head != null && head.GetComponentInChildren<MeshRenderer>() != null, "StoneHead has a mesh");
            ship.enabled = false;   // AI off: the test places the ship
            player.transform.position = new Vector3(0f, 0f, -80f);
            playStart = Time.time;
            stepTime  = Time.time;
        }

        // keep the player out of the way and alive
        if (player.CurrentHP < player.MaxHP) player.TakeDamage(-(player.MaxHP - player.CurrentHP));
        if (GameManager.Instance.IsGameOver) { Abort("game over during the test"); return; }

        float dt = Time.time - stepTime;
        bool first = !stepInit;
        stepInit = true;

        if (step == 0)
        {
            Check(!heal.Healing && !heal.BeamOn, "full HP: no healing, no beam");
            Check(Mathf.Abs(Mathf.DeltaAngle(heal.HeadYaw, 180f)) < 1f, $"full HP: head faces −Z (yaw {heal.HeadYaw:F1})");
            Next();
        }
        else if (step <= Spots.Length)
        {
            float ang = Spots[step - 1];
            Park(SpotPos(ang));
            if (first) SetShipHP(1f);
            if (heal.BeamOn && !beamSeen) { beamSeen = true; hpAtBeam = ship.CurrentHP; }
            if (dt >= SettleTime)
            {
                Vector3 to = ship.transform.position - head.position;
                float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                Write($"spot {ang,5:F0}°: ship at {ship.transform.position}, head yaw {heal.HeadYaw,7:F1}, " +
                      $"wanted {want,7:F1}, aim error {heal.HeadAimError,5:F1}, beam {heal.BeamOn}, HP {ship.CurrentHP}");
                Check(heal.Healing, $"spot {ang}: healing active");
                Check(Mathf.Abs(heal.HeadAimError) < 3f, $"spot {ang}: head faces the ship (error {heal.HeadAimError:F1}°)");
                Check(heal.BeamOn, $"spot {ang}: beam on");
                Check(ship.CurrentHP >= 2f, $"spot {ang}: ship healed (HP {ship.CurrentHP}, was 1)");
                Vector3 eyeToShip = (ship.transform.position - heal.EyePosition); eyeToShip.y = 0f;
                Vector3 faceDir = head.rotation * Vector3.back; faceDir.y = 0f;
                Check(Vector3.Angle(faceDir, eyeToShip) < 8f,
                      $"spot {ang}: beam leaves the eye in the face direction ({Vector3.Angle(faceDir, eyeToShip):F1}°)");
                Shot($"spot{step}_{ang:F0}", ang);
                Next();
            }
        }
        else if (step == Spots.Length + 1)
        {
            // circle the island at the stone ship's speed while healing — the head must keep up
            if (first) SetShipHP(1f);
            float ang = Spots[Spots.Length - 1] + dt * (ShipData.Stone.speed / SpotRadius) * Mathf.Rad2Deg;
            Vector3 p = SpotPos(ang);
            ship.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.Cross(Vector3.up, p.normalized)));
            if (dt > 3f) maxTrackError = Mathf.Max(maxTrackError, Mathf.Abs(heal.HeadAimError));
            if (dt >= 1f && ship.CurrentHP > 4f) SetShipHP(1f);   // keep it healing
            if (dt >= 9f)
            {
                Write($"moving ship: max aim error after settling {maxTrackError:F1}°, beam {heal.BeamOn}");
                Check(maxTrackError < 5f, $"moving ship: head keeps tracking (max error {maxTrackError:F1}°)");
                Check(heal.BeamOn, "moving ship: beam stays on");
                Shot("moving", ang);
                Next();
            }
        }
        else if (step == Spots.Length + 2)
        {
            if (first) SetShipHP(ShipData.Stone.hp);
            if (dt >= 4f)
            {
                Check(!heal.Healing && !heal.BeamOn, "full HP again: beam off");
                Check(Mathf.Abs(Mathf.DeltaAngle(heal.HeadYaw, 180f)) < 1f, $"full HP again: head back to −Z (yaw {heal.HeadYaw:F1})");
                Shot("rest", 0f);
                Next();
            }
        }
        else if (step == Spots.Length + 3)
        {
            if (dt >= 0.5f) Done();   // let the last screenshot render
        }
    }

    static void Next()
    {
        step++;
        stepTime = Time.time;
        beamSeen = false;
        stepInit = false;
        if (step >= 1 && step <= Spots.Length) Write($"-- spot {Spots[step - 1]}°");
    }

    // Wide shot from the side of the ship (head, beam and ship in view) + a close-up of the face
    static void Shot(string name, float shipAngle)
    {
        Vector3 shipPos = SpotPos(shipAngle);
        Vector3 headPos = head != null ? head.position + Vector3.up * 5f : new Vector3(0f, 15f, -5f);
        Vector3 mid = (shipPos + headPos) * 0.5f;
        Render(name, SpotPos(shipAngle + 55f) * 1.7f + Vector3.up * 22f, mid, 55f);
        if (head == null) return;
        Vector3 face = head.rotation * Vector3.back; face.y = 0f; face.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, face);
        Render(name + "_face", headPos + face * 16f + side * 7f + Vector3.up * 3f, headPos, 45f);
    }

    static void Render(string name, Vector3 camPos, Vector3 lookAt, float fov)
    {
        Directory.CreateDirectory(ShotDir);
        var go = new GameObject("JungleHealShotCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov;
        go.transform.position = camPos;
        go.transform.LookAt(lookAt);
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(ShotDir, "level8_heal_" + name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }

    static void Abort(string msg)
    {
        Error(msg);
        Done();
    }

    static void Done()
    {
        step = 999;
        SessionState.SetBool(DoneKey, true);
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        else Finish();
    }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        PlayerPrefs.SetInt("CurrentLevel", SessionState.GetInt(PrevKey, 1));
        PlayerPrefs.Save();
        int errs = SessionState.GetInt(ErrKey, 0);
        File.AppendAllText(ReportPath, $"[JungleHeal] finished: {errs} error(s). CurrentLevel restored to {SessionState.GetInt(PrevKey, 1)}\n");
        SessionState.EraseBool(ActiveKey);
        if (Application.isBatchMode) EditorApplication.Exit(errs > 0 ? 1 : 0);
    }
}
