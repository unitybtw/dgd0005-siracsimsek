using UnityEngine;

public static class SumoArena
{
    public const float Radius = 6f;
    public const float PlayerRadius = 0.45f;
    public const float SpawnY = 1.05f;
    public const float FallY = -4f;
    public const int WinningScore = 5;

    // Movement rules, shared by the server simulation and the client prediction.
    public const float Acceleration = 34f;
    public const float MaxSpeed = 5.5f;
    public const float DashSpeed = 10.5f;
    // Enough slide to keep momentum, but short enough to stop before the edge:
    // from full speed the body stops in about 0.6 s / 1.7 m.
    public const float Friction = 9f;
    public const float DashCooldown = 1f;

    public static readonly Vector3 BlueSpawn = new Vector3(-3f, SpawnY, 0f);
    public static readonly Vector3 OrangeSpawn = new Vector3(3f, SpawnY, 0f);

    public static string SlotName(int slot)
    {
        if (slot == 0) return "BLUE";
        if (slot == 1) return "ORANGE";
        return "SPECTATOR";
    }

    public static Color SlotColor(int slot)
    {
        if (slot == 0) return new Color(0.25f, 0.55f, 1f);
        if (slot == 1) return new Color(1f, 0.55f, 0.2f);
        return new Color(0.6f, 0.6f, 0.6f);
    }
}
