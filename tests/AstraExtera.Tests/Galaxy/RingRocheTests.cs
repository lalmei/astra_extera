using AstraExtera.Galaxy;
using Xunit;

namespace AstraExtera.Tests.Galaxy;

/// <summary>
/// A dense ring is what the giant's tides keep from becoming a moon, so it stays inside its own Roche
/// limit, and the giant's large moons orbit outside it.
/// </summary>
public sealed class RingRocheTests
{
    [Fact]
    public void Water_Ice_Rings_Stop_Where_Saturns_Do()
    {
        Assert.InRange(GiantAppearances.RingRocheLimitPlanetRadii(RingComposition.Ice), 2.15, 2.30);
        Assert.True(GiantAppearances.RingRocheLimitPlanetRadii(RingComposition.RockAndDust)
                    < GiantAppearances.RingRocheLimitPlanetRadii(RingComposition.Soot));
        Assert.True(GiantAppearances.RingRocheLimitPlanetRadii(RingComposition.Soot)
                    < GiantAppearances.RingRocheLimitPlanetRadii(RingComposition.Ice));
    }

    [Fact]
    public void Every_Ring_Stays_Inside_Its_Roche_Limit()
    {
        var rings = 0;
        foreach (var appearance in Giants(400))
        {
            if (appearance.Ring is not { } ring)
            {
                continue;
            }

            rings++;
            var roche = GiantAppearances.RingRocheLimitPlanetRadii(ring.Composition);
            Assert.InRange(ring.OuterRadiusPlanetRadii, ring.InnerRadiusPlanetRadii, roche + 1e-9);
            Assert.True(ring.WidthPlanetRadii >= GiantAppearances.MinRingWidthPlanetRadii - 1e-9);
            Assert.True(ring.InnerRadiusPlanetRadii >= GiantAppearances.MinRingInnerPlanetRadii - 1e-9);
        }

        Assert.True(rings > 50, $"only {rings} rings in 400 systems");
    }

    [Fact]
    public void No_Moon_Orbits_Inside_A_Ring()
    {
        var checkedMoons = 0;
        for (long seed = 1; seed <= 400; seed++)
        {
            var system = GalaxyGenerator.Generate(seed).System;
            if (system.ParentGiantAppearance?.Ring is { } parentRing && system.ParentGiantMassEarth is { } mass)
            {
                var edge = parentRing.OuterRadiusPlanetRadii * LocalSystem.GiantRadiusEarthRadii(mass);
                foreach (var moon in system.Moons)
                {
                    checkedMoons++;
                    Assert.True(
                        moon.OrbitalDistanceEarthRadii >= edge * LocalSystem.RingClearance - 1e-9,
                        $"seed {seed}: moon {moon.DisplayName} at {moon.OrbitalDistanceEarthRadii:0.00} R⊕ inside a ring ending at {edge:0.00} R⊕");
                }
            }

            foreach (var giant in system.Companions.Where(static body => body.Appearance?.Ring is not null))
            {
                var edge = giant.Appearance!.Ring!.OuterRadiusPlanetRadii * giant.RadiusEarth;
                foreach (var moon in giant.Moons)
                {
                    checkedMoons++;
                    Assert.True(moon.OrbitalDistanceEarthRadii >= edge * LocalSystem.RingClearance * 0.96 - 1e-9,
                        $"seed {seed}: {giant.Role} moon {moon.DisplayName} inside its ring");
                }
            }
        }

        Assert.True(checkedMoons > 100, $"only {checkedMoons} moons of ringed giants in 400 systems");
    }

    [Fact]
    public void A_Ringed_Giant_Keeps_Its_Home_Moon_And_A_Moon_Family()
    {
        var ringedHomes = 0;
        for (long seed = 1; seed <= 400; seed++)
        {
            var system = GalaxyGenerator.Generate(seed).System;
            if (system.ParentGiantAppearance?.Ring is null)
            {
                continue;
            }

            ringedHomes++;
            var home = Assert.Single(system.Moons, static moon => moon.Habitable);
            Assert.Equal(system.MoonOrbitalDistanceEarthRadii, home.OrbitalDistanceEarthRadii);
            Assert.Equal(system.Moons.Length, system.Moons.Select(static moon => moon.Index).Distinct().Count());
            var orbits = system.Moons.Select(static moon => moon.OrbitalDistanceEarthRadii).ToArray();
            Assert.Equal(orbits.OrderBy(static orbit => orbit), orbits);
        }

        Assert.True(ringedHomes > 10, $"only {ringedHomes} habitable moons of ringed giants in 400 systems");
    }

    private static IEnumerable<GiantAppearance> Giants(int seeds)
    {
        for (long seed = 1; seed <= seeds; seed++)
        {
            var system = GalaxyGenerator.Generate(seed).System;
            if (system.ParentGiantAppearance is { } parent)
            {
                yield return parent;
            }

            foreach (var body in system.Companions)
            {
                if (body.Appearance is { } appearance)
                {
                    yield return appearance;
                }
            }
        }
    }
}
