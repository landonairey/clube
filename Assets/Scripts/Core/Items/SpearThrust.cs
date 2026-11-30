using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// The spear's thrust as the player sees it (GL917), in the camera's frame (right, up, forward): from rest the shaft
    /// swings down to point along the aim, at the crosshair, draws back, drives straight forward along its own length,
    /// holds a moment, and comes back to rest.
    /// </summary>
    public static class SpearThrust
    {
        /// <summary>Which way the held spear's shaft runs in its model, butt to point.</summary>
        public static readonly Vector3 Shaft = new Vector3(0f, 1.2f, 0.35f).normalized;

        /// <summary>Where the hand holds it, aimed and ready.</summary>
        public static readonly Vector3 Ready = new Vector3(0.2f, -0.22f, 0.45f);

        /// <summary>Metres ahead along the aim that the shaft points at.</summary>
        public const float AimDistance = 2f;

        /// <summary>Metres the hand draws back before the thrust.</summary>
        public const float DrawBack = 0.2f;

        /// <summary>Metres past ready the thrust reaches.</summary>
        public const float Reach = 0.4f;

        /// <summary>Time (0-1) the spear is drawn back and aimed.</summary>
        public const float DrawnAt = 0.24f;

        /// <summary>Time (0-1) the thrust is at its furthest.</summary>
        public const float ExtendedAt = 0.46f;

        // Time the held thrust starts back.
        private const float ReturnAt = 0.58f;

        /// <summary>The way the shaft points once aimed.</summary>
        public static Vector3 AimDirection => (Vector3.forward * AimDistance - Ready).normalized;

        /// <summary>
        /// The held spear's place and turn at <paramref name="time"/> (0-1) of a thrust, from its resting ones; at 0 and 1
        /// they are the resting ones.
        /// </summary>
        public static void Pose(float time, Vector3 restPosition, Quaternion restRotation, out Vector3 position, out Quaternion rotation)
        {
            float aim, along;
            if (time < DrawnAt)
            {
                aim = Ease(0f, DrawnAt, time);
                along = -DrawBack * aim;
            }
            else if (time < ReturnAt)
            {
                aim = 1f;
                // Fast out of the draw, stopping hard at the end.
                float left = 1f - Mathf.Clamp01((time - DrawnAt) / (ExtendedAt - DrawnAt));
                along = Mathf.Lerp(-DrawBack, Reach, 1f - left * left);
            }
            else
            {
                aim = 1f - Ease(ReturnAt, 1f, time);
                along = Reach * aim;
            }
            Vector3 direction = AimDirection;
            Quaternion aimed = Quaternion.FromToRotation(restRotation * Shaft, direction) * restRotation;
            rotation = Quaternion.Slerp(restRotation, aimed, aim);
            position = Vector3.Lerp(restPosition, Ready, aim) + direction * along;
        }

        private static float Ease(float from, float to, float time)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, time));
        }
    }
}
