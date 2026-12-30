using AstraExtera.Galaxy;
using Xunit;

namespace AstraExtera.Tests.Galaxy;

/// <summary>
/// A ring's division is not a random lane: it is where a moon's 2:1 resonance falls, the way Mimas
/// keeps the Cassini division.
/// </summary>
public sealed class RingDivisionTests
{
    private static readonly PlanetRing Ring = new(1.30, 2.20, 0.6, 0.0, RingComposition.Ice, 0.95f, 0.95f, 0.95f);

    [Fact]
    public void Mimas_Clears_The_Cassini_Division()
    {
        // Saturn: Mimas at 3.08 of its radii, the Cassini division at 1.95 to 2.03.
        var saturn = new PlanetRing(1.24, 2.27, 0.6, 0.0, RingComposition.Ice, 0.95f, 0.95f, 0.95f);
        var divided = GiantAppearances.WithResonantDivision(saturn, [3.08, 3.95, 4.88]);

        Assert.True(divided.HasDivision);
        Assert.InRange(divided.DivisionRadiusPlanetRadii, 1.93, 1.97);
    }

    [Fact]
    public void The_Innermost_Moon_Whose_Resonance_Lands_In_The_Ring_Sets_The_Division()
    {
        var divided = GiantAppearances.WithResonantDivision(Ring, [5.0, 2.6, 3.2]);

        Assert.Equal(2.6 * GiantAppearances.TwoToOneResonanceFraction, divided.DivisionRadiusPlanetRadii, 9);
    }

    [Fact]
    public void A_Ring_No_Resonance_Reaches_Stays_Undivided()
    {
        var undivided = GiantAppearances.WithResonantDivision(Ring with { DivisionRadiusPlanetRadii = 1.8 }, [8.0, 12.0]);

        Assert.False(undivided.HasDivision);
        Assert.False(GiantAppearances.WithResonantDivision(Ring, []).HasDivision);
    }

    [Fact]
    public void A_Resonance_Against_An_Edge_Does_Not_Divide_The_Ring()
    {
        var nearOuterEdge = 2.19 / GiantAppearances.TwoToOneResonanceFraction;

        Assert.False(GiantAppearances.WithResonantDivision(Ring, [nearOuterEdge]).HasDivision);
    }

    [Fact]
    public void Every_Generated_Division_Sits_On_A_Moons_Resonance()
    {
        var divided = 0;
        var undivided = 0;
        for (long seed = 1; seed <= 400; seed++)
        {
            var system = GalaxyGenerator.Generate(seed).System;
            if (system.ParentGiantAppearance?.Ring is { } parentRing && system.ParentGiantMassEarth is { } mass)
            {
                var radius = LocalSystem.GiantRadiusEarthRadii(mass);
                Check(parentRing, system.Moons.Select(moon => moon.OrbitalDistanceEarthRadii / radius));
            }

            foreach (var giant in system.Companions.Where(static body => body.Ring is not null))
            {
                Check(giant.Ring!, giant.Moons.Select(moon => moon.OrbitalDistanceEarthRadii / giant.RadiusEarth));
            }
        }

        Assert.True(divided > 20, $"only {divided} divided rings in 400 systems");
        Assert.True(undivided > 0, "every ring in 400 systems was divided");

        void Check(PlanetRing ring, IEnumerable<double> orbits)
        {
            var expected = GiantAppearances.WithResonantDivision(ring, orbits);
            Assert.Equal(expected.DivisionRadiusPlanetRadii, ring.DivisionRadiusPlanetRadii, 9);
            if (ring.HasDivision)
            {
                divided++;
            }
            else
            {
                undivided++;
            }
        }
    }
}
