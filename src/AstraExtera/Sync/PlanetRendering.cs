using AstraExtera.Galaxy;
using AstraTerra.Astronomy;

namespace AstraExtera.Sync;

/// <summary>Optional AstraTerra rendering extensions for giant planets and rings.</summary>
internal static class PlanetRendering
{
    private static readonly System.Reflection.MethodInfo? WithSurfaceMap =
        typeof(NearBodyFace).GetMethod("WithSurfaceMap", [typeof(int), typeof(int), typeof(int[]), typeof(double), typeof(double)]);
    private static readonly System.Reflection.MethodInfo? WithWeather = typeof(NearBodyFace).GetMethod("WithWeather",
        [typeof(float), typeof(float), typeof(float), typeof(float), typeof(int), typeof(double),
            typeof(double), typeof(double), typeof(double), typeof(double), typeof(float), typeof(float), typeof(float)]);
    private static readonly System.Reflection.MethodInfo? WithRing = typeof(NearBodyFace).GetMethod("WithRing",
        [typeof(NearBodyFace), .. Enumerable.Repeat(typeof(double), 9)]);
    private static readonly System.Reflection.MethodInfo? WithRingProfile =
        typeof(NearBodyFace).GetMethod("WithRingProfile", [typeof(byte[])]);
    internal static readonly System.Reflection.PropertyInfo? Portrait = typeof(PlanetEntry).GetProperty("Portrait");
    internal static readonly System.Reflection.PropertyInfo? ParentPortrait = typeof(NearBodyEntry).GetProperty("Portrait");
    internal static readonly System.Reflection.PropertyInfo? EclipseGeometry = typeof(NearBodyLightSource).GetProperty("EclipseGeometry");
    internal static bool SeparateRings => WithRing is not null;

    internal static NearBodyFace AddSurfaceMap(NearBodyFace face, GiantAppearance giant, CelestialSource source,
        CelestialTexture texture, long seed, double homePeriodDays)
    {
        if (WithSurfaceMap is null) return face;
        var pixels = GiantSurfaceMap.Build(source, texture, giant, seed);
        // At day zero the observer faces the supplied disc's central meridian.
        var mapped = (NearBodyFace)WithSurfaceMap.Invoke(face, [GiantSurfaceMap.Width, GiantSurfaceMap.Height,
            pixels, GiantSurfaceMap.TurnsPerDay(giant, homePeriodDays), 0d])!;
        if (WithWeather is null) return mapped;
        var weather = GiantWeather.For(giant, seed, homePeriodDays);
        return (NearBodyFace)WithWeather.Invoke(mapped,
            [weather.Tint.X, weather.Tint.Y, weather.Tint.Z, weather.Rim, weather.Bands, weather.WindTurnsPerDay,
                weather.StormLongitudeTurns, weather.StormLatitudeDeg, weather.StormWidthDeg, weather.StormHeightDeg,
                weather.StormTint.X, weather.StormTint.Y, weather.StormTint.Z])!;
    }

    internal static NearBodyFace AddRing(NearBodyFace face, GiantAppearance? appearance, double openness,
        CelestialSource? pixels = null, CelestialTexture? art = null)
    {
        if (WithRing is null || appearance?.Ring is not { } ring) return face;
        // Geometry-only calls on the server never load the PNG.
        var texture = new NearBodyFace(pixels?.Size ?? 0, pixels?.Pixels ?? [], 1);
        var profile = WithRingProfile is not null && art?.RadialRgba is { Length: > 0 } shipped
            ? RingProfile.WithGaps(shipped, ring)
            : null;

        // A moon's dust ring is only drawn through a profile, which then reaches out to it and
        // carries the division itself.
        var dust = profile is not null && ring.Dust is { } fed && fed.OuterRadiusPlanetRadii > ring.OuterRadiusPlanetRadii
            ? fed
            : null;
        if (dust is not null)
        {
            profile = RingProfile.WithDust(profile!, ring);
        }

        var ringed = (NearBodyFace)WithRing.Invoke(face, [texture, art?.InnerRadiusFraction ?? 0d,
            art?.OuterRadiusFraction ?? 0d, art?.BakedOpenness ?? 0d, ring.InnerRadiusPlanetRadii,
            dust?.OuterRadiusPlanetRadii ?? ring.OuterRadiusPlanetRadii,
            dust is null ? ring.DivisionRadiusPlanetRadii : 0d, ring.OpticalDepth, openness,
            GiantAppearances.RingRollRadians(appearance)])!;
        return profile is not null
            ? (NearBodyFace)WithRingProfile!.Invoke(ringed, [profile])!
            : ringed;
    }
}
