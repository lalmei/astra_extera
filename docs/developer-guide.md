# AstraExtera Developer Guide

This guide describes the current code contract. AstraExtera authors one procedural astronomical
setting per save and hands its renderable catalogs to AstraTerra. It does not modify Vintage Story's
terrain or physical world simulation.

## System boundary

AstraExtera owns:

- deterministic galaxy, observer-site, home-world, host-star, and local-system generation;
- server save data and the join packet;
- conversion of the stored sky into AstraTerra catalog records;
- generated near-body artwork and motion inputs;
- the unresolved galactic-glow renderer;
- the galaxy facts command and inspection panel.

AstraTerra owns:

- equatorial-to-horizontal projection using game time and observer position;
- fixed-star, planet, comet, meteor, constellation, deep-sky, and near-body rendering;
- the longitude-aware sun and displayed local time;
- telescope, Sextant, Astrolabe, Sky Disc, constellation journal, and handbook mechanics;
- the public catalog-replacement methods used by AstraExtera.

Vintage Story still owns the terrain seed, blocks, ores, climate, calendar, day and year lengths,
seasons, sun base motion, moonlight, and calendar moon phase. Generated world facts in
`EarthAnalogWorld` are metadata and authoring constraints; no code applies them to those game
systems.

## Startup and data flow

[`AstraExteraModSystem`](../src/AstraExtera/AstraExteraModSystem.cs) runs at order `0.6`.

1. On the server, `StartServerSide` creates `GalaxyServerSync`, registers the `astraextera.galaxy`
   network channel, hooks `SaveGameLoaded` and `PlayerJoin`, and registers `/astraextera`.
2. `SaveGameLoaded` asks `GalaxySkyStore` to resolve the three stored records. Missing records are
   authored and saved. A stale placement schema causes all three records to be rebuilt.
3. The server then tells its own AstraTerra what sky this save has. `AstraTerraCatalogBridge`
   replaces the star, planet, comet, and shower catalogs; `AstraTerraWorldBridge` sets the near-body
   light source and the world obliquity. A reroll repeats both.
4. `PlayerJoin` sends one `GalaxyPlacementPacket` containing the placement, star field, and local
   sky. A reroll stores a complete replacement and broadcasts the same packet.
5. On each client, `GalaxyClientSync` decodes the packet into a `GalaxySky`.
6. `AstraTerraSkyBridge.Publish` publishes the same four catalogs through the same
   `AstraTerraCatalogBridge`, then the painted near bodies, then the light and tilt. It runs once per
   cosmology seed.
7. `GalaxyGlowRenderer.Apply` builds and uploads the generated galactic-glow cubemap. The galaxy
   panel reads the same decoded `GalaxySky`.

Clients never run the star sampler or local-sky authoring code during normal play. This is the
multiplayer consistency boundary: the server stores the result, and clients render that result.

## Source map

| Area | Entry points | Responsibility |
| --- | --- | --- |
| Bootstrap | [`AstraExteraModSystem.cs`](../src/AstraExtera/AstraExteraModSystem.cs) | Side-specific startup and disposal. |
| Persistence and network | [`Sync/GalaxyServerSync.cs`](../src/AstraExtera/Sync/GalaxyServerSync.cs), [`Sync/GalaxyClientSync.cs`](../src/AstraExtera/Sync/GalaxyClientSync.cs) | Resolve save records, transmit a snapshot, decode it, and publish it. |
| Galaxy placement | [`Galaxy/GalaxyGenerator.cs`](../src/AstraExtera/Galaxy/GalaxyGenerator.cs), [`Galaxy/GalaxyModels.cs`](../src/AstraExtera/Galaxy/GalaxyModels.cs) | Galaxy morphology, galactocentric location, home world, local system, and celestial orientation. |
| Physical constraints | [`Galaxy/MetallicityModel.cs`](../src/AstraExtera/Galaxy/MetallicityModel.cs), [`Galaxy/EarthAnalog.cs`](../src/AstraExtera/Galaxy/EarthAnalog.cs), [`Galaxy/LocalSystem.cs`](../src/AstraExtera/Galaxy/LocalSystem.cs) | Metallicity gates, Earth-analog metadata, stellar relations, habitable orbit, companion spacing, rings, and moons. |
| Visible stars | [`Galaxy/StarFieldSampler.cs`](../src/AstraExtera/Galaxy/StarFieldSampler.cs), [`Galaxy/StellarLuminosityFunction.cs`](../src/AstraExtera/Galaxy/StellarLuminosityFunction.cs) | Statistical sampling through density and dust to a naked-eye limit and render budget. |
| Coordinate frame | [`Galaxy/CelestialOrientation.cs`](../src/AstraExtera/Galaxy/CelestialOrientation.cs), [`Galaxy/ObserverFrame.cs`](../src/AstraExtera/Galaxy/ObserverFrame.cs) | Generated celestial pole and transformations between galactic and equatorial coordinates. |
| Local visible catalogs | [`Galaxy/LocalSystemSky.cs`](../src/AstraExtera/Galaxy/LocalSystemSky.cs), [`Sync/LocalSystemSkyExport.cs`](../src/AstraExtera/Sync/LocalSystemSkyExport.cs) | Observer orbit, companion elements, comet apparitions, shower schedules, and AstraTerra record conversion. |
| Nearby bodies | [`Galaxy/NearSky.cs`](../src/AstraExtera/Galaxy/NearSky.cs), [`Sync/NearBodyExport.cs`](../src/AstraExtera/Sync/NearBodyExport.cs) | Parent giant and moon geometry, then AstraTerra near-body records. |
| AstraTerra handover | [`Sync/AstraTerraCatalogBridge.cs`](../src/AstraExtera/Sync/AstraTerraCatalogBridge.cs), [`Sync/StarCatalogHandover.cs`](../src/AstraExtera/Sync/StarCatalogHandover.cs), [`Sync/AstraTerraSkyBridge.cs`](../src/AstraExtera/Sync/AstraTerraSkyBridge.cs), [`Sync/AstraTerraWorldBridge.cs`](../src/AstraExtera/Sync/AstraTerraWorldBridge.cs) | Replace AstraTerra's catalogs on the sides that read them, and publish this world's light and tilt. |
| Artwork | [`Client/CelestialTextureLibrary.cs`](../src/AstraExtera/Client/CelestialTextureLibrary.cs), [`Galaxy/CelestialFaceComposer.cs`](../src/AstraExtera/Galaxy/CelestialFaceComposer.cs), [`Client/BodyFacePainter.cs`](../src/AstraExtera/Client/BodyFacePainter.cs) | Load source faces, choose them deterministically, composite rings, and produce lit-disc inputs. |
| Galactic glow | [`Galaxy/GalaxySkyView.cs`](../src/AstraExtera/Galaxy/GalaxySkyView.cs), [`Galaxy/SkyCubemap.cs`](../src/AstraExtera/Galaxy/SkyCubemap.cs), [`Client/GalaxyGlowRenderer.cs`](../src/AstraExtera/Client/GalaxyGlowRenderer.cs) | Integrate unresolved light, reproject it, and render a six-face sky cubemap. |
| Inspection | [`Galaxy/GalaxyFacts.cs`](../src/AstraExtera/Galaxy/GalaxyFacts.cs), [`Client/GalaxyPanelDialog.cs`](../src/AstraExtera/Client/GalaxyPanelDialog.cs), [`Commands/GalaxyServerCommands.cs`](../src/AstraExtera/Commands/GalaxyServerCommands.cs) | Shared facts, diagrams, hotkey panel, and server commands. |

## Deterministic authoring

`GalaxySky.Author(seed)` has three outputs:

- `GalaxyPlacement`: galaxy, site, world kind, Earth-analog facts, local system, and celestial
  orientation;
- `StarField`: stars in galactic coordinates plus sampling totals and limits;
- `LocalSystemSky`: observer orbit, companion planets, comet apparitions, and meteor showers.

`SplitMix64` drives generation. Subsystems mix the cosmology seed with their own constants, which
keeps a deterministic stream from depending on the game process or client timing. Do not replace
these streams with `Random.Shared` inside authoring code. `Random.Shared` is used only to select a new
seed when an admin omits one from the reroll command.

The initial cosmology seed is Vintage Story's terrain world seed. Once saved, it is independent. A
reroll changes the cosmology seed but not the terrain seed. When a valid older `GalaxyPlacement` is
rejected only because its schema is stale, `GalaxySkyStore` preserves its cosmology seed while
reauthoring the sky.

### Galaxy and observer site

`GalaxyGenerator` chooses an unbarred spiral, barred spiral, or rare elliptical analytic model. The
spirals use disks, bulges, density-wave arms, metallicity gradients, and a habitable annulus. An
elliptical uses a Sersic-like spheroid and a habitable shell outside its dense core. This is a
statistical galaxy model, not an N-body or cosmological simulation.

The site must satisfy the metallicity rules used for an iron-bearing Earth analog. The generated
location records local density, metallicity, and relative supernova rate. These values feed later
authoring and the panel; they do not rewrite Vintage Story ore generation.

`EarthAnalog` samples bulk world facts. `LocalSystem.Sample` then chooses a main-sequence host,
habitable orbit, and companion layout. Its mass-luminosity, main-sequence lifetime, habitable-zone,
snow-line, Roche-limit, Hill-sphere, and separation formulas are explicit approximations. The
generated surface and equilibrium temperatures are not Vintage Story climate values.

A terrestrial-planet world can receive zero to three home moons. A terrestrial-moon world is chosen
inside a parent giant's regular moon family, with the home moon constrained to a 0.4-to-7-Earth-day
orbit. Other giant moons can have periods as long as 120 Earth days; planet-world moons use a
2-to-90-Earth-day range subject to the home world's Hill sphere.

A giant's dense ring ends inside the Roche limit of its own material, about 2.2 giant radii for
water ice and less for denser rock and soot. Moons, the parent's family included, orbit at least
`LocalSystem.RingClearance` times the ring's outer edge; a moon that no longer fits between the ring
and the family's outer limit is left out, while its mass is still drawn so the rest of the seed is
unchanged. The home moon's day-long orbit lies far outside any dense ring and is never moved.
A ring's division is placed by `GiantAppearances.WithResonantDivision` once the moons are known:
it sits on the 2:1 resonance of the innermost moon whose resonance falls inside the ring, the way
Mimas keeps Saturn's Cassini division, and a ring that no resonance reaches is undivided.
Up to three narrow lanes kept clear by moonlets (`PlanetRing.Gaps`, the way Pan keeps the Encke
gap) sit in the outer part of a ring. They come from a random stream of their own, forked from the
giant's draws, so adding them changed nothing else in a seed. `RingProfile.WithGaps` cuts them into
the radial profile handed to AstraTerra, which draws the ring and its shadow from that profile.
`GiantAppearances.WithMoonDust` sometimes gives a ringed giant a faint dust ring fed by one of its
moons (`PlanetRing.Dust`, the way Enceladus feeds the E ring): thickest on the moon's orbit, outside
the dense ring, and, around the parent giant, ending `LocalSystem.MoonDustClearance` inside the home
moon's orbit. Its randomness is seeded from the ring rather than drawn from the system's stream.
`RingProfile.WithDust` extends the profile handed to AstraTerra out to the dust and cuts the
division into it, so the division is handed over as zero; the composed faces and the panel portraits
show the dense ring only.

### Star field

`StarFieldSampler` integrates the binned `StellarLuminosityFunction` along 192 directions and 72
radial cells from 0.5 pc to 30 kpc. Each sight line uses the generated stellar density and cumulative
dust extinction. The default apparent-magnitude limit is 6.5. A Poisson draw turns the expected
weight in each luminosity bin into individual stars.

Stars receive a deterministic total order: apparent magnitude, galactic longitude, then galactic
latitude. The sampler keeps the brightest 10,000 when a crowded site exceeds the render budget. That
ordering is a save contract because `StarCatalogExport` assigns `Hip = index + 1`, and constellation
books store edges between those values.

`StarFieldCodec.Quantize` applies the same float precision used by the binary save format before a new
field enters live state. The server and client therefore calculate against the stored precision, not
against a higher-precision transient result.

The integrated light left after resolving stars is computed separately by `GalaxySkyView`. It is a
line-of-sight density and dust integral, not the sum of discarded `VisibleStar` records.

### Local system, comets, and showers

`LocalSystemSky` converts every companion into an `AuthoredPlanet` with fixed eccentricity,
inclination, node, perihelion, and initial mean longitude. Only mean longitude advances. Export sets
all other per-century rates to zero, so there are no perturbations or precession.

Each save receives two to four `AuthoredComet` records. A record is an apparition model: period,
first perihelion, visibility half-width, brightness curve, tail length, and equatorial path keyframes.
It is not a physical orbit integrated from state vectors.

Every comet receives one shower at one end of its authored path. Comets with periods of at least 45
world years receive a second. Peak solar longitude is derived from the authored perihelion phase,
and the radiant comes from a path endpoint. The parent-comet association is stored, but no debris
particles or orbital intersections are integrated.

## Coordinates and time

Sampled stars begin in **galactic coordinates** relative to the generated galaxy. Longitude zero
points toward the galactic center; latitude zero is the galactic midplane. `ObserverFrame` performs
the spatial density integration from the generated site.

`CelestialOrientation` gives the save a generated celestial pole and zero point. It rotates each
galactic unit vector into **equatorial coordinates**:

- right ascension, the angle around the celestial equator;
- declination, the angle north or south of that equator.

`StarCatalogExport` stores those equatorial coordinates in the AstraTerra catalog. AstraTerra later
obtains observer latitude from Vintage Story's world-Z mapping and longitude from world X when its
longitude-aware sun is active. Given latitude `phi`, declination `delta`, and hour angle `H`, the
altitude `h` follows:

```text
sin(h) = sin(phi) sin(delta) + cos(phi) cos(delta) cos(H)
H = local sidereal angle - right ascension
```

Azimuth comes from the corresponding horizontal projection. The local sidereal angle uses Vintage
Story total days, `DaysPerYear`, `HoursPerDay`, and AstraTerra's observer longitude. AstraExtera's
glow renderer calls the same AstraTerra coordinate helpers so its band remains registered behind the
star billboards.

World X has no longitude meaning in the Vintage Story API by itself. AstraTerra maps it using the
same `polarEquatorDistance` scale that Vintage Story uses for latitude and shifts the sun through a
calendar delegate when `LongitudeAwareSun` is enabled. A compatibility mod that also shifts the sun
can double-apply longitude; that integration belongs at the AstraTerra boundary.

Near bodies use **hour angle** rather than right ascension, with one exception. A moon-world parent has
a fixed hour angle, while orbiting siblings use either a flat angular rate or `NearBodyOrbit` for
bounded motion about the parent. Planet-world moons are the exception: they carry a `NearBodyTrack`,
an inclined circular orbit held in the equatorial frame, so their right ascension and declination are
both derived per frame and the prime-meridian convention below does not apply to them. All of this is
deliberately separate from the heliocentric planet ephemeris.

That authored hour angle is measured **at the world's prime meridian**, and AstraTerra adds the
observer's longitude to it when placing the body:

```text
H = authored hour angle + observer longitude
right ascension = local sidereal angle - observer longitude - authored hour angle
```

The subtraction matters. Every near body is fixed to the world it is seen from rather than to the
star field, so deriving right ascension from the local sidereal angle alone cancels longitude
against itself and pins the body to each player's own sky. With the term in place a ground-fixed
giant falls behind an observer travelling east at the same rate the sun does, and past roughly a
quarter of the world it sets: the far side of a tidally locked moon never sees the planet it is
locked to. `NearSky`'s parent hour-angle range is therefore the offset **at the prime meridian**, not
the offset every player gets.

Near-body daylight has two terms of its own, both in AstraTerra's mesh builder. A body draws by how
far its own light clears the daytime sky's brightness rather than by its light alone, so
`NearBody.Brightness` decides whether a generated moon is visible at noon at all. Below its own
horizon cutoff band a body fades rather than blinking out, which a disc tens of degrees wide
requires. Neither of those two terms changes the world's illumination — they decide how a body is
drawn, not how bright the ground is.

The world's illumination is changed, by a separate path. AstraTerra models both halves of what a
parent giant does to the light — planetshine on a locked moon's night, and solar obscuration when
the giant crosses the sun — in `NearBodyLight` and `NearBodyLightController`, gated on
`AstraTerraConfig.NearBodyLighting` (default `true`). AstraExtera is the mod that supplies the
source: `NearBodyLightExport` builds a `NearBodyLightSource` from the same `ParentGiant` the
renderer draws, and `AstraTerraWorldBridge` publishes it. Two details are load-bearing:

- `NearBody.GlobeAngularDiameterDeg` converts the projected disc fraction through the tangent
  of the half-angle. The render catalog and the light source use this same diameter. When
  AstraTerra supports separate rings, both sides also receive the ring geometry and sibling
  orbits. The light controller samples the solar disc during possible contacts. The server
  needs no pixels. The shadow model uses the optical depth and main division of the ring,
  so fine gaps in the PNG do not individually modulate the light on the ground.
- The giant is authored at declination ≈ 0 (`NearSky`, up to the orbit's own inclination), because a
  locked regular satellite orbits in its giant's equatorial plane. That is what makes eclipse
  seasons possible at all, and it is the same geometry `RingOpennessFromMoon` already assumes.

  It replaced an authored ±[8°, 26°] band whose stated purpose was to prevent daily eclipses. Worth
  recording that the band did not achieve that either: a sun swinging ±23.44° still reaches a giant
  at 8–23°, and a giant tens of degrees wide is reached well past that — so the old geometry
  produced one lopsided eclipse season a year rather than none. The change is from an accidental
  asymmetric season to a deliberate symmetric one, not from no eclipses to some.

How often an eclipse season comes round is the world's axial tilt, which on a locked moon is the
giant's. `NearBodyLightExport.BuildWorldObliquityDeg` publishes it through
`AstraTerraModSystem.SetWorldObliquity`, clamped to `AstraExteraConfig.MaxMoonWorldObliquityDeg`
(default 45°) because Vintage Story's seasonal temperature curve follows its calendar rather than
its sun, and past roughly that a world's daylight and its weather stop describing the same place.
The giant keeps its full generated tilt for its rings. An upright giant eclipses its moon nearly
every day, as Jupiter does Io; a tipped one gives two seasons a year, as Saturn does Titan.

## Persistence and serialization

The save contains three blobs:

| Key | Format | Compatibility behavior |
| --- | --- | --- |
| `astraextera:galaxy-placement.v1` | JSON from `GalaxyPlacementCodec` | The decoded `SchemaVersion` must equal `GalaxyPlacement.CurrentSchemaVersion` (currently 7). A mismatch reauthors all three records with the stored cosmology seed. |
| `astraextera:star-field.v1` | GZip-compressed binary from `StarFieldCodec` | The binary header version must equal `StarFieldCodec.CurrentSchemaVersion` (currently 1). Missing or invalid data is resampled from a current placement. |
| `astraextera:local-sky.v1` | JSON from `LocalSystemSkyCodec` | The payload does not encode or validate a schema field. Missing or invalid data is reauthored from a current placement. `LocalSystemSky.SchemaVersion` is used only when exporting AstraTerra catalogs. |

Load failures are logged and treated as missing data. With a current placement, only the missing star
field or local sky is regenerated. With a missing or stale placement, the complete sky is rebuilt.
There is no field-by-field migration layer.

`GalaxyPlacementPacket` carries the same three encoded payloads. This duplicates encoded bytes rather
than protobuf-serializing every model type, so save and network decoding use the same codecs.

The repository has no machine-readable JSON Schema files for these payloads or the texture manifest.
The C# records, codecs, and round-trip tests are the source of truth. A numeric field called
`schema_version` is not by itself a migration contract; only the validation paths described above
currently enforce one.

Changing a generator without raising the placement schema preserves old placements. Changing only
star sampling does not affect a save that already has a stored field. Schema changes therefore need
an explicit decision about whether an existing sky remains valid. Raising the placement schema
rewrites constellation ID meaning because the new star field is completely resampled.

## Catalog handoff to AstraTerra

Three bridges perform the handover, each on the sides that read what it publishes.
`AstraTerraCatalogBridge` publishes what is in the sky and runs on both sides: on the server when the
save loads and on each reroll, on a client when the packet arrives. `AstraTerraSkyBridge` adds the
painted near bodies and is a client only. `AstraTerraWorldBridge` publishes the light and the tilt on
both sides.

| AstraTerra method | Side | AstraExtera input |
| --- | --- | --- |
| `ReplaceStarCatalog` | Both | Brightness-ranked fixed stars; empty guide groups, sky cultures, and deep-sky objects. The first 58 stars are flagged as guide anchors. `FoundSkyDisc.Install` gets the same catalog, which `ReplaceStarCatalog` does not reach. |
| `ReplacePlanetCatalog` | Both | Observer orbit and every generated companion planet. |
| `ReplaceCometCatalog` | Both | Generated apparition records. |
| `ReplaceMeteorShowers` | Both | Generated shower records. |
| `ReplaceNearBodies` | Client | Parent giant and siblings on a moon world, or home moons on a planet world; `HidesVanillaMoon` is always true. Client only because the entries carry painted faces. |
| `SetNearBodyLightSource` | Both | The parent giant reduced to four numbers: globe diameter, hour angle, declination, albedo. `null` on a planet world. The server needs it because the light it computes is what decides night-time mob spawning. |
| `SetWorldObliquity` | Both | The parent giant's obliquity, clamped, as the locked moon's own axial tilt. `null` on a planet world, leaving Earth's 23.44°. |

The client call is guarded by `publishedSeed`, because painting near-body faces is expensive. A second
packet carrying the same seed is ignored even if its other content differs. Normal rerolls use a new
seed, so this is safe for the implemented path. Code that mutates a sky in place under the same seed
has no supported refresh operation. The server publishes unguarded on save load and on each reroll;
every call it makes is idempotent.

`StarCatalogHandover` is the only place the stored field becomes a runtime `StarCatalog`, so both
sides build the same numbered sky by construction. `GalaxySky.Author` quantizes the sampled field to
its stored single precision before anything sees it, so a client's decoded field is bit-identical to
the server's in-memory one. `StarCatalogExport.ToJson` and `EmptyGuideGroupsJson` are tool/test
helpers and do not write assets during play.

### Server-side catalog services

AstraTerra reads its star catalog on the server as well as on its clients: to validate the
constellation edges a player submits, to fill prepared books, and to answer `/stars` and the
server-handled `.stars` journal commands. It resolves the catalog through a closure over its own
field (`ConstellationBookServer(() => catalog)`, `StarsServerCommands(() => catalog, () => planets)`),
so a replacement pushed at save-load time reaches every one of those services with no ordering
constraint against AstraTerra's startup.

`GalaxyServerSync` therefore publishes from the stored field, and server-side star IDs now resolve to
the same stars a client draws. `/stars debug` reports the generated star count, and `.stars build Ori`
refuses with "Authored constellation not found" rather than laying an Earth figure over unrelated
stars, because the replacement carries no guide groups or sky cultures.

Found sky discs are a second server-side catalog, and are handled too. `FoundSkyDisc` holds its own
static catalog installed at asset time, and `ReplaceStarCatalog` does not reach it, so the bridge
calls `FoundSkyDisc.Install` with the same replacement. A dug-up disc therefore comes up with a solar
band and no engraved figure -- the documented behaviour for a sky whose cultures are empty -- instead
of an Earth figure drawn between generated stars.

One Earth-keyed remnant is outside AstraExtera's reach: AstraTerra registers its creative prepared
books in `AssetsFinalize`, capturing the shipped catalog by value long before any world is known, so
those stacks still hold Earth HIP IDs. Note also that catalog replacement remains last-writer-wins
across mods, so another replacement mod loading after AstraExtera can still leave the two sides
disagreeing.

## Rendering

### Fixed stars, planets, and comets

AstraTerra renders the replacement stars and companion planets as celestial billboards. Naked-eye
companion planets are points with generated photometric values and tints. `LocalSystemSkyExport` does
not supply AstraTerra `Disc` or `Moons` data, so telescope magnification does not resolve generated
companions into panel-style discs.

AstraTerra owns the star and wanderer brightness curves, horizon fade, daylight gating, moonlight
response, and instrument exposure checks. AstraExtera supplies catalog magnitudes and colors but does
not add another visibility policy for those objects. Its galactic glow is the exception described
below.

The replacement star catalog has no deep-sky objects. No telescope plates are generated. Guide-star
groups and sky cultures are also empty; the `IsGuideStar` flag on the first 58 stars supplies drawing
anchors, not named figures.

### Galactic glow

`GalaxySkyView` integrates a 720 by 360 equirectangular glow map in galactic coordinates. The client
reprojects it into equatorial coordinates, converts it to six 256-pixel cube faces, and renders 12
subdivisions per face. `GalaxyGlowRenderer` runs at opaque order `0.2`, after Vintage Story's night
sky (`0.1`) and before AstraTerra's stars (`0.3`). Depth is disabled for the sky pass, while later
terrain still occludes it.

The glow opacity follows natural daylight. It does not read AstraTerra's `StarfieldMode`,
`MilkyWayBrightness`, moon-brightness response, or `.stars render` flags. AstraTerra hides its
Earth Milky Way when AstraExtera replaces the star catalog.

`GalaxySkyView` caches one glow array by cosmology seed and returns clones. The panel and sky renderer
share that expensive result. `CelestialTextureLibrary` separately caches decoded body textures by
manifest ID. Both caches assume that data under a seed or asset ID is immutable.

### Near bodies and the moon

`NearSky.Author` produces geometry records. `NearBodyExport` chooses client assets and converts them
to AstraTerra `NearBodyEntry` records. Each moon has its own disc. A renderer that exposes
`NearBodyFace.WithRing` receives a separate annulus with the planet's physical radii, optical
depth and division. The renderer tests the eye ray for transits and the solar ray for shadows.
The globe and ring can shade each other, and siblings can enter or cast a shadow. The
composite path remains available for portraits and older versions of AstraTerra.

`NearBodyCatalog.HidesVanillaMoon` is always true, including on planet worlds generated with no moon.
AstraTerra's `MoonArt` selection cannot restore the Vintage Story disc while this catalog is active.
Only the drawing is hidden: Vintage Story moonlight and calendar phase continue.

The generated parent and moon motion is circular and does not include orbital perturbations. A moon
world's parent giant and its siblings are coplanar, which regular satellites of a giant are to well
inside anything the eye catches at that distance.

A planet world's own moons are not: each is authored as a `HomeMoonTrack` and handed over as
AstraTerra's `NearBodyTrack`, so it runs a tilted circle rather than one line of declination. The
inclination is the world's own axial tilt (`HomeWorldObliquityDeg`, Earth's 23.44°, because
AstraExtera does not change a planet world's tilt) leaned on by up to `MaxHomeMoonOrbitTiltDeg` of the
moon's own orbit, capped at `MaxHomeMoonDeclinationDeg`. The node regresses once per
`NodalCycleMonths` of that moon's own months, which slides the track around the sky over years without
changing how far it reaches. Declination and right ascension are both derived per frame by AstraTerra;
the `HourAngleDeg` and `HourAngleRateDegPerDay` on the body are records of the track rather than
instructions — day-zero position and average drift — and `DeclinationDeg` is zero, because a track
that crosses the equator has no one declination to report.

A tracked body is held in the equatorial frame, so it keeps station with the star field and the
prime-meridian convention does not apply to it. That is the one place where near-body motion here is
not anchored to the ground.

## Assets and handbook

[`assets/astraextera/config/celestial-textures.json`](../assets/astraextera/config/celestial-textures.json)
lists 12 giant, 54 moon, and 16 ring images under `assets/astraextera/textures/celestial/`.
The server reads a copy of this manifest embedded at build time. For newly authored giants,
`GiantAtmosphere` draws a family and a compatible texture from an independent random stream.
The weights are Jovian 30%, Saturnian 20%, methane-rich 15%, sulfurous 15%, hazy 10%, and
exotic 10%. These are artistic choices independent of the orbital role. The placement stores
the texture ID, target color, contrast, saturation, and rim strength. A placement without an
atmosphere keeps its old globe through the historical color lookup in `SavedGlobe`.

The client applies the palette to a copy of the PNG. The galaxy panel and Astrolabe use
the same static portrait with an open view of the rings. The sky uses the viewing angle
from the moon. `PlanetRendering` detects the additional AstraTerra capabilities at runtime.
Older clients keep a composite disc and their original Astrolabe. Dynamic ring and sibling
shadows require the updated renderer. Run compatible builds on both sides for matching light.

When AstraTerra exposes `WithSurfaceMap`, the client builds one 1024 × 512 RGBA map
for the parent while publishing the sky. [`GiantSurfaceMap`](../src/AstraExtera/Galaxy/GiantSurfaceMap.cs)
projects the visible belts into longitude and continues them around the far side with
overlapping, seed-dependent strips from the same latitudes. The first row is north.
The view-dependent rim stays out of the map. The server and static portraits skip this work.

The saved rotation period is in Earth hours. One game day on the locked moon advances
the observer by one orbit, so the apparent turns per game day are
`(sign × 24 × MoonDayLengthDays / RotationPeriodHours) − 1`, with sign −1 for retrograde
and +1 otherwise. At day zero the observer faces the original central meridian.
AstraTerra samples the map using absolute calendar time, keeping rotation aligned after
a reload or a time jump without storing animation frames.

With `WithWeather` available, [`GiantWeather`](../src/AstraExtera/Galaxy/GiantWeather.cs)
passes the saved tint, rim strength and band count alongside the map. Legacy planets use
the sky catalog's blend of light and dark bands. Jet drift uses 1–2.8% of intrinsic spin
according to family, so the jets can move even when rotation matches the observer's orbit.
Named storms keep their saved latitude, full spans and tint. A separate world-seed stream
sets the initial longitude and supplies a smaller visual eddy on planets without a named
storm. These effects leave the placement and server weather unchanged.

`make celestial-textures` rebuilds the images and manifest. To measure existing PNGs without
regenerating them, run `python3 tools/celestial-textures/prepare.py --colours-only`. Use
`--check-colours` to check the alpha-weighted means. Rebuild the mod after a manifest change.

The AstraExtera handbook page is an asset in AstraTerra's `astraterra` category. Its visible strings
live in `assets/astraextera/lang/en.json`. Keep item instructions in AstraTerra's handbook; the
AstraExtera page should explain only how the generated sky changes those instruments and which
limitations apply.

## Configuration

`AstraExteraConfig` is loaded by `AstraExteraConfigLoader` from `ModConfig/astraextera.json`, which
is written with defaults on first run. It holds two kinds of setting: what a generated world hands to
AstraTerra (`PublishNearBodyLight`, `PublishWorldObliquity`, `MaxMoonWorldObliquityDeg`), and what the
generator is allowed to produce (`WorldKind`, `StarClass`, `GalaxyMorphology`, `ParentGiantRings`,
`HomeMoons`). `StarFieldOptions` still contains authoring defaults for tools and tests and is not
exposed. The texture manifest is an asset index, not player configuration.

The generation settings become a `GalaxyConstraints` via `AstraExteraConfig.GetGalaxyConstraints`,
which widens anything unreadable back to `any` and names it for the loader to warn about. The
generator takes that record rather than the config, so it stays pure and testable.

Constraints narrow a choice the sampler was about to make rather than rejecting a finished draw:
`GalaxyGenerator.Draw` forces the morphology branch and `GalaxyConstraints.ResolveWorldKind` the
world kind, `LocalSystem.TrySample` narrows the host-class array through `GalaxyConstraints.Narrow`,
and `GiantAppearances.SampleRing` and `LocalSystem.PlaceHomeMoons` override their own coin. Each of
those still takes the draw it would have taken, so forcing one thing does not shift everything
downstream of it, and every physical check runs unchanged. A satisfiable request therefore lands on
the first placement; `LocalSystem.MaxConstrainedAttempts` and
`GalaxyGenerator.MaxConstrainedAttempts` are the budgets for the cases that do not.

`GalaxyConstraints.Reconcile` widens away the two contradictory combinations -- a moon world asked
for moons of its own, and a planet world asked for an M dwarf that `LocalSystem.PlanetHostClasses`
excludes -- and returns the warnings for the caller to log. It is what makes every config-expressible
set satisfiable; `GalaxyGenerator`'s give-up path, which authors an unconstrained world and reports
it through `GalaxyConstraintOutcome`, is the backstop behind it.

`GalaxyPlacement.AuthoredUnder` records what a sky was authored under, and is null when nothing was
asked for. It is an optional record parameter suppressed from JSON when null rather than a schema
bump, so an existing save's stored payload is unchanged and its sky is not regenerated to record a
field that would be null for it. `GalaxySkyStore.Resolve` consults the constraints only when it is
authoring; a stored placement is returned untouched.

Rendering, coordinates, clock display, and instrument settings belong to AstraTerra. In particular:

- `LongitudeAwareSun` and `DisplayedClockTime` affect the coordinate/time pipeline and require a
  restart after file edits;
- `MilkyWayBrightness` controls only AstraTerra's Earth band;
- `StarfieldMode` controls AstraTerra's star renderer, not AstraExtera's glow or near bodies;
- `MoonArt` and `SolarSystemArt` do not replace AstraExtera-authored near-body faces or add telescope
  discs to its generated companions.

Do not add an AstraExtera setting to documentation until it has a runtime load path and a defined
client/server owner.

## Extension and integration contract

### Supported API

AstraExtera exposes no supported public extension API. Its records and helpers are `public` largely
for cross-namespace use and tests; their namespaces, constructors, serialization shapes, and behavior
may change with the implementation. There is no catalog registry, merge hook, generated-state query,
event, invalidation method, or JSON drop-in directory in AstraExtera.

The supported integration seam is AstraTerra's `AstraTerraModSystem`:

```csharp
var astraTerra = api.ModLoader.GetModSystem<AstraTerraModSystem>();
if (astraTerra is null)
{
    return;
}

var replaced = astraTerra.ReplaceStarCatalog(myCompleteCatalog);
astraTerra.ReplacePlanetCatalog(myCompletePlanetCatalog);
astraTerra.ReplaceCometCatalog(myCompleteCometCatalog);
astraTerra.ReplaceMeteorShowers(myCompleteShowers);
astraTerra.ReplaceNearBodies(myCompleteNearBodyCatalog);
```

These calls replace complete catalogs. They do not append or merge. There is no separate invalidation
step; AstraTerra pushes a replacement into consumers that already exist. `ReplaceStarCatalog` alone
returns `false`, which means AstraTerra did not have a usable catalog to replace.

For stars, replace on both server and client because server constellation services also read the
catalog. Run after AstraTerra has loaded its assets and built the relevant side. Preserve stable HIP
IDs across reloads because books store them as save data.

Multiple replacement mods are **last writer wins**. AstraTerra provides no ownership or composition
protocol. A mod that loads after AstraExtera can replace its catalogs; a mod that loads before it can
be overwritten when the server packet arrives. Set an explicit mod dependency/order and document
which mod owns each complete catalog.

### Adding content to AstraExtera's generated sky

There is no supported additive route. A mod may build complete AstraTerra replacement catalogs of its
own, but it cannot query AstraExtera's current generated `GalaxySky` through a stable API and append
one body. Depending on `GalaxyClientSync`, `GalaxySky`, the save keys, or the packet type is depending
on internal implementation.

If additive generated content becomes a product requirement, add an explicit versioned contract
instead of asking consumers to reflect over the current mod system. That contract needs:

- a side and lifecycle point where the stored `GalaxySky` is available;
- immutable query records separated from internal generator records;
- catalog composition and ID ownership rules;
- server/client agreement for constellation validation;
- a refresh event or revision value stronger than the current seed-only guard.

Until such a contract exists, do not advertise star-catalog replacement, catalog addition,
astronomical-state queries, or cache invalidation as AstraExtera APIs.

### Compatibility boundaries

- A mod that replaces any AstraTerra catalog competes with AstraExtera for that complete catalog.
- A mod that changes `IGameCalendar.OnGetSolarSphericalCoords` must coordinate with AstraTerra's
  longitude-aware wrapper or longitude can be applied twice.
- A mod that changes Vintage Story latitude changes the projection of both AstraTerra stars and
  AstraExtera glow because both read the calendar latitude delegate.
- A mod that expects the vanilla moon renderer will lose its visible disc while AstraExtera's near
  catalog is active, although the calendar state remains.
- Books and Sky Discs persist AstraTerra star IDs independently of AstraExtera's save blobs. A reroll
  changes their meaning without migrating the items.

## Build, tools, and tests

The repository targets `net10.0` and pins SDK `10.0.100`. `AstraExtera.csproj` resolves Vintage Story
from `VINTAGE_STORY`, defaulting to `/Applications/Vintage Story.app`. It resolves AstraTerra from
`ASTRA_TERRA`, then a sibling `../astra_terra` build, then the installed macOS Mods path. The
AstraTerra reference is not copied into the package because it is a separate required mod.

```bash
make test
make build
make package
```

`make package` includes `LICENSE`, `modinfo.json`, and all AstraExtera assets. `make deploy` removes an
older deployed AstraExtera folder/zip and copies the package into `MODS_DIR`; use it only when that is
the intended local installation.

Generation and documentation tools:

```bash
make galaxy-preview SEED=42
make star-catalog SEED=42
make celestial-textures
make moddb-preview
make moddb-copy
```

The preview and live panel share facts and geometry helpers, which reduces drift but does not prove
the in-game renderer. Tests cover deterministic generation, scientific constraints, persistence,
binary codecs, AstraTerra export, near-body geometry, cubemap mapping, commands, art selection, and
bootstrap packaging. Changes to rendering or interaction still need a restarted client and a real
world at representative latitudes, longitudes, times, and both observer-world kinds.

Start a subsystem change at its authoring type, then follow the stored record into the export and
renderer boundary. For example:

- star density: `StarFieldSampler` -> `StarFieldCodec` -> `StarCatalogExport` -> AstraTerra star pass;
- companion orbit: `LocalSystem` -> `LocalSystemSky` -> `LocalSystemSkyExport` -> AstraTerra planet
  ephemeris;
- parent/moon motion: `NearSky` -> `NearBodyExport` -> AstraTerra near-body renderer;
- galactic band: `GalaxyGenerator` density/dust -> `GalaxySkyView` -> `SkyCubemap` ->
  `GalaxyGlowRenderer`;
- save compatibility: model/codec -> `GalaxySkyStore.Resolve` -> server packet -> client decoder.

Update the player guide whenever a model change alters something visible, an interaction condition,
or the meaning of the galaxy panel. Update the placement schema only after deciding how existing
saves and constellation IDs should behave.

### Manual runtime checks

After a rendering, networking, catalog, or coordinate change, verify a restarted game rather than
stopping at `make test`:

1. Load a planet-world cosmology. Confirm `/astraextera galaxy` reports its seed and catalog counts,
   and that the panel's moon count agrees with the visible near bodies at a dark hour.
2. Load a moon-world cosmology. Confirm the parent stays fixed, phases with the sun, and orders
   sibling occlusion correctly.
3. Observe at the equator and in both hemispheres. Confirm the fixed stars and generated glow keep
   registration while latitude changes.
4. Travel far enough east or west to make longitude visible. Confirm the sun, fixed stars, glow,
   Sextant, Astrolabe, and displayed local time agree.
5. Join from a second client. Confirm both clients receive identical catalog counts and panel facts.
6. Preview an explicit seed, then reroll to it with `confirm`. Confirm the preview changed nothing,
   that the applied readout matches the previewed one, that connected clients update, that the
   result survives a server restart, and that the terrain seed remains unchanged.
7. Check `StarfieldMode`, both Milky Way passes, `MoonArt`, telescope zoom, constellation drawing,
   Sextant records, and Sky Disc marks against the limitations in the player guide.

Record the cosmology seed, observer world kind, coordinates, date, hour, mod versions, and relevant
log lines for any failed visual check. The automated suite does not currently provide this evidence.
