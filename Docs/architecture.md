# clube — Architecture

How the code is put together, why, and where new work goes. The plan and the
rules it follows (A1–A13, G1–G5) are in [clube-objectives.md](clube-objectives.md);
measurements are in [benchmarks.md](benchmarks.md). This file is the map
between them: read it before changing how the world is generated, meshed or
streamed, or before adding a new game system.

*Written 2026-10-05, with the chunk pipeline (K35, P1–P3). Keep it current:
when a section stops matching the code, fix the section in the same PR.*

---

## 1. The big picture

Three assemblies (A1). Core is the engine; the labs and the game are both
just users of it.

```mermaid
flowchart LR
    Debug["Clube.Debug<br/>labs, gizmo meshes, panels, benchmarks"] --> Core
    Debug --> Game
    Game["Clube.Game<br/>player, settings, (later) inventory, UI"] --> Core
    Core["Clube.Core<br/>data, generation, meshing, streaming"]
```

Inside Core, code is grouped by **layer**, and each layer only uses the ones
below it:

| Layer | Folders | Knows about Unity objects? | Runs on |
|---|---|---|---|
| Presentation | `Rendering/` | Yes: MonoBehaviours, meshes, colliders | Main thread |
| Runtime | `Streaming/` | Mesh data and job handles only | Main thread, schedules jobs |
| Algorithms | `Generation/`, `Meshing/`, `Editing/`, `Queries/`, `Volume/`, `Saving/`, `Sky/`, `Fauna/` | No (structs, static code, managed reference paths) | Jobs or main thread |
| Data | `Voxels/`, `World/`, `Materials/`, `Items/`, `Crafting/`, `Economy/`, `Skills/`, `Quests/`, `Config/`, `Controls/`, `Power/` | Only ScriptableObjects for definitions | Main thread |

The rule that keeps this tidy: **data and algorithms never reach up.** A
`Chunk` doesn't know it is drawn; a generator doesn't know about chunks; the
streamer doesn't know about lab tools. Debug code hooks the events Core raises
(A4) — `WorldView.ChunkLoaded`, `ChunkMeshed`, `IRenderedChunk.MeshRebuilt` —
and never the other way round.

### Folder map (Core)

```
Core/
  Config/        WorldConfig (A2), ChunkSizing (M25)
  Voxels/        Chunk (also water per sample, GL315), IVoxelStorage + schemes (2G), VoxelMaterials (M10), VoxelArrayPool, VoxelBox
  World/         World (loaded chunks, borders, edit paths), WorldGrid (coordinates)
  Materials/     VoxelMaterial, MaterialRegistry (M9), TerrainLayers, MaterialCensus, MineralNotes (GL73)
  Items/         ItemDefinition (O6), ToolDefinition (GL1), Inventory + ItemStack (GL6), Composition (GL32),
                 ToolRepair (mending with ingots, GL286), TorchDefinition (GL287), BowDefinition + ArrowDefinition
                 (a bow is a tool with range and arrow speed, an arrow a shaft, tip and damage; rows in ArcheryTuning, GL904),
                 GrindingTable + Grinding (what the grind wheel makes from what, one item a turn, GL983-GL984),
                 WeaponFacts (GL916), SpearThrust (GL917)
  Crafting/      Recipe, CraftingStation (GL8; fixed batches GL61, fuel GL35; strike power and upgrade slot GL699/GL703; ingot-form alloy variants GL700, wood swap variants GL813; group inputs, `ItemAmount.Group`, GL903), RecipeFamily (recipes one station entry stands for, picked by a dropdown per axis: Arrowheads, Arrows, GL920), StationUpgrade, CraftingCheats (free crafting for testing, GL918: read by CraftingStation and StationPanel, switched from the lab panel)
  Economy/       Wallet, PriceList (GL12, GL13), ShopSpecialty (what a town shop buys, sells and teaches; its prices come
                 from the one PriceList, GL401), ShopHours (a keeper's day: counter, chores, sleep, GL404-GL406)
  Power/         PowerNode, PowerNetwork (which parts of a water-power network get power), IPowerSource, IPoweredMachine (GL982)
  Controls/      ControlBindings: the player's key choices as plain data (one entry per rebindable binding, default and current
                 control path; a key in use swaps; saved as "id=path" lines). The game's KeyBindings (Game/Settings) fills it
                 from the input asset and applies it as binding overrides (GL978)
  Skills/        SkillSet: experience and levels per skill (GL47), MiningJournal (GL73), SkillTraining (lessons for coins, GL402)
  Quests/        QuestLog: the checklist in sections, done once each (GL216); what counts is decided in Game (PlayerQuests)
  Generation/    TerrainSettings, ITerrainGenerator, TerrainGenerators, ChunkGenerator, TerrainSurface (GL56)
    Generators/  managed generator classes (Flat, Sine, FractalPerlin2D, Spline, Perlin3D)
    Map/         the bounded map (GL589-GL592, GL637-GL641): MapDefinition, MapLayout, MapBoundaryType, MapShapeType,
                 MapShape, MapLandBuilder, MapLimit, MapHorizon, BiomeDefinition,
                 BiomeField, BiomeMap, ResourceSurvey, SurveyResource + ResourceReach (GL595)
    Heightmaps/  Heightmap import, HeightmapGenerator, HeightmapExport (K29)
    Noise/       PerlinNoise (struct), VoxelHash, ErosionFilter + ErosionSettings (gullies as a filter on a heightfield, P12a; both eroded heights steer them by a slope over 4 m, `ErosionFilter.SteeringStep`, GL804: over 0.5 m the shaping's creases became metre-high steps)
    Rocks/       BoulderField (large faceted boulders, stamped as TreePart.Boulder parts with the trees, GL342)
    Fields/      the Burst shapes: IHeightField / IVolumeField structs
    Fill/        generation jobs and the shared ChunkFillKernel; SlopeRidges (ridges down slopes in the density, GL293)
    Water/       WaterGeneration (settings), Hydrology (drains the heightfield), WaterMap (rivers and lakes as job data, GL307),
                 WaterFill (the map's water into a loaded chunk's samples, GL315)
    Ores/        OreSpec, OreField (placement), OreRoll (the roll, shared)
    Trees/       TreeGeneration (settings), TreeField (placement), TreeShape (one tree), TreeStamp (into a chunk, GL30),
                 TreeSpecies (kinds past birch and maple as rows, TreeKind, GL721)
    Settlements/ TownSiteSearch + TownSiteFinder (where the town stands: a parcel near ores and water, from the seed, in steps, GL399),
                 TownPlan (one town worked out once: frame, shop pads, wall stones, mine shafts, GL408-GL414), TownStructures
                 (the shapes: wall stones, a shop's voxels, a shaft's stair line and passage),
                 TownLayout (the town's plan: wall, gate, shop plots, keeper spots, cobbled paths, GL400, GL405, GL407)
                 CartRoute (the trade cart's road to a distant town 10+ parcels out of the gate: bends moved to the least climb, GL477)
    Flora/       GrassGrowth (grass height, wheat fields, GL234-GL235), BushGrowth (where bushes grow, sizes, drops, GL236;
                 in groups, GL722), ReedGrowth (reeds by fresh water, from the WaterMap, GL723),
                 TreeCover (how thick the grown trees stand round a place)
  Meshing/       MarchingCubes + tables, ChunkMeshSettings, variants (A6)
    Managed/     ChunkMesher and its strategies, the managed material pass: labs, step-through (A11)
    Jobs/        ChunkMeshJob: the Burst mesh build the world runs; CarvedVoxels: walls round chiselled voxels (GL92);
                 MeshMerge + MeshMergeJob: many meshes copied into one (chunk regions, GL776)
    Far/         FarTerrainGrid (one clipmap level), FarTerrainMeshJob (its mesh): the far terrain (P7a)
    Water/       WaterMeshJob: marching cubes over a chunk's water samples in Burst (GL775); WaterMeshInput copies the chunk and
                 the 26 round it in blocks; WaterMesher is the managed reference it's tested against (GL315)
                 WaterSheetMesh: a far sheet's vertex streams, and two triangles per map cell (the detailed far tiles)
                 CoarseWaterMesher: far water as a quadtree of level sheets per region, cells at shores and rivers (GL626)
    Recording/   MeshingRecorder (A11)
    Models/      LowPolyMeshBuilder (flat, vertex-coloured models from boxes and prisms: held tools, the town, GL269, GL400),
                 TownMeshes (the town's wall, gate, shops and props, drawn with `Clube/Low Poly`),
                 Figures/ (GL608, every person): FigureLook (a person as data), FigureLooks (the presets, one row per look, and
                 the variation a seed gives), FigureSkeleton (joints), FigureMeshes (seven part meshes per look, shared by
                 matching looks), FigureProps, FigurePoses (pure: action + time + step -> joint angles). `Clube.Game`'s
                 FigureRig hangs the parts on the joints and plays the pose; a new NPC look is a new FigurePreset row
  Editing/       GroundLeveling (flat ground with a ramp, or the land as it lies, trees cut down, paths paved: the town and merchant table, GL38, GL400, GL413), SquareVoxels (square blocks and flat-walled tunnels on the chisel's carving: boards, shops, shafts, GL411-GL414), NodeMining (one ore sample at a time, the miner, GL415), TreeFelling (cut-off limbs and how they land, GL344), TerrainBrush (K13–K16), ToolStrike + StrikeDamage (GL2–GL5; slivers GL79), TerrainPile (I4), GroundDrying (GL34), ChiselStrike + FlatTop (GL87, GL88), GroundSettling (falling dirt and sand, GL308), LiveWater (the water's cellular flow: falls, runs downhill, fills dug holes, GL313, GL315), WaterScoop (the bucket, GL319), IDensityField, IEditableTerrain
  Queries/       SurfaceRaycast, VoxelRaycast, SurfacePoints (GL4), WaterQuery (what's under water: swimming, GL316),
                 TreeFinder (standing trees round a place, GL615)
  Volume/        VoxelVolume, ChunkVolume (V11, V12, K30), RegionVolume (the mesh volume round some samples: what a hit gathers, GL288)
  Saving/        GameSave (plain data), GameSaveFile (versioned binary, S1), WorldSaving (edited chunks, S2), StackSaving (GL205), SaveNames (GL207)
  Sky/           SkyPositions (the sun, the moon's orbit and phases, the stars' sidereal turn, GL248, GL253),
                 SkyWeather (each
                 sunset's colour and each day's cloud cover, GL262, GL263)
  Fauna/         BirdFlock (a group of birds flying a pattern, then leaving, GL250); AnimalSpecies, HerdSites, AnimalBrain
                 (the animals as data, where herds live, one animal's decisions, GL602-GL606)
  Motion/        SlideMotion (the player's slide: when it starts, its speed on a slope, when it ends; read by PlayerController, GL872)
  Population/    the people of settlements as data (GL615, GL616): Duty and Occupation rows, DutyShift (a week of duties),
                 SettlementRoster (who lives where), SettlementWalks (the ways through the lanes), DigPlan (a pit or a
                 tunnel, voxel by voxel), SettlementWorks, DigSite, DutyHours, WorkRate, WorkLand (work off screen and
                 where it may happen, GL730, GL731), CartKind and CartRuns (which carts run which roads, and where by the clock),
                 VesselClass and BoatRuns (the same for vessels on the water routes, GL618), ThiefHaunts, Robbery and
                 RaiderRuns (where a thieves' camp steals, what a robbery moves, its boat, GL617)
  Audio/         SoundSynth (sound effects made in code, GL271)
  Streaming/     ChunkPipeline (jobs), WorldStreamer (policy), StreamingArea, FarTerrainBuilder (far terrain levels),
                 TerrainLodRing + TerrainLodBuilder (coarse terrain levels, P7c), DistantTreeBuilder (GL162)
  Rendering/     WorldView, ChunkView, ChunkRenderer(+Pool), MeshRegionSet (chunks drawn by region, GL776), ChunkCollider,
                 ChunkMeshBuilder, GrassScatter (GL67),
                 FarTerrainView + ChunkCoverageMask (P7a), TerrainLodView (P7c), DistantTreeView + DistantTreeMeshes (GL162)
                 BushScatter + BushMeshes (GL236; reed clumps on the same grid, ReedMeshes, GL723), GrassyGround (flora spots on the built meshes, one material or several; the managed reference) and InstanceBatches
                 (the grass draws its batches from one GPU buffer each, GL416),
                 shared by the grass and the bushes. GL775: flora is found in Burst jobs that read the chunk meshes through
                 Mesh.MeshDataArray: GroundMesh + GroundSpotSearch (the spots), GrassScatterJob (a chunk's tufts, with
                 TreeCoverGrid, GrassGrowthRules, DahliaRules), GroundSpotsJob (bushes and reeds), a batch of chunks at a
                 time through GrassScatterBatch and GroundSpotBatch
```

All of it is namespace `Clube.Core`; folders are for people, not the compiler.

---

## 2. Data: chunks and the world

**A chunk** (`Voxels/Chunk.cs`) is a block of `N³` voxels holding `(N+1)³`
density samples and a material id per sample. Neighbouring chunks each keep a
copy of their shared border samples; `World` keeps every copy identical (M2).

- **Storage** is behind `IVoxelStorage` (A12): flat float, flat byte (the game's
  choice, M12), run-length, octree. The streamed world uses bytes; labs keep
  floats for exact teaching values. Bulk paths: `ReadLayer` / `WriteLayer` for
  any scheme, `ByteVoxelStorage.CopyFrom/CopyTo` for one-block copies to and from
  jobs.
- **Uniform chunks.** A chunk whose samples all hold the same density (all air
  above the ground, all solid below it) keeps **no density storage** until an
  edit changes a sample (`Chunk.Uniform`, `IsUniform`). At 8 voxels/m about three
  quarters of a world's chunks are uniform. They have no surface, so no mesh, no
  renderer and no collider either (five in six chunks have no surface at all).
- **Proven layers (GL773, sparse chunks).** In a streamed heightfield world a column's sky and deep rock are proven
  uniform from its heights, trees, ores and water (`ChunkPipeline.TryProveColumn`, the same tests generation makes per
  chunk) and recorded as `UniformLayers` (`World.ProveColumn`, `World/WorldProvenColumns.cs`). A proven layer counts as
  loaded (`IsLoaded`, `LoadedLayersIn`, `AreLoaded`) and answers `GetDensity` / `GetMaterial`, but holds **no `Chunk`**:
  nothing is generated, stored or meshed. The real chunk is made on the spot (`ChunkMaterialised`) when a write changes
  the layer (`SetDensity`, `SetMaterial`, `SetWater` with water, a carve) or when something asks for it with
  `TryGetChunk` / `TryGetOwner`; readers to whom such a layer means "nothing here" use `TryPeekChunk` / `TryPeekOwner`
  (the water). An edited chunk drops its proof; a layer touching an edited chunk is never proven, so it loads the usual way
  and takes the edited border. `World.Chunks` and `LoadedCount` hold real chunks only. On MapGen about 94% of the
  render distance's layers are proven.
- **Materials** (`VoxelMaterials`) are uniform until a sample differs, the same
  idea.
- **Water** (GL315) is a byte per sample (0-1 full), null until a sample holds
  any. It's not ground: the terrain mesher and colliders never see it, and a
  water change bumps `Chunk.WaterVersion` instead of marking the chunk dirty.
  `World.SetWater` writes every border copy. The generated rivers and lakes are
  written in as a chunk loads (`WaterFill`); `LiveWater` moves the rest, a
  managed cellular flow over the awake samples (main thread, `WaterView` steps it).
  Rivers hold their level with water from their chunk's soil (WT2): `Chunk.SoilWater`
  feeds river samples below their level and takes back water over it, so no water
  is made or lost; `LiveWater.HoldSoilWaterFull` refills it each step until there is rain.
  Flowing water isn't saved yet (GL311): an edited chunk near water is woken whole
  on load and fills again.
- **Memory** for byte densities and material ids comes from `VoxelArrayPool`
  and goes back when the world drops a chunk (`Chunk.Release`), so a streamed
  world stops allocating once it has warmed up. *Don't use a chunk after
  releasing it.*

**The world** (`World/World.cs`) is plain data: the loaded chunks by coordinate,
the edited ones kept in memory after unloading (until saving exists, S2), and
the single edit path (A7): `SetDensity` / `SetMaterial` write every copy of a
border sample; `ApplyBrush` runs the brush on the world as one density field.
`Load` generates synchronously (labs, tests); the streamed world instead adds
chunks as their jobs finish (`Add`, `TryRestoreKept`), and a chunk added next to
an edited neighbour takes that neighbour's border values.

**Coordinates** (`WorldGrid`): world position ↔ global sample ↔ chunk ↔ local
sample, floored so negatives work. Chunks are cubes stacked in
`WorldHeightInChunks` layers from y = 0 (M17: against full-height
columns they store 7x less and remesh a dig 6x faster; `benchmarks.md`).
Chunks are 16³ (plan of record), so every chunk mesh fits 16-bit indices, which
every GPU supports (`ChunkIndexBudget`; 32-bit index buffers are not universal).

---

## 3. Generation (K9, K35)

One implementation of every terrain shape, used by labs and jobs alike:

```mermaid
flowchart LR
    S[TerrainSettings] --> TG[TerrainGenerators.Create]
    TG --> G["generator class<br/>(HeightfieldGenerator&lt;T&gt; / VolumeGenerator&lt;T&gt;)"]
    G -- "wraps" --> F["field struct<br/>IHeightField / IVolumeField"]
    G -- "managed calls: Height, Depth" --> Labs[labs, ore placement, tests]
    G -- "schedules" --> J["ColumnHeightsJob&lt;T&gt; → HeightfieldFillJob<br/>or VolumeFillJob&lt;T&gt;"]
    J --> K["ChunkFillKernel<br/>density, layers, clay, ores, rocks, trees, summary"]
    K --> O["ChunkFillOutput<br/>(bytes or floats, materials, summary)"]
    O --> C["Chunk (Load / Uniform)"]
```

- **Fields** are small structs holding everything inline (the Perlin
  permutation is 256 bytes; the spline curve is baked into a 1,001-sample
  `CurveTable`), so copying them into a job needs nothing disposed. The
  heightmap's pixels are the one native array; its generator copies them per job.
- **Heightfields** compute one height per column (`ColumnHeightsJob`), shared by
  every chunk stacked on the column; each chunk then derives its depths
  (`HeightfieldFillJob`). **Volumes** (3D) sample every point (`VolumeFillJob`).
  A managed `ITerrainGenerator` with no job form is sampled on the main thread
  (`DepthFillJob`) — slow, but it still shares the kernel.
- **The kernel** (`ChunkFillKernel`) is the only code that turns depths into
  densities, layer materials and ore, and reports whether the chunk came out
  uniform. Ore rolls use `OreRoll`, which `OreField.Pick` uses too, so the two
  can't drift.
- **Clay** (GL34) only changes materials: `ClayDepthAt` gives each column the depth of
  the deposit over it (at most one lens-shaped deposit per cell, hashed from the seed),
  and the kernel turns the solid samples above that depth to clay, so deposits sit
  flush with the ground. Steep columns are left as bare rock.
- **The start area** (`StartArea`, in `TerrainSettings`): a square the player starts on that
  generation stocks for the first loop. `TreeField` counts the seed's trees rooted in it and
  grows more on its flattest spots up to the minimum; `LayerTable.From(layers, start, seed)`
  checks for clay on a 1 m grid and, when there is none, adds one deposit in its middle
  (`StartClayCentre`, `StartClayRadius`), which `ClayDepthAt` adds to the hashed ones. Both
  are worked out once on the main thread, so the jobs see plain data. The world labs set it to
  the parcel the player lands in (GL42).
- **Ore contents** (GL32): each node rolls its grade (and any extra contents) from
  the seed and its cell when it's placed, so a node's ore is always the same mix.
  Generation only stores the ore's material id; `OreField.ContentsAt` finds the node
  that likeliest placed a mined sample and hands back its `Composition`.
- **Trees** (GL30) are placed like ore: `TreeField` gives each square cell at most
  one tree, rolled from the seed and the cell, rooted where the generator's depth
  says the surface is and only where it's flat; `TreeShape` builds it as tapered
  wood capsules (trunk, large and small branches) and leaf balls. A chunk gathers
  the parts reaching it on the main thread, and the kernel stamps them last
  (`TreeStamp`): each sample takes the part it is deepest inside, then keeps
  whichever density is higher, the ground's or the tree's, with its material. A
  chunk wholly above the ground is only skipped when no tree reaches it.
  Trees keep off the large boulders (GL974): `TreeField` takes an `IGroundFootprints` (the `BoulderField`, from
  `WorldView`) and skips a spot within 1 m of a boulder's turned waist ellipse, near and far trees alike.
- **Forests and ages** (GL164, GL165): `TreeForests` splits the land into forest and
  open field with a smooth value noise (a cell's chance is `Chance` in forest,
  `FieldChance` in the open), and gives each tree an age that scales its whole
  shape (`SizeOf`, from `YoungestSize` to 1; deep forest leans old). Both are pure
  functions of the seed and the cell, read by `TreeField`, `TreeShape` and the
  distant trees alike.
  Each kind has its own full-grown height and trunk (GL720: birch 11-44 m, maple 14-56 m, pine
  16-60 m in the world configs, skewed to the low end). Up to 20 m a tree's crown, lean and leaf
  balls grow with its height (`TreeShape.LeafReferenceHeight`); past it they grow with the square
  root (`TreeShape.CrownHeight`), trunks thicken (`TrunkScale`) and a branch is added every 8 m, so
  a tall tree is tall rather than a blown-up copy, and `MaxSpread` (what chunks gather trees by)
  stays near what it was.
- **Kinds of tree** (GL721): kind 0 is birch and kind 1 maple (`TreeGeneration`'s own fields, which
  the saved configs name); kinds 2 on are `TreeSpecies` rows (`MoreSpecies`: pine, yew), each with its
  form (`TreeForm.Broadleaf`, or `Conifer`: `TreeShape.BuildConifer`'s narrow cone), materials,
  heights and a share that rises where it's cold (`ITreeClimate.TemperatureAt`, a coarse
  temperature grid in `BiomeMap`). `TreeShape.KindOf` rolls the rows first on their own hash, then
  birch or maple by the old roll; `TreeGeneration.Kind(i)` gives any kind as a `TreeKind`. Felling
  (`TreeMaterials.From`) and the distant trees (`DistantTree.Kind`, up to 6 kinds, a row's own far
  colours) read every kind.
- **Stamp fields** (GL504): besides trees, a chunk gathers parts from an `IStampField` (`BoulderField`, `RiverDebris`;
  `StampFields.Combine`), all stamped by `TreeStamp`. `RiverDebris` lays a log bank to bank and rocks in the stream from the
  water map. Fallen trees (GL505, `TreeForests.IsFallen`) are built by `TreeShape.BuildFallen`; the distant trees skip them.
  Sand shores wander by `WaterMap.ShoreJitter` (GL506).
- **Determinism** (P4, O4): every value is a pure function of position and seed,
  and positions come from integer global sample indices, so border copies agree
  exactly. Burst's float rounding differs from Mono by a few ULPs (heights
  within ~4 µm): all world chunks are generated by the same Burst code, so this
  never shows at a border. Cross-platform determinism (saves shared between
  machines, PK2) would need `FloatMode.Deterministic` — not set.

- **The bounded map** (GL589-GL592, GL637-GL641, `Generation/Map/`): `TerrainGeneratorType.BoundedMap` is the eroded
  landscape shaped into a map centred on the origin. `TerrainSettings.Map` (`MapDefinition`) resolves by seed to a
  `MapLayout`: an outline (`MapShapeType`, data: continent, peninsulas, island and satellites, island chain, archipelago),
  as many sea sides as the outline wants, and a `MapBoundaryType` (data) for each other side by weight.
  `MapLandBuilder` lays the outline out as plain points: round lands, the sea's reaches into a mainland, islets, bays, and
  the ranges as chains of bumps (a main range with one highest summit, spurs, forks or other islands' spines; it comes in
  from a side whose kind has a range). The plain-value `MapShape` holds them and `MapShape.Apply` turns the endless land's
  height into the map's inside `BoundedMapHeight`, before the erosion:
  - the coast is the zero line of a land field in metres inland (the lands joined with a soft maximum, bays and sea
    reaches cut with a soft minimum, read at a position bent by `Warp`, plus a fractal wander and the ranges' own lift);
    the ground rises from it to the plains and on inland (rivers run to the sea) and the sea floor falls away from it;
  - the ranges' sum stands on the land, with the endless land's own hills at full size by a range and lower on the plains;
  - `EdgeInside` is metres inside the playable edge, a rounded square that wanders (`MapLayout.Contains`), and
    `SideWeights` shares every point between the four sides across wandering borders; an ocean side lets no land near
    the edge, any other side keeps land at it and blends its own change in (a desert's plain and dunes over the plains
    there, the larger range's wall of winding crests, the void's cliff);
  - `LimitAt` is how far into a side's limit a point is (0 free, 1 at the stop line, `MapBoundaryType` data), and
    ground short of the stop line is kept between `Floor` and `Ceiling`, the voxel world's bottom and top
    (`MapDefinition.VoxelFloor`, `VoxelCeiling`; `MapShape.Keep`, applied again after the erosion).
  `GradientNoise` (hashed 2D gradient noise, no table) is the broad noise of all of it. The water is `Hydrology` with a
  `WaterExtent`: the whole map plus a margin, 2 m cells by default (1 m would be about 700 MB for 5 km), a sea, which
  is every low cell joined to the area's edge where `IsSea` says so (everywhere but by the void), an outlet at sea level
  that the rest reads as one lake (`WaterMap.IsSea`), and `IsDry`, ground that holds no lake (the desert's dunes). Past
  the water map the edge cell answers where it is sea, so the ocean has no far shore.
- **The map's limit** (GL640): `MapLimit.Held` (Core) takes back the outward part of a step by `LimitAt`;
  `MapBoundaryLimit` (Game, added to the player by `MapSession`) applies it in `LateUpdate` through the
  `CharacterController` and shows the side's `LimitMessage`. `ResourceSurvey` marks cells where the player does not
  walk freely (`MapLayout.WalksFreely`: past the playable edge, or inside a limit)
  `Outside` and empties them, so no settlement or road is planned there.
- **The map's horizons** (GL641): `MapHorizon.Colours` lays each side's `HorizonColor` out past the playable edge;
  `FarTerrainView` uploads it as a texture and the far terrain shader tints its ground by it (`_HorizonTint`,
  `_HorizonRect`), under the rock and snow it already draws by slope and height.
- **Biomes** (GL591): `BiomeDefinition` rows, first match wins, picked from elevation over the sea, temperature (latitude,
  height, a noise) and moisture (a noise), both read at the map's bent position and shifted near the edges by the boundary types
  (`MapShape.EdgeClimate`, over a wider band than the land's own change). `BiomeField` holds them inline
  for jobs (`ChunkFillSettings.Biomes`): the kernel's `StampBiomes` swaps each column's top and band layer for its biome's,
  after the layers and before clay, banks and ore. `BiomeMap` (`BoundedMapGenerator.Biomes`, `BiomeMap.For(generator)`) is
  the main-thread query; trees read it through `TreeGeneration.Climate` (`TreeForests.ChanceIn`, `TreeShape.IsMaple`), from a
  16 m grid filled by one job on first use, so the voxel trees and the distant trees agree.
- **Cliffs, canyons and strata** (GL737, `MapDefinition.Cliffs`, a `CliffSettings`): three changes to the map's ground,
  each at its own stage. Sea cliffs are in `MapShape.Apply`'s coast (`SeaCliffAt`): the beach, hills and ranges rise
  across the cliff's face, and a lift of at most `InlandRise` is taken back by the inland rise, so the ground behind a
  cliff never falls towards it. Inland cliffs (`Escarpments`) are added by `BoundedMapHeight` after the erosion and
  before the water, so rivers fall over them or pool against them. Canyons (`Canyons`) come after the water: `CanyonReach`
  builds (Burst, cached by the water's key) each water cell's metres to the nearest water, and `BoundedMapHeight.RawHeight`
  raises dry land (`BiomeField.MoistureAt`) into a tableland in ledges from it, broken here and there by scree slopes
  (`RampAt`) gentle enough for a cart road; they only ever raise dry ground away from water, so the water map stays true.
  The road refiner knows nothing of the breaks: it finds one only when its corridor reaches it. `CreateDry` (the preview) has no canyons. Strata (`RockStrata`, in `BiomeField`) are
  materials only: in a `LayeredRock` biome the kernel's `StampBiomes` turns base rock within `Depth` of the surface into the
  band at its height; deeper rock stays the base, where ores grow. `TerrainLayers.CliffAngle` makes any face that steep
  bare rock, whatever its height.
  A band can hold small clusters of another rock (GL906, `VoxelMaterial.Nodules`: flint in limestone): `RockStrata.RockAt`
  puts at most one flattened ball wholly inside each `NoduleCell` (1.5 m) cell, so no neighbour is read. In river cells the
  small surface rocks of `StampRocks` (GL22) are `TerrainLayers.RiverRock` at `RiverRockShare`, rolled once per stone at its
  start column (`ChunkFillKernel.TryRockClusterStart` / `RollsRiverRock`), so a stone of several columns is one material.
- **The resource survey** (GL592): `ResourceSurvey.Build` grids the map without voxels. It calls what the chunks call
  (`OreField.AppendTries` + `MarkPlaced`, `TreeField.TryGetSpot` + `IsFlatEnough`, `ChunkFillKernel.ClayDepthAt`,
  `WaterMap.MaterialAt`, `LayerTable.IsSteep`, `BiomeField.IndexAt`) and gets every ground height from
  `SchedulePointHeights` jobs, a band of ore columns at a time. Don't place nodes with `NodesInCell` over a wide area (§7).
- **The world plan** (GL593-GL597, `Generation/Settlements/`, `Economy/EconomySpecialty.cs`): `WorldPlanner.Build(survey, seed,
  rules)` makes a `WorldPlan`, plain data (settlements with type, cell, name, shops and reasons; roads; water routes), from
  the survey alone, in about 0.3 s for 5 km. The tables are `WorldPlanRules`: `SettlementType.Defaults()`,
  `EconomySpecialty.Defaults()`, `RoadClassDefinition.Defaults()`, `NamedVessel.Defaults()`; a new type, specialty or
  vessel is a row, and the steps read fields, never ids. Steps, each its own class over a shared `PlanContext` (the cells,
  `ResourceReach` summed-area tables, a Dijkstra over the 40 m cells): `SettlementPlacer` (largest first, by `SiteRule`, on any piece of land: `PlanContext.Land`; after the capital every
  other land with resources gets a settlement of its own, GL643; how steep a site may be goes by the road its type
  needs, `WorldPlanRules.FlatnessFor`, GL642),
  A specialty row also names the skills its keeper teaches (`Trains`, GL681), which `ToShop` passes to the shop;
  `SpecialtyAssigner` (fit = the scarcest needed resource nearby; then every specialty is made to exist),
  `RoadPlanner` (paved, then dirt, then footpaths, each from its settlement to the nearest point of the network so far;
  a settlement with no way by land starts a network of its own land, `PlannedSettlement.RoadNetwork`),
  `WaterRoutePlanner` (sea routes from the capital's harbour, river routes, named vessels). Roads leave the planner as
  cell-centre polylines; `WorldRoads.Finish(plan, map)` (`Generation/Roads/`), called right after by whoever has
  the generator, puts them on the real ground: `RoadRefiner` (each road searched again on an 8 m grid in a 64 m corridor,
  three times as wide where the planned line is steep or over a lake; forty-eight ways from a point, the long shallow
  ones being what lets a cart path cross a steep face; a cart path's slope read from ground evened out as its bed will
  be; a bridge pays for its climb as well as its water; ground where `MapLayout.WalksFreely` is false is closed; heights
  for a whole corridor from one job, `WorldRoads.HeightsOf`; a state is a grid point and the way it was come to by, so
  `RoadClassDefinition.TurnCost` makes; GL805: a road's water steps may not cross an earlier road's bridge stretches, `BridgeDecks`, and a joining road ends where it first meets the road it joins on dry ground, `EndAtFirstMeeting`;
  switchbacks long-legged; slope by `StretchCost`; then eased and corner-cut) and `SignpostPlanner` (a graph of the roads;
  `WorldPlan.Signposts`). A road class is one `RoadClassDefinition` row: slope limit as a share of the walkable angle
  (`WorldPlanRules.SetWalkableSlope`), width, surface material, grading, bridge width. `RoadLine` (points, distances,
  heights every metre) is what a refined road and the trade cart's `CartRoute` both are; `RouteBridges.Find` takes one.
- **Roads in the terrain** (GL613): `RoadBed` (Core) is a road's shape from its class (bed height along it, evened out
  for cart paths; half width with a wandering edge; shoulders), `RoadWriter` (`Editing/`) writes it in 1 m pieces through
  `GroundLeveling` (`Area.Surface` for a per-column height, `Inside` so a piece touches only its own strip, `TreeReach`
  so a tree cut does not spread through a wood). `MapRoads` (Game) decides when: roads whose box is within 150 m of the
  viewer are worked out once (heights, bridges, bed), their unwritten pieces queued nearest first and written when their
  chunks are loaded, 3 ms a frame; bridges (`RoadBridge`) and `Signpost`s stand once their ground loads; written pieces
  are saved. Far terrain and the coarse levels know nothing of roads.
- **Roads, water and bridges** (GL645, GL651): a road is never written on water (`RoadBed.WetAt`); where its line crosses
  water `RouteBridges.Find` gives a span, for settlement lanes too (`SettlementWriter.Bridges`, stood by `MapSettlements`).
  Over the sea a span is humped (`Span.Rise`, `Span.HeightAt`; every user of a deck's height asks `HeightAt`): its middle
  stands `BridgeClearance` over the water (the tallest sea vessel where a planned sea route passes within 240 m, 3 m
  elsewhere) and its ends reach back over the land as far as the climb needs. `RouteBridges.Ravines` adds dry spans over
  narrow deep gaps. The planner joins an island by road only through `RoadPlanner`'s sea search (`WorldPlanRules.SeaBridgeMaxSpan`,
  `SeaBridgeMinimumRoad`); such a road has `PlannedRoad.CrossesSea`. A deck longer than 40 m stands once its near end has loaded.
- **Road beds** (GL646-GL649): every class has a graded bed, so a road is level from edge to edge; `RoadBed.LevelTurns`
  makes a hairpin's turning place one level; over rock the class's `RockSurface`/`RockMix` are laid through
  `GroundLeveling.Area.PavingOver` (`RoadBed.OnRock`). A settlement's lanes and banks meet the roads' beds:
  `MapRoads.SurfaceNear` is the site's `SettlementSite.RoadSurface`.
- **Cutting trees** (GL652): a tree is stamped into every chunk it reaches. `RoadWriter` and `SettlementWriter` therefore wait
  for the chunks within a `TreeRoom` of a piece before writing it, and `GroundLeveling.ClearSevered` clears what a
  reach-limited cut (`TreeReach`) leaves hanging. `FloatingWoodScan` (Debug) counts floating plant parts in a loaded world.
- **Tunnels** (GL642): `RoadTunnels.Bore` runs inside `WorldRoads.Finish`, after the refiner. For each cart path still
  over its limit it scores every pair of its points a straight bore could join (grade within a share of the class's
  limit, ground never far under the floor and well over it for a third of the length, no water over it, no junction or
  settlement between) by what the road it stands in for costs (`StretchCost`, so over-limit metres are dear) less the
  bore's cost at the tunnel price, takes the best, and repeats
  (`RoadTunnelRules`). The bore becomes one straight part of `PlannedRoad.Points` and a `RoadTunnel` in
  `PlannedRoad.Tunnels`. A road's `RoadLine` is made with `RoadGrading.HeightAt(road, ...)`, which gives the tunnel's
  floor inside a tunnel and the graded bed on a graded stretch: the bed then leads in on the floor, and `RoadWriter`
  digs the open cutting at each end.
- **Road build costs and grading** (GL737): `RoadBuildCosts` (`WorldPlanRules.BuildCosts`) prices each `RoadWork` by
  the voxel of road length: path 1, grade 2, bridge 3, tunnel 3. The refiner prices a step over the limit at the grading
  price where the ground evened over `GradeRun` (±24 m) is within it, and a bridge deck at the bridge price (its ends at
  the class's `BridgeCost`); the planner prices bridges the same way. `WorldRoads.Finish` runs refine → `RoadGrading.Grade`
  → `RoadTunnels.Bore` → grade again. `RoadGrading` reads each road every 2 m and makes a graded class's bed the mean of
  the highest and lowest lines within the slope limit under and over the ground, kept within `GradeDepth` (3 m): it
  fills `PlannedRoad.Grades` (bed heights the road is built on), `Works` (metres per way), `BuildCost`, and measures
  `SteepLength`/`SteepestSlope` on what is built (bed, tunnel floor; water bridged).
  `TunnelWriter` (`Editing/`) carves the part with 4.5 m of ground overhead a metre at a time (`SquareVoxels.Carve`, an
  arch, the floor surfaced as the road); `MapRoads` skips the road's pieces over the bore (`TunnelWriter.IsBored`),
  queues the bore's metres after the road's pieces, stands a `TunnelPortal` at each end and saves what is bored.
- **Settlements in the terrain** (GL613, GL614, GL642): `SettlementLayout.Plan` (Core) lays one `PlannedSettlement` out
  as a `SettlementSite`, from the land's heights on a 2 m grid (one job). Rows run along whichever axis lies across the
  slope (buildings turn by quarters: they are whole voxels); a row is a street, then buildings 9 m apart facing
  downhill; rows are 18 m apart. Places are taken nearest the centre first, shops before houses; a place is refused on
  water or closed ground, within 3 m of a planned road's own ground, or where the land rises more than 9 m across it.
  Each run of neighbours in a row is a `SettlementTerrace` at the mean of their ground (land under a run may differ by
  2 m), so rows step up a hillside. `SettlementSite.HeightAt(x, z, ground)` is the one definition of the settlement's
  ground: level on a terrace, a smooth bank back to the land over 3 m, and the land itself on and beside a planned road
  (the road writes that). Lanes are a street a row and a climb between rows at alternate ends, doubled back where it
  would be steeper than 30%. `SettlementWriter` (`Editing/`) writes a site in a fixed order of pieces: 3 m tiles of
  ground (`GroundLeveling` with `Area.Surface` = the site's heights, `KeepTop` so cut ground keeps its grass, banks
  faced with stone), the lanes (each a `RoadWriter` over `SettlementSite.HeightAt`), the buildings in four slices
  (`SettlementStructures.Blocks`: the trading post's shop, or a house with a door and a window). `MapSettlements`
  (Game) lays a settlement out when the viewer is within 160 m of its edge (or the loaded area reaches it) and writes its pieces, nearest first, whenever their
  chunks are loaded, 3 ms a frame (a piece whose chunks aren't in is put aside until the next look, so pieces reaching
  past the streamed area never hold up the ones behind them, GL886); a shop that stands is fitted (`TownBuilder.FitShop`: sign, sleeping roll, wares)
  and gets a `SettlementKeeper`, an `ITrader` whose shop is `EconomySpecialty.ToShop` and whose prices, purse and
  disposition are a `ShopTrade` (shared with the trading post's `Shopkeeper`). The parcels under a settlement are locked;
  progress is saved as which pieces are written; its ground is held back until it is (GL653, "Held columns"). `KeptHeights` (Core) is the store of generated heights both `MapRoads` and
  `MapSettlements` write through. Not done: houses are empty (the people are GL615), thieves' camps build nothing
  (GL617), and far terrain shows no settlements.
  Buildings (GL710, GL711): each `SettlementBuilding` carries a `BuildingDesign` row (`SettlementSiteRules.Buildings`,
  `BuildingDesign.Defaults()`: footprint, 1-3 stories, a roof-pitch range, a work yard, the settlement types and shop
  specialties it is for), picked by `BuildingDesign.Choose`; places keep the catalog's largest footprint.
  `SettlementStructures.Voxels` builds any row as square blocks; `RoofSkin` gives the samples within a voxel of the
  roof's plane their plane density, written after the blocks by `SquareVoxels.Shape`, so the roof's top is one slant
  over steps that stay square inside. A row of two or more storeys, or with `Battlements`, gets `BuildingStairs` (GL873, GL874): a square spiral of board treads round the inside of the walls (inside the turrets), from the door corner up to the top floor or the flat roof, with floors and roof cut away over it for headroom; `Voxels` asks it per interior sample. Work-yard fixtures (`YardFixture`) are Game meshes (`YardFixtureMeshes`, stood by
  `MapSettlements.FitYard`; a kind with a `YardStationPrefab` row shows the player's own station instead, GL833); `BuildingDesign.StationFor` stations a shop's yard workers at them (GL713, GL714). Streets
  wander and climbs bend (GL712), straight only where lanes join.
  Landmarks, walls, lights (GL715-GL717): a type's `Landmarks` (landmark `BuildingDesign` rows, never picked by
  `Choose`: the capital's castle and guard tower, a city's guard tower) take the first places after its shops; landmark
  rows widen the places only in types that build them. `Masonry`/`Battlements`/`Turrets` make a row stone with a flat
  crenellated roof (no `RoofSkin`); `Cobblestone` (the guard tower) lays its stone as `SettlementWriter.Materials.Cobble` (Loose stone, `MapSettlements.cobbleMaterial`). A type with `Walls` gets a ring (`SettlementSite.Wall`, `SettlementLayout.PlanWall`)
  that `SettlementWriter` writes as 4 m `Wall` pieces after everything under them (`SettlementWalls.Blocks`: stone
  following the ground, merlons, corner towers, gateways where roads or lanes cross). `SettlementLights.Plan` puts a
  type's light rules (`SettlementLightRule`, kinds `SettlementLightKind`) beside building fronts on free terrace ground;
  `MapSettlements.FitLights` stands each with its building (`SettlementLamp`, `SettlementLightMeshes`, lit at night).
  A settlement's edge signpost carries `Settlement`/`Outward`/`Roadside`; `MapRoads` stands a swinging chained name
  board beside it (`Signboard`, `SignboardSway`).
- **The map in a scene** (GL598-GL601, `Game/Map/`): `MapSession` (one per scene, `MapSession.Current`) watches
  `WorldView.Generator`; when it is a `BoundedMapGenerator` it builds the survey and the plan once (GL762: 100 ms of each
  frame through `SlicedWork`, so the load screen keeps drawing) and raises `Rebuilt`, again after every regenerate. Everything that
  needs the map reads `Map`, `Survey`, `Plan` from it: `MapMarkers` (posts at sites; road posts off now), `MapRoads` (the roads themselves),
  `MapSettlements` (the settlements), `WorldMapScreen` (M, also during the tutorial on this map, GL763; the standalone `Tutorial` scene has no map; it marks `LandParcels.Home`, GL764). `ArrivalCutscene` stops the cart at the place `ArrivalDropSpot` (Core) picks round that parcel, clear of trees and in view of the arrow placed by `ParcelArrowSpot` (GL765, GL766). `MapStart.Pick` (Core) chooses where the player is set down: beside `MapStart.Home`, an outpost with a Merchant shop (one is given a Merchant when none has it, so call it before the settlements are built; GL656). `MapStart.FamilyParcel` then picks the family's parcel (the cheapest free parcel by distance, wet points, relief and climb that `TreeField.CanGrow` says can hold its birches, GL885), and `MapSession` hands it to `PlayerParcels.StartOn`, which grants it; only scenes with no chosen start grant the parcel the player lands in. `LandParcels.SaleArea` keeps parcels whose centre is past the playable edge off sale (GL666). The menu's Demo game (`GameMode.Demo`) plays this scene (GL655). A settlement's Merchant keeper carries its `SettlementLand` (`IParcelSeller`), which `ParcelPurchaseView` sells from at `ParcelPrices` (Core) prices (GL863–GL865). The waypoint (`PlayerWaypoint`, a `MapWaypoint` in Core) is set on `WorldMapScreen` and shown by `Minimap` (GL866–GL867). The M map is fogged (GL994): `MapExploration` (Game/Map, `ISavedValues`) keeps an `ExploredLand` grid (Core) that the player explores within 100 m; `WorldMapScreen` shows the full `MapPicture` where explored and the `MapContours` sketch of the same heights elsewhere, and draws no settlement, road, route or vessel in unexplored land. The minimap is not fogged.
  `MapPicture` (Core) is the one place the map's colours live (terrain pixels, road colours, widths and line types as
  `MapLineStyle`, route and
  settlement colours); the world map and `BoundedMapPreviewMenu` both draw with it, and `MapLegend` (Game) lists the
  styles as legend rows. `MapContours` (Core) is the other picture: contour lines from a coarse height grid of
  `BoundedMapGenerator.CreateDry` (no water worked out, so milliseconds), shown by the menu's `MapPreview` (GL636). The scene's world is 104 chunk
  layers tall because the streamer loads whole columns from y = 0: ground below 0 (the void, deep sea floor) and above
  the top (the ridge) is drawn by the coarse and far terrain only.
- **Far water** (GL626): past the drawn chunks `WaterView` draws the water map in two layers. Within
  `farDetailMetres` (256 m) of the viewer: 64 m tiles of two triangles per cell (`WaterSheetMesh.AddCell`), built as
  the viewer nears (a tile's width ahead) and dropped behind; they ripple, fading to nothing at the square's edge.
  Past it: `CoarseWaterMesher`'s meshes, one per 512 m region, built once: a square of the quadtree is one sheet when
  every cell in it is *flat* (wet, not river, level with every wet cell touching it), else it splits down to single
  cells; a sheet with smaller squares along its rim is a fan through their corners. The `Clube/Water` shader's
  `_Detail` (centre, half width, side) draws the tiles inside the square and the regions outside, and stills the
  ripples outside, so the layers meet at one height and nothing is rebuilt as the viewer moves. The half width stops
  short of any tile not built yet (`WaterDetailSquare`, GL761), so the regions draw that water until its tile is ready;
  tiles build nearest first, and a tile and a region are built every frame however many chunks wait. Both are clipped by
  the chunk coverage mask (GL323), which for water also waits for the column's own water (GL654): a wet chunk with no
  water mesh yet is *awaited* (`WaterView.Await`, `IsWaterReady`), the far sheets stay over its column until it is built
  (or found to need none), and awaited chunks are built before redraws with `catchUpBudgetMs` (5 ms) a frame, so no
  ring of missing water opens as the viewer walks to a shore. Rivers are not merged: a river cell is a quad at any distance.
- **The sea past the map** (GL600): the water map covers the map plus `WaterMargin`; `WaterView.BuildOuterSea` adds one
  flat mesh at sea level from its edge to 40 km, in cells growing from 256 m, wherever `MapShape.IsSeaSide`.
  `Water.shader` darkens and closes the water by its depth from the camera depth texture (GL673), so the ground under
  and past it is hidden; it needs the depth texture on (PC_RPAsset has it). Its still-water waves are bent and patchy by world
  position alone (`WaveWarp`, `WavePatch`, GL758), so every sheet and chunk agrees where they meet. The far sheets shade by a smooth per-pixel normal from world-space noise waves (`FarWaveSlope`, GL807) instead of their facets.

**Adding a generator:** write an `IHeightField` (or `IVolumeField`) struct in
`Fields/`; a generator class in `Generators/` deriving from
`HeightfieldGenerator<T>` (or `VolumeGenerator<T>`); one
`[assembly: RegisterGenericJobType(...)]` line in `Fill/ChunkFillJobs.cs`; a case in
`TerrainGenerators.Create` and `TerrainGeneratorType`; a test comparing the job
output with the managed calls (see `GenerationJobTests`). Nothing else changes.

---

## 4. Meshing (A6, K12, K32, M13, M15)

Two paths, same output, tested against each other (`ChunkMeshJobTests`):

| | Managed (`Meshing/Managed`) | Jobs (`Meshing/Jobs`) |
|---|---|---|
| Used by | `ChunkView` with *Mesher = Managed*; step-through (A11) | the streamed world always; `ChunkView` with *Mesher = Burst* |
| Variants (A6) | strategy objects (`IEdgeVertexPlacer`, `IVertexWriter`, `IMaterialSplitter`) | generic struct strategies (`IEdgePlacement`, `IVertexSharing`), picked once at the top of `ChunkMeshJob.Execute` |
| Materials | recovered from vertex positions afterwards (`VertexMaterialSampler`) | read from the loop: each vertex's edge's solid end |
| Output | lists, then `Mesh.SetVertices` etc. | written straight into `Mesh.MeshData`; one `ApplyAndDisposeWritableMeshData` call on the main thread |

The managed path stays because it is the readable one — the lab and the
step-through teach from it. When the two disagree, the test fails; fix whichever
is wrong, never loosen the test.

**Adding a mesh variant:** add the enum value (`MeshVariants.cs`), a strategy
for each path, and the branch at the top of `ChunkMeshJob.Execute` /
`ChunkMesher.Build`. Never test a variant per vertex.

---

## 5. Streaming: the runtime (P1–P3)

`WorldView` (the MonoBehaviour in the scene) is a façade over four parts, each
with one job:

```mermaid
flowchart TB
    WV["WorldView (MonoBehaviour)<br/>config, focus, API, events"] --> WS
    WV --> W
    WS["WorldStreamer — policy<br/>what to load, mesh, bake; budgets"] --> CP
    WS --> W["World — data"]
    WS --> RP["ChunkRendererPool — chunk objects, region renderers"]
    CP["ChunkPipeline — mechanism<br/>generation, mesh and bake jobs"] -. jobs .-> Workers((worker threads))
```

**Fixed areas (labs, M27).** With `StreamingSettings.FixedColumns` set, the wanted set is the render-distance
circle around the focus cut to that square of columns, every layer, so render distance works
at run time as in streamed worlds (a distance past the square loads it whole). With `SealEdges`, each chunk on the square's outside is meshed with
a `MeshSeal` for those faces (and the bottom): the mesh job writes air into its density copy
there, so walls show the underground while the chunk's data stays as generated.

### One frame

`WorldView.Update` → `WorldStreamer.Update(focus)`:

1. **Poll**: finished jobs move to ready queues (cheap; nothing copied yet).
2. **Area**: rebuild the wanted columns when the focus crosses a chunk border or the
   render distance changes (precomputed offsets, no sort); only then unload the loaded columns that left it
   (renderers back to the pool, unedited chunks' memory back to `VoxelArrayPool`). The area is kept per
   column, never per chunk (P17): a chunk is wanted by a distance test (`IsWanted`), `World` counts the
   loaded layers of each column (`LoadedColumns`), and the load cursor passes a full column in one step.
   At render distance 64 that is 13,000 columns against 514,000 chunks, every crossing.
3. **Apply meshes** (up to half the frame budget): hand finished mesh data to
   chunk objects; a chunk's first surface takes one from the pool (drawn through its region, GL776).
4. **Add chunks** (rest of the budget): copy finished generation results into
   new chunks and add them to the world.
5. **Start generation**, nearest first, up to the in-flight limit (two jobs per
   worker by default). Heightfield chunks wait for their column's heights (one
   job per column); then a chunk wholly above the column's highest point is air,
   and one buried deeper than the surface layers below its lowest point, with no
   ore node or tree reaching it, is all base rock: both are made without a job
   and don't count against the limit, only the frame budget. At WorldLab's 104 m
   square and 40 layers that is 94% of the chunks. A heightfield column's tree parts, rocks and ore nodes are gathered
   once (`ColumnStamps`, GL774), with exact masks of the layers each reaches (the same box tests a chunk's own gathering
   makes, so the proof and the chunks made without a job use them); a chunk's share is picked at the start of its fill
   job (`ColumnStamps.ScheduleFill`, Burst), so starting it asks no field on the main thread, and its fill buffers are
   reused from finished chunks. `OreField` places a heightfield's nodes with every try's ground height from one
   point-heights job (`PlaceMissing`), whoever asks, so all callers see the same nodes. With `StreamingSettings.SparseChunks` (streamed worlds; a fixed
   area loads whole) each wanted column is first **proven** (`ProveAhead`, nearest first, 1 ms a frame while playing,
   its own phase in `StreamingPhases`): its proven layers count as loaded at once and are never started, and the load
   cursor waits at a column not proven yet rather than start all its layers. A column's proof is dropped when it
   unloads.

6. **Start meshing**: the dirty chunks, nearest first; uniform ones need no job. They are taken from the world as they
   become dirty (`World.TakeDirty`) into `DirtyChunks`, which parks the chunks of held columns (GL774): at render
   distance 64 a hundred thousand wait for roads, and scanning them every frame was most of this step. A slice of the
   parked columns is looked at each frame (every one within 16 frames); a column let go sends its chunks back.
7. **Colliders**: cook shapes in jobs (`Physics.BakeMesh`) for renderers within
   the collider radius; assign finished ones; drop shapes well outside it (walking only the chunks given a shape). Only
   a mesh landing near the last look's focus sets off another look.
8. **Flush**: start the scheduled jobs on the workers now.

Steps 3–4 always take at least one result each, so neither can starve the other,
and stop when the budget (`WorldView.frameBudgetMilliseconds`, 3 ms) runs out. Until
the area first finishes loading (and again after a regenerate or a larger render
distance), the larger `loadingBudgetMilliseconds` (30 ms) applies instead, so a big
fixed area loads in seconds rather than minutes. Overlay materials (every chunk
material after the first: the build grid) are drawn only within `overlayRadius` of
the focus.
`StreamingStats.Phases` reports each step's time (the WorldView Inspector shows
it) — look there first when a frame runs long.

`WorldView.LateUpdate` → `WorldStreamer.RebuildEdited`: every chunk edited this
frame is meshed **now** (its job scheduled and waited for: a fraction of a millisecond) and, near the
focus, its collider cooked now, so digging shows and can be walked on in the
same frame. Then the changed regions are merged (below).

### Drawing by region (GL776)

A chunk has a `ChunkRenderer` object (its mesh, its collider, what the lab tools and the flora read) but **no renderer**:
the pool draws each block of 4 x 4 x 4 chunks (16 m, `ChunkRendererPool.DefaultRegionSpan`) as one merged mesh with one
`MeshRenderer` (`MeshRegionSet`), so each pass costs a draw call per region instead of per chunk, and the engine culls a
few hundred renderers instead of 30,000. The region renderer is a plain `MeshRenderer` with the chunk materials, so the
shader passes (forward, shadows, depth prepass, DepthNormals for SSAO) are the same as before.

- **Merging**: `MeshMerge` (Meshing) queues the regions to merge and copies them in Burst jobs (`MeshMergeJob`, one per
  region, run together and waited for): each chunk's vertices one after another, moved by its offset in the region, and
  its indices raised; 32-bit indices only past 65,535 vertices. It reads the chunk meshes through
  `Mesh.AcquireReadOnlyMeshData`; every source must share one vertex layout (a region halfway through a change of
  material display waits until it does).
- **When**: a chunk's new mesh, cleared mesh, unload or `SurfaceHidden` marks its region changed; the old merged mesh
  keeps drawing until the new one is made. `WorldStreamer.RebuildEdited` ends with `BuildRegions`: regions within 24 m of
  the focus always (edits show the same frame), then the nearest drawn ones and those within two regions past the detail
  distance (ready when the player walks up) to 300,000 vertices a frame (3 million while the drawn area loads). Regions
  past that wait, undrawn and unmerged.
- **The detail distance switches whole regions** (P18): a region whose nearest column is within the draw radius is drawn
  whole (`RegionDraw.Whole`), so the edge with the coarse terrain is a 16 m staircase and the coverage mask follows it
  exactly (`IsColumnDrawn` answers per region there). Past it a region is drawn **partly**, merged from its edited columns
  only, as before GL776 an edited column drew at any distance (roads and settlements are edits: drawing their whole
  regions far away cost the GPU 2.7 → 17 ms); a region without edits isn't drawn. Which regions hold edits is cached
  (`World.ColumnEdited` keeps it current). A move of the focus column re-checks every region (a few thousand); only a
  region changing between whole and partly is merged again, at once, whatever the budget.
- **Overlays** (the build grid) are on regions whose nearest column is within the overlay radius.
- **The coarse terrain** draws each level's chunks through its own `MeshRegionSet` (4 x 4 x 4 coarse chunks), merged in
  the frame a level swaps its square; a coarse region is switched off only when none of its chunks draws anything.
- **Cost**: the chunk meshes stay uploaded as well as the merged ones (about twice the chunk vertex memory on the GPU),
  and a region near the player is re-copied whole (up to ~60,000 vertices) for each edit.

### Threading rules

- Jobs never touch managed objects. Generation writes into buffers the pipeline
  owns; meshing reads a snapshot (`ChunkMeshInput`), so a chunk may be edited
  while its job runs — the edit re-dirties it and it is rebuilt after.
- At most one job per stage per chunk. Before a renderer's mesh changes, any bake
  reading it is finished (`FinishBakeNow`).
- A `MeshCollider` keeps its old shape when its mesh's data is replaced (checked:
  Unity doesn't re-cook it), so a stale-but-valid collider stays until the new
  bake lands.
- Flora and chunk water (GL775) schedule a batch of up to 16 chunks' jobs (8 for water) and wait for them in the same
  frame: the main thread only gathers inputs (a chunk's tree roots and gold nodes; a wet chunk's and its neighbours'
  samples, copied in blocks) and fills in the results. Flora reads the renderers' meshes through
  `Mesh.AcquireReadOnlyMeshData`, released before the frame goes on, so no mesh changes under a job.
- Native buffers that live across frames are `Allocator.Persistent`; the
  pipeline frees them when results are taken, cancelled, or on `Dispose`.
  Scene teardown only disposes the pipeline (`WorldStreamer.Dispose`), never
  renderers.

### A chunk's life

```mermaid
stateDiagram-v2
    [*] --> Wanted: enters the render distance
    Wanted --> Generating: StartGeneration (job)
    Wanted --> Loaded: air above its column, or kept edits restored
    Wanted --> Proven: its column proves it all air or rock (GL773)
    Proven --> Loaded: written to, or asked for (made on the spot)
    Generating --> Loaded: taken, World.Add
    Loaded --> Meshing: dirty (new, edited, or settings changed)
    Meshing --> Shown: mesh applied (renderer if it has a surface)
    Loaded --> Shown: uniform, nothing to mesh
    Shown --> Meshing: edited / remesh
    Shown --> Collidable: within the collider radius, bake done
    Collidable --> Meshing: edited (rebuilt this frame)
    Shown --> [*]: leaves the area (kept in memory if edited)
    Collidable --> [*]: leaves the area
```

### Held columns (GL653)

Roads and settlements are written into chunks after they are generated (`RoadWriter`, `SettlementWriter`, through
`World`'s edits). So that no chunk is shown and then written over, whatever still has to write registers an
`IColumnHold` with `WorldView.AddHold`: while a hold says a column (x, z) is held, the streamer loads its chunks but
`StartMeshing` skips those with a surface that were never meshed (`WorldStreamer.IsHeld`). Nothing else changes: the
column isn't in the coverage mask until every layer is meshed, so the coarse terrain goes on standing in for it, an edit
to an unmeshed chunk costs no rebuild in `RebuildEdited`, and when the hold lets go the chunks are still dirty and mesh
in the next frames, written. `IsColumnSettled` is false for a held column. The focus's own column and the eight round
it are never held, so there is always ground under the player.

- `ColumnHoldSet` is the usual hold: a count of unwritten pieces per column (`Add` a piece's ground when it is worked
  out, `Remove` it when written) plus a `Rule` for what isn't in pieces yet. `MapSession` holds every column until the
  map is planned; `MapRoads` holds the box round a road not worked out, then its pieces; `MapSettlements` the circle
  round a settlement not laid out, then its pieces. Both write everything in the loaded area (`Range()`), not only
  within their build range, so nothing loaded stays held but the band along the area's edge whose pieces need chunks
  past it (a piece waits for the room of a tree, 25-45 m): that band shows as coarse terrain until the viewer is nearer.
- A hold must let go: one that never does leaves its columns unshown. A writer that is switched off disables its set.
- `SettlementWriter` writes in any order that puts a piece after those it stands on (`IsReady`: a lane after the
  terrace tiles under it, a building after tiles and lanes, a terrace's tiles after an earlier terrace's where they
  overlap), found once through a grid of the pieces' boxes. A settlement wider than the loaded area is built round
  the viewer; the save keeps which pieces (`PieceFlags`), and still reads the older "written/pieces".
- **The world's floor** (`WorldFloor`, added by `PlayerSpawn`): a box collider with its top at Y 0 follows the player, who cannot fall below it (GL887).
- **The spawn** (`PlayerSpawn`): the player is set down once every column within `settleRadius` (32 m) is loaded, not
  held and meshed (`WorldView.IsSettledAround`) and its own has colliders. Meanwhile `LoadCurtain` covers the view and
  `WorldView.Hurry` is set: the streamer takes twice its loading budget and the map's writers most of a frame
  (50 and 100 ms), since nothing is watched. While any bulk load runs the streamer keeps 8 jobs in flight per worker
  (2 otherwise), and a chunk 96 m over its column's highest ground is air without looking for trees.
- **Playing during a long load** (GL759): at a long render distance the bulk load runs for minutes after the curtain
  lifts, so "loading" no longer means "nobody is watching". `WorldView.IsLoadingInSight` is true only behind the curtain
  or while drawn chunks are arriving; the roads and settlements take their loading budgets only then, and distant tree
  tiles start without a budget only behind the curtain (1.5 ms a frame otherwise). While only hidden chunks load, the
  streamer's job starts keep to the frame's budget (`RationsStarts`) and generation pauses while meshing is behind, so
  dirty chunks can't pile up; chunks held for roads don't count, so a hold can't stall the load. `StartMeshing` takes the
  nearest dirty chunks from `NearestChunkHeap` rather than sorting them all.
- **Walking** (GL770): once a load curtain has lifted (`WorldStreamer.IsPlaying`) streaming takes 5 ms a frame however much
  is left to load. The layers round the ground of the drawn columns load first (`StartGroundFirst`), then the sky and deep
  rock. A road or settlement piece holds its ground until every chunk it reaches has loaded, so a piece within 128 m asks for
  exactly those chunks (`WorldView.RequestChunks`), and they go ahead of everything else. Lumpy background work (road and
  settlement pieces, digs laid out, distant tree tiles) keeps to an average with `FrameAllowance`: the frames after a long
  piece do none, except that a road or settlement piece within 64 m is never made to wait.
- **Big edits over frames** (GL771): a road or settlement piece is a `SlicedWork` over `WriteSteps`, one at a time, and counts as written only when done, so a save or a reload never loses half of one. Trees are still cut before the ground is levelled (`GroundLeveling.LevelSteps`). A piece within 64 m gets 6 ms a frame, because it holds the ground the player is walking towards; others share `FrameBudget`. Waiting pieces list their missing chunks in turn, every eighth frame each. The look for pieces to write (`CollectSteps`) also runs over frames, and the old list goes on being written until the new one is ready. `GroundSettling` takes a share of its queue each step, `WaterLanes.ForSteps` finds a boat's lane over frames, and `WorldStreamer.UnloadSome` unloads columns 2 ms a frame while playing.
- *Measure walking:* `clube.exe -walkbench` or *Clube → Debug → Measure walking on the map* (`MapWalkBenchmark`) walks a road
  and reports frame rates, what the main thread spent them on, and how much of the ground near the player is ready.
- **Keeping the load screen drawing** (GL762): `SlicedWork` runs an iterator a few milliseconds a frame. It stays on the
  main thread because the work schedules jobs and shares the ore, tree and biome fields' caches with the streaming chunks.
  `GameLoadScreen` works out the map's water first (`BoundedMapGenerator.PrepareSteps`, kept in `Hydrology`'s cache, with
  the scene's config from `Resources/MapLoadSettings`), so `WorldView.Awake` finds it ready. `MapSession` slices the survey
  and roads, `WorldMapScreen` the picture and `SettlementWorkings` each settlement's trees and digs, nearest first. The
  longest step left is one leg of a road's route search (`RoadRefiner.Route`, about 1.7 s).
- *Measure the tutorial start:* `clube.exe -tutorialbench` or *Clube → Debug → Measure tutorial start*
  (`TutorialBenchmark`) writes frame, thread and system times per five seconds, and in the Editor each script's cost.
- *Measure:* *Clube → Debug → Measure load time* (`LoadTimeReport`) enters Play mode and logs when the map was
  surveyed, the player stood, the area finished loading and the last piece was written, with the streamer's phases
  and, every 3 s of the wait, what the columns round the spawn still lack. MapGen, seed 1, in the Editor, before →
  after: player stood 15.2 → 30.1 s (behind the curtain; before, the next minute was watched), area loaded
  62.4 → 44.4 s, last piece written and last chunk shown 76.8 → 50.9 s. The survey and plan (10.8 s of it: ores 3.2 s,
  roads on the ground 6.2 s) are untouched, and are the next thing to cut; then the 333,000 chunks of a 104-layer
  area (34 µs each on the main thread) and `World.SetDensity`'s listeners (10 µs a sample; a terrace tile is 13 ms).

### The far terrain (P7a)

Chunks are 4 m wide, so voxels can't reach the horizon: 30 km would be ~7,500 chunks each
way. Beyond the chunks the world is drawn as a **geometry clipmap** of the generator's
heightfield instead, the same function sampled coarser:

```mermaid
flowchart LR
    FV["FarTerrainView (Rendering)<br/>a renderer per level, camera far plane"] --> FB
    FV --> CM["ChunkCoverageMask<br/>a texel per chunk column the chunks draw in full"]
    FB["FarTerrainBuilder (Streaming)<br/>which levels moved; one batch"] -. "ColumnHeightRowsJob → FarTerrainMeshJob" .-> Workers((worker threads))
    WV[WorldView] -- "Generator, ChunkMeshed, ChunkUnloaded" --> FV
```

- **Levels** (`FarTerrainGrid`): level *l* is a square of 128 × 128 quads, 2·2^*l* m apart, so
  each level is twice as wide as the one inside it; nine reach 33 km. A level is centred on a
  multiple of twice its spacing, which puts the finer level's edges exactly on its grid lines:
  it leaves a hole for the finer level (`Hole`), and on the finer level's outer edge every odd
  vertex takes the mean of its neighbours, so it lies on the coarser edge and the rings close
  (`FarTerrainTests`). Spacings are powers of two, so shared vertices sample identical
  positions.
- **Rebuilds**: a level is rebuilt when its centre moves (every two of its spacings) or the
  finer level moves (that shifts its hole). Every level a move touches is built as one batch
  and swapped in together, so rings never gap while they catch up. Heights are spread over the
  workers by row (`HeightfieldGenerator.ScheduleColumnHeightsParallel`); the main thread only
  applies finished `Mesh.MeshData` (~0.2 ms for all nine).
- **Where chunks draw** the shader (`Clube/Far Terrain`) discards the far terrain in every pass:
  `ChunkCoverageMask` counts the meshed layers of each column (from `ChunkMeshed` /
  `ChunkUnloaded`) and marks a column once all of them are meshed. So caves and edits show as
  the chunks have them, and anywhere chunks are still streaming the far terrain fills the gap.
  It sits 0.3 m low, casts and receives no shadows, and takes the scene's fog as its haze.
- **Limits**: heightfield generators only (a 3D generator has no single height); edits never
  reach the far terrain. With the coarse terrain (below) in the scene it starts past that
  instead: only the clipmap levels wider than the coarse terrain's reach are built, they are
  clipped to its outer square (`_NearRect`) and sunk half a coarse voxel.

### The coarse terrain (P7c)

Between the world's chunks and the far terrain, the land is **voxel chunks again, coarser
with distance**, so it keeps its look (the same material and textures; its trees are meshes, below)
and only its detail steps down:

```mermaid
flowchart LR
    LV["TerrainLodView (Rendering)<br/>renderers, a material copy per level"] --> LB
    LB["TerrainLodBuilder (Streaming)<br/>rings, swap when built"] --> P1["ChunkPipeline per level<br/>WorldGrid at 2^l × the voxel"]
    P1 -. "column heights → fill (ForLod) → Burst mesh" .-> Workers((worker threads))
    LV --> CM["ChunkCoverageMask"]
    FV["FarTerrainView"] -- "outer square, reach" --> LV
```

- **Levels** (`TerrainLodRing`): level *l* (from the first worth building, `TerrainLodView.FirstLevelFor`, to 8) has voxels 2^*l* times the world's and the same
  16³ chunks, so its chunks are 2^*l* times as wide; it covers 16 × 16 of them round the focus,
  64 m to 8 km, centred on every second chunk. It leaves out its four middle columns, which the
  finer level always covers however the two centres fall (`TerrainLodTests`).
- **The first level** is the finest whose square would show past the world's own chunks (P17), but
  never one whose unbuilt middle could reach past them, or the ground in between is left empty
  (P19): the world's sure reach is its detail distance (below) within the render distance when it
  streams, and nothing in a fixed area, where the focus can be anywhere up to its edge (level 1).
- **Building**: each level is a plain `ChunkPipeline` on its own `WorldGrid`. A column's height
  range (`TryGetColumnRange`) says which layers hold its surface, so there is no world top. The
  fill divides depths by the scale (`ChunkFillSettings.LodScale`): the density ramp and the layer
  bands widen with the voxels, so a 64 m voxel still puts the surface on the height and grass on
  top. Chunk samples go back to the pool as soon as the mesh job has its snapshot; only meshes
  are kept. A level keeps showing its old square until every chunk of the new one is built, then
  swaps in one frame.
- **Where each level draws** is decided per pixel in `Clube/Terrain Materials` (`ClipLod`), on
  a copy of the surface material per level, so the SRP batcher still batches and a move costs
  eight material updates: every level leaves out the chunk columns the world covers in full
  (running 0.6 m on under their edge), and each level past the first also the square of the level
  inside it, less one of that level's voxels. Each level sits 0.15 of its voxel low, so where two
  draw the finer wins and no gap shows at its edge.
- **Limits**: heightfield generators only; edits don't reach the coarse levels (the world's
  chunks draw over them, and a dug pit shows because the mask clips the coarse ground there);
  swaps pop (no geomorphing); one draw call per coarse chunk (~2,500).

### Detail distance (P18)

The world loads chunks out to the render distance (for edits, colliders and the player), but draws
them only within the **detail distance** (`WorldView.DetailDistance`, 24 chunks = 96 m in the labs,
a player setting): past it each chunk stays loaded but its region isn't drawn (GL776: whole 16 m regions switch), and the
coarse terrain and the distant trees draw the ground and the trees there. At render distance 64 over
a 400 m area that is 5,600 of 35,000 chunk renderers, and about a sixth of the 57 million vertices.

- **Who decides**: `WorldStreamer.IsColumnDrawn` (within the detail distance of the focus column,
  or holding an edited chunk: `World.HasEditsIn`, so a dug pit still shows from far away; GL776: whole regions within it, edited columns past it). The
  renderer pool applies it to every region (`ChunkRendererPool.SetDrawRule`); when the
  focus column moves every region is checked again (`UpdateDrawCentre`). The
  radius shrinks with the focus's height over the world's top (`DrawRadius`, GL323): within the detail
  distance in three dimensions, so from far above no chunk draws and the coarse terrain stands in.
- **The coverage mask follows it**: a column counts as covered only while drawn, and the mask refills
  whenever `WorldView.DrawVersion` changes, so the coarse levels and the distant trees fill in exactly
  where the world stops drawing.
- **Only once the coarse terrain is there**: `TerrainLodView` sets `WorldView.CoarseTerrainReady`
  when its first level is shown; until then (and for generators the coarse terrain can't build)
  every loaded chunk draws (`EffectiveDetailDistance` is 0). It is at least 8 chunks
  (`MinDetailDistance`), past the first coarse level's unbuilt middle.

### Distant trees (GL162)

Past the world's chunks, trees aren't voxels: `DistantTreeView` (Rendering) draws every tree the
voxel world would grow, out to 3 km, as instanced low-poly meshes (`DistantTreeMeshes`, in the voxel
trees' bark and leaf colours). Four levels of detail (GL258) are made from real trees (`TreeShape.Build` for six
full-grown cells of each kind; each distant tree keeps its variant): every branch and leaf ball (to 220 m), a blob per
leaf cluster (to 520 m), a crown of up to five blobs (to 1100 m), one blob beyond.

- **Placement** (`DistantTreeBuilder`, Streaming) is the voxel trees' own: 128 m tiles round the
  focus, nearest first; each tile's candidate spots come from `TreeField.TryGetSpot` (the cell's
  roll and spot), the root and four flatness probes are heighted in one job
  (`HeightfieldGenerator.SchedulePointHeights`), and `TreeField.IsFlatEnough` keeps the trees
  the voxel world would grow (`DistantTreeTests` checks they match cell for cell). Height and kind
  are `TreeShape.HeightOf` and `IsMaple`, the same rolls `TreeShape.Build` makes.
- **Edits** (GL821): the generator knows nothing of cuts, so a tree whose root stands on a column holding an edit
  (`World.HasEditsIn`) isn't drawn; `World.ColumnEdited` marks the tile holding a newly edited column stale, and its
  draw is built again. Far off, where the kept chunks aren't loaded, a cut tree no longer comes back whole.
- **Drawing**: a tile's matrices are made once, when it arrives; each frame copies only the tiles
  in the main camera's view into the draw arrays of every level whose band (with its fade) the tile reaches
  into, then one `RenderMeshInstanced` call per 1,023 trees. Neighbouring levels cross-fade over 60 m: the shader keeps a
  pixel of a level by the screen dither against each tree's own distance (`_FadeIn`, `_FadeOut` per draw), so between two
  levels every pixel shows exactly one. The `Clube/Distant
  Trees` shader drops a tree in the vertex stage when its root stands on a chunk column the world
  draws in full (`ChunkCoverageMask`), where the voxel tree is. Trunks run on below the ground, so
  none floats over the coarse terrain, which sits a little low. Crowns are sized like the voxel
  trees' (about 0.4 of the height either side, up to 1.15 of it). Vertex colours reach the shader
  unconverted, so the view passes them in linear (else they wash out pale).
- **Limits**: heightfield generators only; a tree cut down in the world still shows far off
  (nothing is stored); the start area's extra trees (`StartArea.MinTrees`) are near the origin,
  inside the world, so they aren't placed here.

### Distant settlements, roads and haze (GL718, GL719)

Settlement buildings and roads are voxels only where the world's chunks are; past them:

- **Stand-ins**: `MapStandIns` (Game) lays every settlement out (`MapSettlements.LaidSite`: the layout alone, no
  writer, no held ground), a few milliseconds a frame, nearest first, and hands its parts to `DistantBuildingView`
  (Rendering). `BuildingStandIns` (Core) makes the parts from the same building plan the voxels come from: a walls box
  per building (from 2 m under its pad, for the coarse ground with no terrace) and a gable prism to the voxel roof's
  ridge, or one stone box for a battlemented building. They are drawn instanced per building (`Clube/Distant
  Buildings`), then past `MergeFrom` (900 m) one merged mesh per settlement, the two cross-fading by the screen's
  dither like the tree levels; a part whose origin stands on a column the world draws (`ChunkCoverageMask`) is dropped,
  since the voxel building is there (and its ground is held until written, GL653).
- **Roads**: `RoadMask` (Core) paints the plan's road lines (their tunnels left out) into one picture of the map, the
  road colour (its surface's `VoxelMaterial.MeanColor`, the texture's mean in linear space, GL757) premultiplied by its coverage; `MapRoadTint` (Game) paints it once per map and `TerrainRoadTint` sets it
  as globals. The coarse terrain levels (`Clube/Terrain Materials` with `_LodClip` on) and the far terrain colour their
  ground with it (`RoadTint.hlsl`); the world's own chunks have the road voxels.
- **Haze**: `AirHaze` owns the scene fog's mode and density (exponential squared, `HalfDistance` 7 km), which every
  world shader takes; `DayNightCycle` owns its colour (MapGen's base: light blue-grey, to meet the horizon sky).
- **Limits**: one stand-in per building (no walls, yards, turrets or bridges); a building standing on two columns
  shows as a stand-in until its origin column draws; the merged meshes keep the colours they were made with.

---

## 6. Labs and the game (A13)

The labs and the game share all of the above; the labs add what they need on
top, through events and `IRenderedChunk`:

- **Lab-only paths**: the managed mesher and step-through recording, the
  comparison storage schemes (float, run-length, octree), `ChunkView` for single
  chunks, every `Clube.Debug` view.
- **The game path** is what `WorldView` runs: byte storage, Burst generation and
  meshing, pooled renderers, colliders near the player.
- Lab views on a streamed world must stay cheap when not in use: `OreDebugView`
  only scans chunks while its counts or X-ray are shown; `WorldDebugView`
  rebuilds its grid at most four times a second. Follow that pattern: **a lab
  view does no per-chunk work unless it is visible.**

The lean `Game` scene (GW1–GW4) can now be built on `WorldView` directly; what
remains for GW2 is removing the variant switches the game never uses (it would
lock one edge placement, shading and material display).

### Notes on `Clube.Debug`

The lab code is in good shape where it matters most: every panel section is a
shared `*Controls` class drawn by both the panel and the Inspector (M22), and
the tools reach chunks only through `LabChunkTarget` / `IRenderedChunk` (M18).
Three things to know before it grows further:

- **`LabPanel` is the one coordinator that knows everything.** It finds 24 tools
  by type and hand-codes each section's order and visibility. When the coming
  systems bring their own lab sections (inventory, crafting, economy), turn it
  into a registry: each tool exposes a section (title, order, "available",
  draw), registers itself when enabled, and the panel just draws what's
  registered. `LabPanelEditor` then mirrors the registry instead of the list.
- **Step-through is the largest feature** (`StepThroughLab` 527 lines,
  `StepThroughVisuals` 493). It records the managed mesher only, by design
  (A11); keep it that way rather than teaching it the Burst job.
- **Lab views on a world are opt-in work.** See the rule above; `OreDebugView`
  and `WorldDebugView` show the pattern.

---

### Animals (GL602-GL607)

Data and decisions are Core (`Core/Fauna/`), bodies are Game (`Game/Fauna/`):

- `AnimalSpeciesTable` holds the species rows (`AnimalSpecies`: biomes by name, herd size, body, speeds, health,
  skittishness, `AnimalRoutine`, `AnimalDrop`s by item id, with a `Chance` for what only some carcasses hold: gut, GL930). A new species is a row there plus an `AnimalLook` in
  `AnimalLooks` (its model recipe).
- `HerdSites` says where herds are from the world's seed alone: up to `SlotsPerCell` (2) possible herds per 96 m cell (GL690; a slot has its own chance, species and place, and a name in saves only past slot 0), its species picked from
  those living in the biome at its home. Nothing is stored. `AnimalHerds` (on the World object) asks for the sites
  round the player once a second, makes a herd when its home is within `spawnRadius` and its ground is loaded, removes
  it past `despawnRadius`, and keeps the keys of killed animals (`ISavedValues`). The biome comes from
  `BiomeMap.For(generator)`; a world without one uses `HerdSites.StandInBiome` on the ground's material.
- `AnimalBrain` is one animal's state machine (graze, wander, gather, rest, flee, dead) with no GameObject: it reads
  `AnimalSenses` and leaves a heading and a speed. `Animal` moves the body along it, with `AnimalHerds.TryGround` A crouching player (`AnimalSenses.ThreatCrouching`) does not scare a calm animal (GL691); `AnimalVoices` (Game) plays the hit thuds and a dying groan from `SoundSynth.Groan`, pitched by body length (GL692).
  (a short `World.Raycast` down, and `WaterQuery`) looking ahead every 0.15 s so it stays on dry ground without drops,
  and poses the `AnimalRig` built by `AnimalModels` (`LowPolyMeshBuilder` shapes on the LowPoly material).
- Tools reach animals through `IToolTarget`: `PlayerToolUser` strikes whatever target its view ray lands on first,
  with damage by the tool's power. A dead `Animal` gains a `StorageChest` holding its rolled drops, so the interaction
  system and `ChestPanel` open it like any chest.
- Arrows reach animals through `IArrowTarget` (GL905): `PlayerBow` (Game/Tools) draws a held bow on Attack (and
  `PlayerToolUser` leaves a bow alone), then launches an `ArrowFlight` that steps itself with `ArcheryShot.Step` and
  raycasts each frame's segment; an `IArrowTarget` it hits takes the arrow's damage, anything else just stops it. The
  rules with no scene (draw share, spread, launch speed, the bow's pull from its range, the 50% return)
  are `ArcheryShot` in Core/Items, tested on their own. The bow is drawn only when the two hands hold a pair (GL907):
  `BowPairing` (Core/Items) says what pairs, which slot the other hand switches to when one lands on half a pair
  (`Hotbar.PairHands`, on selection changes only), and which hint to show. Each shot wears the bow
  (GL916; `ToolDefinition.HitsAtQuality`, which a bow caps at its wood's shots), and `WeaponFacts` (Core/Items) is
  what the item details say about weapons.
- The held view's swings are keyframes in `HeldToolView`, except the spear's thrust (GL917): `SpearThrust`
  (Core/Items) poses it along the aim, with the spear a child of the arm so only the spear turns.

### Tool models and dropped items (GL609-GL611)

- `HeldToolMeshes` (Game) builds every tool model in code from `LowPolyMeshBuilder` parts, with or without the hand; a
  tool's head is a `HeadMaterial` row (colour, shine, wear) found by a word in its name. The hand axe is `HandAxeMesh` (Core, `Meshing/Models/`, GL875) in the head's colour, placed by `HeldToolMeshes.AddHandAxe`. It needs no scene, so an
  editor tool can build a model to draw an icon. `LowPolyMeshBuilder.Surface` writes what each part is made of (wood,
  metal and how much it shines) into the mesh's first UV; only `Clube/Held Item` reads it (grain, glint, gleam).
  Other meshes leave it unset and get no UV channel.
- What a dropped item becomes is data: `ItemDefinition.DropsAs` (`DropForm`), the asset's field or its kind's default
  (`KindDropForm`: tools, torches and buckets a model, placeables a bag, the rest a pile). `ItemDropper` piles
  materials into the terrain as before and hands everything else to `DroppedItems` (on the player, added by the
  dropper at Awake, so no scene holds it): one `DroppedItem` per model or bag, a rigid body with a convex collider,
  an `IInteractable` for E. Items are simulated only within 30 m of the player and are held still (kinematic)
  otherwise, and after a load until a collider is under them, so nothing falls through ground that isn't there yet.
  They are saved as text in the save's named values (`DroppedItemSaving` in Core, `ISavedValues`); restoring finds
  items through `GameSessionHost.Catalog`. An ingot (icon shape `Ingot`) is a model too (GL684); a lit torch carries a
  `DroppedTorch` (flame, light, burning, GL683); an item whose centre or top is inside solid terrain is frozen until
  dug out (GL685). `GroundSettling` takes a pinned-sample set (`FallingGround.Pin`): `TerrainStructure` pins its stones
  so the ground under a furnace rotting or sliding away never carries them off (GL688).

### Inventory icons (GL612)

Icons are pictures of the 3D models, baked in the Editor and read by the inventory as plain textures
(`ItemDefinition.Icon`, as before). Four steps, one class each:

- **Which model** is data (Core, `Items/`): `ItemDefinition.IconShape` (`ItemIconShape`) and `IconTint`, plus
  `IconTextureZoom` and `IconVividness` (how much the material's texture is enlarged and pushed in colour on the
  model: 1.7 and 0.4 on ores, so their flecks show in a slot).
  `ItemIconShapes.Resolve` settles Auto by kind: a tool, torch, bucket or placeable is its own `Model`; a material's
  drop is a `Chunk` (rock) or `Mound` (soil) of the material found by `MaterialOf` (a crushed ore's is its ore's,
  through `PurityAs`); an item of no material is a chunk in its tint. A new item needs no code.
- **The models** with no model of their own are `ItemChunkMeshes` (Core, `Meshing/Models/`): chunk, mound, gravel,
  log, leaves, boards, ingot, bun, iron bloom (GL876), brick, hide, tuft, stick, each about a unit across from `LowPolyMeshBuilder` parts.
  `ItemIconModels` (Game) puts it together: mesh or prefab, the terrain texture it wears (and its `IconGloss`, GL913), how it is turned and viewed.
- **The camera** is `IconFraming` (Core): an orthographic view that holds the model's corners, centred, with a margin;
  pure arithmetic, tested without a camera.
- **The picture** is `ItemIconRenderer` (Debug/Editor): a `PreviewRenderUtility` scene with its own lights, drawing
  vertex-coloured models with `HeldItem.mat` and textured chunks with `Clube/ItemIconChunk` (three-axis mapping; never
  drawn in the world, so no depth passes). It shoots on black and on white and takes alpha from the difference.
  `ItemIconBaker` (*Clube > Items > Bake icons from models*) walks the catalog, writes
  `Assets/Textures/Items/<item>.png` and links it. Its cache is a key in each PNG's importer `userData`: a hash of the
  mesh's corners and colours, the texture's or prefab's dependency hash, the turn, the view and a `Look` version to
  raise when lights or shaders change. `ItemIconContactSheet` writes every icon into one picture.
- `ItemIconTools` (the old painter) now only writes items whose shape is `Painted`.

### People and carts (GL615, GL616)

Who lives in a settlement and what they do is Core data (`Core/Population/`, an algorithm-layer folder that reads the
settlements of `Generation/`); the bodies are Game (`Game/People/`, `Game/Travellers/`, `Game/Map/MapCarts`).

- **Rows.** A `Duty` is one thing a resident does: a `DutyPlace` (bed, home, the shop's yard, the streets, the field),
  a `FigureAction` to hold there, and for field work the name of a work, the item id of its tool, target species and a
  range. An `Occupation` names the `EconomySpecialty` ids whose shops employ it, a `FigurePreset` and a week of
  `DutyShift`s; `DutyAt(dayOfWeek, hour)` is the first shift that holds (else bed at night, home by day).
  `Occupation.For` gives a shop's occupation; the row with no specialties is anybody else. A new duty or occupation is a
  row in `Defaults()`; `SettlementPeople.Duties` and `.Occupations` are the lists the scene runs on.
- **Works.** A duty's `Work` is looked up in `DutyWorks` (name → maker), which makes an `IDutyWork` for the villager
  each time the duty begins: `Seek` says where to stand and what to face (asked again after every stroke, so the place
  can move), `Stroke` does one blow. `FellWork`, `DigWork`, `HuntWork` and `ShearWork` are the four. Terrain work goes
  through `WorkerStrike.Hit`, which is `ToolStrike.FindTargets` and `ToolStrike.Hit` with the worker's own
  `StrikeDamage`: the same edit path, hits and drops as the player's. A felled tree goes through the scene's
  `TreeFeller.TryFell(box, fall)`. A new kind of work is a class and a `DutyWorks.Register` line.
- **Who and where.** `SettlementRoster.Build(site, occupations, seed)` gives the `Resident`s (population less one
  keeper a shop, shared among the shops, housed in the site's houses). `SettlementWalks` turns a site's lanes into a
  web of points 2 m apart and routes over it (Dijkstra, a metre through a building costing a thousand), so a walk
  goes by the streets. `DigPlan.Pit` and `.Tunnel` list voxels in digging order; `Next` finds the first still solid in
  the world, so a pit holds no progress of its own and goes on from whatever is there.
- **Work off screen (GL730, GL731).** Every settlement works whether loaded or not. `SettlementWorks` (one a
  settlement, from `SettlementPeople.WorksOf`) holds what its people work, all from the ground and trees as generated:
  its claimed trees (`TreeField` spots within the felling range, where the tree grows and `WorkLand.MayWork`, nearest the
  middle first) and a `DigSite` a mining shop (a run of up to eight pits, or tunnels into the nearest slopes; a shop with
  no slope digs pits on the tunnel shifts too). Progress is a pure function of the clock: `DutyHours` reads the hours an
  occupation spends on a work from its week, times the `WorkRate` row (trees or voxels a worker-hour), so the first N
  claimed trees are down and the first M ground voxels of each site dug. `SettlementWorkings` (added beside
  `SettlementPeople` at run time) writes that into the chunks as they load: `TreeFelling.ClearStanding` once every chunk
  in the tree's `TreeRoom` is loaded, pit voxels set to air in plan order; never on land the player owns, and not within
  60 m of the viewer while the settlement's people are about (theirs to do on screen). What it has applied is saved per
  settlement (`works.<index>`: runs of done trees, ground voxels a site); the clock is the game's own. `FellWork` and
  `DigWork` take the same trees and sites in the same order. `WorkLand` (also `Villager.MayWorkAt`) keeps the player's
  starting parcel and the eight round it (from `MapSession.StartPosition` and the parcel size) free of felling and
  digging. Not yet: the far tree view (`DistantTreeBuilder`) still draws claimed trees until their chunks load.
- **In the scene.** `SettlementPeople` (on the World object, beside `MapSettlements`) looks twice a second: a
  settlement that `MapSettlements.BuiltSite` says stands, within `liveRange` of the viewer, gets its `Villager`s (up
  to `mostPeople`); once the viewer is past `liveRange + leaveMargin` of the town and of every one of them (GL670) they
  are destroyed. A `Villager` reads its duty from the clock each frame, walks (no physics; `Villager.Spread` keeps it
  apart from its neighbours and out of buildings, `SettlementWalks.PushOut`, GL668; `GroundProbe.TryGround`, a short `World.Raycast` down from near its own height, keeps its
  feet on the terrain, a pit's floor included) and poses its `FigureRig`. Nothing of a villager is saved: where it is
  follows from the clock, and what it did to the terrain is in the world.
- **Figure detail.** `FigureLod` (added by `FigureRig.Build`) sets `FigureRig.Detail` from the camera's distance every
  0.4 s: `Full` to 30 m, `NoShadow` to 60 m, then `Far`, one combined mesh of the figure standing (built on first
  use) with the limbs' renderers off and the pose no longer updated. The distances are statics on `FigureLod`.
- **Carts.** `CartRuns.Plan(plan, kinds, seed)` gives each cart path its `CartRun`s; `CartRun.At(seconds)` is a
  `RunPlace` (fraction along the road, outbound or not, moving or standing, the trip's number) from the clock alone.
  `MapCarts` asks `MapRoads.TryLine(road)` for the `RoadLine` and bridge spans of roads worked out near the viewer and
  keeps a `RoadTraveller` for each run within `showRange`; `RoadCart` sets `TradeCartModel` (and a `CartHorse`) on the
  ground with `GroundProbe`, on a bridge between the deck's end heights. GL868: a `CartKind` row with `OnFoot` (the
  sherpa, on footpaths, `RoadChance` 0.5) gets a `Sherpa` instead: a `FigureRig` with a `SherpaPack` (a `StorageChest`
  with a `CargoCrate`, its collider behind the figure's) and a `SherpaTrader` (`ITrader` + `IStockedTrader`, which
  `MerchantPanel` uses to sell no more than the pack holds and to take sales out of it). `MapCarts` builds either from a
  `TravellerKit` (material, crate, prices, the run's session-long `Disposition`, a `HoldFor` callback). A held run stays
  on the road (`timed.Moving`), it no longer jumps to its town stop.
- **Boats (GL618).** A vessel class is a `VesselClass` row (the water it sails, speed, rest, the hull's measures and
  fittings, crew and crates); `BoatRuns.Plan(plan, classes, seed)` gives each `WaterRoute` its `BoatRun`s (a river boat
  on a river route, a sea trader on a sea route, and a route's `NamedVessel` in the class its row names: the *Edmund
  Fitzgerald* is an `ore-freighter`), and `BoatRun.At(seconds)` is the same `RunPlace` timetable. The plan's routes run
  through 40 m survey cells, so `WaterLanes.For(route, class, water)` finds the lane on the real `WaterMap` the first
  time a vessel of a route comes within `MapBoats.showRange`: a grid search inside a corridor round the planned line
  over cells `WaterLanes.Floats` says float that class (the sea, deep and wide enough; any river water, widened by a
  cell because streams are one cell wide), a cell by the bank costing more, then smoothed; where the water does not
  join end to end the vessel plies the longest stretch. `MapBoats` keeps a `Boat` (hull from `BoatMeshes`, hands,
  crates as real storage loaded by `CargoLoad`, which carts share) for each vessel near the viewer, at most
  `mostBoats`; far ones are only `MapBoats.PositionOf(run)`, which the world map draws as dots. GL847: every lane is
  also worked out in the background (`StartNextLane`), and `PositionOf` is where the vessel really is: the boat itself
  when in the world, else its place on its lane (timed by the route through `LaneTimetable`, since a river lane is often
  only a stretch of its route), else the planned route; the show range is measured from the same place.
- **Trade off the map (GL725).** `RoadPlanner` lays a trade road (`PlannedRoad.LeavesMap`, `ExitSide`) from the
  settlement on the roads farthest towards each land side that is neither sea nor void to the edge of the free ground,
  unless the way is too steep (`WorldPlanRules.ExitRoads`, `ExitRoadSteepShare`; a mountain-ridge edge usually gets
  none); `WaterRoutePlanner` always gives the hub an open-sea route (`OpenSeaRoutes`). `OffMap.Lay` continues a route's
  end out of the map (`OffMapPath`: where it leaves the free ground, where it passes the border, then a fade's length);
  `CartRuns.Plan`/`BoatRuns.Plan` take its length into the timetable, `MapCarts` (a second `RoadLine` past the road's
  end) and `MapBoats` (lane extended) run it, and `OffMapPresence` turns a traveller's colliders off past the free
  ground and dithers it out past the border (`_Fade` on the Low Poly shader, which every low-poly model can use).
- **Stops and docks (GL726).** `RunPlace.Rested` says how long a traveller has stood at an end; `TradeStop.At` splits
  that rest into drive in, unloading, loading and drive out (`StopPhase`), `TradeStop.CratesHeld` says which crates hold
  which load, `TradeStop.ShopFor` picks the shop that buys what a cart brings. `MapCarts` drives a standing cart along
  the lanes (`SettlementWalks.Route`) to that shop's front and back; `RoadCart.Stop`/`Boat.Stop` fill crates through
  `CrateCargo` while `Porter` walks the carter or a deckhand back and forth with a sack. Docks are `DockDesign` rows by
  settlement type, laid by `Docks.Lay` on the shore nearest the buildings, built near the viewer by `SettlementDocks`
  (added to the World by `MapBoats`; `DockMeshes`). The way down to a dock is a road of the plan (GL753): `RoadPlanner.DockRoads` plans it (`PlannedRoad.ToDock`, class from `DockDesign.Road`), `DockLandings.Land` brings its end to the real shore before `WorldRoads.Finish` refines it, `DockLandings.Prune` drops one that ends on a cliff or runs too steep (no road, no dock), and the pier starts at its end;
  `MapBoats.RunLane` runs each vessel to and from its berth (`DockLayout.Berth`, `DockBerth.Mooring`).
- **Riding, horse hire and theft from travellers (GL727-GL729).** Carts and vessels carry a `Rideable` marker; the
  player's `PlatformRider` (added by `PlayerController`, runs after everything has moved) finds the rideable collider
  under the feet and moves and turns the player by however far it moved since the last frame. `CartKind.PavedCount`
  puts two horse carts on each paved cart path, half a round apart. `HorseHire.Plan` (Core) puts one stand by the first
  edge signpost of each settlement whose type has `HorseHire` (the capital and cities; the nearest post where it has
  none); `MapHorseHire` (added at runtime by `MapRoads`) builds a `HorseHireStand` near the viewer, whose groom opens
  `HorseHirePanel`; a ride takes `HorseHire.Fare` and sets the player down through `PlayerSpawn.SetDownOver`. Theft:
  a cart's or vessel's crates carry a `CargoCrate`, which counts what leaves while `ChestPanel` has it open (the
  vehicle's own restocking through `CrateCargo` excluded) and reports on close; `MapCarts`/`MapBoats` find where the
  goods are bound (`TradeStop.GoodsBoundFor`) and `CargoTheft` lowers that shop's `Disposition` (`TradeStop.ShopTaking`,
  `Theft.PointsFor`). Map keepers' dispositions live in `MapSettlements.Dispositions` (a `DispositionBook` by
  settlement and shop, saved as one named value), so they outlast the keeper and count for a shop not yet built.
- **The tutorial's quarry (GL734).** The plan makes one settlement the stone quarry (`PlannedSettlement.IsQuarry`, one
  shop); its layout adds a `QuarryYard` (a place the size of `CompanyWork.Yard`; GL989: only `CompanyWork.Grounds`, the warehouse's plot, is a terrace, at the land's height, and the crew's pit is cut into the land beside it through `SettlementSite.HeightAt`, written in tiles by `SettlementWriter`) and a town wall round both,
  and `DispositionBook.StartOf` starts its keepers at 0. The demo's tutorial is not in any scene: `MapTutorialStarter`
  makes `MiningCorpTutorial` from a Resources prefab when MapGen loads with `GameSession.Tutorial` set, and the tutorial's
  map space (everything in `CompanyWork` and `CompanyWarehouse` coordinates) is a transform at `QuarryYard.Origin`; code
  that writes terrain in map space takes that origin. The Tutorial scene stays as the fallback for a map with no pit. The crew digs a `TerracedPit` (Core/Editing: pure geometry plus `Carve`; GL989: a 4 m floor), `TutorialTerrain.Pit` on the Tutorial map or `QuarryYard.MapPit` (rim at the land, `PitLevel` deep enough to reach stone) on MapGen, driven down a level per wedge by `WorkerCrew` (GL900).
- **The start of a new game (GL742-GL745).** `MapSession` picks the family's parcel after the plan (`MapStart.FamilyParcel`: off settlements' locked land and the roads) and stocks it (`TreeField.EnsureTrees`). `GameScenes.LoadGame` loads through `GameLoadScreen`; `LoadCurtain` and `ArrivalCutscene` carry on with the same `LoadingMessage` line. The cart drops the player just outside the parcel and `ParcelEntryQuest` leads them onto it.
- **Thieves (GL617).** A thieves' camp is a settlement whose type has a `Band` and names its `Residents` occupation:
  `SettlementLayout` houses the band, `SettlementRoster` makes them residents, and they are `Villager`s like anyone
  (plus a `Bandit`, the `IToolTarget` that makes a struck thief drop his sack and lie dazed; there is no health). Their
  duties are rows (`waylay`, `burgle`, `lurk`, with `LootTo`, `Stacks`, `Share`, `Notice`) naming works built on
  `ThiefWork` (`WaylayWork`, `BurgleWork`, `RobWork`). `ThiefHaunts` reads each camp's ambush (nearest cart path, out
  of sight of settlements), mark (nearest settlement with shops) and water route off the plan; `Robbery` moves stacks
  and coins and never makes or loses any. A work may name a far post (`IDutyWork.TryPost`): `SettlementPeople` then
  puts the band in the world when the viewer is near the post, though the camp is far and unbuilt. `ThievesCamps`
  keeps each camp's stash (a chest and a `CoinPouch` by the first hut) and the scene's side of a robbery;
  `MapCarts.HoldFor` and `MapBoats.HoldFor` stop a cart or a vessel, whose timetable slips by as long.
  `RaiderRuns` gives a camp with water of its own a boat of a `Raider` class; `PirateBoats` sails it on the `pirate`
  occupation's `prowl` shifts, boards a vessel that passes, and lands the haul in the stash.

### Clams and meteors (GL735, GL736)

Both are made at run time, no scene holds them. `ClamBedsStarter` (scene load) adds `ClamBeds` and a `ClamPanel` on the player; `ClamBeds` asks `ClamScatter` (Core, pure) for hashed cells and keeps a `Clam` on those whose spot is under water. `MeteorEvent.Find()` makes the event on first call (debug cheat); the shape is `MeteorPlan` (Core: the fall path, gouge cuts, crater, ore ball with inclusions, scattered pieces); GL869–GL871 split the Game side into `MeteorFireball` (the seen meteor), `MeteorCrashSite` (the `WorldView.ApplyBrush` edits, held until `IsSettledAround` covers `MeteorPlan.Reach`), `MeteorSizzle` and `MeteorSounds` (a `Resources/Meteor` asset); `MeteorFx` holds the run-time materials. GL808: the clam is `ClamMeshes` (Core/Meshing/Models, two half shells and a pearl); what a clam closed with the Close button still holds is kept in `ClamBeds`, and taking from it plays `ClamBubbles` (Game) and destroys it.

### Water power (GL982, DV2)

Power is plain data in Core (`Power/`, a data folder): a part is a `PowerNode` (base position, axle direction on the ground, `PowerRole` Source / Shaft / Machine, and for a source whether it runs), and `PowerNetwork.Solve` floods power from running sources to parts on neighbouring 1 m cells (along x or z, within `MaxStep` 1.5 m of height) where each reaches the other: shafts and sources along their axle, machines from any side; machines don't pass power on. It compares every pair, fine for tens of parts; a cell lookup would take over for hundreds. `IPowerSource` (the water wheel; a working animal later) and `IPoweredMachine` (the grind wheel, GL983) are the hooks. In Game (`Game/Power`), a `PowerPart` on a placed object's prefab registers with the static `PowerGrid`, which solves four times a second and at once when a part comes or goes, and tells each part's `IPoweredMachine` components when power starts or stops. Nothing is saved: placed objects are (`PlacedObjectSaving`), and the network follows from where they stand. `WaterWheel` is the source: `RiverCurrent` (Core/Generation/Water) says whether the water map has a running river cell under it and how hard the current pushes its paddles (across the axle, within 45° of square to the current), and the world's live water at its paddles must be there too. Where it may be placed is an `IPlacementRule` on its prefab, which `PlayerBuilder` asks before showing a clear preview; any placeable can carry one. `PowerSpinner` turns a part's rotor child while it has power.

The first machine is the grind wheel (GL983–GL984): `GrindWheel` (Game/Power) takes `SetPowered` from its `PowerPart` and, while powered, grinds one item every `SecondsPerItem` from its input `Inventory` to its output `Inventory`. What becomes what is data, a `GrindingTable` asset (Core/Items: rows of input item, output item, and whether the row crushes), and the step is `Grinding.GrindOne` (Core/Items, plain code with tests): a crushing row runs the boulder's `Crushing.Crush` on the item's contents and splits it into the output and crushed stone; it tries the products on a copy of the outputs first, so nothing is lost when they are full. Its slots save in `PlacedSave.Input`/`Output`, as a station's do. A new machine is another `IPoweredMachine` on a prefab with a `PowerPart` (role Machine) and, if it processes items, a table of its own.

## 7. Where the next systems plug in

Notes for upcoming chapters, so new code lands in the right layer.

| Upcoming | Where it goes | Hooks that exist already |
|---|---|---|
| **Edits and seams in the coarse terrain (rest of P7).** The coarse levels (§5, P7c) are generated, never edited, and overlap per pixel rather than stitching. | `TerrainLodBuilder` (rebuild a coarse chunk an edit reaches, from `World` data where it exists) and `ClipLod` | Big edits (a quarry) vanish once you walk away from them; downsampling the world's edited chunks into the coarse level would keep them. Transvoxel would replace the per-pixel overlap and the sink. Render distance should become metres (P16) rather than chunks. |
| **P5 caves, P12 multi-noise terrain** | new `IVolumeField` / `IHeightField` structs in `Fields/` | `LandscapeHeight` (GL26) is P12's first pass: a mask, ridged and plains noise in one height field; `ErodedLandscapeHeight` (P12a) runs `ErosionFilter` over its smooth-massif form, and its valleys start rivers (`HeightfieldGenerator.ScheduleValleys`, P12b). Growing it means more fields and editable splines in the same struct. A height field plus a 3D modifier can be one volume field that samples the column height; see "Adding a generator". |
| **P6 / S1–S6 save and load** | `Core/Saving/` (first pass, GL205), called from `Game` (`GameSessionHost`, `PlayerSaveState`, `PlacedObjectSaving`) | Done so far: named saves, one file each (`SaveSlots`, `SaveNames`), written on the main thread at Save and Exit: the header (version, mode, seed) plain, the rest gzipped; edited chunks per sample (bytes for byte storage), restored with `World.Keep` before streaming. The quests done are at the body's end (version 3, GL216), the picked and broken bushes after them (version 4, GL236); a chest's slots go in its placed object's input slots (GL249); the load list deletes saves (GL230). Still open: run-length chunks (K26) to shrink saves, writing off the main thread (S5), autosave (S4), a station's work in progress. |
| **I5 mining → inventory, PK1 mixed ore** | `Editing/` (what was removed, per material) → `Game` (inventory) | Tools already collect: `ToolStrike.Hit` adds one drop per removed sample and `PlayerToolUser.Collected` reports it (GL5), so the inventory (GL6) subscribes there. For the brush, `BrushResult` would need removed volume per material id (the brush already reads each sample's material). |
| **N1 inventory, CR crafting, T tech tree** | plain C# data models in Core (or a new `Clube.Items` / `Clube.Economy` assembly when they grow), UI in `Clube.Game` | `ItemDefinition` (O6) is the start. Keep the models free of MonoBehaviours so they're unit-testable (G3). |
| **ST1 settlement scoring, U1 mini map** | `Generation/` queries | Column heights and `OreField.NodesInCell` answer "what's here" without generating voxels. `TownSiteSearch` (GL399) is the first: it scores a grid of sites by distance to ore nodes and water, but only places nodes in the ore cells between the ground and the deepest ore (`OreField.NodesInCellUncached`, `MaxNodeDepth`): placing a node samples the terrain per try, and a whole-height survey of a 550 m square took 6 s. It runs 4 ms a frame. Several towns (ST3-ST5) would score regions the same way. |
| **PK9/PK10 falling terrain, PK11 explosives** | `Editing/` | Everything goes through the A7 edit path; the streamer rebuilds whatever it dirties in the same frame (`MaxEditsPerFrame` caps a huge blast; the rest follow next frame). |
| **PK17 building, walls and floors** | `World/BuildGrid` (Core) for the cells; placing in `Clube.Game/Building` | `PlayerBuilder` places any `PlaceableDefinition` (an item with a prefab) on a build cell, and `PlacedObject` turns it back into the item. Hard-material piles already fill build cells (`TerrainPile` with `PileShape.Block`, GL17), so blocks of terrain and placed objects share one grid. Saving placed objects joins P6/S1. |
| **NPCs, towns (7A, 7B)** | `Clube.Game` (behaviour), Core for anything simulated off screen | First pass (GL399-GL407): one town, `Game/Town/`. `TownSite` (on its own object) searches, builds with `TownBuilder` (game objects from `TownMeshes`) and levels with `GroundLeveling` once the chunks under it load (0.9 s once, in the Editor; see §8). Second pass (GL408-GL415): the town fills one locked parcel and is terrain (`TownPlan` once, then the square, pads, shafts, wall stones and stone-and-board shops written in that order; 1.5 s once); keepers walk 3D routes over it through `TownContext` (a data raycast for the ground, exact stair lines in the shafts). `Shopkeeper` is an `ITrader` (the trade screen works for it and the merchant table) and an `IClosableInteractable` (a notice while the shop is shut); it follows `ShopHours` from the `DayNightCycle` and walks `TownLayout`'s spots by the shop door; `KeeperFigure` poses a blocky body in code. Nothing about the town is saved: it follows from the seed and the clock, and its levelled ground is in the edited chunks. Raycasts against data (`World.Raycast`) work without colliders, for anything far from the player. Travellers (GL476-GL477, `Game/Travellers/`): the adventurer's camp on the nearest peak (`PeakSearch` over the generated surface, once at start; on the bounded map once `MapSession` is built, round its `StartPosition`, GL860) and the trade cart, whose position follows from `CartSchedule`, the seed and the clock; its road (`CartTrack`) is written into the terrain in 2 m `GroundLeveling` pieces as chunks load, a few ms each, so a streamed world gets the far end only when the player goes there. |

---

## 8. Local optimization targets

Self-contained jobs for a later session: each names the code, how to measure
it, and when it's done. None needs the big picture changed. Measure with
*Clube → Benchmarks → World streaming (P3)* (frames) and *World meshing (K32)*
(stages), Burst safety checks off for real numbers; record results in
`benchmarks.md`. In the built demo: `clube.exe -townbench` (the town) and `-roambench` (walking the whole map,
GL560). Rough value order. Walking on the bounded map: `clube.exe -walkbench` reports each system's time from the release
build (`FrameCost`, `PlayerLoopTimes`, `ProcessLoad`); [walking-fps-breakdown-20261118.md](walking-fps-breakdown-20261118.md)
has the breakdown and the architectural findings, ranked by expected gain.
The Windows player is IL2CPP (GL772). `clube.exe -playthrough` plays a build from the menu through a saved and reloaded game and writes `playthrough.txt` beside the exe.

Allocations (GL778): `-walkbench` prints "allocation by system" (KB a frame by `FrameCost` scope, from managed heap growth; the per-thread byte count and the Profiler recorder read 0 in the player). Never call `Mathf.Max` or `Mathf.Min` with three or more arguments in a per-frame loop: it is the `params` overload and allocates an array each call; nest two-argument calls. Walking still allocates about 55 KB a frame (3 collections a 15 s stretch); chunk data in the managed heap is what the load stretches collect for.
  Buildings (GL710, GL711): each `SettlementBuilding` carries a `BuildingDesign` row (`SettlementSiteRules.Buildings`,
  `BuildingDesign.Defaults()`: footprint, 1-3 stories, a roof-pitch range, a work yard, the settlement types and shop
  specialties it is for), picked by `BuildingDesign.Choose`; places keep the catalog's largest footprint.
  `SettlementStructures.Voxels` builds any row as square blocks; `RoofSkin` gives the samples within a voxel of the
  roof's plane their plane density, written after the blocks by `SquareVoxels.Shape`, so the roof's top is one slant
  over steps that stay square inside. A row of two or more storeys, or with `Battlements`, gets `BuildingStairs` (GL873, GL874): a square spiral of board treads round the inside of the walls (inside the turrets), from the door corner up to the top floor or the flat roof, with floors and roof cut away over it for headroom; `Voxels` asks it per interior sample. Work-yard fixtures (`YardFixture`) are Game meshes (`YardFixtureMeshes`, stood by
  `MapSettlements.FitYard`; a kind with a `YardStationPrefab` row shows the player's own station instead, GL833); `BuildingDesign.StationFor` stations a shop's yard workers at them (GL713, GL714). Streets
  wander and climbs bend (GL712), straight only where lanes join.
- *HUD and IMGUI (GL777):* the always-on HUD (hotbar, coins, skills, quest boxes, minimap) is on one uGUI canvas, `HudCanvas`, with parts built once and updated on change; a new always-on HUD part goes there, not into an `OnGUI`. Screens and short-lived notices implement `IGuiDrawer` and register with `GuiHost` in `OnEnable`/`OnDisable` (no component has its own `OnGUI`, except `MainMenu`); `GuiHost` is created before the first scene loads (creating it mid-load crashed the IL2CPP player). IMGUI draws over a canvas, so screens cover the HUD. The minimap is drawn from the world's data, not filmed (GL980): `MinimapBaseMap` reads a square round the player (`MinimapSurface` in Core/Queries, `MinimapFeatureCanvas` stamped by `IMinimapFeatureSource`s, a new kind of thing on the map is a new source) into textures now and then, sliced over frames; `Clube/Minimap` (`Assets/Resources`) sketches them every frame and brightens them after dark (GL928). The picture is north up and sees the map square's diagonal; the HUD turns it under a `RectMask2D` every frame (GL927); `Minimap.Hidden` takes it off and stops its reads (the tutorial, GL987); moving things go on `MinimapMarkerLayer` (GL981): a mover is marked with a `MinimapBlip` of a `MinimapSpriteKind` row where it is spawned (a new kind of mover is a new row), and `MinimapBlips` turns the enabled blips within reach into sketched sprites each frame; marks on it go through marks on it go through `MapWaypoint.TurnedToFacing` and `OnMinimap`. Both IMGUI and the canvas are scaled by `UiScale` (GL936; 75/100/125%, x1 by default at every resolution, GL970): `GameUi.Apply` sets `GUI.matrix`, the canvas scaler follows it, and layouts use `UiScale.Width`/`Height`, never `Screen.width`/`height`; anything that reports to `HudLayout` (the lab FPS box too) calls `GameUi.Apply` first, so every report is in UI units (GL969). Text must reach the screen at its final pixel size (GL968): the canvas makes glyphs at the font size times the scale and is pixel-perfect (the turning minimap has its own unsnapped canvas, `HudCanvas.Unsnapped`); `GUI.matrix` only stretches IMGUI glyphs, so HUD labels go through `GameUi.SharpLabel` / `OutlinedLabel`, which draw unscaled at the scaled place (plain labels inside groups and scroll views).

1. **Budget the job starts too.** `WorldStreamer.StartGenerating` / `StartMeshing`
   aren't held to the frame budget (scheduling 38 jobs with their ore lookups and
   snapshots costs 1–2 ms on a busy frame). *Measure:* `StreamingStats.Phases`
   max over a load. *Done when:* p95 streamer time ≤ the budget + 0.5 ms.
3. **Pool the pipeline's native buffers.** Each generation allocates a
   `ChunkFillOutput` and ore array, each mesh job a `ChunkMeshInput`
   (`Allocator.Persistent`). Keep a few per size and reuse them. *Measure:*
   `start generation` phase; Profiler allocations.
4. **Shared-vertex lookup without hashing.** `SharedVertices` (smooth shading)
   uses a `NativeHashMap`; Marching Cubes implementations usually keep the vertex
   index of each edge for the current and previous Z slice in arrays. *Measure:*
   `MesherSpeedBenchmark`, smooth rows. *Done when:* smooth ≈ flat cost, and
   `ChunkMeshJobTests` pass.
5. **Raycasts without allocations.** `World.Raycast` walks the chunk grid now, but
   `SurfaceRaycast.Cast` still allocates lists and a closure per call (the player casts
   every frame). Reuse buffers. *Done when:* no allocations per cast.
6. **Brush on chunk spans.** `World.ApplyBrush` goes through `IDensityField` per
   sample, each a dictionary lookup plus `ChunksContainingSample`. Precompute the
   chunks the sphere reaches and work on their local boxes; keep the soft
   brush's neighbour test seeing across borders (that's why it uses the world
   field — see `WorldTests.SoftBrush_SeesAcrossTheBorder`). *Measure:* M12's
   stroke ms at 8 voxels/m. *Done when:* ≥ 3× faster, `TerrainBrushTests` and
   `WorldTests` pass.
7. **Load what the camera sees first.** `StreamingArea` orders by distance only.
   Weight chunks in front of the camera ahead. (Skipping the job for buried rock
   is done; buried chunks that hold ore still run one, and could wait until a
   neighbour or an edit needs them.)
8. **Batch collider bakes and mesh uploads.** One `IJobParallelFor` over all mesh
   ids instead of a job per mesh; one `ApplyAndDisposeWritableMeshData` for
   several meshes. *Measure:* `colliders` and `apply` phases.
9. **Smooth normals across chunk borders.** Normals are computed per chunk, so
   smooth shading can show a faint line at borders (M2 note). Give the mesh job a
   one-sample apron from neighbours and take normals from the density gradient.
10. **Parallel rows within a chunk.** `HeightfieldFillJob` and `ColumnHeightsJob`
    are single jobs; for 64³ chunks an `IJobFor` over Z slices spreads one chunk
    over workers (matters for edits and the first chunk under the player, not
    for streaming throughput).
11. **Ore collection off the main thread.** `ChunkGenerator.CollectOres` runs
    `OreField.CollectNodes` per chunk on the main thread (cached cells, but a box
    query each time). Cache per chunk column, or collect per column once.
12. **Lab census in a job.** `MaterialCensus.Count` (ore readout, X-ray) reads every
    sample through `Chunk.GetDensity`; read the storage's bytes in a Burst job.
13. **Water flow in jobs.** Chunk water is meshed in Burst jobs since GL775 (`WaterMeshJob`, 8 chunks a batch within
    `WaterView.buildBudgetMs`, 1.5 ms, nearest first, drawn columns only). `LiveWater` (the flow) is still managed and
    runs on the main thread: a big spill steps within `flowBudgetMs` (2.5 ms; about 2 µs a sample in the
    Editor, so ~1,200 samples a step) and moves more slowly. A big spill
    keeps thousands of samples awake. Step the flow per chunk in a job. *Measure:* `WaterView` frame time while
    a lake loads and while a dug channel drains. *Done when:* `LiveWaterTests`
    pass and neither costs over 1 ms a frame.

14. **Write the town without a hitch.** `TownSite.Level` (GL400, GL408-GL414) writes the square, pads, shafts, wall stones and
    shops in one frame when the chunks under the town first load: 1.5 s in the Editor (2026-11-05). The first pass's levelling alone
    wrote about 180k samples through `World.SetDensity` in one frame when the chunks under the town first load: 0.9 s in the
    Editor (was 5.4 s before it read through `World.TryGetOwner`, compared byte-stored densities within a step and left
    ground within 12 cm of its height alone). Each write raises `DensityChanged` for the settling and the water; carving
    (`World.SetCarved`) checks eight voxels per corner. Write
    per chunk (a bulk path on `World` that raises one event per chunk), or spread the rows over frames once rebuilds
    are deferred. *Measure:* `TownSite.LevelMilliseconds`. *Done when:* under 50 ms, or no frame over 20 ms.

15. **The town's frame spikes.** After GL416 the town runs at 11.4 ms a frame settled, but about 4% of frames
    pass 16.7 ms (worst 36 ms) and the grass's full look (every renderer, each metre the focus moves) still peaks
    at 14 ms. Distant trees cost a steady 1.9 ms. *Measure:* `clube.exe -townbench` at 1440p (`townbench.txt`).
    *Done when:* the last 10 s have no frame over 20 ms.

16. **Distant trees from a GPU buffer.** `DistantTreeView.Draw` copies every visible tree's matrix into arrays
    (`Collect`, each frame the camera moves or turns) and hands them to `Graphics.RenderMeshInstanced` in batches of
    1,023 every frame: 1.3-1.9 ms of main thread, standing or walking. Keep each tile's matrices in a GPU buffer and
    draw them procedurally as the grass does (`InstanceBatches.DrawFromBuffer`), culling whole tiles.
    *Measure:* `clube.exe -roambench` (`roambench.txt`, "distant trees"). *Done when:* under 0.3 ms.

17. **Fewer chunk renderers.** *(World chunks and coarse terrain drawn by region since GL776; water and flames still a renderer each.)* Walking the demo draws 3,000-4,500 draw calls from about 4,000 renderers (1,500 world
    chunks, 300 per coarse level, water, flames); rendering takes 2.7-3.7 ms of main thread and scripts' LateUpdate
    4.5-5.8 ms (GL560). Merge neighbouring chunks' meshes into one renderer (or draw them through the GPU Resident
    Drawer, which needs the chunk shaders to support DOTS instancing). Also find the 1-1.4 s hitch about 650 m into
    the roam. *Measure:* `clube.exe -roambench`, draw calls and "cpu main". *Done when:* walking stays under 8 ms on
    the reference machine.
18. **Billboard impostors for the farthest trees** (asked in W5, not built). `DistantTreeView` already draws four
    instanced mesh levels per kind and variant (every branch to 220 m, a blob per cluster to 520 m, a few crown blobs
    to 1,100 m, one blob past it), with a screen-dither cross-fade between levels (`DistantTrees.shader`). Far grass is
    already 4-tuft clumps that give way to the lawn colour. So a sprite level would replace only the last one-blob
    level, saving a few dozen triangles per far tree. It would need octahedral impostor atlases baked per kind and
    variant (6 x 6 now, about 36 x 1-4 MB), a shader with Forward, DepthOnly and DepthNormals passes that writes the
    impostor's depth so SSAO and fog still work, and the existing dither between the mesh levels and the sprites.
    It doesn't touch the main-thread cost (item 16: matrix copies, not triangles). Worth doing only if a GPU capture
    of `-roambench` shows the far-tree vertex work matters after item 16. *Measure:* GPU frame time and triangles with
    the last level on and off. *Done when:* the GPU frame drops by at least 0.5 ms at 1440p with no visible pop.

When one of these is done, move it into `benchmarks.md` with its numbers and
delete it here.

---

## 9. Rules of thumb

- **Where does it go?** Data → `Voxels`/`World`; a pure function of data →
  an algorithm folder; anything per frame → `Streaming`; anything with a
  `GameObject` → `Rendering`; anything lab-only → `Clube.Debug`; player-facing →
  `Clube.Game`.
- **Hot paths allocate nothing per frame.** Reuse lists, pool arrays, keep native
  buffers. A collection on the Editor's heap stalls a frame for milliseconds.
- **Variants are picked once per build** (A6): a strategy object, a generic
  struct, or one switch at the top of a job.
- **Two implementations of the same thing need a test that compares them**
  (managed ↔ Burst meshing, `Pick` ↔ the kernel, generated tables ↔ the source
  tables).
- **Lab views pay nothing when hidden.**
- **Measure before and after**, with the benchmark that covers the stage, and
  write the numbers down.
