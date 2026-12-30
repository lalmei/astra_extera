namespace AstraExtera.Galaxy;

/// <summary>
/// A ring's radial profile, inner edge to outer edge, with what the authored ring clears cut out of
/// it, so the renderer and the eclipse model see the same lanes.
/// </summary>
/// <remarks>
/// The shipped profiles are a few dozen samples across, coarser than a moonlet's lane. A ring with
/// lanes is resampled finely, and a lane narrower than one sample dims that sample by the share of
/// it the lane covers instead of vanishing between two of them.
/// </remarks>
public static class RingProfile
{
    /// <summary>Samples across a profile that has lanes cut into it.</summary>
    public const int LaneSamples = 1024;

    /// <param name="profile">Straight RGBA, four bytes a sample, as the texture manifest stores it.</param>
    public static byte[] WithGaps(byte[] profile, PlanetRing ring)
    {
        var source = profile.Length / 4;
        if (ring.Gaps.Length == 0 || source < 2 || ring.WidthPlanetRadii <= 0.0)
        {
            return profile;
        }

        var output = new byte[LaneSamples * 4];
        var cell = ring.WidthPlanetRadii / (LaneSamples - 1);
        for (var i = 0; i < LaneSamples; i++)
        {
            var t = (double)i / (LaneSamples - 1);
            var at = t * (source - 1);
            var left = Math.Min((int)at, source - 2);
            var blend = at - left;
            var radius = ring.InnerRadiusPlanetRadii + (t * ring.WidthPlanetRadii);
            var kept = 1.0 - Cleared(ring, radius, cell);
            for (var channel = 0; channel < 4; channel++)
            {
                var value = (profile[(left * 4) + channel] * (1.0 - blend)) + (profile[((left + 1) * 4) + channel] * blend);
                if (channel == 3)
                {
                    value *= kept;
                }

                output[(i * 4) + channel] = (byte)Math.Clamp(Math.Round(value), 0.0, 255.0);
            }
        }

        return output;
    }

    /// <summary>The share of one sample, centred on this radius, that a lane leaves empty.</summary>
    private static double Cleared(PlanetRing ring, double radius, double cell)
    {
        var cleared = 0.0;
        foreach (var gap in ring.Gaps)
        {
            var low = Math.Max(radius - (cell * 0.5), gap.RadiusPlanetRadii - (gap.WidthPlanetRadii * 0.5));
            var high = Math.Min(radius + (cell * 0.5), gap.RadiusPlanetRadii + (gap.WidthPlanetRadii * 0.5));
            cleared += Math.Max(0.0, high - low) / cell;
        }

        return Math.Min(1.0, cleared);
    }
}
