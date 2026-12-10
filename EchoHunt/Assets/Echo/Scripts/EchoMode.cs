using UnityEngine;

public static class EchoMode
{
    // On the `dedicated` branch this is true; on the `listen` branch this is false.
    // Same game, same rules, same scene: only the network architecture mode changes.
    public const bool DedicatedOnly = false;

    public const float ArenaHalfW = 10f;
    public const float ArenaHalfH = 7f;
    public const float PlayerRadius = 0.45f;
    public const float BoltRadius = 0.22f;
    public const float PlayerY = 0.5f;
    public const float BoltY = 0.55f;
    public const int HitsToWin = 3;

    // 6 symmetrical stealth cover pillars: (centerX, centerZ, halfWidth, halfHeight)
    public static readonly Vector4[] Pillars =
    {
        new Vector4(-4.6f,  2.8f, 0.85f, 1.15f),
        new Vector4(-4.6f, -2.8f, 0.85f, 1.15f),
        new Vector4( 4.6f,  2.8f, 0.85f, 1.15f),
        new Vector4( 4.6f, -2.8f, 0.85f, 1.15f),
        new Vector4( 0.0f,  3.2f, 1.35f, 0.55f),
        new Vector4( 0.0f, -3.2f, 1.35f, 0.55f),
    };

    public static Vector3 SpawnForSide(int side)
    {
        if (side == 0) return new Vector3(-8.2f, PlayerY, 0f);
        if (side == 1) return new Vector3( 8.2f, PlayerY, 0f);
        return new Vector3(0f, PlayerY, 0f);
    }

    public static Color ColorForSide(int side)
    {
        if (side == 0) return new Color(0.15f, 0.88f, 1.0f);   // Neon Cyan (Hunter 1)
        if (side == 1) return new Color(1.0f,  0.56f, 0.14f);  // Neon Amber (Hunter 2)
        return new Color(0.60f, 0.66f, 0.78f);                 // Spectator
    }

    public static string SideName(int side) => side == 0 ? "CYAN" : side == 1 ? "AMBER" : "SPECTATOR";
}
