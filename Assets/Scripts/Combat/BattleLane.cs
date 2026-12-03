using UnityEngine;

namespace BerserkIdle.Combat
{
    /// <summary>Shared ground line for the side-view battle and its effects.</summary>
    public static class BattleLane
    {
        public const float GroundY = 0f;
        public const float CameraSize = 9f;
        public const float MeleeDistance = 1.35f;
        public const float EnemySpacing = 0.85f;

        public static Vector3 Position(float x, float z = 0f) => new Vector3(x, GroundY, z);

        public static Vector2 Direction(float horizontalDistance) => horizontalDistance < 0f ? Vector2.left : Vector2.right;
    }
}
