# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

ShipButtlr is a Unity 6 (6000.3.7f1) 3D naval action game — a 1v1 torpedo battle between a player-controlled ship and a bot. It is a native Unity project — there are no npm/yarn scripts, Makefiles, or CLI build commands. All building, running, and testing is done through the Unity Editor.

**Target platform:** Android. The game is locked to **landscape orientation only** (`allowedAutorotateToPortrait: 0`, `allowedAutorotateToPortraitUpsideDown: 0` in `ProjectSettings/ProjectSettings.asset`).

**Coin economy:** Win awards +20 coins, losing awards +1 consolation coin. Stored in `PlayerPrefs` under key `"Coins"` via `CoinManager`. `CoinManager.AddCoins(amount)` accepts negative values (used for purchases).

**PlayerPrefs keys** (all persistence is via PlayerPrefs — no save files):
| Key | Type | Default | Meaning |
|---|---|---|---|
| `"Coins"` | int | 0 | Coin balance (managed by `CoinManager`) |
| `"YellowShipOwned"` | int | 0 | 1 = yellow ship purchased |
| `"YellowRedShipOwned"` | int | 0 | 1 = yellow-red ship unlocked via `pizza1` |
| `"WhiteShipOwned"` | int | 0 | 1 = white ship unlocked via `godship` |
| `"PiratShipOwned"` | int | 0 | 1 = pirate ship purchased |
| `"SharkShipOwned"` | int | 0 | 1 = shark ship won from the loot box (0.5 % drop — the only way to get it) |
| `"KrakenWins"` | int | 0 | Level 7 wins counted toward the Kraken ship (0–3) |
| `"KrakenShipOwned"` | int | 0 | 1 = Kraken ship unlocked (3 Level 7 wins — the only way to get it) |
| `"Map2Unlocked"` | int | 0 | 1 = second map page (levels 8+, `Level_8.png`) unlocked by winning Level 7 (`MapProgress`); also set automatically if `"KrakenWins"` > 0 / Kraken owned and the key is missing; `resetl` sets it to 0 |
| `"SelectedShip"` | string | `"blue"` | Active ship: `"blue"`, `"yellow"`, `"yellowred"`, `"pirat"`, `"white"`, `"shark"`, or `"kraken"` |
| `"Promo_pizza1"` … `"Promo_pizza8"`, `"Promo_godship"`, `"Promo_shchuka"` | int | 0 | 1 = promo code already redeemed (`щука` uses the ASCII key `Promo_shchuka`) |
| `"FreeBoxes"` | int | 0 | Free loot boxes left (granted by `10box`; spent before coins) |
| `"Promo_10box"` | int | 0 | 1 = `10box` already redeemed |
| `"CurrentLevel"` | int | 1 | Highest unlocked level: 1–8 (`GameManager.MaxLevel = 8`) |
| `"Language"` | string | device language | UI language: `"en"`, `"ru"`, `"pl"`, `"vot"`, `"be"`, `"uk"`, `"es"`, `"zh"` or `"ar"` (managed by `Loc`) |

## Development Workflow

- **Git: work only on `main`.** Commit and push directly to `main` (`git push origin main`). **Never create other branches**: no feature, docs or PR branches. This overrides any default "branch first" guidance. Release tags (`v<version>`) go on `main` commits.
- Open the project in Unity 6 Editor to build, run, and test
- Edit C# scripts in VS Code with IntelliSense via the `visualstudiotoolsforunity.vstuc` extension
- Attach the VS Code debugger to a running Unity Editor instance using the "Attach to Unity" launch config (`.vscode/launch.json`)
- Unity Test Framework (com.unity.test-framework 1.6.0) is available for writing Play Mode and Edit Mode tests via the Unity Test Runner window
- **Rebuild scenes from scratch**: run `ShipButtlr > Build All` from the Unity menu bar — this executes `Assets/Scripts/Editor/GameSetup.cs`, which programmatically creates all materials, prefabs, and both scenes. Script-only changes (no scene/material changes) are picked up by Unity automatically without a rebuild.
- **Regenerate the Level 6 models**: `"C:\Program Files\Blender Foundation\Blender 4.5\blender.exe" -b --factory-startup --python 3d/level6/build_dreadhold.py` (Blender 4.5 installed). Writes `3d/level6/Dreadhold*.fbx` (incl. `DreadholdSeagull.fbx`) + `dreadhold.blend` and fails if any FBX is ≥ 2 MB; then run Build All to import them.
- **Regenerate the Level 8 models**: `"C:\Program Files\Blender Foundation\Blender 4.5\blender.exe" -b --factory-startup --python 3d/level8/build_jungle.py`. Writes `3d/level8/JungleIsland.fbx` + `StoneHead.fbx` + `StoneShip.fbx` + `jungle.blend`; fails if any FBX is ≥ 2 MB. Then Build All.
- **Regenerate the Level 7 models**: `"C:\Program Files\Blender Foundation\Blender 4.5\blender.exe" -b --factory-startup --python Tools/Blender/build_kraken.py`. Writes `3d/level7/*.fbx` + `KrakenTentacle.clips.json` / `Dolphin.clips.json` (clip frame ranges + tentacle reach) + `kraken.blend`; fails if any FBX ≥ 2 MB or any mesh > 3000 tris. Then Build All. Full encounter / tuning / debug docs: `Tools/Blender/README.md`.

### Unity Editor & Batch-Mode Integration

**Installed editor:** `C:\Program Files\Unity\Hub\Editor\6000.3.7f1\Editor\Unity.exe` (Unity Hub install, version matches the project).

Claude Code can't drive the editor UI, but it **can run Unity headless from the terminal in batch mode**. It can check compilation, run tests and run editor scripts without opening the editor. **The Unity Editor must be closed for this project first.** Unity locks the project (`Temp/UnityLockfile`), so a second instance on the same project fails.

Common commands (PowerShell; `-logFile` is required because batch mode prints nothing to the console). Use `Start-Process -Wait` so the shell waits for Unity to exit:

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.7f1\Editor\Unity.exe"
$proj  = "C:\project\battle-ship"

# Compile check: imports the project, compiles all scripts, quits. Look for "error CS" in the log.
Start-Process $unity -Wait -ArgumentList "-batchmode -nographics -quit -projectPath `"$proj`" -logFile `"$proj\Logs\batch_compile.log`""

# Run EditMode tests (use -testPlatform PlayMode for Play Mode tests). Results are NUnit XML.
# Do NOT pass -quit with -runTests; Unity exits by itself when the tests finish.
Start-Process $unity -Wait -ArgumentList "-batchmode -nographics -projectPath `"$proj`" -runTests -testPlatform EditMode -testResults `"$proj\Logs\TestResults_EditMode.xml`" -logFile `"$proj\Logs\batch_tests.log`""

# Run an editor method headless, e.g. rebuild all scenes/materials/prefabs (same as ShipButtlr > Build All):
Start-Process $unity -Wait -ArgumentList "-batchmode -quit -projectPath `"$proj`" -executeMethod GameSetup.BuildAll -logFile `"$proj\Logs\batch_buildall.log`""
```

Notes:
- `Start-Process -Wait` also waits for child processes (licensing client, Unity Hub) and can hang after Unity has exited. If it does, use `$p = Start-Process … -PassThru; $null = $p.Handle; $p.WaitForExit(600000)` instead.
- Exit code: 0 = success, 2 = tests failed, 3 = run/compile error. Always read the log file and the test-results XML. The exit code alone is not enough.
- `-executeMethod` needs a **static** method on a class in an `Editor` folder. `GameSetup.BuildAll` is `public static`. Omit `-nographics` for Build All because it creates materials, and rendering may be needed.
- PlayMode tests in batch mode run real scenes. Gameplay that needs input can be tested by calling public methods directly (e.g. `TakeDamage()`, `GameManager.BotDefeated()`), not by simulating keys.
- **Level 7 smoke test** (editor-side, no asmdef needed): `Start-Process $unity -Wait -ArgumentList "-batchmode -projectPath `"$proj`" -executeMethod KrakenSmokeTest.Run -logFile `"$proj\Logs\batch_smoke.log`""` (no `-quit`, no `-nographics`). Enters Play mode on Level 7, plays the natural flow, then drives every phase to victory via the debug API; writes `Logs/kraken_smoke.log` + `Screenshots/level7_play_*.png` + `level7_ink_overlay.png`; exit 0 = pass. Temporarily sets `"CurrentLevel"` to 7 and restores it (also `"KrakenWins"` / `"KrakenShipOwned"`, so the test never counts toward the unlock; the +20 coins are kept). The first render of a new shader variant in batch play mode can show the editor's async-compile placeholder (e.g. a white kraken) — not a game bug.
- **Level 8 heal-beam test** (editor-side): `-executeMethod JungleHealSmokeTest.Run -logFile …\Logs\batch_jungle.log` (no `-quit`, no `-nographics`). Enters Play mode on Level 8, turns the stone ship's AI off, parks it at 6 spots around the island with 1 HP and checks that the head faces it, the beam is on and HP goes up; then circles it (head must keep tracking) and restores full HP (beam off, head back to −Z). Writes `Logs/jungle_heal_smoke.log` + `Screenshots/level8_heal_*.png` (wide + `_face` close-up); exit 0 = pass. Temporarily sets `"CurrentLevel"` to 8 and restores it.
- **Level 8 net test** (editor-side): `-executeMethod JungleNetSmokeTest.Run [-netShip blue] -logFile …\Logs\batch_net.log` (no `-quit`, no `-nographics`). Level 8 Play mode: 48 s of natural play with a parked player (net interval 10–15 s, caught, slowed exactly 3 s), real input via a virtual keyboard (W held: caught ship moves at 40 %), then forced shots at a player crossing at 20 u/s with braking / reversing / hard turns after 0.25 / 0.4 / 0.55 s reaction. Writes `Logs/jungle_net_smoke.log` + `Screenshots/level8_net_<ship>_*.png`; exit 0 = pass. `-netGallery` instead only catches every player ship once (scene reloaded per ship), checks the net covers it (on top, rim at the water, footprint not oversized) and writes `level8_net_<ship>_chase/side/front.png`. `-netShip` temporarily sets `"SelectedShip"`; `"CurrentLevel"` and `"SelectedShip"` are restored. The test scripts run nested `IEnumerator` steps through their own stack (no Unity coroutines in `EditorApplication.update`).
- **Level screenshots** (edit mode): `-executeMethod ClaudeBridge.CaptureLevel7` (or `CaptureLevel6` / `CaptureLevel8`) renders preview shots into `Screenshots/`.
- **No unit tests exist yet.** To add them, create `Assets/Tests/EditMode/` and/or `Assets/Tests/PlayMode/`, each with an `.asmdef` that references `UnityEngine.TestRunner`, `UnityEditor.TestRunner` (EditMode only) and `nunit.framework.dll`. Game scripts live in the default `Assembly-CSharp`, which an asmdef **cannot reference**, so the scripts would first need their own asmdef (e.g. `Assets/Scripts/ShipButtlr.asmdef` referencing `Unity.InputSystem` and `UnityEngine.UI`, with the `Editor` folder getting a separate editor-only asmdef).
- PlayerPrefs written by tests are the editor's real PlayerPrefs (Windows registry). Tests should save and restore keys such as `"Coins"` and `"CurrentLevel"`, or call `PlayerPrefs.DeleteAll()` only when that's acceptable.
- **Signed Android AAB build** (`Assets/Scripts/Editor/AndroidBuild.cs`, also menu `ShipButtlr > Build Android AAB`): `Start-Process $unity -Wait -ArgumentList "-batchmode -quit -projectPath `"$proj`" -buildTarget Android -executeMethod AndroidBuild.BuildAab -versionName 0.9.0 -versionCode 10 -logFile `"$proj\Logs\batch_android.log`""` → `aab/ShipWar-<versionName>.aab`. `-versionName` / `-versionCode` are written into `ProjectSettings.asset` (the version code must go up for every Play upload). Keystore `C:/project/key.keystore`, alias `ship`; passwords come from `C:\project\keystore.txt` (line 1 keystore, line 2 key, outside the repo, never commit) and are cleared from PlayerSettings after the build. Look for `[AndroidBuild] SUCCESS` / `FAILED` in the log. Exit code 1 = failed. A full IL2CPP build takes ~10 min.
  - **Known failure — "Access is denied" (2026-11-15):** the build failed 4 times in a row with `Couldn't execute program '…/ld.lld.exe': Access is denied`, `Building …\*.o failed with output: Access is denied` and `ninja: fatal: CreateProcess: Access is denied` (`:unityLibrary:buildCMakeRelWithDebInfo`). A different tool failed each time. **Cause:** third-party antivirus on this PC — **Avast** (`AvastSvc`) and **Reason Cybersecurity / ReasonLabs EPP** (`rsEngineSvc`) — intermittently refusing process creation under the build's heavy parallel load. Windows Defender and Smart App Control are off and not involved. Spawning the linker 200× on its own never failed. Unity's sandboxed shell is not the cause (the same error happened with the sandbox disabled). An "Internal build system error … backend process appears to still be running" seen once was the same crash.
  - **Fixes:** (1) just **re-run the build**. Bee/IL2CPP/Gradle keep finished work, so every retry gets further (it succeeded on attempt 5). After an internal-backend crash, delete `Library/Bee/Player*` first. (2) Permanent fix: add `C:\project\battle-ship` and `C:\Program Files\Unity\Hub\Editor\6000.3.7f1` as exclusions in **both** Avast and Reason (or pause them while building). (3) Building from the editor menu has worked before.
  - **Verify the AAB** with the bundled JDK (`…/PlaybackEngines/AndroidPlayer/OpenJDK/bin`): `jarsigner -verify aab/ShipWar-<v>.aab` → "jar verified". `keytool -printcert -jarfile <aab>` SHA-256 must match the `ship` key: `A2:8C:03:BC:…:DA:FE:27:7E`.
- **Google Play upload**: `Tools/upload_play.py --key C:/project/play-service-account.json --aab aab/ShipWar-<v>.aab --track internal [--status draft]` (Play Developer API v3; needs `pip install google-api-python-client google-auth` and a service account invited in Play Console > Users and permissions with release rights). Use `--status draft` while the app has never been published. Package `com.mataco.seewargame1`.
- **Release tagging (required):** after every successful Play upload, commit the version bump, then create an annotated tag `v<versionName>` on that commit (e.g. `git tag -a v0.9.0 -m "ShipWar 0.9.0 (versionCode 10) — Google Play internal testing"`) and `git push origin v<versionName>`. Releases so far: `v0.9.0` (code 10, internal), `v0.9.1` (code 11, internal — 9 languages), `v0.9.2` (code 12, internal — new main menu with live ship battle).
- APK/AAB output folders: `apk/`, `aab/` (the `*_BackUpThisFolder_*` / `*_DoNotShip` folders are build by-products, not for upload or git).
- Live editor control (enter Play mode, read the console, screenshots) would need a third-party Unity MCP bridge package. **None is installed.**

## Player Controls

- **Move**: WASD or arrow keys (forward/back/turn) **or virtual joystick** (left side of screen on Android)
- **Fire**: Space or left mouse button **or tap right side of screen** — 2 s cooldown between shots
- **Ink shot (Kraken ship only):** E **or the round INK button** (bottom-right) — 12 s cooldown

## Architecture

### Tech Stack
- **Engine:** Unity 6000.3.7f1 with Universal Render Pipeline (URP) 17.3.0
- **Input:** Unity New Input System 1.18.0 — gameplay scripts poll `Keyboard.current` / `Mouse.current` / `Touchscreen.current` directly rather than using the generated `InputSystem_Actions` class
- **UI:** Legacy `UnityEngine.UI` (`Text`, `Image`, `Button`, `InputField`) — not TextMeshPro. `GameSetup` uses `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`. Canvas mode: `ScreenSpaceOverlay`, `ScaleWithScreenSize` at 1920×1080.
- **Scripting:** C# targeting .NET Standard 2.1

### Key Directories
- `Assets/Scripts/` — all game logic scripts
- `Assets/Scripts/VirtualJoystick.cs` — mobile joystick; exposes `Direction` (Vector2 −1…1); uses UI pointer events (`IPointerDownHandler`, `IDragHandler`, `IPointerUpHandler`)
- `Assets/Scripts/FireZone.cs` — mobile fire zone; exposes `IsPressed`; polls `Touchscreen.current` in `Update()` (NOT UI events — avoids blocking the End Panel buttons)
- `Assets/Scripts/Editor/GameSetup.cs` — editor-only tool; run via `ShipButtlr > Build All`
- `Assets/Scenes/MainMenu.unity` / `Assets/Scenes/GameScene.unity` — the two scenes in build order
- `Assets/Prefabs/` — `Torpedo.prefab`, `ExplosionEffect.prefab` (created by Build All)
- `Assets/Materials/` — URP Lit materials (created by Build All); includes Water, Sand, Grass, TreeTrunk, TreeLeaves, Skybox, Player, Bot, Torpedo
- `Assets/Settings/` — URP render pipeline assets; PC and Mobile variants (`PC_RPAsset`, `Mobile_RPAsset`)

### Scene Flow
`MainMenu` → `GameScene` (play) → `MainMenu` (main menu button) or reload `GameScene` (play again). Scene names passed to `SceneManager.LoadScene` must match exactly: `"MainMenu"` and `"GameScene"`.

### Shop System

The Shop is a modal overlay panel on the MainMenu canvas, built entirely in `BuildShopPanel()` inside `GameSetup.cs`. All shop state is driven by `MainMenu.RefreshShopUI()` — this is the single method that reads PlayerPrefs and sets `SetActive` / `interactable` on every shop widget. Call it whenever state might have changed (on open, after buy, after sell, after select, after promo redemption).

**Four tabs** — TO BUY / BOUGHT / STATS / LOOT BOX (content panels toggled via `ShowToBuyTab()` / `ShowBoughtTab()` / `ShowStatsTab()` / `ShowLootBoxTab()`; each hides the other three):
- **To Buy** — shows ship cards for purchasable unowned ships (top area), plus a **Promo Code section** at the bottom (anchors 0.02–0.98 × 0.02–0.50 within ToBuyContent). The promo section has a label, a legacy `InputField`, a REDEEM button, and a feedback `Text`.
- **Bought** — shows all owned ships. Blue ship is always present. Each purchasable ship's card has: SELECT button + SELL button (both hidden when that ship is selected; replaced by "✓ SELECTED" label). Selling is blocked on the currently selected ship.

**Promo codes** (`MainMenu.OnRedeemPromoCode()`): valid codes are defined in the static array `MainMenu.s_validPromoCodes` (`pizza1`–`pizza8`, `godship`, `щука`). Each grants +5 coins once — except `щука`, which grants **+250** (`RewardFor(code)`); used codes are tracked in PlayerPrefs via `PromoPrefsKey(code)` (`"Promo_<code>"`, or `"Promo_shchuka"` for `щука`). Input is lower-cased with `ToLowerInvariant()`, so `ЩУКА` also works. Feedback: green on success, orange for already-used, red for invalid.

- **`pizza1` special case**: also sets `"YellowRedShipOwned" = 1` and shows "+5 COINS + SHIP!" feedback.
- **`godship` special case**: also sets `"WhiteShipOwned" = 1` and shows "+5 COINS + SHIP!" feedback.
- **`resett` special code**: not in `s_validPromoCodes`; handled first in `OnRedeemPromoCode()`. Iterates `s_validPromoCodes`, subtracts each code's `RewardFor(code)` coins and clears the PlayerPrefs flag for each redeemed code; if `pizza1` was reset, also clears `"YellowRedShipOwned"`; if `godship` was reset, also clears `"WhiteShipOwned"`; clears `"SharkShipOwned"` if owned (no coin deduction); clears the Kraken ship and its win progress (`KrakenUnlock.Reset()`, no coin deduction); also resets `"PiratShipOwned"` and deducts 200 coins if owned. Reverts `"SelectedShip"` to `"blue"` if any reset ship was selected. Shows cyan feedback. Can be used any number of times (not stored in PlayerPrefs).
- **`10box` special code**: not in `s_validPromoCodes` (gives no coins); handled in `OnRedeemPromoCode()` before the valid-code check. One-time (`"Promo_10box"`): grants 10 free loot boxes via `LootBox.AddFreeBoxes(10)`. `resett` clears its flag and sets `"FreeBoxes"` to 0.
- **`resetl` special code**: not in `s_validPromoCodes`; handled in `OnRedeemPromoCode()` before the valid-code check. Sets `"CurrentLevel"` to 1 and immediately updates `MainMenu.levelText` to "LEVEL: 1" so the top-right HUD reflects the reset without a scene reload. Also locks map page 2 (`MapProgress.Lock()`). Shows cyan feedback. Can be used any number of times (not stored in PlayerPrefs).
- **Future-proofing**: add new codes to `s_validPromoCodes` and `resett` covers them automatically. If a new code unlocks a ship, add the ship-revocation logic to the `pizza1WasReset`-style check in the `resett` block.

**Loot Box tab** (`LootBox.cs`, component on the `ShopPanel` root; tab content built by `GameSetup.BuildLootBoxContent()`):
- "SEA CHEST" card (chest drawn from Images) with price + OPEN button on the left, POSSIBLE DROPS table on the right. The table rows are generated from `LootBox.Drops`, so the displayed odds always match the real ones.
- Costs `LootBox.Price` = **65 coins**, unlimited purchases. **Free boxes** (`LootBox.FreeBoxes`, PlayerPrefs `"FreeBoxes"`) are spent first — OPEN / OPEN AGAIN then read "(FREE)". A small red **"BOXES: N"** badge sits in the top-right of the chest card (built at runtime by `LootBox.EnsureCounter()`, updated in `RefreshButton()`). OPEN is disabled when there are no free boxes and coins < 65 (`LootBox.RefreshButton()`, also called from `RefreshShopUI()`).
- Drop table (`LootBox.Drops`, chances sum to 100): 10 coins 49.5 % (gray) · 50 coins 16.5 % (light blue) · 100 coins 12 % (blue) · yellow ship 11 % (purple) · pirate ship 5.5 % (pink) · 250 coins 4 % (gold) · 1000 coins 1 % (red) · shark ship 0.5 % (teal, tile shows a metal ship icon with the shark picture).
- Already-owned ship drops are refunded at sell price instead: yellow → 75 coins, pirate → 100 coins, shark → 1000 coins (`SharkDuplicateCoins`; promo-only ship has no sell price).
- The reward is rolled and saved **immediately** when OPEN is pressed (quitting mid-animation never loses it); the coin counter is held back until the reveal. `CoinManager.AddCoins(amount, playSound: false)` is used for the silent grant.
- **Opening animation** (case-roulette style): a full-shop overlay built at runtime (`LootBox.EnsureOverlay()`) with a masked horizontal strip of 60 reward tiles (rarity-tinted, rarity bar at the bottom, coin diamond or mini ship icon). The rolled reward sits at tile 50; the strip scrolls with a quartic ease-out over 6.5 s (unscaled time) and stops at a random point inside the winning tile under a gold centre marker. A tick (`click`, pitch 1.35) plays each time a tile passes the marker. Reveal: winning tile pulses, "YOU GOT: …" in the rarity colour, `victory` sound for ships / ≤10 % drops, otherwise `coins`. Then OK (close) and OPEN AGAIN (65) buttons appear.

**Ship card pattern in Bought tab:**
- Standard (purchasable) ships — blue, yellow: ColorSwatch `(0.05,0.45)–(0.95,0.92)`, ShipNameText `(0,0.30)–(1,0.43)`, bottom strip `(0.04–0.26)`: SELECT (left, 0.05–0.52) + SELL (right, 0.55–0.95, red tint), replaced by "✓ SELECTED" label when selected.
- Non-sellable ships — yellow-red, white (promo), shark (loot box only), kraken (Level 7 reward): same swatch/name layout but **no SELL button**; SELECT spans full width `(0.05–0.95)`. Yellow-red swatch uses two nested `Image` children (bottom half yellow, top half red). White swatch is a single solid `Color.white` image on a dark gray `(0.15, 0.15, 0.15)` card background. Shark swatch is a metal-gray `Image` with a child `RawImage` + `SharkSwatch` component that shows the runtime-drawn shark picture (`AspectRatioFitter` set from the texture's aspect, 3.0). Kraken swatch works the same way with `KrakenSwatch` (`KrakenShipVisual.CardTexture`).

**BoughtContent card grid positions** (anchor coords within BoughtContent):
| Card | anchorMin | anchorMax |
|---|---|---|
| Blue | (0.02, 0.70) | (0.32, 0.98) |
| Yellow | (0.35, 0.70) | (0.65, 0.98) |
| Kraken | (0.68, 0.70) | (0.98, 0.98) |
| YellowRed | (0.02, 0.38) | (0.32, 0.66) |
| Pirat | (0.35, 0.38) | (0.65, 0.66) |
| White | (0.02, 0.06) | (0.32, 0.34) |
| Shark | (0.35, 0.06) | (0.65, 0.34) |

**Adding a new purchasable ship:** add its card to ToBuyContent and BoughtContent in `BuildShopPanel()`, add corresponding `public GameObject`/`public Button` fields to `MainMenu`, add `PlayerPrefs` key for ownership, add a new `"SelectedShip"` string value, and extend `RefreshShopUI()` and `ApplySelectedShip()` (in `PlayerShip.cs`) to handle the new variant.

**Adding a new promo-only ship:** add its card to BoughtContent only (not ToBuyContent), add `public GameObject`/`public Button` fields to `MainMenu`, add `PlayerPrefs` ownership key, handle in `RefreshShopUI()` and `ApplySelectedShip()`, add the unlock to the relevant promo code's special-case block in `OnRedeemPromoCode()`, and add ship-revocation to the `resett` block (model after the `pizza1WasReset` pattern).

**Runtime ship appearance** is applied in `PlayerShip.ApplySelectedShip()` — called from `Start()` after the default HP/health-bar setup. It reads `"SelectedShip"` from PlayerPrefs, looks up the matching `ShipStats` from `ShipData`, and sets `moveSpeed`, `maxHP`, `currentHP`, `fireInterval`, and `torpedoDamage` from it, then sets hull/cabin colors and refreshes the health bar. The yellow-red ship uses split colors: yellow hull + red cabin. The **shark ship** (`"shark"`) hides the box hull/cabin renderers (Hull BoxCollider stays for torpedo hits) and calls `ModernShipVisual.Build()`, which generates a modern grey-metal warship entirely in code: custom pointed-bow V-hull mesh, deck, bow gun, VLS + missile canisters, superstructure/bridge, mast with spinning radar (`RadarSpin.cs`), funnel, hangar + CIWS dome, helipad with a **3D shark statue** (`BuildHelipadShark()`: 2.6-unit lofted body with smooth normals and a runtime skin texture — blue back, cyan flanks, white belly, orange stripe, red mouth with teeth, gill slits — plus wedge fins with orange tips, yellow/black sphere eyes, on a stand pole; head to starboard). A procedurally drawn, colourful shark picture (royal-blue → cyan body, white belly with orange stripe, orange fin tips, yellow eye, red mouth, jumping out of cyan waves) (`ModernShipVisual.SharkTexture`, 384×128, shark fills ~85 % of the height, background = hull metal colour so it blends in) is applied as a decal on both hull sides (≈ 5.8 × 1.9 units — the whole straight mid-hull from waterline to deck edge), facing the bow. No model/texture assets — materials are cloned from the hull's material at runtime. All ship stats are centrally defined in `Assets/Scripts/ShipData.cs`.

### Kraken Ship (Level 7 reward)

- **Unlock** (`KrakenUnlock.cs`): every Level 7 win calls `KrakenUnlock.RegisterWin()` from `GameManager.TriggerVictory()`; the **3rd** win (`WinsNeeded`) sets `"KrakenShipOwned"`. Free, can't be sold, not auto-selected. `GameManager.rewardText` (`RewardText` on the End Panel) shows only "NEW SHIP: KRAKEN!" on the unlocking win; the win progress (1/3, 2/3) is deliberately **never shown** to the player. Wins from before this feature were never saved, so they don't count.
- **Visual** (`KrakenShipVisual.cs`, built by `PlayerShip.ApplyKrakenShip()`): generated in code, no assets — dark hull with gold rails, glowing portholes, red carpet, twin gun, bow trident, and a stern throne with a small crowned Kraken King. Static parts are merged into one mesh per material, using the `internal` helpers of `ModernShipVisual` (`Mat`, `Part`, `Ring`, `MeshObject`, `MeshBuilder`). Hull and throne stay below y ≈ 5.9 so the chase camera sees over them. `KrakenTentacles.cs` animates eight tentacles as one mesh (vertices recomputed in `LateUpdate`, no garbage). The box Hull collider stays for torpedo hits.
- **Ink shot** (`InkShot.cs`, `PlayerShip.TryFireInk()`): a torpedo dressed as an ink blob (`Torpedo.jamSeconds > 0`), so every `ITorpedoTarget` reacts to it. 1 damage, 12 s cooldown. An enemy ship it hits can't fire for 3 s (`BotShip.JamGuns()`, ink stains on the hull while `IsJammed`; a new hit restarts the timer); bosses and pillars only take the damage. Collisions between the latest ink shot and the latest player torpedo are ignored (they share a spawn point).
- **INK button** (`InkButton.cs`): built at runtime only for this ship, bottom-right (190×190 at (−150, 150)), with a cooldown pie and seconds. Inserted just below `EndPanel` in the sibling order and hidden on game over. It uses UI pointer events; `FireZone` skips touches that **start** on it (and `PlayerShip` ignores mouse clicks over it), so tapping it doesn't fire a torpedo.

### Mobile Controls (Android)

Both keyboard and touch inputs are active simultaneously — works in Editor (keyboard) and on device (touch).

**Virtual Joystick** (`VirtualJoystick.cs`):
- Fixed position, bottom-left of HUD canvas: 260×260 circle at anchoredPosition `(150, 150)` from the `(0,0)` anchor
- Background circle (white, 25 % alpha) + inner stick circle (white, 75 % alpha, 110×110)
- Uses Unity UI pointer events — `raycastTarget = true` on its Image, so it participates in the UI event system
- `PlayerShip` reads `virtualJoystick.Direction` (Vector2) and adds it to keyboard forward/turn each frame

**Fire Zone** (`FireZone.cs`):
- Covers the right 55 % of screen (`anchorMin.x = 0.45`), transparent Image with **`raycastTarget = false`**
- Uses `Touchscreen.current` in `Update()` — checks if any active touch has `position.x > Screen.width * 0.45f`
- **Do NOT switch to UI pointer events** — doing so would re-introduce the bug where the transparent panel absorbs taps meant for the End Panel "PLAY AGAIN" / "MAIN MENU" buttons (FireZone is the last sibling in the HUD canvas, so it would be the topmost raycast target)
- `PlayerShip` reads `fireZone.IsPressed` in `HandleFiring()`; automatically returns false when `GameManager.IsGameOver`

**`PlayerShip.HandleMovement()` input order:**
1. Read keyboard (null-checked — `Keyboard.current` is null on Android with no physical keyboard)
2. Add joystick direction, clamp result to −1…1
3. Apply movement

**HUD canvas sibling order** (matters for raycast priority — last = topmost):
`PoopSplat` (L6 seagull droppings, not a raycast target) → `InkSplat` (L7 kraken ink, not a raycast target) → `PlayerHP` → `BotHP` → `BossHP` (L7 boss bar, raycasts off, hidden unless L7) → `InkButton` (runtime, Kraken ship only) → `EndPanel` → `CoinText` → `LevelText` → `JoystickBackground` → `FireZone`

### Core Script Relationships

```
CoinManager (DontDestroyOnLoad singleton — spawned in MainMenu, survives to GameScene;
             duplicate in GameScene is silently destroyed by Awake singleton check)

GameManager (non-persistent singleton, IsGameOver)
  ├── PlayerShip  → TakeDamage() → GameManager.PlayerDefeated()
  │               → PushOutOfIslands() / PushOutOfShip() — code-based collision
  │               → TryShake() → GameManager.ShakeCamera()
  ├── BotShip     → TakeDamage() → GameManager.BotDefeated()
  │               → PushOutOfIslands() / PushOutOfShip() — code-based collision
  │               → Level 3: ApplyPiratShipVisual() hides red box hull/cabin, instantiates
  │                 Assets/Models/PiratShip/pirat_ship.fbx scaled to 12 units (hull length)
  ├── Torpedo     → routes damage via isPlayerTorpedo flag + root tag lookup
  ├── HealthBar   → driven by SetHealth(current, max) calls from ships
  │               → scales fill RectTransform localScale.x (not fillAmount); pivot (0, 0.5)
  ├── IslandData  → data component on each island root; stores radius for collision
  └── CameraFollow → Shake() coroutine (unscaledDeltaTime); shakeOffset applied
                     directly to transform.position AFTER the lerp (not inside it)
                     → Start() snaps to correct position instantly (no lerp drift on game start)
                     → follows player at distance=21.6, height=8.8, smoothSpeed=5
                     → looks at target.position + Vector3.up*5 (tilted up to show sky)
```

**GameManager** is a non-persistent singleton (not `DontDestroyOnLoad`). It sets `Time.timeScale = 0f` on game-over and restores it to `1f` on scene reload. `ShakeCamera(duration, magnitude)` is the public entry point for all camera shake — do not call `CameraFollow.Shake()` directly.

**BotShip visual**: Bot ship type is determined by level at runtime in `BotShip.Start()`:
- **Level 1** — **Red ship**: hull/cabin painted red `(0.70, 0.10, 0.10)` via `ApplyColorShipVisual()`. Hull 12 units; collision half-radius = 6f; `minPlayerDist = 18f`.
- **Level 2** — **Red ship**: same as Level 1 red bot.
- **Level 5** — **Red ship**: same as Level 1 red bot.
- **Level 4 (survival)** — **Black ship**: box geometry scaled down by 1/1.5 (root `localScale = (0.667, 0.667, 0.667)`), hull/cabin painted near-black. Hull world length ≈ 8 units; collision half-radius = 4f; `minPlayerDist = 14f`.
- **Level 3** — **Pirate ship** (`pirat_ship.fbx`): box MeshRenderers are disabled, FBX instantiated as a child and auto-scaled so its longest XZ axis = 12 units. Both player and bot share the same `pirat_ship.fbx` asset (`Assets/Models/PiratShip/`). The Hull BoxCollider stays active for torpedo hits.

`ApplyBotShipVisual(isBlack, isPirat, isRed)` in `BotShip` dispatches to `ApplyBlackShipVisual()`, `ApplyPiratShipVisual()`, or `ApplyColorShipVisual(color)` (red for L1/L2/L5, blue fallback). The same `ApplyPiratShipVisual()` logic exists in `PlayerShip` for when the player selects the pirate ship. The FBX is exported from Blender (Z-up, `bakeAxisConversion: 0`) so rotation `(-90°X, 270°Y, 0°Z)` is applied before AABB measurement.

**Black ship** is bot-only (not available in the shop). It appears only on Level 4.

**Purple ship** is bot-only (`ShipData.Purple`: speed 13, HP 1, torpedo dmg 1, fire delay 2.3 s, size 0.5). Spawned only on Level 5 when the red bot is destroyed: `GameManager.BotDefeated()` destroys the red ship and `SpawnPurpleShips()` instantiates 2 copies of `botShipPrefab` at the wreck position (±4 units along its right vector, same heading), setting `BotShip.spawnAsPurple = true` before `Start()` runs. Purple ships are scaled to 0.5, painted `(0.50, 0.15, 0.70)`, use hull half-radius 3f and `minPlayerDist = 13f`, and don't drive the bot HP bar (it is hidden once they spawn). Victory on Level 5 fires only after both purple ships are sunk.

**BotShip AI** has two states — `AIM` and `REPOSITION` — in a forward-only attack-run loop:
- `AIM` (default) → rotates bow toward player (`RotateToward`), advances via `MoveForwardClamped()`, fires when player is within 10° of the bow and cooldown is ready, then transitions to `REPOSITION`.
- `REPOSITION` (post-fire) → rotates to a peel-off heading perpendicular to the player (random side, ±25° jitter), drives 24 units (2 hull lengths) forward via `MoveForwardClamped()`, then returns to `AIM`.

Bot fires every 1.6–2.4 s (randomised), with a 2 s initial delay. Torpedoes are aimed directly at the player's position, but the bot can only fire when the player is within the 10° forward arc (`FiringArc = 10f`) — no side-shots.

**18-unit floor** (`MinPlayerDist = 18f` — 1.5 hull lengths): all movement goes through `MoveForwardClamped()`. Steps that would cross inside 18 units from the player are projected onto the 18-unit ring — the bot slides/circles at the boundary rather than stopping or fleeing. The bot **never retreats** regardless of HP.

**Movement constraints**: bot moves forward only (`transform.forward`) — no strafing. Rotation and movement are strictly separated; only one `RotateToward` call per frame per state.

**Torpedo** collision first looks for an `ITorpedoTarget` in the hit collider's parents (L6 pillars, L7 kraken / sunfish / jellyfish / throne — `OnTorpedoHit(torpedo)` returns true when the torpedo is used up), then uses `collision.transform.root` to reach the ship script, since ships are multi-object hierarchies (root → Hull, Cabin, TorpedoSpawn). Tags used: `"Player"`, `"Enemy"`, `"Wall"`, `"Island"`. Collisions against friendly ships are silently ignored. Self-collision on spawn is prevented by a 0.1 s `Invoke` delay. Torpedoes explode on island base colliders (islands are tagged `"Island"`).

### Game Balance Values
| Stat | Value |
|---|---|
| Ship HP — blue / yellow | 7 |
| Ship HP — yellow-red | 8 |
| Ship HP — pirate | 7 |
| Ship HP — white (godship) | 1000 |
| Ship HP — shark | 6 |
| Ship HP — kraken | 15 |
| Ship HP — black (bot L4) | 2 |
| Ship HP — purple (bot L5 split) | 1 |
| Ship HP — gunboat (bot L6) | 3 |
| Torpedo damage — blue / yellow / yellow-red / black | 1 |
| Torpedo damage — pirate / shark | 1.2 |
| Torpedo damage — kraken | 2 |
| Kraken ink shot | 1 damage, enemy ship can't fire for 3 s, 12 s cooldown |
| Torpedo speed | 50 units/s |
| Torpedo lifetime | 5 s |
| Player fire cooldown — blue / yellow / yellow-red | 2 s |
| Player fire cooldown — pirate | 1.5 s |
| Player fire cooldown — shark | 1.6 s |
| Player fire cooldown — kraken | 1.2 s |
| Bot fire interval | ±20% of ship base delay |
| Player move speed — blue ship | 20 units/s |
| Player move speed — yellow ship | 40 units/s (2× blue) |
| Player move speed — yellow-red ship | 24 units/s (1.2× blue) |
| Player move speed — pirate ship | 20 units/s (same as blue) |
| Player move speed — shark ship | 32 units/s |
| Player move speed — kraken ship | 35 units/s |
| Bot move speed — L1/L2 (red) | 20 units/s |
| Bot move speed — L3 (pirate) | 20 units/s |
| Bot move speed — L4 (black) | 15 units/s |
| Bot fire delay — L1/L2 (red) | 1.7 s base (±20%) |
| Bot fire delay — L4 (black) | 2.5 s base (±20%) |
| Ship — stone (bot L8) | 11 HP, 18 units/s, torpedo dmg 1.5, fire delay 1.7 s base (±20%), size 1.15 |
| L8 stone-ship net | every 10–15 s, range 8–45, bow arc ±40°, slows the player to 40 % speed for 3 s, no damage |
| Bot move speed — L5 purple | 13 units/s |
| Bot fire delay — L5 purple | 2.3 s base (±20%) |
| Yellow ship cost | 150 coins |
| Yellow ship sell price | 75 coins (half price) |
| Pirate ship cost | 200 coins |
| Pirate ship sell price | 100 coins (half price) |
| Promo code reward | 5 coins (`щука`: 250 coins) |
| Loot box price | 65 coins (unlimited) |
| L6 pillar HP | 5 player-torpedo hits each (3 pillars) |
| L6 cannon damage | 1 per cannonball hit (lands within the hull footprint ±3 × ±6.5) |
| L6 bomb damage (after 2 pillars down) | 2, area radius 7.93 around the impact |
| L6 cannon fire interval | 5 s (±15 %) per cannon, range 10–110, full 360° traverse |
| Bot move speed / fire delay — L6 gunboat | 18 units/s / 2.2 s base (±20%) |
| L7 (all in `KrakenLevelConfig.asset`, SL = 12 u) | arena Ø 7 SL; tentacle slam 1 dmg, 1.5 s telegraph, ≤ 3 at once, 20 s; whirlpool Ø 7.5 SL, pull 9–19.5 u/s, 3 s, emergence 2 dmg; kraken 5 HP, 5 s surfaced, ink 1 dmg + 80 % screen for 1 s + 0.5 s fade; Phase 2 arena Ø 14 SL walled by 48 rocks (1 HP per contact); sunfish 2 HP; throne 8 HP, after 4 damage +1 HP, shield again + 5 more jellyfish (once); 4 jellyfish 1 HP, 1 dmg sting; rocks 1 dmg; 7 victory dolphins |

### Arena & Environment
- **Sea plane**: 2000×2000 units (scale 200), covers the full visible horizon
- **Gameplay area**: Ships soft-clamped to ±95 on X and Z; Y always forced to 0
- **Walls**: Invisible `BoxCollider`-only at ±105 — catch torpedoes and other physics objects
- **Sky**: Procedural skybox (`Skybox/Procedural` shader) with sun disk wired to the directional light via `RenderSettings.sun`
- **Islands**: 6 decorative islands (flat cylinders, sandy base + green top) placed at ±42–80 units from center, each with 2–3 procedural trees (cylinder trunk + sphere canopy). Island positions and tree layout are deterministic (seeded `System.Random`).

### Collision System (No Rigidbody on Ships)
Both ships move via direct `transform.position +=` — Unity physics does not run on them. Collision is resolved in code each frame after the position update:

- **Ship vs island**: `PushOutOfIslands()` in each ship script. Reads `IslandData[]` (found in `Start()`). Circle-vs-circle in XZ: `shipRadius = 6f` (hull half-length), pushes ship center to `islandRadius + 6` from island center.
- **Ship vs ship**: `PushOutOfShip()` in each ship script. Combined minimum distance = 12 units (6 per ship).
- Island base `CapsuleCollider` is kept (not destroyed) so torpedoes physically collide with them. Tree and grass-top colliders are destroyed.

### Levels System

Eight levels share a single GameScene. Level state persists via `"CurrentLevel"` PlayerPrefs key (highest unlocked level — never decreases).

- **Level 1** — open water, red bot ship: all 6 islands are parented under `IslandsRoot`. `GameManager.Awake()` calls `islandsRoot.SetActive(false)` when `playingLevel == 1`. Island collision is a no-op.
- **Level 2** — island map, red bot ship: `IslandsRoot` active; islands behave as before.
- **Level 3** — Skull Shoals, pirate bot ship: `Islands3Root` active; one skull island + 6 rocks.
- **Level 4** — Volcano, survival mode: `Islands4Root` active; central Vulcano.fbx island. **Win condition: survive 120 s without dying.** One black ship spawns at game start (the scene's BotShip); an additional black ship spawns every 11 s (up to 5 total). Bots that are destroyed are simply removed — no game over. A countdown timer (`TimerText`, 48pt white bold, top-centre HUD) is shown; the bot HP bar is hidden. When the timer hits 0, all remaining bots are destroyed and `TriggerVictory()` is called. **Volcano eruption**: the volcano island has a `VolcanoEruption` component that launches a `VolcanoStone` projectile every 5 s, aimed at the player's current XZ position. Stones arc up from the volcano top `(0.5, 13.5, 1.4)` with `VertSpeed=22`, `Gravity=14`; time-of-flight is solved analytically so the stone lands on target. On impact the stone spawns a `SplashEffect` (blue-white burst particles), shakes the camera, and deals **3 damage** to the player if within 8 units. Prefabs: `Assets/Prefabs/VolcanoStone.prefab`, `Assets/Prefabs/SplashEffect.prefab` (created by Build All). Scripts: `VolcanoStone.cs`, `VolcanoEruption.cs`. **Atmosphere**: Level 4 swaps the skybox to `SkyboxMaterial_L4.mat` (gray overcast, no sun disk) and dims the directional light to intensity 0.5 with a cool gray color — applied in `GameManager.Start()`. **Clouds**: 43 cloud objects parented under `Level4_Clouds` (activated only for Level 4 in `GameManager.Awake()`). Clouds are built by `GameSetup.CreateCloud()` from 4 overlapping sphere primitives (no colliders). Each cloud has a `CloudDrifter` component that orbits the volcano center at a fixed linear speed of 10.5 units/s (angular speed = linearSpeed / radius × Rad2Deg, so all clouds move at the same perceived pace). Cloud color is lerped per-cloud from dark gray `(0.50, 0.50, 0.53)` at radius 0 to light gray `(0.90, 0.90, 0.92)` at radius 150, using inline `new Material()` (not saved as asset files). One special central cloud sits stationary at `(0, 22, 0)` directly above the volcano mouth, is 1.3× normal size, and slowly self-rotates at 6°/s around its Y axis (`CloudDrifter.selfRotateSpeed`). 14 inner clouds orbit at 15–50 units radius; 28 outer clouds orbit at 50–150 units radius; all go the same direction. **Lightning strike**: the volcano island also has a `LightningStrike` component. Every 15 s it snapshots the player's XZ position and spawns a `LightningMarker` prefab there — a flat transparent red disc (radius 12 units, `Assets/Prefabs/LightningMarker.prefab`) just above the water surface. After 1.99 s, the marker is destroyed and 3 `LightningBolt` instances are spawned from the central cloud base `(0, 17, 0)` down to the strike centre (bolts 2 and 3 have ±2-unit XZ jitter). Each bolt is a `LineRenderer` with 8 segments zigzagging between endpoints; it flashes 7 times (0.12 s on / 0.23 s off ≈ 2.45 s total) using `WaitForSecondsRealtime` then self-destructs. A ground-level white particle burst (`LightningEffect.prefab`) also fires at the strike point. Camera shakes `(0.4 s, 0.35)`. **Damage per flash**: the main bolt (bolt 1 only, so 1 hit per flash, not 3) checks on every flash whether the player is within 12 units of the strike centre and deals 1 damage each time — even though the red marker is already gone. Up to 7 damage per strike if the player stays inside. Logic lives in `LightningBolt.SetDamage()` / `TryDamagePlayer()`; skipped when `GameManager.IsGameOver`. The lightning bolt material is saved as `Assets/Materials/LightningBoltMaterial.mat` (URP/Lit, white + emission) — **must be a saved asset** or it will appear pink. Scripts: `LightningStrike.cs`, `LightningBolt.cs`. Prefabs: `LightningMarker.prefab`, `LightningBolt.prefab`, `LightningEffect.prefab`.
- **Level 5** — Anchor Bay, red bot ship (L1/L2 stats); when the red ship sinks it splits into **2 purple ships** at the same spot — win after both are sunk: `Islands5Root` (`Level5_AnchorBay`) active. Two islands in the middle, built by `GameSetup.BuildAnchorBay()` from `Assets/Models/AnchorBay/` (copied from `3d/anchor/` by Build All): **AnchorIsland1** (right, +X as seen from player spawn) uses `targetRadius = 33.6` like L3/L4 (footprint 53.76, collision radius 26.88); **AnchorIsland2** (left, −X) is 3× smaller across (`targetRadius = 11.2`, radius 8.96). Edge-to-edge gap = 24 units (2 ship lengths); the pair is centred on x = 0 → centres ≈ (+20.96, 0, 0) and (−38.88, 0, 0). **Anchor hazard** (`AnchorHook.cs`, on AnchorIsland1): `AnchorModel.fbx` (largest dimension = 53.76 / 5 ≈ 10.75) rests on the island's −Z side (Y found by an editor-time raycast against temporary MeshColliders in `GameSetup.SurfaceHeight()`). After 10 s idle it homes onto the player at 60 u/s (chain `LineRenderer`, saved `AnchorChainMaterial.mat`), hooks the ship and calls `PlayerShip.BeginPull(island centre, 30)` — player input is ignored (firing still works) and the ship is dragged toward the island. When `PlayerShip.PushOutOfIslands()` resolves contact with **any** island (`PullCrashed`) or after a 6 s timeout, it calls `EndPull()`, shakes the camera, and reels back at 45 u/s; the 10 s idle timer restarts once it is back. The anchor deals no damage itself — the crash is charged by the island-collision rule below.
- **Level 6** — Dreadhold, castle island on three pillars (no regular bot ship): `Islands6Root` (`Level6_Dreadhold`) active, built by `GameSetup.BuildDreadhold()` from the Blender models in `Assets/Models/Dreadhold/` (generated by `3d/level6/build_dreadhold.py`, copied by Build All; imported with `bakeAxisConversion = true`, so no runtime rotation/scaling; FBX material slots `L6_*` are remapped to saved URP materials of the same name by `RemapL6Materials()`). Layout constants (`L6*` in GameSetup) must match the Python script.
  - **Island** at the origin: rocky mass at sea level (r≈23 at the waterline) flaring to an overhanging rim (r≈26, y≈6.6) with a grassy top and a flat plateau (y 10, r 16). `IslandData.radius = 24`; torpedo `CapsuleCollider` r 22.5 (height 80, so it's full-radius at torpedo height and stays inside the pillar ring). Rock + castle + cannons live under a `Visual` child (`CastleIsland.sinkRoot`).
  - **Pillars** (`CastlePillar.cs`): 3 at r 26.5, angles 180° / 60° / 300° (the first faces the player spawn), standing in the water under rock corbel lips. Highlighted by pulsing emissive rune bands (one per drum — they double as the HP read-out), a glowing ring on the water and a bobbing arrow `Marker` at y 11. Collider: capsule r 2.2 (y −1.5…7); own `IslandData` r 2.5 (counts for the L5+ crash rule). **5 player-torpedo hits** each (`Torpedo` checks `GetComponentInParent<ITorpedoTarget>()` — implemented by `CastlePillar` —` before the tag logic; bot torpedoes just explode): hits 1–4 swap drum *n* (bottom → top) for its cracked `_Damaged` mesh, darken its rune (`L6_RuneDead`), throw `Chunk` debris (`FallingPiece.cs`, scripted gravity, no Rigidbody) and tilt the pillar 1.5° outward; hit 5 disables the collider/IslandData and topples every drum + capital outward into the sea (splashes, sink, self-destruct).
  - **Each collapse** (`CastleIsland.OnPillarCollapsed`): the island sags 2° toward the lost support and **one enemy gunboat** spawns 12 units outward (`GameManager.SpawnLevel6Boat` → `botShipPrefab` with `BotShip.spawnAsBoat = true`: `ShipData.Boat`, 2/3 scale like the black ship, `DreadholdBoat.fbx` visual via `BotShip.AttachModel()`, turned 180° about Y by `BotShip.BoatYawFix` because the FBX imports bow −Z, no HUD bar; destroyed boats are just removed). The scene `BotShip` is destroyed in `GameManager.Awake()` and the bot HP bar hidden.
  - **Cannons** (`CastleCannon.cs`): 6 total, one on top of each **edge tower** of the hexagonal outer wall (r 13.5, top y 10 + 6.3, angles 0°, 60° … 300°); none on the wall segments or the keep. The cannon pivots are children of `Visual`, **not** of `CastleModel` — the castle FBX root carries the ≈ 90° X axis-fix rotation, so positions given in its local space land off the towers. Build All raycasts each spot against the castle mesh (`SurfaceHeight()`), seats the cannon on the hit and logs `Orientation FAIL — Cannon_i on edge-tower top` if it is not at the expected tower top. Each cannon traverses the full **360°** (no blind zones, 90°/s); when the player is 10–110 units away it pitches the barrel to the launch angle and fires every 5 s (±15 %, staggered start) once aimed within 3°. Each shot spawns the muzzle flash (`ExplosionEffect`) plus **grey smoke** (`Assets/Prefabs/CannonSmoke.prefab`, built by `GameSetup.CreateCannonSmokePrefab()`, saved `CannonSmokeMaterial.mat` + `SmokePuffTexture.asset`) blown out along the barrel. `Cannonball.cs` (prefab `Assets/Prefabs/Cannonball.prefab`, sphere, no collider) flies ballistically (g 14, flight time `clamp(dist/35, 1.2, 3)` s, aimed at the player plus 50 % lead) and deals **1 damage** if it lands within the player hull footprint, otherwise splashes. **Bomb mode**: once **2 pillars** are destroyed (`CastleIsland.BombMode`, `BombsAfterPillars = 2`), every cannon shot is a bomb (`Cannonball.Launch(vel, bomb: true, target)`): 1.7× bigger, glowing red `L6_Bomb` material, a red warning disc (the `LightningMarker` prefab scaled to radius 7.93) on the landing spot during flight, and a big explosion on impact. Area damage: **2 HP** if the player ship's centre is within `Cannonball.BombRadius` = **7.93 units** (half the 12-unit lightning radius, then +15.5 %, +6.3 %, +7.1 %, +0.5 %) or the bomb lands on the hull.
  - **Finale**: when the third pillar falls, `GameManager.BeginLevel6Finale()` removes boats, cannonballs and bot torpedoes, stops the cannons and makes the player invulnerable (`PlayerShip.TakeDamage` returns while `Level6Finale`). The island shakes for 2 s, then sinks 45 units over 6 s (tipping, rim splashes, camera shakes), then `Level6Cleared()` → `TriggerVictory()`.
  - **HUD**: `ObjectiveText` ("PILLARS LEFT: N", 40 pt white bold with outline, top-centre — same slot as the L4 timer) shown only on L6 via `GameManager.SetObjective()`.
  - **Seagull** (`SeagullSpawner.cs` on `Level6_Dreadhold`, `Seagull.cs`, `CameraSplat.cs`): every **15 s** (`SeagullSpawner.Interval`; none after game over or during the finale) a seagull (`Assets/Prefabs/Seagull.prefab`, built by `GameSetup.CreateSeagullPrefab()` from `DreadholdSeagull.fbx`) flies in from 50 units out toward the camera, turns round to hover tail-first ~4.6 units in front of the lens and drops a white blob onto it. The flight is in **camera-local space** (`[DefaultExecutionOrder(100)]`, runs after `CameraFollow`). The FBX has separate `Body`, `WingL/WingR` (pivot at the shoulder) and `WingTipL/WingTipR` (pivot at the wrist) objects; `Seagull.Awake()` re-parents the tips under the wings and flaps both in code (tips lag in phase). The flap axis comes from the geometry, and Build All turns the model so the beak faces +Z (it logs `Orientation OK/FAIL — DreadholdSeagull …`). On impact `CameraSplat.Splat()` draws a fresh random dropping (blob + splash arms + drips + specks, cream/grey-green with a gloss highlight) into a screen-aspect texture. A binary search sizes it so it covers **45 %** of the screen (`CoverageTarget`). The texture is shown on the full-screen `PoopSplat` RawImage (first HUD child, `raycastTarget = false`) stays **fully opaque for 3 s** (`HoldDuration`), then fades out linearly over **3 s** (`FadeDuration`, unscaled time). Sounds: `seagull_cry` (arrival and leaving) and `poop_splat`. Both are synthesised `.wav` files from `python 3d/level6/make_seagull_sounds.py`.
  - Model sizes: every `Dreadhold*.fbx` is < 100 KB (limit 2 MB, enforced by the script).
- **Level 7** — Kraken's Throne, two-phase boss (no regular bot ship: the scene `BotShip` is destroyed in `GameManager.Awake()`, which also moves the player to `GameManager.Level7PlayerStart` (0, 0, −24) inside the arena): `Islands7Root` (`Level7_KrakensThrone`) active, built by `GameSetup.BuildKrakensThrone()` in **`Assets/Scripts/Editor/GameSetup.Kraken.cs`** (GameSetup is a `partial` class) from `Assets/Models/Kraken/` (Blender models from `Tools/Blender/build_kraken.py`, copied from `3d/level7/`). Runtime scripts in `Assets/Scripts/Kraken/`. Full description, state diagram, tuning and debug keys: **`Tools/Blender/README.md`**.
  - **State machine**: `BossEncounterController` on the root — Intro → P1_Tentacles → P1_Whirlpool → P1_Surfaced → (P1_Dive → P1_Tentacles, kraken HP kept | P1_KrakenDeath) → P2_Sunfish → P2_ThroneRise → P2_Jellyfish → P2_Rocks (→ once the throne has lost `secondWaveAfterDamage` HP: `Heal(1)`, shield, `secondWaveJellyfish` → P2_Jellyfish → P2_Rocks) → Victory → Done. Phase 2 (`SetPhase2`) doubles the arena (`phase2ArenaScale`) and raises `edgeRockCount` rocks (`KrakenEdgeRock.prefab`: `IslandData` + capsule) on its edge — contact damage comes from the L5+ island rule; actors read the current radius from `BossEncounterController.ArenaRadius`. Victory spawns `dolphinCount` dolphins (runtime copies of the scene one) in a ring around the ship. Actors (`TentacleAttacker` ×8 + 2 throne throwers, `Whirlpool`, `SurfacedKraken`, `Sunfish`, `ThroneKraken`, `Jellyfish` prefab, `DolphinApplause`) animate themselves and call back into the controller (`ResolveSlam`, `LaunchRock`, `OnBossDamaged`, `OnJellyfishKilled`, `OnThroneRisen`, `GetZone`/`ReleaseZone`, `Splash`).
  - **Config**: every number lives in `KrakenLevelConfig` (ScriptableObject, `Assets/Config/KrakenLevelConfig.asset`, distances in ship lengths). Build All **creates it only when missing** (tuning survives rebuilds) and re-measures `shipLength` from the player Hull collider.
  - **Arena**: 7 SL circle at the origin with a runtime-built glowing ring. `PlayerShip.SetArenaConstraint()` clamps the ship inside (released during the whirlpool; when re-enabled with the ship outside, the wall shrinks back at 14 u/s instead of snapping). Other new `PlayerShip` hooks: `SetExternalDrift()` (whirlpool pull), `ApplyKnockback()`, `RefreshIslands()`, `CurrentHP` / `MaxHP`. `PushOutOfIslands()` skips disabled `IslandData` (the throne's is enabled once it has risen).
  - **Telegraphs**: `DangerZone` (`KrakenDangerZone.prefab`, pooled) — faint outer disc + inner disc that fills it exactly when the attack lands; red = slam / emergence / throne rise, purple = ink, orange = rock. Ink and rocks are pooled `ArcProjectile`s (`InkProjectile.prefab`, `KrakenRockProjectile.prefab`).
  - **Ink overlay**: second `CameraSplat` instance (`InkSplat`, ink palette). `CameraSplat` now has serialized style fields (`coverageTarget`, `holdDuration`, `fadeDuration`, colours, gloss — defaults = the L6 seagull values) plus `Pregenerate(n)` / `ShowCached()` (3 ink splats baked at level start, no spike on hit).
  - **HUD**: `BossHUD` bar (`BossHP`, top-centre under `ObjectiveText`) shows the current boss (KRAKEN / SUNFISH / KRAKEN KING), dimmed while submerged, cyan while shielded; the phase sentence goes to `ObjectiveText` via `GameManager.SetObjectiveText()`.
  - **Animation**: `KrakenTentacle.fbx` and `Dolphin.fbx` are Generic rigs; Build All splits one Blender timeline into clips from the `.clips.json` and builds `Assets/Animations/Kraken/Tentacle.controller` (Idle, Rise, Windup, Slam, Recover, Throw, Sink) / `Dolphin.controller` (Jump, Applaud). Code drives states with `CrossFadeInFixedTime` (no transitions). Build All samples the Slam clip to verify the tip lands flat along +Z and to measure the reach (the tentacle needs a 180° yaw fix after import — applied automatically).
  - **Whirlpool shader**: `Assets/Shaders/Whirlpool.shader` (`ShipButtlr/Whirlpool`, URP unlit transparent spiral, `_Alpha` driven per instance). The funnel mesh is drawn almost flat just above the opaque sea plane.
  - **Victory**: throne sinks, the dolphin leaps out ~16 u ahead of the ship and claps, then `GameManager.LevelCleared()` → `TriggerVictory()`. `GameManager.SetPlayerInvulnerable(true)` during the sequence (`PlayerInvulnerable` also covers the L6 finale).
  - **Debug** (Editor / development builds): F1–F9 jump to a state, F10 = 1 damage to the current target, runtime `DBG` button row on the HUD; gizmos for arena, tentacle ring, whirlpool, emergence zone, throne radius.
- **Level 8** — Jungle Temple, one **stone ship** bot (classic duel, win = sink it): `Islands8Root` (`Level8_JungleTemple`) active, built by `GameSetup.BuildJungleTemple()` in **`Assets/Scripts/Editor/GameSetup.Jungle.cs`** from `Assets/Models/JungleTemple/` (Blender models from `3d/level8/build_jungle.py`, copied by Build All, `bakeAxisConversion = true`, `L8_*` material slots remapped to saved URP materials by `RemapL6Materials()`; both models get a 180° yaw fix `L8YawFix` like the L6 boat). One island at the origin: sandy beach (r ≈ 22.5 at the waterline), grassy hill, 13 palm trees, bushes, shore rocks, a wooden dock (−X after the yaw fix) and a giant moss-capped **ancient stone head** with lianas set into a rock outcrop, facing −Z (the player spawn). `IslandData.radius = 23.5`, torpedo capsule r 22. Build All logs `Orientation OK/FAIL — JungleIsland …` / `StoneShip …`.
  - **Stone ship** (`ShipData.Stone`, `BotShip` when `PlayingLevel == 8`): rough stone hull with boulders grown into its sides, a boulder cabin, stone stern mast and bow cannon, overgrown with moss and lianas. Root scaled 1.15 (`shipHullRadius` 6.9, `minPlayerDist` 18.9); the visual is `Assets/Prefabs/StoneShipVisual.prefab` (built by `CreateStoneShipVisualPrefab()`, bow +Z, L8 materials) attached via `BotShip.AttachModel()` (`stoneShipModel` field); drives the normal bot HP bar.
  - **Net cannon** (`StoneNetLauncher.cs` + `StoneNet.cs`, added to the stone ship at runtime by `BotShip.Start()`, no Build All, no assets): every **10–15 s** (`MinInterval` / `MaxInterval`) the bow cannon (muzzle at ship-local (0, 3, 4.6)) shoots a rope net with 8 stones on its rim — only when the player is in the bow arc (±40°) and 8–45 units away; otherwise the due shot waits until the bot has turned onto the player. **No warning marker.** Ballistic flight (g 20, `clamp(dist / 40, 0.75, 1.3)` s), aimed at the player's position after the flight time from its measured velocity (full lead), opening on the way. Caught when the landing point is within ±(6 + 0.6 × 4) along the player's hull axis and ≤ 3.8 across it: the net mesh is rebuilt as a tent over the ship (from the ship's mesh bounds: top on its highest point, capped at y 7 so tall pirate masts poke through; footprint capped at ±5.5 × ±8.1 around the hull because the Kraken tentacle mesh reports oversized bounds; rim with the stones just above the water; rope thickness and stones never stretch). Rope colour: dark brown on the light ships (yellow, yellow-red, white), pale hemp on all others and in flight and the ship is **slowed for 3 s** (`PlayerShip.ApplySlow(0.4, 3)`: 40 % move speed, 70 % turn rate; a new net restarts it; `IsSlowed` / `SpeedMultiplier` / `SlowTimeLeft`), then the net slides off and sinks. A miss splashes and sinks. Holding course is always caught; with a ~0.25 s reaction braking, reversing or a hard turn escapes, by 0.4–0.55 s only reversing does (`JungleNetSmokeTest`). Respects the ink jam. Sounds: launch `big_explosion` (pitch 1.5, quiet) + `anchor_throw`, catch `anchor_hook` + `hit_island`, miss `splash`.
  - **Statue heal beam** (`StatueHealBeam.cs`, added to the stone ship at runtime by `BotShip.Start()`, no Build All): while the stone ship has **≤ 5 HP** (and > 0), a wavy green emissive `LineRenderer` beam runs from the stone head's right eye (island position + (−1.2, 16.2, −7.45)) to the ship, with a glowing orb in the eye, and heals it **+1 HP every 2 s** (`BotShip.Heal()`, capped at max HP; first heal 2 s after the beam appears). The beam switches off once HP is above 5, on defeat or game over. While healing, the **stone head turns to face the ship** (yaw around the neck, any angle, shortest way, 60°/s `HeadTurnSpeed`) and keeps tracking it; the beam and the 2 s heal timer start only once the face is within 6° (`AimTolerance`) of the ship. After healing the head turns back to −Z. The beam starts at the `Eye` point that turns with the head. The head is a separate model, `StoneHead.fbx` (exported by `build_jungle.py`, origin = neck base `HEAD_PIVOT` (0, 10.8, −5)); Build All puts it under `JungleIsland/StoneHead` (a rotation-free pivot) with the `Eye` child, and logs `Orientation OK/FAIL — StoneHead seated on the torso`. Materials are emissive clones of the hull material. Sounds: `thunder` (pitch 1.8, quiet) when the beam starts, `coins` (pitch 0.7) on each heal.
- **Island collision damage (Level 5+)**: from `PlayingLevel >= 5`, every new player-ship collision with any island costs **1 HP** (`PlayerShip.PushOutOfIslands()`, constants `IslandCrashDamageFromLevel` / `IslandCrashDamage`). Counted once per contact (edge-triggered via `wasTouchingIsland`, with a 0.5-unit `IslandTouchMargin` hysteresis) — scraping along the coast does not drain HP every frame. Applies to manual collisions and anchor-pull crashes alike; bots are unaffected.
- **Ship collision damage (Level 8 only)**: bumping into the stone ship costs the player **1 HP** per new contact (`PlayerShip.PushOutOfShip()`, constants `ShipCrashDamageLevel` / `ShipCrashDamage`, edge-triggered via `wasTouchingShip` with the same 0.5-unit hysteresis; the stone ship takes no damage). Contact distance = 6 + `BotShip.HullRadius` (6.9 for the stone ship). The stone ship is solid like an island (`BotShip.solidHull`): it never pushes itself out of the player and `MoveForwardClamped()` does not snap it out to the `minPlayerDist` ring — inside that ring a step that would bring it closer becomes a slide around the player at the current distance (never closer, never pushed out), so the player is stopped against its hull and the bot never freezes in `REPOSITION` next to a parked player. Crash effect `ShipCrashEffect.Play()` (runtime, no Build All): dusty orange burst (torpedo `ExplosionEffect`), 10 stone chips / hull splinters (`FallingPiece`), `island_crash` + `hit_ship`, camera shake (0.45 s, 2.2). Other levels: ship contact does no damage.
- **Progression**: `TriggerVictory()` (and `BotDefeated()` for levels 1-3) advances `"CurrentLevel"` by 1, capped at `GameManager.MaxLevel` (8). Level 7 victory goes through `GameManager.LevelCleared()`. Loss never changes the level.
- **Play Again after win**: advances to `playingLevel + 1` (capped at `MaxLevel`, so a Level 7 win goes on to Level 8 and a Level 8 win replays Level 8). Play Again after loss replays the same level.
- **UI**: A `"LEVEL: X"` text (black, 30pt) sits below the coin counter (top-left, anchoredPosition `(20, -75)`) on both the MainMenu canvas (`MainMenu.levelText`) and the GameScene HUD (`GameManager.levelText`). GameManager sets it from `playingLevel` in `Start()`.
- **Coin text color**: yellow (`Color.yellow`) on both canvases. **Level text color**: black (`Color.black`).

### Map Panel

A full-screen map modal on the MainMenu opened via the **MAP** button (between PLAY and SHOP). Shows a treasure-map image with clickable island hit areas.

**Map images** live in `Assets/Resources/` (copied from `images/` at project root by `GameSetup.CopyMapImages()` during Build All, imported as Sprites):
- `Level_1.png` — Coral Cove bright, rest dim. Shown when `CurrentLevel == 1`.
- `Level_2.png` — Coral Cove + Pirate's Rest bright. Shown when `CurrentLevel >= 2`.
- `Level_3.png` / `Level_4.png` / `Level_5.png` / `Level_6.png` / `Level_7.png` — shown when `CurrentLevel >= 3 / 4 / 5 / 6 / 7`.

**Runtime flow** (`MainMenu.cs`):
- `OnMapClicked()` → calls `RefreshMapImage()` (loads correct sprite via `Resources.Load<Sprite>()`) → sets `island2Button`…`island7Button.interactable` based on `CurrentLevel` → shows panel.
- `OnIsland1Clicked()` … `OnIsland7Clicked()` → sets `MainMenu.levelToPlay = 1…7` → loads GameScene.
- `OnCloseMapClicked()` → hides panel.
- **Map pages** (`MainMenu.EnsureMapPager()` / `ShowMapPage()`, built at runtime — no Build All needed): page 0 = levels 1–7 (`Level_1…7.png`), page 1 = levels 8+ (`Level_8.png`), unlocked by a Level 7 win (`GameManager.TriggerVictory()` → `MapProgress.Unlock()`). Once unlocked, round amber arrow buttons (left/right edge, 150×150) and two page dots (bottom centre) appear; ←/→ keys also switch pages. The map opens on the newest unlocked page. Island1–7 buttons are hidden on page 1. Page 1 has a runtime `Island8Button` (Jungle Temple, anchors (0.03, 0.17)–(0.22, 0.41) on `Level_8.png`, interactable when `CurrentLevel >= 8`) → `OnIsland8Clicked()`; islands 9–14 on that image are not playable yet (no "coming soon" banner). `MainMenu.Start()` raises `"CurrentLevel"` to 8 when map 2 is unlocked but progress is still 7 (Level 7 beaten before Level 8 existed).

**`MainMenu.levelToPlay` static override** (session-only, not persisted):
- Default `-1` — GameManager falls back to `PlayerPrefs.GetInt("CurrentLevel", 1)`.
- Set by map island buttons before loading GameScene.
- `GameManager.Awake()` reads it into `private int playingLevel`, then resets `levelToPlay = -1`.
- `MainMenu.Start()` also resets it to `-1` as a safety guard.
- Normal PLAY button never touches `levelToPlay` — always plays the current progress level.

**`GameManager` fields for level tracking:**
- `private int playingLevel` — which level this session is actually running (set in Awake, used for HUD and PlayAgain logic).
- `private bool wonLastGame` — set true in `BotDefeated()`, false by default. Used in `PlayAgain()` to decide whether to advance.

**Map panel structure** (built by `GameSetup.BuildMapPanel()`):
- `MapPanel` (full-screen, dark overlay) → `MapImage` (fills panel, sprite swapped at runtime) + `Island1Button`…`Island7Button` (transparent hit areas) + `CloseButton` (top-right "X").
- Island button anchors are calibrated against image pixel positions (image ≈ 600×400). **Do not estimate — measure from the island body, not the label text:**

| Button | anchorMin | anchorMax | Notes |
|---|---|---|---|
| Island1 (Coral Cove) | (0.07, 0.17) | (0.19, 0.31) | bottom-left |
| Island2 (Pirate's Rest) | (0.20, 0.47) | (0.32, 0.61) | middle-left |
| Island3 (Skull Shoals) | (0.23, 0.15) | (0.39, 0.31) | bottom-center |
| Island4 (Storm Isle) | (0.37, 0.38) | (0.60, 0.72) | center — volcano body, NOT the label to its right |
| Island5 (Anchor Bay) | (0.66, 0.38) | (0.86, 0.56) | right — island body on Level_5.png (1536×1024 px ≈ x 1010–1330, y 450–640) |
| Island6 (Dreadhold) | (0.58, 0.68) | (0.79, 0.92) | top-right — castle + rock on Level_6.png (≈ x 890–1215, y 80–330 px), label excluded |
| Island7 (Kraken's Throne) | (0.80, 0.71) | (0.96, 0.91) | far top-right — tentacles + spires on Level_7.png (≈ x 1225–1475, y 90–295 px), label excluded |

**4-button MainMenu layout** (anchor Y bands):
- PLAY: 0.56–0.65 | MAP: 0.44–0.53 | SHOP: 0.32–0.41 | QUIT: 0.20–0.29
- **Runtime restyle** (`MenuStyler.cs`, called from `MainMenu.Start()`, no Build All needed) overrides the layout above. Left side: dark left/bottom fade + vignette (`MenuOverlay`, first canvas child); title top-left (cream, serif OS font via `Font.CreateDynamicFontFromOSFont` — Georgia / Noto Serif …, built-in font for ZH / AR) with an art-deco rule; PLAY / MAP / SHOP / QUIT are left-aligned text items (x 110, y 0.565 / 0.455 / 0.38 / 0.305; PLAY amber 84 pt, others cream 52 pt) whose button Image is an amber hover bar (alpha 0 in Normal/Selected) plus a diamond marker on a thin vertical rule; `MenuItemFx` slides the label on hover / press. Coins (amber + coin icon) and level are top-right, left of the language globe. Right side: `MenuBattle.cs` (spawned by `MenuStyler.Apply`) re-frames the scene camera, sets a dusk skybox / low sun / fog, enlarges the `Water` plane and builds the blue (PlayerMaterial colour) and red (BotMaterial colour) ships from primitives; they circle each other around (10, 0, 8), turrets track, shells hit (fireball, smoke, debris, heel, burning) or miss (splash). Materials are clones of the Water material (URP Lit). Unscaled time; quiet sounds via `SoundManager.PlayAt`.

### Adding New Islands
Islands are created in `GameSetup.CreateIsland(Vector3 pos, float radius, int treeCount, mats, Transform parent = null)`. Each island root gets an `IslandData` component (runtime data) and the `"Island"` tag. All calls in `BuildGameScene()` pass `islandsRootGO.transform` as the parent so the levels system can toggle them. To add an island: add a `CreateIsland(...)` call in `BuildGameScene()` with `islandsRootGO.transform` as the parent — no other changes needed.

### Localization (EN / RU / PL / BE / UK / ES / ZH / AR / Votic)

`Assets/Scripts/Localization.cs` — static `Loc` class. **Keys are the English strings**; the table in the static constructor maps each key to Russian and Polish (`Add(en, ru, pl)`); Votic lines are added separately in `AddVotic()` (`Vo(en, vot)`); Belarusian, Ukrainian, Spanish, Chinese (Simplified) and Arabic in `AddMore()` (`More(en, be, uk, es, zh, ar)`). A missing entry falls back to English.
- **Arabic** (`ArabicText.cs`): legacy `Text` draws left-to-right and never joins letters, so `More()` stores Arabic already shaped: letters → presentation forms (isolated/final/initial/medial, lam-alef ligatures) and the string in visual right-to-left order (Latin/digit runs and `{0}` placeholders keep their order, brackets mirrored). `string.Format` fills placeholders afterwards. Write Arabic in normal logical order without diacritics; keep it short (single line — a wrapped Arabic line would come out in the wrong line order). `"{0}!"` is a key so the `!` lands on the correct side (and Spanish gets `¡…!`).
- **Chinese** relies on the OS font fallback of the dynamic `LegacyRuntime.ttf` font (works in the Windows editor and on Android, which ship CJK fonts); no font asset is bundled.
- **Votic (`vot`) is an unverified draft** written without a speaker (Finnic roots + Russian loans). Have it checked against the *Vadja keele sõnaraamat* or by a Votic speaker before relying on it. It is never chosen automatically (no `SystemLanguage` value), only via the selector.
- `Loc.T(key)` translates a literal, `Loc.F(formatKey, args)` translates a format string (`"COINS: {0}"`, `"LEVEL: {0}"` …). Every string that code writes to a `Text` must go through one of them.
- Scene texts built by `GameSetup` stay English in the scene. On every scene load and on every language switch, `Loc` rewrites every `Text` (incl. inactive) whose text is a known string in **any** language, so no Build All is needed. It also turns on best fit (`Loc.Fit`, down to half size) so longer translations shrink instead of overflowing. Two keys must never share a translation (a `[Loc]` warning is logged).
- Language: PlayerPrefs `"Language"`; on first launch it follows `Application.systemLanguage` (Russian, Belarusian, Ukrainian, Polish, Spanish, Chinese (any) and Arabic map to their language, otherwise EN). `Loc.Set(lang)` saves, retranslates and raises `Loc.Changed` (`MainMenu` refreshes coins / level / shop, `LanguageSelector` its highlight).
- `LanguageSelector.cs`: a **globe icon** (drawn in code, no image asset; small badge shows the current code, e.g. EN / ZH / AR) in the top-right of the main menu. Tapping it opens a dropdown listing the languages in their own names (ENGLISH, ESPAÑOL, POLSKI, РУССКИЙ, УКРАЇНСЬКА, БЕЛАРУСКАЯ, 中文, العربية, VAĐĐA (BETA); current one gold with ✓); tapping a language switches and closes it, tapping anywhere else closes it (invisible full-screen `Blocker`). Built at runtime by `MainMenu.Start()` and placed right after `CoinText` so the shop / map panels cover it. The language can only be changed in the main menu.
- **Adding UI text:** add an `Add("ENGLISH", "РУССКИЙ", "POLSKI")` line plus a `Vo(...)` and a `More(...)` line and use `Loc.T` / `Loc.F` in code. Map images (`Assets/Resources/Level_*.png`) have English island names baked in and are not translated; debug buttons (`DBG`, F-keys) stay English.

### Sound

`SoundManager.cs` is a self-bootstrapping `DontDestroyOnLoad` singleton (`[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`) — it is **not** in any scene and needs no Build All. It loads clips by name from `Assets/Resources/Sounds/<name>.ogg` (all CC0 from OpenGameArt; see `SOUND_CREDITS.md`).
- `SoundManager.Play(name, volume, pitchJitter, pitch)` — 2D one-shot from a 12-source pool. `SoundManager.PlayAt(name, worldPos, ...)` — same, volume falls off with distance from `Camera.main` (floor 0.3 at 160 units). Sources ignore `Time.timeScale`, so end-panel jingles play while paused.
- Looping `ocean_loop` ambience (volume 0.25) plays in every scene.
- Every `Button` in each loaded scene (including inactive panels) gets a `click` sound automatically via `sceneLoaded`.
- Hooks: torpedo fire (player/bot) → `torpedo_fire`; torpedo hits ship → `hit_ship`, hits island/wall → `hit_island`; ship sunk → `big_explosion` + `ship_sink`; new island contact → `island_crash`; victory/defeat → `victory` / `defeat`; `CoinManager.AddCoins` → `coins`; volcano launch → `big_explosion` (pitch 0.7), stone impact → `splash`; lightning → `thunder`; anchor throw / hook / reel → `anchor_throw` / `anchor_hook` / `anchor_reel`; L6 cannon shot → `big_explosion` (pitch 1.4, vol 0.45), cannonball miss → `splash`, hit → `hit_ship`, bomb impact → `big_explosion` (pitch 1.1); pillar hit → `hit_island`, pillar collapse → `big_explosion` (pitch 0.8); island sinking → `big_explosion` (pitch 0.5) + `ship_sink` (pitch 0.6); L6 seagull → `seagull_cry`, dropping hits the lens → `poop_splat`; L7 tentacle slam → `big_explosion` (pitch 0.6) + `splash`, whirlpool → repeating `splash` (pitch 0.55), kraken emerges → `big_explosion` (0.55) + `splash`, ink spit → `splash` (1.6), ink on the lens → `poop_splat` (0.7), boss hit → `hit_ship`, shield block → `hit_island` (1.7), shield pops → `big_explosion` (1.6), rock throw → `anchor_throw`, rock miss → `hit_island` (0.7), sinking → `big_explosion` + `ship_sink`, dolphin claps → `click` (0.75); Kraken ship ink shot → `splash` (1.6), ink impact → `poop_splat` (0.7). No new audio files.
- To add a sound: drop `<name>.ogg` into `Assets/Resources/Sounds/` and call `SoundManager.Play("<name>")`.

### Rendering
Two URP quality tiers:
- `PC_RPAsset` / `PC_Renderer` — full-quality desktop rendering
- `Mobile_RPAsset` / `Mobile_Renderer` — optimized mobile rendering

`MakeMat(assetName, color, smoothness, metallic)` creates and saves URP Lit materials. `ParticleMaterial()` creates the shared saved particle material (`Assets/Materials/ParticleUnlit.mat`, URP Particles/Unlit, soft round texture) used by `ExplosionEffect`, `SplashEffect` and `LightningEffect` — a `new Material()` assigned to a prefab renderer is not serialized (the prefab saved `{fileID: 0}` and the particles rendered magenta). Water uses `smoothness=0.8, metallic=0.1` for reflectivity; all other gameplay materials use defaults (0, 0).
