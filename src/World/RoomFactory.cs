using Godot;

namespace Nightglass;

/// <summary>Builds the two playable rooms entirely from code.</summary>
public static class RoomFactory
{
    /// <summary>
    /// Screen-space reflections (characters, muzzle flashes and explosions mirror in the wet floor). Costs about 0.65 ms at 2560x1440
    /// on an RTX 5070; set it before calling <see cref="Create"/>. The static reflection probe is always active.
    /// </summary>
    public static bool ScreenSpaceReflections { get; set; } = true;

    /// <summary>Returns a complete room: environment, lights, geometry, colliders, signage and pads. Add it to the tree and it works.</summary>
    public static Room Create(AreaId area)
    {
        FacilityRoom room = area == AreaId.Condition ? new ConditionRoom() : new ApproachRoom();
        room.Name = area == AreaId.Condition ? "Room_Condition" : "Room_Approach";
        room.Layout.Area = area;
        room.Construct();
        return room;
    }

    /// <summary>Camera placement for the menu card illustration (use a vertical FOV of roughly 60-70 degrees).</summary>
    public static Transform3D CardCamera(AreaId area) => area == AreaId.Condition
        ? Look(new Vector3(1.9f, 2.25f, 7.3f), new Vector3(-0.55f, 1.35f, -4f))
        : Look(new Vector3(1.75f, 1.75f, 12.6f), new Vector3(-1.1f, 2.05f, -6f));

    private static Transform3D Look(Vector3 from, Vector3 to) => new(Basis.LookingAt(to - from, Vector3.Up), from);
}
