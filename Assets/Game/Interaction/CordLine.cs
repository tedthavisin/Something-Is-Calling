using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>Draws a sagging cord between two points on a <see cref="LineRenderer"/> (a cubic Bézier).</summary>
    public static class CordLine
    {
        /// <param name="leaveA">Direction the cord leaves <paramref name="a"/> in, times how far it keeps going.</param>
        /// <param name="sag">How far the middle hangs down.</param>
        public static void Draw(LineRenderer line, Vector3 a, Vector3 b, Vector3 leaveA, float sag)
        {
            if (line == null) return;
            Vector3 down = Vector3.down * sag;
            Vector3 c1 = a + leaveA + down, c2 = b + down;
            int n = line.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), u = 1f - t;
                line.SetPosition(i, u * u * u * a + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * b);
            }
        }
    }
}
