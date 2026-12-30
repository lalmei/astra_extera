namespace AstraExtera.Galaxy;

/// <summary>
/// Gives a giant planet a face: the tilt it spins at, the bands that tilt whips up, a long-lived
/// storm parked between two of them, and -- often -- a ring system in its equatorial plane.
/// </summary>
/// <remarks>
/// <para>
/// None of this is derived from first principles the way the star and the habitable zone are. A
/// giant's banding, its spot, and whether it kept its rings are accidents of history that no
/// habitability argument settles, so they are sampled from ranges the solar system's four giants
/// bracket: rotation between eight and twenty hours, obliquity anywhere from Jupiter's three
/// degrees to Uranus lying on its side, and rings that are common but rarely as bright as Saturn's.
/// </para>
/// <para>
/// The one place this feeds back into physics is brightness. Ice rings are the most reflective
/// surfaces in a system, so an open, icy ring measurably lifts the planet's magnitude -- which is
/// how a ringed giant reaches the sky AstraTerra draws, where every planet is a point of light.
/// See <see cref="RingBrightnessBoostMagnitudes"/>.
/// </para>
/// </remarks>
public static class GiantAppearances
{
    /// <summary>Rings sitting inside this many planet radii are ground back to dust and lost.</summary>
    public const double MinRingInnerPlanetRadii = 1.10;

    /// <summary>Beyond roughly this, ring particles clump into moonlets instead of staying rings.</summary>
    public const double MaxRingOuterPlanetRadii = 4.20;

    /// <summary>The narrowest ring kept, in planet radii.</summary>
    public const double MinRingWidthPlanetRadii = 0.15;

    /// <summary>
    /// The bulk density every giant is given when its Roche limit is worked out, in kg/m³. Saturn's
    /// is 690; it is the same figure <see cref="LocalSystem"/> uses for its moons.
    /// </summary>
    public const double GiantDensityKgPerCubicMetre = 700.0;

    /// <summary>
    /// Where a ring of this material stops being a ring, in planet radii: past its Roche limit the
    /// particles' own gravity wins over the giant's tides and they gather into moonlets. Saturn's
    /// dense rings end at 2.27 of its radii, just inside the 2.2 to 2.3 that water ice gives.
    /// </summary>
    public static double RingRocheLimitPlanetRadii(RingComposition composition)
    {
        var particleDensity = composition switch
        {
            RingComposition.Ice => 920.0,
            RingComposition.RockAndDust => 2500.0,
            _ => 1500.0
        };

        return 2.44 * Math.Cbrt(GiantDensityKgPerCubicMetre / particleDensity);
    }

    public static GiantAppearance Sample(
        ref SplitMix64 rng,
        CompanionRole role,
        double massEarth,
        PresenceConstraint rings = PresenceConstraint.Any)
    {
        // Fork before ring constraints or storms consume a variable number of draws.
        var fork = rng;
        var art = new SplitMix64(unchecked((long)fork.NextUInt64()) ^ 0x434C4F554453L);
        // Moonlets were added after every other draw, so they take a stream of their own.
        var moonlets = new SplitMix64(unchecked((long)fork.NextUInt64()) ^ 0x4D4F4F4E4C4554L);
        var obliquity = SampleObliquity(ref rng);
        // Retain the historical band and storm draws to preserve the rest of the system
        // for a given seed. Author replaces their colours from the chosen artwork below.
        var (light, dark) = SampleBandColors(ref rng, role);
        var rotationHours = role == CompanionRole.OuterIceGiant
            ? rng.NextRange(14.0, 20.0)
            : rng.NextRange(8.0, 13.0);

        // Faster spinners drive more jets, and so more bands, which is what sets Jupiter apart from
        // the slower ice giants.
        var bandCount = (int)Math.Round(Math.Clamp(150.0 / rotationHours, 4.0, 16.0));
        bandCount += rng.NextInt(-1, 2);
        bandCount = Math.Clamp(bandCount, 3, 17);

        var giant = new GiantAppearance(
            obliquity,
            Retrograde: rng.NextBool(0.12),
            rotationHours,
            AscendingNodeDeg: rng.NextRange(0.0, 360.0),
            bandCount,
            light.R,
            light.G,
            light.B,
            dark.R,
            dark.G,
            dark.B,
            SampleStorm(ref rng, role, bandCount, light, dark),
            SampleRing(ref rng, ref moonlets, role, massEarth, rings));
        return GiantAtmosphere.Author(giant, art);
    }

    /// <summary>
    /// How wide open the rings look from the observer's own orbital plane. A ring lying in the
    /// orbital plane is seen edge-on and vanishes; a tipped one opens toward one node and closes at
    /// the other, so this is the average opening over an orbit rather than a single moment.
    /// </summary>
    public static double RingOpenness(GiantAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        var tilt = appearance.ObliquityDeg * Math.PI / 180.0;
        return Math.Clamp(Math.Abs(Math.Sin(tilt)) * 0.637, 0.0, 1.0);
    }

    /// <summary>
    /// Magnitudes a ring system adds to its planet, as a negative number. Saturn's rings roughly
    /// double its light when wide open, which is about 0.7 magnitudes; an edge-on or sooty ring adds
    /// nothing.
    /// </summary>
    public static double RingBrightnessBoostMagnitudes(GiantAppearance? appearance)
    {
        if (appearance?.Ring is not { } ring)
        {
            return 0.0;
        }

        var albedo = ring.Composition switch
        {
            RingComposition.Ice => 0.60,
            RingComposition.RockAndDust => 0.20,
            RingComposition.Soot => 0.06,
            _ => 0.20
        };

        // Ring light against planet light: the projected ring area, dimmed by how much of it the
        // particles actually fill and by how reflective they are, over the planet's own disc.
        var area = (ring.OuterRadiusPlanetRadii * ring.OuterRadiusPlanetRadii)
                   - (ring.InnerRadiusPlanetRadii * ring.InnerRadiusPlanetRadii);
        var share = area * ring.OpticalDepth * albedo * RingOpenness(appearance);
        return -2.5 * Math.Log10(1.0 + Math.Max(0.0, share));
    }

    /// <summary>Which way the ring line runs on the page, in radians, for the system figures.</summary>
    public static double RingRollRadians(GiantAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        var roll = ((appearance.AscendingNodeDeg % 180.0) - 90.0) * Math.PI / 180.0;
        return appearance.Retrograde ? -roll : roll;
    }

    private static double SampleObliquity(ref SplitMix64 rng)
    {
        var roll = rng.NextUnit();
        return roll switch
        {
            // Most giants stand nearly upright, like Jupiter.
            < 0.45 => rng.NextRange(0.5, 12.0),

            // A giant knocked over in the last stages of accretion, like Saturn or Neptune.
            < 0.85 => rng.NextRange(15.0, 40.0),

            // And the rare world lying on its side, like Uranus.
            _ => rng.NextRange(60.0, 98.0)
        };
    }

    private static ((float R, float G, float B) Light, (float R, float G, float B) Dark) SampleBandColors(
        ref SplitMix64 rng,
        CompanionRole role)
    {
        if (role == CompanionRole.OuterIceGiant)
        {
            // Methane over hydrogen: the colder the haze, the further from teal toward deep blue.
            var light = (
                (float)rng.NextRange(0.55, 0.74),
                (float)rng.NextRange(0.82, 0.94),
                (float)rng.NextRange(0.93, 1.00));
            var dark = (
                (float)rng.NextRange(0.10, 0.24),
                (float)rng.NextRange(0.34, 0.52),
                (float)rng.NextRange(0.62, 0.82));
            return (light, dark);
        }

        // Ammonia cloud decks over sulfur and phosphorus hazes: cream zones and ruddy belts.
        var warm = rng.NextUnit();
        var lightBand = (
            (float)rng.NextRange(0.90, 1.00),
            (float)rng.NextRange(0.84, 0.95),
            (float)rng.NextRange(0.66 + (0.14 * (1.0 - warm)), 0.86));
        var darkBand = (
            (float)rng.NextRange(0.52, 0.74),
            (float)rng.NextRange(0.30, 0.48),
            (float)rng.NextRange(0.16, 0.32));
        return (lightBand, darkBand);
    }

    private static PlanetStorm? SampleStorm(
        ref SplitMix64 rng,
        CompanionRole role,
        int bandCount,
        (float R, float G, float B) light,
        (float R, float G, float B) dark)
    {
        var chance = role == CompanionRole.OuterIceGiant ? 0.45 : 0.80;
        if (!rng.NextBool(chance))
        {
            return null;
        }

        // Anticyclones are pinned between two jets, so a storm sits on a band boundary rather than
        // anywhere on the globe.
        var band = rng.NextInt(1, Math.Max(2, bandCount - 1));
        var latitude = ((band / (double)bandCount) - 0.5) * 2.0 * 62.0;
        if (rng.NextBool(0.5))
        {
            latitude = -latitude;
        }

        var span = rng.NextRange(18.0, 46.0);
        var (r, g, b) = role == CompanionRole.OuterIceGiant
            ? ((float)rng.NextRange(0.08, 0.20), (float)rng.NextRange(0.16, 0.30), (float)rng.NextRange(0.40, 0.62))
            : ((float)rng.NextRange(0.72, 0.95), (float)rng.NextRange(0.26, 0.52), (float)rng.NextRange(0.18, 0.36));

        // A pale storm on a dark band reads as well as a dark one on a pale band; pick whichever
        // contrasts with the deck it sits on.
        if (rng.NextBool(0.25))
        {
            (r, g, b) = (
                (float)Math.Clamp((light.R + dark.R) * 0.5 + 0.18, 0.0, 1.0),
                (float)Math.Clamp((light.G + dark.G) * 0.5 + 0.14, 0.0, 1.0),
                (float)Math.Clamp((light.B + dark.B) * 0.5 + 0.10, 0.0, 1.0));
        }

        return new PlanetStorm(
            StormNames[rng.NextInt(StormNames.Length)],
            latitude,
            span,
            LatitudeSpanDeg: span * rng.NextRange(0.35, 0.60),
            AgeYears: rng.NextRange(80.0, 4200.0),
            r,
            g,
            b);
    }

    private static PlanetRing? SampleRing(
        ref SplitMix64 rng,
        ref SplitMix64 moonlets,
        CompanionRole role,
        double massEarth,
        PresenceConstraint required)
    {
        // Every giant in the solar system has rings; only one has rings worth seeing. Massive
        // giants hold theirs longest, so mass tips the odds rather than deciding them.
        var chance = role switch
        {
            CompanionRole.ShepherdGiant => 0.72,
            CompanionRole.OuterGasGiant => 0.68,
            CompanionRole.OuterIceGiant => 0.45,
            _ => 0.0
        };

        chance += Math.Clamp((massEarth - 100.0) / 1200.0, -0.08, 0.12);

        // The coin is taken either way. A constrained ring overrides the answer rather than the
        // draw, so what the rest of the giant looks like is unchanged by having asked.
        var kept = rng.NextBool(chance);
        kept = required switch
        {
            PresenceConstraint.Required => true,
            PresenceConstraint.None => false,
            _ => kept
        };

        if (!kept)
        {
            return null;
        }

        var inner = rng.NextRange(MinRingInnerPlanetRadii, 1.85);
        var outer = inner + rng.NextRange(0.35, 2.30);
        outer = Math.Min(outer, MaxRingOuterPlanetRadii);
        if (outer <= inner + MinRingWidthPlanetRadii)
        {
            outer = inner + MinRingWidthPlanetRadii;
        }

        var composition = SampleComposition(ref rng, role);

        // A dense ring lives inside its own Roche limit. The draws above are kept as they were, so
        // the rest of the system is unchanged by where the ring now has to stop.
        outer = Math.Min(outer, RingRocheLimitPlanetRadii(composition));
        inner = Math.Max(MinRingInnerPlanetRadii, Math.Min(inner, outer - MinRingWidthPlanetRadii));
        var opticalDepth = composition switch
        {
            RingComposition.Ice => rng.NextRange(0.35, 0.95),
            RingComposition.RockAndDust => rng.NextRange(0.08, 0.40),
            _ => rng.NextRange(0.03, 0.22)
        };

        // The division is where a moon's resonance clears a lane, so it waits for the moons; see
        // WithResonantDivision. These draws are still taken so the rest of the seed is unchanged.
        _ = rng.NextBool(0.55) ? rng.NextRange(0.35, 0.75) : 0.0;
        const double division = 0.0;

        var (r, g, b) = composition switch
        {
            RingComposition.Ice => (
                (float)rng.NextRange(0.86, 1.00),
                (float)rng.NextRange(0.88, 1.00),
                (float)rng.NextRange(0.90, 1.00)),
            RingComposition.RockAndDust => (
                (float)rng.NextRange(0.72, 0.90),
                (float)rng.NextRange(0.58, 0.74),
                (float)rng.NextRange(0.42, 0.58)),
            _ => (
                (float)rng.NextRange(0.34, 0.48),
                (float)rng.NextRange(0.30, 0.42),
                (float)rng.NextRange(0.30, 0.44))
        };

        return new PlanetRing(inner, outer, opticalDepth, division, composition, r, g, b,
            SampleMoonletGaps(ref moonlets, inner, outer, composition));
    }

    /// <summary>Narrowest and widest lane a moonlet clears, in planet radii.</summary>
    /// <remarks>
    /// In a giant of Saturn's size these are lanes of about 120 to 1,800 km: Daphnis, 8 km across,
    /// keeps the 42 km Keeler gap and Pan, 28 km across, the 325 km Encke gap, so the range runs from
    /// a moonlet a little larger than Daphnis to one a few times the size of Pan.
    /// </remarks>
    public const double MinMoonletGapPlanetRadii = 0.002;

    /// <inheritdoc cref="MinMoonletGapPlanetRadii"/>
    public const double MaxMoonletGapPlanetRadii = 0.03;

    /// <summary>
    /// The lanes moonlets keep clear in a ring. A moonlet holds together only near the ring's outer
    /// edge, close to the Roche limit, so that is where its lane sits; dense ice rings keep more of
    /// them than thin dusty ones, whose lanes would not show.
    /// </summary>
    private static RingGap[] SampleMoonletGaps(ref SplitMix64 rng, double inner, double outer, RingComposition composition)
    {
        var roll = rng.NextUnit();
        var count = composition == RingComposition.Ice
            ? roll < 0.35 ? 0 : roll < 0.70 ? 1 : roll < 0.90 ? 2 : 3
            : roll < 0.60 ? 0 : roll < 0.90 ? 1 : 2;
        var width = outer - inner;
        var gaps = new List<RingGap>(count);
        for (var attempt = 0; attempt < count * 4 && gaps.Count < count; attempt++)
        {
            var radius = inner + (width * rng.NextRange(0.55, 0.95));
            var lane = Math.Exp(rng.NextRange(Math.Log(MinMoonletGapPlanetRadii), Math.Log(MaxMoonletGapPlanetRadii)));
            lane = Math.Min(lane, width * 0.06);
            if (gaps.Any(gap => Math.Abs(gap.RadiusPlanetRadii - radius)
                                < ((gap.WidthPlanetRadii + lane) * 1.5) + (width * 0.02)))
            {
                continue;
            }

            gaps.Add(new RingGap(radius, lane));
        }

        return [.. gaps.OrderBy(static gap => gap.RadiusPlanetRadii)];
    }

    /// <summary>
    /// Half the width of the division as both renderers draw it, as a fraction of the ring's width.
    /// </summary>
    public const double DivisionHalfWidthFraction = 0.025;

    /// <summary>Where a division may sit, as a fraction of the ring's width in from either edge.</summary>
    public const double DivisionEdgeMargin = 0.05;

    /// <summary>
    /// The ring with its division where a moon's 2:1 resonance falls, the way Mimas keeps the
    /// Cassini division: a particle there goes round twice for every one of the moon's orbits, so
    /// the moon tugs it at the same point each time and the lane stays clear. The innermost moon
    /// whose resonance lands inside the ring sets it; with none, the ring is undivided.
    /// </summary>
    /// <param name="moonOrbitsPlanetRadii">The giant's moons' orbits, in its own radii.</param>
    public static PlanetRing WithResonantDivision(PlanetRing ring, IEnumerable<double> moonOrbitsPlanetRadii)
    {
        var margin = ring.WidthPlanetRadii * DivisionEdgeMargin;
        foreach (var orbit in moonOrbitsPlanetRadii.Order())
        {
            var resonance = orbit * TwoToOneResonanceFraction;
            if (resonance > ring.InnerRadiusPlanetRadii + margin && resonance < ring.OuterRadiusPlanetRadii - margin)
            {
                // A moonlet cannot keep its own lane inside the division the moon already clears.
                var division = ring.WidthPlanetRadii * DivisionHalfWidthFraction;
                return ring with
                {
                    DivisionRadiusPlanetRadii = resonance,
                    Gaps = [.. ring.Gaps.Where(gap => Math.Abs(gap.RadiusPlanetRadii - resonance)
                                                      >= division + gap.WidthPlanetRadii)]
                };
            }
        }

        return ring with { DivisionRadiusPlanetRadii = 0.0 };
    }

    /// <summary>Share of ringed giants with a moon that feeds a dust ring, where one can.</summary>
    public const double MoonDustChance = 0.30;

    /// <summary>
    /// Thinnest and thickest a moon's dust ring reads. The real E ring is about a hundred-thousandth
    /// as solid as Saturn's main rings and only shows against the sun; these are drawn denser so the
    /// ring can be seen at all, while staying a small fraction of a dense ring.
    /// </summary>
    public const double MinMoonDustOpticalDepth = 0.02;

    /// <inheritdoc cref="MinMoonDustOpticalDepth"/>
    public const double MaxMoonDustOpticalDepth = 0.07;

    /// <summary>
    /// The ring, sometimes with a faint dust ring fed by one of its giant's moons, the way Enceladus's
    /// plumes feed Saturn's E ring: thickest on the moon's orbit, from about three quarters of it to
    /// nearly twice it, and never reaching back into the dense ring.
    /// </summary>
    /// <param name="moonOrbitsPlanetRadii">The giant's moons that could feed one, by index, in its radii.</param>
    /// <param name="reachPlanetRadii">
    /// How far out the dust may spread: short of the observer's own orbit when the world is a moon of
    /// this giant, since the dust ring is drawn as something seen from outside it.
    /// </param>
    /// <remarks>
    /// Added after every other draw, so its randomness comes from the ring itself rather than from
    /// the system's stream.
    /// </remarks>
    public static PlanetRing WithMoonDust(
        PlanetRing ring,
        IEnumerable<(int Index, double OrbitPlanetRadii)> moonOrbitsPlanetRadii,
        double reachPlanetRadii = double.PositiveInfinity)
    {
        var feeders = moonOrbitsPlanetRadii
            .Select(moon => (moon.Index, Orbit: moon.OrbitPlanetRadii,
                Inner: Math.Max(ring.OuterRadiusPlanetRadii * 1.05, moon.OrbitPlanetRadii * 0.75),
                Outer: Math.Min(moon.OrbitPlanetRadii * 1.9, reachPlanetRadii)))
            .Where(static moon => moon.Inner <= moon.Orbit * 0.95 && moon.Outer >= moon.Orbit * 1.15)
            .OrderBy(static moon => moon.Orbit)
            .ToList();

        var rng = new SplitMix64(unchecked(
            BitConverter.DoubleToInt64Bits(ring.InnerRadiusPlanetRadii)
            ^ (BitConverter.DoubleToInt64Bits(ring.OpticalDepth) * 31)
            ^ 0x4455535452494E47L));
        var feeds = rng.NextBool(MoonDustChance);
        var pick = rng.NextUnit();
        var depth = rng.NextRange(MinMoonDustOpticalDepth, MaxMoonDustOpticalDepth);
        if (!feeds || feeders.Count == 0)
        {
            return ring with { Dust = null };
        }

        var feeder = feeders[Math.Min((int)(pick * feeders.Count), feeders.Count - 1)];
        return ring with
        {
            Dust = new RingDust(feeder.Index, feeder.Inner, feeder.Orbit, feeder.Outer, depth)
        };
    }

    /// <summary>A 2:1 resonance's orbit as a fraction of the moon's: half the period, so (1/2)^(2/3).</summary>
    public static readonly double TwoToOneResonanceFraction = Math.Pow(0.5, 2.0 / 3.0);

    private static RingComposition SampleComposition(ref SplitMix64 rng, CompanionRole role)
    {
        var roll = rng.NextUnit();
        if (role == CompanionRole.OuterIceGiant)
        {
            // Far from the star, ring ice darkens under irradiation rather than staying bright.
            return roll < 0.30 ? RingComposition.Ice
                : roll < 0.70 ? RingComposition.RockAndDust
                : RingComposition.Soot;
        }

        return roll < 0.58 ? RingComposition.Ice
            : roll < 0.90 ? RingComposition.RockAndDust
            : RingComposition.Soot;
    }

    private static readonly string[] StormNames =
    [
        "the Great Eye",
        "the Long Storm",
        "the Red Wake",
        "the Amber Spot",
        "the Standing Gyre",
        "the Pale Oval",
        "the Old Wound",
        "the Slow Whorl"
    ];
}
