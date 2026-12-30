using AstraExtera.Galaxy;
using Xunit;

namespace AstraExtera.Tests.Galaxy;

/// <summary>
/// A moon can feed a faint dust ring outside the dense one, the way Enceladus feeds Saturn's E ring.
/// </summary>
public sealed class RingDustTests
{
    private static readonly PlanetRing Dense = new(1.40, 2.20, 0.6, 1.9, RingComposition.Ice, 0.95f, 0.95f, 0.95f);

    [Fact]
    public void Dust_Is_Thickest_On_The_Moons_Orbit_And_Gone_Past_Its_Edges()
    {
        var dust = new RingDust(2, 3.0, 4.0, 7.6, 0.05);

        Assert.Equal(1.0, dust.ShareAt(4.0), 9);
        Assert.Equal(0.0, dust.ShareAt(3.0));
        Assert.Equal(0.0, dust.ShareAt(7.6));
        Assert.Equal(0.0, dust.ShareAt(8.0));
        Assert.InRange(dust.ShareAt(3.5), 0.01, 0.99);
        Assert.True(dust.ShareAt(5.0) > dust.ShareAt(3.25));
    }

    [Fact]
    public void Generated_Dust_Follows_A_Moon_Outside_The_Dense_Ring_And_Short_Of_The_Home_Moon()
    {
        var dusty = 0;
        var rings = 0;
        for (long seed = 1; seed <= 400; seed++)
        {
            var system = GalaxyGenerator.Generate(seed).System;
            if (system.ParentGiantAppearance?.Ring is { } parent && system.ParentGiantMassEarth is { } mass)
            {
                rings++;
                var radius = LocalSystem.GiantRadiusEarthRadii(mass);
                if (parent.Dust is { } dust)
                {
                    dusty++;
                    var home = system.Moons.Single(static moon => moon.Habitable);
                    var feeder = system.Moons.Single(moon => moon.Index == dust.MoonIndex);
                    Assert.False(feeder.Habitable);
                    Check(parent, dust, feeder.OrbitalDistanceEarthRadii / radius);
                    Assert.True(dust.OuterRadiusPlanetRadii * LocalSystem.MoonDustClearance
                                <= (home.OrbitalDistanceEarthRadii / radius) + 1e-9);
                }
            }

            foreach (var giant in system.Companions.Where(static body => body.Ring is not null))
            {
                rings++;
                if (giant.Ring!.Dust is { } dust)
                {
                    dusty++;
                    var feeder = giant.Moons.Single(moon => moon.Index == dust.MoonIndex);
                    Check(giant.Ring, dust, feeder.OrbitalDistanceEarthRadii / giant.RadiusEarth);
                }
            }
        }

        Assert.InRange(dusty, rings / 10, rings / 2);

        static void Check(PlanetRing ring, RingDust dust, double feederOrbit)
        {
            Assert.Equal(feederOrbit, dust.PeakRadiusPlanetRadii, 9);
            Assert.True(dust.InnerRadiusPlanetRadii >= ring.OuterRadiusPlanetRadii * 1.05 - 1e-9);
            Assert.True(dust.InnerRadiusPlanetRadii < dust.PeakRadiusPlanetRadii);
            Assert.True(dust.OuterRadiusPlanetRadii > dust.PeakRadiusPlanetRadii);
            Assert.InRange(dust.OpticalDepth, GiantAppearances.MinMoonDustOpticalDepth, GiantAppearances.MaxMoonDustOpticalDepth);
        }
    }

    [Fact]
    public void The_Profile_Reaches_The_Dust_And_Carries_The_Division()
    {
        var ring = Dense with { Dust = new RingDust(1, 2.4, 3.0, 5.0, 0.06) };
        var dense = Enumerable.Range(0, 32).SelectMany(static _ => new byte[] { 200, 210, 220, 255 }).ToArray();
        var row = RingProfile.WithDust(dense, ring);

        Assert.Equal(RingProfile.DustSamples * 4, row.Length);
        Assert.Equal(255, Alpha(row, ring, 1.60));
        Assert.Equal(0, Alpha(row, ring, 1.90));
        Assert.Equal(0, Alpha(row, ring, 2.30));
        Assert.InRange(Alpha(row, ring, 3.0), 24, 26);
        Assert.Equal(0, Alpha(row, ring, 4.999));
        Assert.Same(dense, RingProfile.WithDust(dense, Dense));

        static int Alpha(byte[] row, PlanetRing ring, double radius)
        {
            var t = (radius - ring.InnerRadiusPlanetRadii) / (ring.Dust!.OuterRadiusPlanetRadii - ring.InnerRadiusPlanetRadii);
            return row[((int)Math.Round(t * (RingProfile.DustSamples - 1)) * 4) + 3];
        }
    }

    [Fact]
    public void Dust_Survives_A_Saved_Sky_And_An_Older_Ring_Loads_Without_It()
    {
        var ring = Dense with { Dust = new RingDust(3, 2.4, 3.0, 5.0, 0.04) };
        var options = new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };
        var copy = System.Text.Json.JsonSerializer.Deserialize<PlanetRing>(System.Text.Json.JsonSerializer.Serialize(ring, options), options);

        Assert.Equal(ring, copy);
        Assert.NotEqual(ring, Dense);
        Assert.Null(System.Text.Json.JsonSerializer.Deserialize<PlanetRing>(System.Text.Json.JsonSerializer.Serialize(Dense, options), options)!.Dust);
    }
}
