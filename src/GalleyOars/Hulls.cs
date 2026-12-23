using System;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>Water between two hulls seen from above, as rectangles (length x beam).</summary>
    internal static class Hulls
    {
        /// <summary>Positions in game units, sizes and result in metres; 0 when they touch or overlap.</summary>
        public static float GapM(Vector3 pa, Vector3 fa, Vector2 sa, Vector3 pb, Vector3 fb, Vector2 sb)
        {
            float k = 1f / SeaPower.Constants.METER_TO_UNITY;
            Vector2 d = new Vector2(pb.x - pa.x, pb.z - pa.z) * k;
            return (float)Gap(d.x, d.y, Math.Atan2(fa.x, fa.z), sa.x, sa.y, Math.Atan2(fb.x, fb.z), sb.x, sb.y);
        }

        /// <summary>Metres and radians: the second ship is dx, dz from the first.</summary>
        internal static double Gap(double dx, double dz, double ha, double la, double ba, double hb, double lb, double bb)
        {
            double[] a = Corners(0, 0, ha, la, ba), b = Corners(dx, dz, hb, lb, bb);
            if (!Apart(a, b) && !Apart(b, a)) return 0;
            double m = double.MaxValue;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                { m = Math.Min(m, Math.Min(Far(a, i, b, j), Far(b, i, a, j))); }
            return m;
        }

        static double[] Corners(double x, double z, double h, double l, double w)
        {
            double fx = Math.Sin(h) * l / 2, fz = Math.Cos(h) * l / 2, rx = Math.Cos(h) * w / 2, rz = -Math.Sin(h) * w / 2;
            return new[] { x + fx + rx, z + fz + rz, x + fx - rx, z + fz - rz, x - fx - rx, z - fz - rz, x - fx + rx, z - fz + rz };
        }

        /// <summary>true when an edge of a separates the two rectangles</summary>
        static bool Apart(double[] a, double[] b)
        {
            for (int e = 0; e < 2; e++)
            {
                double ex = a[2 * e + 2] - a[2 * e], ez = a[2 * e + 3] - a[2 * e + 1];
                double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
                for (int i = 0; i < 4; i++)
                {
                    double p = a[2 * i] * ex + a[2 * i + 1] * ez, q = b[2 * i] * ex + b[2 * i + 1] * ez;
                    a0 = Math.Min(a0, p); a1 = Math.Max(a1, p); b0 = Math.Min(b0, q); b1 = Math.Max(b1, q);
                }
                if (a1 < b0 || b1 < a0) return true;
            }
            return false;
        }

        /// <summary>corner i of a from side j of b</summary>
        static double Far(double[] a, int i, double[] b, int j)
        {
            int n = (j + 1) % 4; double px = a[2 * i], pz = a[2 * i + 1], x = b[2 * j], z = b[2 * j + 1], ex = b[2 * n] - x, ez = b[2 * n + 1] - z;
            double t = Math.Max(0, Math.Min(1, ((px - x) * ex + (pz - z) * ez) / Math.Max(1e-9, ex * ex + ez * ez)));
            double qx = x + ex * t - px, qz = z + ez * t - pz; return Math.Sqrt(qx * qx + qz * qz);
        }
    }
}
