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

    /// <summary>Samples across a profile that reaches out to a moon's dust ring.</summary>
    public const int DustSamples = 2048;

    /// <summary>The colour of fine ice grains, which scatter blue the way the E ring does.</summary>
    public static readonly (byte R, byte G, byte B) DustColour = (206, 222, 255);

    /// <summary>
    /// One profile from the dense ring's inner edge out to the edge of its dust: the dense ring as
    /// <paramref name="profile"/> draws it, with its division cut in, then empty space, then the dust.
    /// The renderer is handed the division inside the profile rather than as a radius, since it would
    /// otherwise size the division to the whole span.
    /// </summary>
    /// <param name="profile">The dense ring's profile, lanes already cut, inner edge to outer edge.</param>
    public static byte[] WithDust(byte[] profile, PlanetRing ring)
    {
        var source = profile.Length / 4;
        if (ring.Dust is not { } dust || source < 2 || ring.WidthPlanetRadii <= 0.0
            || dust.OuterRadiusPlanetRadii <= ring.OuterRadiusPlanetRadii)
        {
            return profile;
        }

        var span = dust.OuterRadiusPlanetRadii - ring.InnerRadiusPlanetRadii;
        var division = ring.WidthPlanetRadii * GiantAppearances.DivisionHalfWidthFraction;
        var dustAlpha = 255.0 * dust.OpticalDepth / Math.Max(1e-6, ring.OpticalDepth);
        var output = new byte[DustSamples * 4];
        for (var i = 0; i < DustSamples; i++)
        {
            var radius = ring.InnerRadiusPlanetRadii + (span * i / (DustSamples - 1));
            var at = i * 4;
            if (radius <= ring.OuterRadiusPlanetRadii)
            {
                if (ring.HasDivision && Math.Abs(radius - ring.DivisionRadiusPlanetRadii) < division)
                {
                    continue;
                }

                var u = (radius - ring.InnerRadiusPlanetRadii) / ring.WidthPlanetRadii * (source - 1);
                var left = Math.Min((int)u, source - 2);
                var blend = u - left;
                for (var channel = 0; channel < 4; channel++)
                {
                    output[at + channel] = (byte)Math.Round(
                        (profile[(left * 4) + channel] * (1.0 - blend)) + (profile[((left + 1) * 4) + channel] * blend));
                }

                continue;
            }

            var share = dust.ShareAt(radius);
            if (share <= 0.0)
            {
                continue;
            }

            output[at] = DustColour.R;
            output[at + 1] = DustColour.G;
            output[at + 2] = DustColour.B;
            output[at + 3] = (byte)Math.Clamp(Math.Round(dustAlpha * share), 0.0, 255.0);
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
