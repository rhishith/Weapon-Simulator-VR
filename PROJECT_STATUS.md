# Weapon-Simulator-VR — Project Status & Completion Tracker

> **Last Updated:** 2026-12-23
> **Unity Version:** `6000.7.0f1 (ea2b73bb28cf)`
> **Branch:** `Antigravity`
> **Latest Verified Commit:** `d2598d8` *(plus current pass updates below)*

This file tracks every completed milestone, current verification results, and remaining work so development can resume cleanly at any time.

---

## Completed

### Core Fixes & Unity 6000.7 Migration
- [x] Resolved stash conflicts in `ProjectSettings/ProjectVersion.txt` and `Packages/packages-lock.json` for Unity `6000.7.0f1` (`7af60b0`)
- [x] Fixed `WorkbenchHUD` missing persistent listeners, wrong initial tab highlight (`AR-B` -> `AR-C`), stale telemetry on weapon swap, and multi-pass `AssembleAllParts()` for `RealisticArmorer` mode (`768e7ac`, `23d043d`)
- [x] Fixed `WeaponGhostVisualController` self-unsubscribe on full assembly + cached sockets/ghosts (`768e7ac`)
- [x] Fixed `WeaponSocket` world-space snapping (`GetAttachTransform`), post-detach recycle cooldown preventing instant Frame +2 re-snap, and replaced `interactionLayers = 0` magazine lock with `IXRSelectFilter` (`768e7ac`, `d2598d8`)
- [x] Fixed `WeaponSlide` manual hand racking (`InteractableSelectMode.Multiple`, `LateUpdate` pose apply, slide-socket `CanSelect` bypass) + `PlayFromProfile` audio routing (`d2598d8`)
- [x] Fixed `WeaponSecondaryGrip` pivot-preserving rotation, single active grip ownership, and gimbal guard (`768e7ac`, `d2598d8`)
- [x] Fixed `WeaponSoundManager` pooled spatial audio (10 sources, `MasterVolume`, idle-source selection) and `WeaponHaptics.GlobalScale` (`768e7ac`, `b3e019c`, `d2598d8`)
- [x] Fixed `221` Play Mode kinematic velocity / `throwOnDetach` warnings -> **`0` warnings** (`d2598d8`)
- [x] Cleared Unity `6000.7.0f1` deprecation warnings/errors (`CS0618` `FindAnyObjectByType`/`FindObjectsSortMode`, `CS0619` `IXRSelectInteractable`, `UAC0009` `DEBUG` directive) (`23d043d`, `d2598d8`)
- [x] Fixed `WeaponBase` shared `InputActionReference` lifecycle and `DEBUG`-gated keyboard `E` eject fallback (`768e7ac`, `23d043d`, `d2598d8`)

### Features Built & Verified in Play Mode
- [x] `PartDataPopulator`: populated all **84 `PartData` assets** with realistic display names, masses (kg), and descriptions; fixed `SMG_N_Tigger.asset` -> `SMG_N_Trigger.asset` (`b3e019c`)
- [x] `WeaponCatalog.cs` + `WeaponCatalog.asset`: single source of truth for all 9 weapon platforms (`b3e019c`, `d2598d8`)
- [x] `WeaponAudioProfile.cs`: optional per-class `.wav`/`.ogg` foley clip bank with procedural fallback (`b3e019c`)
- [x] `WeaponInputBridge.cs`: controller face buttons (**A/X** = Eject Mag, **B/Y** = Release Locked Bolt) on all 9 prefabs (`b3e019c`, `d2598d8`)
- [x] `WeaponPart.cs`: velocity-scaled `OnCollisionEnter` drop audio + tray metadata (`b3e019c`)
- [x] `WeaponPartsTray.cs` + procedural numbered 4×3 `TrayGrid.png` / `M_MagneticTray.mat`: organized magnetic tray on `autopsy_table` at `(-1.12, 1.150, 0.80)` (`b3e019c`, `d2598d8`)
- [x] `WeaponDropRecovery.cs`: under-table recovery volume skipping held/socketed parts (`b3e019c`, `d2598d8`)
- [x] `WeaponExplodedView.cs`: smooth exploded blueprint view with pooled cyan guide lines & clean socket detach/reattach (`b3e019c`, `d2598d8`)
- [x] `WeaponTutorialController.cs`: automatic topological Disassemble -> Reassemble tutorial with `WeaponGhostVisualController` override and `assemblyMode` restore (`b3e019c`, `d2598d8`)
- [x] `GhostFresnel.shader` + `M_Ghost.mat`: single-pass stereo URP Fresnel rim + pulsing alpha shader (`_BaseColor.a = 0.35`, green/red hover MPB tints) (`d2598d8`)
- [x] `ArmorerChallengeController.cs` + `ChallengeRecordStore.cs`: timed speedrun, mistake counter, S/A/B/C rank, JSON persistence (`d2598d8`)
- [x] `ComfortSettingsPanel.cs`: master volume, haptics scale, snap/smooth turn, height offset, `PlayerPrefs` persistence (`d2598d8`)
- [x] `WeaponAttachment.cs` + `AttachmentSocket.cs` + `AttachmentSetupTool.cs`: **27 VR-ready attachment prefabs** under `Assets/_My Files/Prefabs/Attachments/` (`d2598d8`)
- [x] `WorkbenchHUD.cs` + `WorkbenchUIBuilder.cs`: **28 persistent UI buttons** (9 weapon tabs + 10 action buttons + ComfortPanel overlay) reading from `WeaponCatalog.asset` (`d2598d8`)
- [x] `WorkbenchScenePolish.cs`: shadowless `WorkbenchKeyLight` + `WorkbenchTrayFillLight`, persisted `WorkbenchVolumeProfile.asset` (ACES `Tonemapping` + Quest-friendly `Bloom`), safe weapon spawn `(-0.10, 1.32, 0.80)` (`d2598d8`)
- [x] `ProjectSettings.asset` hygiene (`WeaponSimStudio`, `1.0.0`, `com.weaponsimstudio.weaponsimulatorvr`), legacy `Grab Weapons/`/`Parts/`/`NewPartData.asset` removed, 7 inactive duplicate weapon roots + dangling `AR_B` missing prefab removed from `Main.unity` (`d2598d8`)
- [x] `WeaponProjectValidator.cs`: Edit-time validation suite passing (`Weapons=9, PartData=84, CatalogEntries=9, PersistentUIButtons=28`) (`d2598d8`)

### Current Pass (Completed)
- [x] Wired `AttachmentSocket` rail/muzzle/underbarrel/side-rail snap points onto all **9 weapon prefabs** (`Assets/Editor/WeaponAttachmentSocketBuilder.cs`)
- [x] Created **5 per-class `WeaponAudioProfile` `.asset` files** (`AR`, `Pistol`, `SMG`, `Shotgun`, `Sniper`) under `Assets/_My Files/Scriptable Objects/AudioProfiles/` and assigned them to `WeaponCatalog.asset` + all 9 weapon prefabs
- [x] Quest optimization pass (`Assets/Editor/QuestOptimizationTool.cs`): **73** Android `ASTC 6x6` (1024px) texture overrides on `Morgue Room PBR` + **91** static room prop objects marked `BatchingStatic | ContributeGI` in `Main.unity`
- [x] Built playable **`WorkbenchAttachmentRack`** (`Assets/Editor/AttachmentRackBuilder.cs`) on the left end of `autopsy_table` at `(-2.04, 1.150, 0.80)` with **8 curated grab-and-snap attachments** (`Optic_RedDot_A`, `Optic_Holo_B`, `Muzzle_Suppressor_A`, `Muzzle_Brake_A`, `Grip_Forward_A`, `Bipod_A`, `Laser_Tactical_Right`, `Light_Tactical_Left`)
- [x] Extended `WeaponDropRecovery.cs` to also recover dropped `WeaponAttachment`s (skipping held/attached ones)
- [x] Pinned `com.coplaydev.unity-mcp` in `Packages/manifest.json` from `#main` to exact lockfile hash `#4ce7dd3cc54e37e2ed6dc59cb5a047f3dccb3f50`
- [x] X-Ray / Cutaway shader (`Assets/_My Files/Shaders/XRayCutaway.shader`, `Assets/_My Files/Materials/M_XRay.mat`) + `WeaponXRayController` (with `0.25x` slow-motion toggle) wired on all **9 weapon prefabs** (`Assets/Editor/XRaySetupTool.cs`)
- [x] Interactive Firing Test Mode (`WeaponFiringController`, `ReactiveTarget`, `FiringRangeBuilder`) wired on all **9 weapon prefabs** + 3-target `TestTargetGallery` in `Main.unity`
- [x] Physical `MagReleaseCatch` (8 mag-fed weapons; skipped on `ShotGun_E`) & `BoltCatchPaddle` (all 9 weapons) trigger interactables added via `Assets/Editor/PhysicalControlsBuilder.cs`
- [x] Mixed Reality (Passthrough) workbench mode (`WeaponMRModeController`) attached to `WorkbenchHUD`
- [x] Added **X-Ray**, **Slow-Mo**, and **MR Mode** buttons with persistent `UnityEventTools` bindings in `WorkbenchHUD` (`ComfortPanel` -> `Row_Tools`)
- [x] Added `Assets/Editor/LightmapBakeTool.cs` (`Tools/Weapon Simulator/Bake Main Scene Lightmaps`) ready for interactive baking in Unity Editor (skipped slow CPU headless bake)
- [x] Re-validated all updates via Unity `6000.7.0f1` CLI (`WeaponProjectValidator.RunAllChecks` — `EXIT_CODE=0`, `Weapons=9, PartData=84, CatalogEntries=9, PersistentUIButtons=31`)

---

## Remaining / Incomplete

### Decisions Needed (Working Tree)
- [ ] **Unstaged Unity `6000.7.0f1` upgrade files (76 files):** Decide whether to commit or revert:
  - 69 `Assets/Samples/.../*.png.meta` texture importer bumps (`serializedVersion: 12 -> 13`)
  - `Packages/manifest.json` & `Packages/packages-lock.json` (`com.unity.pipeline: 1.2.0`)
  - `ProjectSettings/ProjectAuditorSettings.asset`, `ProjectSettings/QualitySettings.asset`
  - Untracked `.agents/`, `.claude/skills/`, `.github/`
- [x] **Pin `com.coplaydev.unity-mcp`** in `Packages/manifest.json` (pinned to `#4ce7dd3cc54e37e2ed6dc59cb5a047f3dccb3f50`; leave unstaged until deciding on `com.unity.pipeline: 1.2.0` in the same file)

### Assets & Hardware QA Required
- [ ] **Real firearm foley audio clips (`.wav`/`.ogg`):** Drop licensed clips into the 5 `WeaponAudioProfile` assets under `Assets/_My Files/Scriptable Objects/AudioProfiles/` (empty banks automatically fall back to procedural audio)
- [x] **Physical `MagazineReleaseButton` / `WeaponBoltCatch` mesh buttons** (added as `MagReleaseCatch` / `BoltCatchPaddle` trigger interactables on all 9 weapons)
- [ ] **Baked lighting / lightmaps** for `Main.unity` (run `Tools/Weapon Simulator/Bake Main Scene Lightmaps` via `LightmapBakeTool.cs` in Unity Editor after confirming final prop layout)
- [ ] **In-headset / Quest manual QA:**
  - Verify `WorkbenchHUD` facing & text readability at `1.22m`
  - Tune `GhostFresnel` pulse speed/alpha and `WeaponPartsTray` slot offsets visually
  - Test `ComfortPanel` sliders, snap/smooth turn, and seated/standing height
  - Build Android IL2CPP ARM64 APK and profile **72 / 90 Hz** frame timing on Meta Quest

### Optional Tier-2 Expansions
- [x] Interactive firing range (trigger squeeze, ammo counter, tracers, muzzle flash, recoil, reactive steel targets)
- [x] X-ray / cutaway internal mechanism slow-motion view (`0.25x`)
- [ ] Physical takedown pins & armorer punch/oil tools
- [x] Mixed Reality (Passthrough) desk workbench mode (using already-installed `AR Foundation` + `Android XR OpenXR`)
- [ ] Hand-tracking grip/pinch pose refinement (`com.unity.xr.hands`)
