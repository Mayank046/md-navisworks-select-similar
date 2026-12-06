// MD Select Similar - AABB geometry fingerprint (no attributes required)
// Author: MD (Mayank Dholariya)
using System;
using System.Globalization;

namespace SelectSimilar.Core
{
    /// <summary>
    /// Size fingerprint from an axis-aligned bounding box.
    /// Axes are sorted L ≥ W ≥ H so rotation that swaps axes still matches.
    /// This is NOT mesh tessellation / true CAD feature recognition.
    /// </summary>
    public sealed class GeometryFingerprint
    {
        public double L { get; private set; }
        public double W { get; private set; }
        public double H { get; private set; }
        public double VolumeProxy { get { return L * W * H; } }
        public double AspectLW { get { return W > 1e-12 ? L / W : 0; } }
        public double AspectWH { get { return H > 1e-12 ? W / H : 0; } }

        public GeometryFingerprint(double extentX, double extentY, double extentZ)
        {
            double a = Math.Abs(extentX);
            double b = Math.Abs(extentY);
            double c = Math.Abs(extentZ);
            // Sort descending → L ≥ W ≥ H
            if (a < b) { double t = a; a = b; b = t; }
            if (b < c) { double t = b; b = c; c = t; }
            if (a < b) { double t = a; a = b; b = t; }
            L = a; W = b; H = c;
        }

        public static GeometryFingerprint FromMinMax(double minX, double minY, double minZ,
            double maxX, double maxY, double maxZ)
        {
            return new GeometryFingerprint(maxX - minX, maxY - minY, maxZ - minZ);
        }

        /// <summary>
        /// Relative tolerance match on L,W,H (and optional volume / aspect).
        /// toleranceFraction e.g. 0.02 = 2%.
        /// </summary>
        public bool Matches(GeometryFingerprint other, double toleranceFraction,
            bool useVolume = true, bool useAspect = true)
        {
            if (other == null) return false;
            double tol = Math.Max(0.0, toleranceFraction);
            if (!RelClose(L, other.L, tol)) return false;
            if (!RelClose(W, other.W, tol)) return false;
            if (!RelClose(H, other.H, tol)) return false;
            if (useVolume && !RelClose(VolumeProxy, other.VolumeProxy, tol * 1.5 + 1e-12))
                return false;
            if (useAspect)
            {
                // Absolute aspect delta scaled by tol (aspects are dimensionless)
                double aspectTol = Math.Max(0.02, tol * 3.0);
                if (Math.Abs(AspectLW - other.AspectLW) > aspectTol &&
                    Math.Abs(AspectLW - other.AspectLW) / Math.Max(AspectLW, other.AspectLW) > tol)
                    return false;
                if (Math.Abs(AspectWH - other.AspectWH) > aspectTol &&
                    Math.Abs(AspectWH - other.AspectWH) / Math.Max(AspectWH, other.AspectWH) > tol)
                    return false;
            }
            return true;
        }

        private static bool RelClose(double a, double b, double tol)
        {
            double scale = Math.Max(Math.Abs(a), Math.Abs(b));
            if (scale < 1e-12) return Math.Abs(a - b) < 1e-12;
            return Math.Abs(a - b) <= scale * tol + 1e-12;
        }

        /// <summary>Bucket key for grouping (rounded relative to tolerance).</summary>
        public string GroupKey(double toleranceFraction)
        {
            double tol = Math.Max(0.005, toleranceFraction);
            // Quantize to ~ half-tolerance bins so identical-ish sizes share a key
            double step = Math.Max(1e-9, Math.Max(L, Math.Max(W, H)) * tol * 0.5);
            if (step < 1e-9) step = 1e-9;
            long ql = (long)Math.Round(L / step);
            long qw = (long)Math.Round(W / step);
            long qh = (long)Math.Round(H / step);
            return ql.ToString(CultureInfo.InvariantCulture) + "|" +
                   qw.ToString(CultureInfo.InvariantCulture) + "|" +
                   qh.ToString(CultureInfo.InvariantCulture);
        }

        public string SizeText()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.###} x {1:0.###} x {2:0.###}", L, W, H);
        }

        public override string ToString()
        {
            return SizeText();
        }
    }

    public sealed class MatchOptions
    {
        public double ToleranceFraction = 0.02; // 2%
        public bool UseVolume = true;
        public bool UseAspect = true;
        public bool PreferSameClass = false; // optional soft hint — never required
        public int HugeModelWarnThreshold = 100000;
        public int ScanCap = 250000;
    }
}
