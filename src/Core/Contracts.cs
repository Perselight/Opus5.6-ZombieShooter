using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

public enum WeaponId { Pistol9 = 0, Magnum500 = 1, Magnum5000 = 2, Knife = 3, Ak47 = 4, Ak50 = 5, M249 = 6 }
public enum AmmoType { Normal = 0, Piercing = 1, Explosive = 2 }
public enum AreaId { Approach = 0, Condition = 1 }
public enum WalkerType { Standard = 0, Armored = 1, Giant = 2, Runner = 3 }
public enum GroupKind { Mixed = 0, Standard = 1, Armored = 2, Giant = 3, Runner = 4 }
public enum WalkerStatus { Standing, Approaching, Attacking, Down, KnockedOut, GettingUp, Incapacitated, Dead }
public enum GunStat { FireRate = 0, Damage = 1, Impact = 2 }

/// <summary>Immutable data for one weapon (tables from the gameplay specification).</summary>
public sealed class WeaponDef
{
    public WeaponId Id;
    public int Slot;                // number key, 1..7
    public string Name;             // "9 mm service pistol"
    public string ShortName;        // "9 mm"
    public bool IsGun = true;
    public bool Automatic;
    public int Capacity;
    public float BaseRate;          // shots per second
    public float ReloadTime;        // seconds
    public float BaseImpact;        // game units
    public float BaseDamage;        // condition points for a plain torso hit
    public float AimTime;           // seconds from hip to sights
    public float Recoil;            // relative visible kick, 9 mm = 1
    public int[] Passes;            // piercing passes per impact level 0..5
    public float[] Radius;          // explosive radius in metres per impact level 0..5
    public string Blurb;
}

public static class Weapons
{
    public const int Count = 7;
    public const int MaxLevel = 5;

    public static readonly WeaponDef[] All =
    {
        new() { Id = WeaponId.Pistol9, Slot = 1, Name = "9 mm service pistol", ShortName = "9 mm", Capacity = 15, BaseRate = 6.25f, ReloadTime = 1.36f,
            BaseImpact = 12.5f, BaseDamage = 10f, AimTime = 0.14f, Recoil = 1f,
            Passes = new[] { 1, 1, 1, 1, 1, 2 }, Radius = new[] { 0.46f, 0.49f, 0.52f, 0.54f, 0.56f, 0.58f },
            Blurb = "Quickest gun to bring to the sights. The slide locks back when empty." },
        new() { Id = WeaponId.Magnum500, Slot = 2, Name = ".500 Magnum", ShortName = ".500 Magnum", Capacity = 5, BaseRate = 2.44f, ReloadTime = 2.06f,
            BaseImpact = 83f, BaseDamage = 36f, AimTime = 0.22f, Recoil = 3.2f,
            Passes = new[] { 3, 4, 4, 4, 4, 5 }, Radius = new[] { 0.87f, 0.93f, 0.98f, 1.02f, 1.06f, 1.10f },
            Blurb = "Silver five-shot revolver. A heavy shove and a pronounced kick." },
        new() { Id = WeaponId.Magnum5000, Slot = 3, Name = "5000 Magnum", ShortName = "5000 Magnum", Capacity = 5, BaseRate = 2.44f, ReloadTime = 2.06f,
            BaseImpact = 830f, BaseDamage = 58f, AimTime = 0.26f, Recoil = 5.2f,
            Passes = new[] { 11, 12, 13, 14, 15, 16 }, Radius = new[] { 1.88f, 2.00f, 2.10f, 2.20f, 2.29f, 2.37f },
            Blurb = "Reinforced revolver with ten times the .500's impact. Defeats the armored vest." },
        new() { Id = WeaponId.Knife, Slot = 4, Name = "Knife", ShortName = "Knife", IsGun = false, Capacity = 0, BaseImpact = 7f, BaseDamage = 13f, AimTime = 0.2f,
            Blurb = "Left click slashes. Right click stabs." },
        new() { Id = WeaponId.Ak47, Slot = 5, Name = "AK-47", ShortName = "AK-47", Automatic = true, Capacity = 30, BaseRate = 10f, ReloadTime = 1.78f,
            BaseImpact = 27f, BaseDamage = 15f, AimTime = 0.24f, Recoil = 1.45f,
            Passes = new[] { 2, 2, 2, 2, 2, 3 }, Radius = new[] { 0.60f, 0.64f, 0.67f, 0.70f, 0.73f, 0.76f },
            Blurb = "Fast automatic rifle with a curved magazine." },
        new() { Id = WeaponId.Ak50, Slot = 6, Name = "AK-47 .50", ShortName = "AK-47 .50", Automatic = true, Capacity = 12, BaseRate = 6f, ReloadTime = 2.15f,
            BaseImpact = 125f, BaseDamage = 33f, AimTime = 0.29f, Recoil = 2.7f,
            Passes = new[] { 4, 5, 5, 5, 6, 6 }, Radius = new[] { 1.00f, 1.06f, 1.12f, 1.17f, 1.22f, 1.26f },
            Blurb = "Heavier, slower variant with more impact per round." },
        new() { Id = WeaponId.M249, Slot = 7, Name = "M249", ShortName = "M249", Automatic = true, Capacity = 200, BaseRate = 12.5f, ReloadTime = 3.36f,
            BaseImpact = 24f, BaseDamage = 13f, AimTime = 0.4f, Recoil = 1.15f,
            Passes = new[] { 2, 2, 2, 2, 2, 2 }, Radius = new[] { 0.58f, 0.61f, 0.65f, 0.67f, 0.70f, 0.73f },
            Blurb = "Belt-fed. The largest supply and the highest sustained rate." },
    };

    public static WeaponDef Get(WeaponId id) => All[(int)id];
}

/// <summary>Mutable state of one weapon. Settings persist across rooms; rounds are refilled by a fresh encounter.</summary>
public sealed class WeaponState
{
    public readonly WeaponDef Def;
    public readonly int[] Levels = new int[3];     // indexed by GunStat
    public AmmoType Ammo = AmmoType.Normal;
    public int Rounds;
    public double NextFire;                        // encounter time at which the gun may fire again

    public WeaponState(WeaponDef def) { Def = def; Rounds = def.Capacity; }

    public static float Mult(int level) => 1f + 0.2f * level;
    public float Rate => Def.BaseRate * Mult(Levels[(int)GunStat.FireRate]);
    public float Damage => Def.BaseDamage * Mult(Levels[(int)GunStat.Damage]);
    public float Impact => Def.BaseImpact * Mult(Levels[(int)GunStat.Impact]);
    public int Passes => Def.Passes == null ? 0 : Def.Passes[Levels[(int)GunStat.Impact]];
    public float BlastRadius => Def.Radius == null ? 0f : Def.Radius[Levels[(int)GunStat.Impact]];

    public void ResetSettings() { Levels[0] = Levels[1] = Levels[2] = 0; Ammo = AmmoType.Normal; }
}

public sealed class Loadout
{
    public readonly WeaponState[] Guns = new WeaponState[Weapons.Count];
    public WeaponId Held = WeaponId.Pistol9;
    public WeaponState this[WeaponId id] => Guns[(int)id];
    public WeaponState Current => Guns[(int)Held];

    public Loadout() { for (int i = 0; i < Weapons.Count; i++) Guns[i] = new WeaponState(Weapons.All[i]); }

    /// <summary>Fresh encounter: full loads, 9 mm in hand. Upgrades and ammunition choices are kept.</summary>
    public void Refill()
    {
        foreach (var g in Guns) { g.Rounds = g.Def.Capacity; g.NextFire = 0; }
        Held = WeaponId.Pistol9;
    }
}

// ---------------------------------------------------------------------------------------------
// Weapon rigs (visual models). Implemented in src/Weapons/.
// ---------------------------------------------------------------------------------------------

/// <summary>Everything a weapon rig needs to pose its moving parts for the current frame.</summary>
public struct WeaponAnim
{
    /// <summary>Seconds since the last shot (large when idle). Drives slide / bolt / cylinder / hammer cycling.</summary>
    public float SinceShot;
    /// <summary>Seconds between shots at the current fire rate. The mechanical cycle must finish within this time.</summary>
    public float ShotInterval;
    /// <summary>Total shots fired since the encounter started. Drives cylinder index and belt offset.</summary>
    public int ShotCount;
    /// <summary>0 = released, 1 = pulled.</summary>
    public float Trigger;
    /// <summary>Reload progress 0..1, or -1 when not reloading.</summary>
    public float Reload;
    /// <summary>Rounds currently in the gun (visible belt / cylinder / follower, slide lock when 0).</summary>
    public int Rounds;
    /// <summary>True when the reload started on an empty gun (slide locked back / bolt needs working).</summary>
    public bool ReloadFromEmpty;
    /// <summary>Knife only: stroke progress 0..1, or -1 when idle.</summary>
    public float Stroke;
    /// <summary>Knife only: true for a stab, false for a slash.</summary>
    public bool Stab;
}

/// <summary>Result of posing a rig: where the hands go and how the whole weapon is offset by the animation.</summary>
public struct WeaponPose
{
    /// <summary>
    /// Hand frames in rig-root space. Origin = centre of the palm (the point that touches the grip),
    /// -Z = direction the extended fingers point, +Y = out of the BACK of the hand, X = across the knuckles.
    /// </summary>
    public Transform3D RightHand, LeftHand;
    /// <summary>Finger curl 0 = flat, 1 = fist.</summary>
    public float RightCurl, LeftCurl;
    /// <summary>Additional offset of the entire weapon in view space during reloads (tilting the gun to show the magazine well, etc.).</summary>
    public Transform3D RootOffset;
}

/// <summary>
/// A weapon model built from code. Local axes of the rig root: -Z = muzzle direction, +Y = up, +X = right, metres, real-world scale.
/// The rig origin is the centre of the pistol grip (where the right palm wraps).
/// </summary>
public abstract partial class WeaponRig : Node3D
{
    public WeaponId Id;
    /// <summary>Muzzle tip in rig space (barrel axis is parallel to -Z).</summary>
    public Vector3 MuzzlePoint;
    /// <summary>Point on the sight line at the rear sight, rig space. The sight line runs from here along -Z through the front sight.</summary>
    public Vector3 SightPoint;
    /// <summary>Distance from the eye to SightPoint when aiming, metres.</summary>
    public float EyeRelief = 0.3f;
    /// <summary>Case ejection port in rig space (guns that eject), and whether this gun ejects a case per shot.</summary>
    public Vector3 EjectPoint;
    public bool EjectsCases;
    /// <summary>Rig root position relative to the camera when held at the hip (view space, -Z forward) with a right-handed hold.</summary>
    public Vector3 HipOffset = new(0.16f, -0.18f, -0.42f);

    /// <summary>Pose all moving parts and return hand targets. Called every rendered frame while visible.</summary>
    public abstract WeaponPose Pose(in WeaponAnim a);
}

// ---------------------------------------------------------------------------------------------
// Rooms. Implemented in src/World/.
// ---------------------------------------------------------------------------------------------

/// <summary>Solid box (its own local axes) used for navigation, AI avoidance and gameplay queries.</summary>
public struct SolidBox
{
    public Transform3D Xform;   // centre + rotation (no scale)
    public Vector3 Half;
}

public sealed class RoomLayout
{
    public AreaId Area;
    public string Title;
    public Vector3 PlayerSpawn;                 // feet position on the floor
    public float PlayerYaw;                     // radians; 0 = facing -Z
    public Aabb Playable;                       // inner volume of the room (floor at y = 0)
    public bool HasShop;
    public Vector3 ShopCounter;                 // centre of the counter, floor level
    public Vector3[] OpeningSpawns;             // Approach: left, centre, right. Condition: the subject.
    public readonly List<SolidBox> Solids = new();  // interior solid scenery (not the outer walls)
}

/// <summary>A moving hazard pad in Condition.</summary>
public abstract partial class HazardPad : Node3D
{
    public Vector3 HalfExtents;                 // collision half extents of the pad face block, local axes
    public bool Low;                            // true = leg height (lane A), false = arm height (lane C)
    /// <summary>World transform of the moving pad block (centre).</summary>
    public abstract Transform3D PadXform { get; }
    /// <summary>True while the pad is extended / extending and able to connect.</summary>
    public abstract bool Armed { get; }
    /// <summary>Advance the motion by dt seconds of encounter time.</summary>
    public abstract void Tick(float dt);
    /// <summary>The pad connected with the player: change colour and retract. It re-arms only after <see cref="PlayerClear"/>.</summary>
    public abstract void OnContact();
    /// <summary>Called each tick with whether the player is clear of the pad's whole path.</summary>
    public abstract void PlayerClear(bool clear);
}

public abstract partial class Room : Node3D
{
    public readonly RoomLayout Layout = new();
    public readonly List<HazardPad> Pads = new();
    /// <summary>Per-frame cosmetic animation (flickering lights, fans). dt is 0 while paused.</summary>
    public virtual void Animate(float dt) { }
}

public static class Layers
{
    public const uint World = 1;        // static scenery
    public const uint Walker = 2;       // walker bodies
    public const uint Debris = 4;       // detached sections / fragments
    public const uint Player = 8;
}

// ---------------------------------------------------------------------------------------------
// UI data. Main fills these every frame; the UI only reads them and calls IGameHost.
// ---------------------------------------------------------------------------------------------

public sealed class WalkerInfo
{
    public int Number;
    public WalkerType Type;
    public WalkerStatus Status;
    public float Condition, MaxCondition;
    public float KnockoutLeft;      // seconds, 0 when conscious
    public int ProjectileExits;
}

/// <summary>Detailed readings of the selected walker.</summary>
public sealed class SubjectReadout
{
    public int Number;
    public WalkerType Type;
    public string Fractures = "None";
    public int BodiesLeft, BodiesTotal, Separations, Feet;
    public int FailedMuscles;
    public string MuscleName;       // null when none has been affected yet
    public float MuscleSlice, MusclePeak;   // 0..1
    public bool MuscleOn;
    public float CurlLeft, CurlRight;       // 0..1
    public bool FlexActive, CurlActive;
    public int Hits, Fragments;
    public float Frame;             // 0..1 remaining structural support
    public float FlexMm;            // visible deformation
    public float Impulse;           // latest impact, game units
    public float Heart, LungL, LungR, Brain, Liver, Stamina;    // 0..1
    public float TravelMm;          // internal travel
    public float Compression;       // 0..1
}

public sealed class HudData
{
    // always visible
    public float Fps;
    public string RoomName = "";
    public float RoomIntro;         // seconds since the room was entered (intro caption fades out after ~6 s)
    public bool ShowDot;
    public AreaId Area;

    // context prompts (null = hidden)
    public string WeaponLine;       // "9 mm service pistol   15 / 15   Normal" etc.
    public string Prompt;           // "E  Open weapon shop", "Empty - press R", "ARMOR  Shot stopped by vest", "F  Emergency care"
    public Color PromptColor = Colors.White;

    // pending group (The Approach)
    public bool ShowGroup;
    public GroupKind Group;
    public int GroupCount = 3;

    // instruments (F1)
    public bool Instruments;
    public float Condition = 100, Loss;
    public bool CareUsed;
    public string Restrictions = "None";
    public string WeaponDetail = "";
    public readonly List<WalkerInfo> Walkers = new();
    public int SelectedWalker = -1; // index into Walkers
    public SubjectReadout Subject;  // null when nothing is selected
    public int BloodMoving, BloodSettled;
    public Vector2I Resolution;
    public bool VSync;

    // full-screen feedback
    public float HurtFlash;         // 0..1
    public float LowCondition;      // 0..1 vignette strength
    public Vector2 HurtDir;         // screen-space direction of the latest blow
}

public enum UiSound { Move, Select, Back, Adjust, Denied, Equip }

/// <summary>Commands the UI can issue. Implemented by Main.</summary>
public interface IGameHost
{
    Loadout Loadout { get; }
    HudData Hud { get; }
    AreaId LastArea { get; }
    void EnterArea(AreaId area);
    void Resume();
    void RestartRoom();
    void RoomSelect();
    void QuitGame();
    void CycleGroupKind();
    void ChangeGroupCount(int delta);
    void SpawnGroup();              // from pause: also resumes
    void ShopEquip(WeaponId gun);   // take the gun and return to play
    void ShopLeave();               // return with the previously held weapon
    void UiSfx(UiSound s);
}

// ---------------------------------------------------------------------------------------------
// Audio. The bank is implemented in src/Audio/.
// ---------------------------------------------------------------------------------------------

public enum Snd
{
    ShotPistol, ShotMagnum500, ShotMagnum5000, ShotAk, ShotAk50, ShotM249,
    DryClick, Explosion, ExplosionBig,
    MagOut, MagIn, SlideBack, SlideForward, BoltBack, BoltForward,
    CylinderOpen, CylinderClose, ShellsOut, ShellsIn, CylinderTick,
    CoverOpen, CoverClose, BoxSwap, BeltSeat,
    WeaponRaise, AimIn,
    KnifeSlash, KnifeStab, KnifeFlesh, KnifeHard,
    HitFlesh, HitHeavy, HitHead, BoneBreak, Tear, Splat, ArmorPing, HitConcrete, HitMetal, Ricochet, CaseTinkle,
    StepPlayer, StepPlayerRun, StepDrag, StepWalker, StepGiant, StepRunner,
    SwingWalker, SwingGiant, HitPlayer, HurtGrunt,
    BodyFall, BodyFallHeavy, FleshThud,
    WalkerGroan, WalkerAttack, WalkerPain, WalkerDeath, GiantGroan, RunnerGroan,
    BreathIn, BreathOut, BreathHardIn, BreathHardOut, Heartbeat,
    Care, PadMove, PadHit, Drip,
    UiMove, UiSelect, UiBack, UiAdjust, UiDenied, UiEquip, ShopOpen,
    AmbienceHall, AmbienceLab, MenuDrone,
    Count
}
