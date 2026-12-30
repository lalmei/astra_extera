using AstraExtera.Galaxy;
using Xunit;

namespace AstraExtera.Tests.Galaxy;

/// <summary>
/// Small moonlets orbiting inside a ring keep narrow lanes clear, the way Pan keeps the Encke gap,
/// and every renderer leaves those lanes empty.
/// </summary>
public sealed class RingLaneTests
{
    private static readonly PlanetRing Laned = new(1.40, 2.20, 0.7, 0.0, RingComposition.Ice, 0.95f, 0.95f, 0.95f,
        [new RingGap(1.90, 0.02), new RingGap(2.10, 0.0005)]);

    [Fact]
    public void Lanes_Sit_In_The_Outer_Part_Of_A_Ring_Apart_From_Each_Other_And_The_Division()
    {
        var lanes = 0;
        var laned = 0;
        var rings = 0;
        foreach (var ring in Rings(400))
        {
            rings++;
            if (ring.Gaps.Length > 0)
            {
                laned++;
            }

            for (var i = 0; i < ring.Gaps.Length; i++)
            {
                lanes++;
                var gap = ring.Gaps[i];
                var t = (gap.RadiusPlanetRadii - ring.InnerRadiusPlanetRadii) / ring.WidthPlanetRadii;
                Assert.InRange(t, 0.55, 0.95);
                Assert.InRange(gap.WidthPlanetRadii, 0.0, GiantAppearances.MaxMoonletGapPlanetRadii);
                Assert.True(gap.WidthPlanetRadii <= ring.WidthPlanetRadii * 0.06 + 1e-12);
                if (i > 0)
                {
                    Assert.True(gap.RadiusPlanetRadii > ring.Gaps[i - 1].RadiusPlanetRadii);
                }

                if (ring.HasDivision)
                {
                    Assert.True(Math.Abs(gap.RadiusPlanetRadii - ring.DivisionRadiusPlanetRadii)
                                >= (ring.WidthPlanetRadii * GiantAppearances.DivisionHalfWidthFraction) + gap.WidthPlanetRadii - 1e-12);
                }
            }
        }

        Assert.True(laned > rings / 5, $"only {laned} of {rings} rings had a lane");
        Assert.True(laned < rings, "every ring had a lane");
        Assert.True(lanes > laned, "no ring had more than one lane");
    }

    [Fact]
    public void A_Ring_Is_Empty_Inside_Its_Lanes_And_Nowhere_Else()
    {
        Assert.True(Laned.IsClearedAt(1.905));
        Assert.False(Laned.IsClearedAt(1.92));
        Assert.False(Laned.IsClearedAt(1.60));
        Assert.False((Laned with { Gaps = [] }).IsClearedAt(1.90));
    }

    [Fact]
    public void A_Profile_Loses_Its_Light_In_A_Lane_And_A_Narrow_Lane_Only_Dims()
    {
        var profile = Enumerable.Range(0, 32).SelectMany(static _ => new byte[] { 200, 210, 220, 255 }).ToArray();
        var carved = RingProfile.WithGaps(profile, Laned);

        Assert.Equal(RingProfile.LaneSamples * 4, carved.Length);
        Assert.Equal(0, Alpha(carved, 1.90));
        Assert.Equal(255, Alpha(carved, 1.60));
        var narrow = Alpha(carved, 2.10);
        Assert.InRange(narrow, 1, 254);
        Assert.Equal(200, carved[0]);
        Assert.Same(profile, RingProfile.WithGaps(profile, Laned with { Gaps = [] }));

        static int Alpha(byte[] row, double radius)
        {
            var t = (radius - Laned.InnerRadiusPlanetRadii) / Laned.WidthPlanetRadii;
            var i = (int)Math.Round(t * (RingProfile.LaneSamples - 1));
            return row[(i * 4) + 3];
        }
    }

    [Fact]
    public void Lanes_Survive_A_Saved_Sky_And_Count_In_Its_Equality()
    {
        var placement = GalaxyGenerator.Generate(Seeds().First(static seed =>
            GalaxyGenerator.Generate(seed).System.ParentGiantAppearance?.Ring?.Gaps.Length > 0));
        var copy = GalaxyPlacementCodec.FromUtf8(GalaxyPlacementCodec.ToUtf8(placement));

        Assert.Equal(placement.System, copy.System);
        Assert.Equal(placement.System.ParentGiantAppearance!.Ring!.Gaps, copy.System.ParentGiantAppearance!.Ring!.Gaps);
        Assert.NotEqual(Laned, Laned with { Gaps = [new RingGap(1.90, 0.02)] });
        Assert.Equal(Laned, Laned with { Gaps = [new RingGap(1.90, 0.02), new RingGap(2.10, 0.0005)] });
    }

    [Fact]
    public void A_Ring_Saved_Before_Lanes_Loads_Without_Any()
    {
        var json = """{"innerRadiusPlanetRadii":1.4,"outerRadiusPlanetRadii":2.2,"opticalDepth":0.7,"divisionRadiusPlanetRadii":0,"composition":"Ice","tintR":0.9,"tintG":0.9,"tintB":0.9}"""u8;
        var ring = System.Text.Json.JsonSerializer.Deserialize<PlanetRing>(json, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        })!;

        Assert.Empty(ring.Gaps);
    }

    private static IEnumerable<long> Seeds()
    {
        for (long seed = 1; seed <= 2000; seed++)
        {
            yield return seed;
        }
    }

    private static IEnumerable<PlanetRing> Rings(int seeds)
    {
        for (long seed = 1; seed <= seeds; seed++)
        {
            var system = GalaxyGenerator.Generate(seed).System;
            if (system.ParentGiantAppearance?.Ring is { } parent)
            {
                yield return parent;
            }

            foreach (var body in system.Companions)
            {
                if (body.Ring is { } ring)
                {
                    yield return ring;
                }
            }
        }
    }
}
