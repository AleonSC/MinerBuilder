# MinerBuilder

A block mining and building game. Unity **6000.7.1f1**, URP.

Open the folder in Unity Hub and press Play. The game starts in the main menu, whichever scene is open.

| Input | Action |
|---|---|
| WASD, Shift, Space | Move, sprint, jump |
| Space, Left Ctrl in water | Swim up, dive |
| Hold left mouse | Mine, or hit a monster |
| Right mouse | Place, open a crafting table, chest, machine or sorting pipe, or switch a pipe's end. Trade with a villager |
| 1-9 or scroll | Pick a hotbar slot |
| E or I | Inventory and crafting |
| Q | Throw one of what you hold |
| R | Choose which bits you cut or place at once |
| F | Change how blocks look |
| F3 | Show or hide your position, biome, light level, the block you look at, FPS and the seed |
| Esc | Pause and save |

## Getting started

1. Mine a few logs by hand. Blocks drop on the ground and fly to you when you get close.
2. Press E. Turn logs into planks, and 4 planks into a crafting table.
3. Place the table and right-click it. Make sticks, then a wooden pickaxe.
4. Mine 3 stone for a stone pickaxe and 8 for a furnace. Smelt iron ore into ingots for iron tools.
5. Mine coal ore for coal, and make torches from coal and sticks before you go into a cave.
6. Look for the village. There is almost always one 60 to 135 blocks from where you start.

## Regions

A new world is made of large regions, each about 380 blocks across. You start in a meadow, and the other four are around it.

| Region | Land | On it |
|---|---|---|
| Meadow | Overhanging cliffs and stone arches over low hills, lakes | Daisies, lavender, wide oaks |
| Blossom valley | Tall rock pillars with trees on top, a winding river | Pink trees, fallen petals |
| Autumn forest | A plateau split by deep gorges, with rivers in them and natural bridges across | Golden grass, orange and red trees |
| Peaks | Sharp mountains up to 90 blocks high, lakes between them | Snow, pines |
| Canyon | Layered walls in two steps, arches, a river with green banks | Red, orange and pale rock, sand. No trees |

Leaves and petals drift down from trees, most of them from pink, orange and red ones. They are only there to look at and are gone after a few seconds on the ground.

Worlds from before regions or water keep their old terrain. Make a new world to see them.

## Villages

Almost every region has one village, in its own style.

| Region | Village |
|---|---|
| Meadow | Thatched cottages around a well, with fields |
| Blossom valley | Houses on stilts along the river, with a red bridge. Only where the river leaves room |
| Autumn forest | Steep wooden lodges around a campfire, a saw mill, a lookout |
| Peaks | Stone halls with snow on the roofs |
| Canyon | Flat clay houses with cloth in the doors, market stalls |

Who lives there is the same for a whole village: people, gnomes, or the animals of the region. Each village has 8: a trader, a farmer, a smith, a miner, an elder and three others. They walk between their work, the square and the houses.

- **Trade:** right-click someone. What they want is on the left, what you get on the right. Each job offers other things, and some are only found in one region. Nobody wants money.
- Whatever runs out is back after at most 15 minutes of playing.
- Cloth comes only from trades and from village buildings.
- Villagers can't be hurt. Houses are made of normal blocks, so you can take them apart, and their chests are yours to open.

Only new worlds have villages.

## Tall grass

Tall grass stands in patches on every kind of grass block, golden on golden grass and tilled soil. A new world starts with some in each of its five stages.

- **It grows:** each plant gets taller every 3 to 7 minutes. The patches get wider over the first 90 minutes of play, and some ground always stays open.
- It also grows where you aren't, but only while you play.
- It needs the open sky above it. Leaves are fine, a roof isn't.
- **Cut it:** one click, with anything. It drops nothing and comes back later. Turn the ground into something other than grass to keep it away.
- You walk through it, and blocks and bits can be placed right into it. Water washes it away.

Older worlds start without any, and it comes up as you play.

## Underground

| What | Where |
|---|---|
| Caves | Everywhere below the ground. Some open at the surface or in the side of a cliff |
| Ravines | Long, narrow cracks, about 30 to 60 blocks deep. Some are open to the sky, usually with one within 250 blocks of the start. Others are hidden far below, some with lava along the bottom |
| Mineshafts | Look for a pitched plank roof on four posts. Braced timber holds up the passages, except where it fell down. Stairs lead down to a maze of passages and halls on several floors, up to 200 blocks across. There is almost always an entrance within 220 blocks of the start |
| Deep mines | Far below the others, without stairs. Dig down, or follow a cave that runs into one. There is always one within 200 blocks of the start, at least 40 blocks down |
| Chests | In some of the mines' dead ends, with coal, iron ingots, planks and now and then an iron tool. Deep mines have more |
| Lava | In lakes, more than 25 blocks below the lowest ground, and in every cave near bedrock |

- Mines can run right through a ravine, on plank bridges from wall to wall.
- It is pitch dark down there, and monsters live in the dark. Bring torches.
- Lava burns anything you drop in it. It hurts you and slows you down. Hold Space to get out.
- Dig next to lava and it runs in and down. Where it meets water they turn to stone.

Only new worlds have these. Older ones keep the ground they started with: those from before deep mines have smaller mines, those from before ravines have none, and those from before chiselled supports have mines held up by whole logs and planks.

## Light

Every open block has a light level from 0 to 15, which goes down by 1 with each block away from the light. It works in all worlds, also older ones.

| Light | Level |
|---|---|
| Daylight | 15 under the open sky. It spreads into caves from there |
| Lava, lantern | 15 |
| Torch | 14 |

- Torches stand on the ground or hang on a wall. They fall down when that goes away, and you can walk through them.
- Blocks stop light. Leaves and water only dim it, and glass lets all of it through.
- It is always day for now.

## Monsters

Monsters appear out of sight wherever it is dark enough for them, 12 to 40 blocks away from you.

| Monster | Light level | Health | Hits for | |
|---|---|---|---|---|
| Crawler | 7 or less | 8 | 2 | Quick, often in groups |
| Ghoul | 4 or less | 16 | 3 | Keeps coming, a bit slower than you walk |
| Brute | 2 or less, and only far below | 30 | 6 | Slow |

- **Keep them away:** light up a place with torches. Ones that are already there don't mind.
- **Fight:** left-click them. Axes hit hardest, then pickaxes, then shovels, and better materials hit harder. Each hit uses up the tool a little.
- **Run:** they find their way around walls, but lose you after a few seconds out of sight. Daylight burns them.
- They drop nothing and aren't saved.

## Health

The red bar above the hotbar is your health, 20 points. Monsters and lava take it away. It comes back by itself after 8 seconds without getting hurt.

If you die you wake up where the world began, with everything you carried. Falling and staying under water don't hurt.

## Water

- Hold Space to float. Hold it against the shore to climb out.
- Water flows. Dig into a lake and it pours out, falls, and spreads until everything it reaches is level, also through tunnels and up shafts.
- None is made from nothing: whatever runs out is missing from where it came from. A pond can run dry, a big lake hardly drops.
- It stops at the edge of the hole. To drain a lake, dig as deep as its bottom.
- Blocks and bits can be placed in water, which rises to make room. Drops float.
- Flowing water washes torches and tall grass away. Puddles too thin to run on dry up.

Lakes that were dug open before water could flow start to run out when you come near.

## Animals

| Animal | Lives on |
|---|---|
| Rabbit | Green and golden grass |
| Sheep | Green grass |
| Cow | Green grass |
| Deer | Golden grass, fallen petals |
| Fox | Golden grass, snow |
| Squirrel | Golden grass, fallen petals |
| Goat | Snow |
| Lizard | Canyon rock |
| Duck | On the water |
| Fish | Under water |
| Butterfly | Flowers, fallen petals |
| Songbird | Green grass, fallen petals, green and pink treetops |
| Crow | Golden grass, autumn and pine treetops |
| Eagle | In the sky above snow and canyon rock |

Songbirds and crows fly from place to place, land on the ground and in trees, and take off when you get close. Eagles never land.

The others wander about, and most run away when you get close. Animals can't be hurt and drop nothing. They aren't saved: new ones appear out of sight as you explore, and those far behind you disappear. Worlds from before have them too.

## Inventory and crafting

You have 9 hotbar slots and 27 more behind E. Drops stay on the ground until someone picks them up, also after you quit.

| In the inventory | Action |
|---|---|
| Left click | Pick up, put down or swap a pile |
| Right click | Take half, or put down one. Hold it to leave one in every slot you pass |
| Shift + left click | Send a pile to the other side |
| Click outside | Throw what is on the pointer |

Click a recipe on the right to lay it out, then click the result. Shift + click the result to make as many as you can. Faded recipes are missing something. Point at one to see what it needs.

| Recipe | Needs | Crafting table |
|---|---|---|
| 4 planks | 1 log | No |
| 4 sticks | 2 planks | No |
| Crafting table | 4 planks | No |
| Pickaxe or axe | 3 planks, stone or iron ingots and 2 sticks | Yes |
| Shovel | 1 plank, stone or iron ingot and 2 sticks | Yes |
| Chisel | 1 stone or iron ingot and 1 stick | No |
| Iron (the block) | 9 iron ingots | Yes |
| 9 iron ingots | 1 iron | No |
| Chest | 8 planks | Yes |
| Furnace | 8 stone | Yes |
| 8 pipes | 2 stone | No |
| 4 sorting pipes | 4 pipes and 1 iron ingot | Yes |
| Crusher | 4 iron ingots and 1 stone | Yes |
| 1 coal | 1 coal ore | No |
| 4 torches | 1 coal and 1 stick | No |
| 16 glass panes | 6 glass | Yes |
| Lantern | 2 glass and 1 torch | Yes |
| 4 cobblestone | 4 stone | No |
| 4 plaster | 2 sand and 2 dirt | No |
| 4 thatch | 4 leaves | No |
| 4 slate tiles | 2 stone and 2 cobblestone | No |
| 6 shingles | 3 planks | Yes |
| 8 dark planks | 8 planks and 1 coal | Yes |

Ingots and coal can't be placed. Glass is smelted from sand. Panes are thin and join up with walls, glass and other panes beside them.

## Tools

| Tool | Best for |
|---|---|
| Pickaxe | Stone, rock, ores, machines, pipes |
| Axe | Wood, leaves, chests |
| Shovel | Dirt, grass, sand, snow |
| Chisel | Cutting bits. Stone lasts 512 uses, iron 2,048 and cuts faster. A cut takes one use for each block it reaches |

| Material | Speed | Uses |
|---|---|---|
| Wood | 3x | 64 |
| Stone | 5x | 128 |
| Iron | 8x | 256 |

Stone, canyon rock and coal ore drop nothing without a pickaxe. Coal ore drops coal. Iron ore needs a stone pickaxe or better. The bar under a tool shows how much is left of it.

## Chiselled blocks

Every block is made of 16x16x16 voxels, called bits, one per texture pixel. There are two ways to make a chiselled block:

- **Cut one:** hold a chisel and left-click any normal block. The bits go into your inventory.
- **Build one:** hold bits and right-click anywhere. They don't need a chisel or a block that is already cut.

Press R while holding a chisel or bits to choose a mode. The outline shows what it will cut or fill.

| Mode | Cuts or fills |
|---|---|
| Cube | A cube around the crosshair |
| Aligned Cube | A cube on a fixed grid. 16 is a whole block: 4,096 bits |
| Line | Straight on to the block's edge |
| Plane | A full layer of the block |
| Connected Plane | The part of a layer that is joined up and one material, or open space |
| Extrude | The open surface you point at: pushed in by a chisel, built out by bits |
| Sphere | A round hole or a dome |
| Drawn Box, Line, Wall | Hold the button, drag and let go. Up to 4 blocks long. The other button cancels |
| Replace | Hold bits and click to swap them for one material in the block |

- Mining a chiselled block drops its bits.
- Drags can go up into the open air.
- Chests, machines, pipes, crafting tables, glass and bedrock can't be chiselled.
- You walk up anything half a block high or lower without jumping.

## Chests

Place a chest and right-click it to open it. It has 27 slots.

- Shift + click a pile to move it to the other side.
- Hold Shift to place a block against a chest, a machine, a sorting pipe or a pipe's end instead of using it.
- Mining a chest spills everything in it on the ground.

## Pipes

Pipes join up with every pipe and chest next to them.

1. Lay pipes from one chest to another.
2. Right-click the pipe's end at the first chest. It turns into a big coloured ring and starts taking items out.

- Each ring takes out two blocks a second, and items go to the nearest chest with room.
- Nothing is taken out unless there is room for it somewhere on the line.
- If a chest disappears while items are on their way to it, they look for another one or wait in the pipe.
- Mining a pipe drops what was in it.

### Sorting pipes

Right-click the box in the middle of one to choose up to 9 kinds of items. Only those can go in. Click items in your inventory to add them. They stay where they are. With an empty list it works like a normal pipe.

- **Sort into chests:** put a sorting pipe on the branch to each chest. Listed items go there first, even if another chest is nearer.
- **Leftovers:** a chest on the line without a sorting pipe gets everything else. It also gets listed items when their own chest is full.
- **Take only some items out:** put a sorting pipe right at the chest and switch its end to take items out.

## Machines

| Machine | Turns |
|---|---|
| Furnace | Iron ore or crushed iron into iron ingots, dirt into brick, sand into glass |
| Crusher | Iron ore into 2 crushed iron, stone into sand |

Both burn coal, logs, planks and sticks. Coal lasts the longest, four times as long as a log. Right-click a machine to open it.

- Pipes bring a machine only what it can use and take only what it has made. Fuel goes to the fuel slot by itself.
- Use separate pipe lines for what goes in and what comes out.
- Crush iron ore first and then smelt it to get twice the iron.
- Pipes stop at 16 blocks in a slot, so the next machine on the line gets some too.
- Mining a machine drops what was in it. Fuel that is already burning is lost.

## Block looks

Aim at a block and press F. Pick a look, then use it on just that block (or every voxel of that kind in it), every block of that kind, the ones you place next, or the whole world. **Draw my own from this** opens a pixel editor.

Your looks are saved as PNGs in `Looks/<block name>` inside Unity's [persistent data folder](https://docs.unity3d.com/ScriptReference/Application-persistentDataPath.html). You can also put your own there: 48x16 (top, side, bottom from left to right) or 16x16 for every face. Tall grass only uses the side, and its see-through pixels stay empty. To delete a look, delete its file. Changes there show up the next time you press Play.

## Sounds

Steps, mining and placing sound like the material: stone, wood, soil, sand, leaves or metal. Machines can be heard from up to 24 blocks away. Water splashes when you or anything you throw falls in, and when you swim, wade or climb out. There is wind and birdsong outside, and dripping deep underground. Lava bubbles, and hisses when it burns something. Monsters growl when they see you.

The volume slider is in the main menu and the pause menu.

## Fog

The **Fog distance** slider in the pause menu sets how far you can see, from 32 to 248 blocks. It starts at 136. Land is loaded as far as the fog reaches, so a shorter distance runs faster and a longer one needs a faster computer. After you raise it, the new land takes a few seconds to appear.

## Shadows

**Shadows** in the pause menu sets how good the sun's shadows look. It starts at High. Lower it if the game runs slowly.

| Shadows | Up to | Detail |
|---|---|---|
| High | 70 blocks away | Sharpest close by |
| Medium | 50 blocks | A bit softer |
| Low | 30 blocks | Coarser |
| Off | | Outside there are none. Caves stay dark |

## Head bob

The view and what you hold bob as you walk, a bit more when you sprint. Turn it off with **Head bob** in the pause menu.

## Worlds

Click Play in the main menu to open, make or delete a world. To switch worlds while playing, press Esc and choose **Save and quit to main menu**.

The world saves itself every 15 seconds, when you pause and when you quit. Everything stands still while the game is paused.

Each world is a folder in `Worlds`, next to `Looks`. Copy it to back it up or rename it to rename the world. Do that while the game is closed.

Saves refer to blocks and looks by name. If you rename a block in `Blocks.cs`, saved blocks with the old name load as air.

Worlds are 384 blocks tall: at least 120 blocks of ground down to bedrock, and at least 130 to build up, even on a mountain. Worlds from when the limit was 64 get the extra depth and height the first time you open them, with everything you built still in place.

## Layout

- `Assets/Scripts/Core`: world data, terrain, meshing, collision, inventory, crafting, drops. No scene objects, covered by `Assets/Tests`.
- `Assets/Scripts/Game`: the components in the scene (world, player, mining and placing, breaking effects, screens).
- `Assets/Shaders`: `Block.shader` draws everything in the world with its light levels.
- `Assets/Resources/Blocks`: one folder per built-in style, each with one 16x16 PNG per block texture.
- `Assets/Resources/Items`: one 16x16 PNG per item that isn't a block, and `hand.png` for the player's arm.
- `Assets/Resources/Animals`, `Monsters` and `Villagers`: one 64x64 PNG for each look of an animal, a monster or a villager.
- `Assets/Resources/Sounds`: every sound as a WAV file.

**Change the land:** each region in `Landscape.cs` has its low ground in `BaseHeight`, its water in `AddWater`, its cliffs in `AddCliffs`, `Inside` and `IsRock`, its surface in `FillColumn` and its trees in `TreeChance` and `PlaceTree`. Saves hold only changed chunks, so once people have worlds they care about, add a new generator and raise `LandGenerator.Latest` instead. Worlds from before regions keep the one in `TerrainGenerator.cs` that way, and those from before caves, deep mines or ravines get `Landscape` without them.

Land is generated on other threads by `LandWorkers.cs`, each with its own generator. So a generator may only use its own fields and the chunk it is given, and nothing from Unity that needs the main thread.

Land far behind the player is taken out of memory by `VoxelWorld.Forget` and made again, or read from the save, when it is needed. So whatever changes a chunk has to mark it with `MarkUnsaved`, or the change is lost. Chunks with pipes or running machines stay, because those go on while the player is away. Never look at far places every frame, or they are made again each time.

**Change what is underground:** how wide tunnels are and how common lava lakes are is at the top of `Caves.cs` and in its `FindLakes`. How common, long and wide ravines are is at the top of `Ravines.cs`, how deep in its `LayOut`, and `Landscape.SplitAt` decides where they may be open. `Mineshafts.cs` has the size of the mines at its top, their passages in `Sprawl` and `TryAdd` and what is in the chests in `AddChest`. `MineSupports.cs` has the shapes of the wood that holds them up, in voxels. `Landscape.CaveRoof` decides where caves may reach the surface. All of this changes existing worlds too, wherever nobody has built or mined.

**Change the villages:** each style has its own file, such as `MeadowVillage.cs`. `Plan` says where houses and paths go, and `Build` puts them up with the tools in `VillageKit.cs`, which can also carve single bits. What they share is in `Village.cs`, and `Villages.cs` picks the places. A building needs an `AddSpot` in it or in front of it for villagers to go there. This changes existing worlds too, wherever nobody has built or mined.

**Change a trade:** the lists are in `Trade.cs`, one for each job and one for each region. At most 6 fit on the screen. How long it takes to get more is at the top of `Market.cs`.

**Change a villager:** looks are in `VillagerKind.cs`, which works like `AnimalKind.cs`. Who lives in a village and how they spend their day is in `Villagers.cs`.

**Change a sound:** replace its file. Files that only differ in the number at the end are variations, and the game picks one at random. Add another number for more variety.

**Add a block:** add an id and a `Define` line in `Blocks.cs`, then add its PNG to every style folder with Read/Write enabled and compression off. Its bits are added by themselves. It sounds like the tool that mines it, unless you pass `sound:`.

**Change how water flows:** how fast it falls and spreads, when it stops and when puddles dry up is at the top of `Water.cs`. Each block of water holds an amount up to `Water.Full`.

**Change how tall grass grows:** how big its patches are, how fast they spread and how long a stage takes is at the top of `GrassPatches.cs`, and what it grows on is in its `PlantOn`. Everything follows from the seed and the age of the world, so land that only grew isn't saved. Other patch sizes move the grass in existing worlds too.

**Add a block that holds items:** also pass `slots:` in its `Define` line. Opening, saving, mining and pipes then work like with a chest.

**Add an item:** add an id and a `DefineItem` line (or `DefineTools` for a new tool material) in `Blocks.cs`, then add its PNG to `Items`. See-through pixels stay empty.

**Add a biome:** define it in `Biome.cs` with its name, ground height, top blocks and trees, and add it to `Biome.All`. `BiomeMap` gives each one areas about 192 blocks wide and blends the ground between them. Right now there is one, Wooded Hills. Stone and ores are the same in every biome.

Biomes only show up in worlds made by `TerrainGenerator`. New worlds get the regions of `Landscape` instead, until `LandGenerator.Latest` is set to `Biomes`. Then only new worlds get a new biome. Existing ones keep the biomes they started with. Changing, renaming or removing a biome does change the worlds that have it, everywhere the player hasn't built or mined.

**Add an animal:** define it in `AnimalKind.cs` with where it lives, how it moves and the boxes it is made of, and add it to `AnimalKind.All`. Then add its PNGs to `Animals`, with the same import settings as the others. `AnimalPart.Picture` says where each box has its faces on them. How many there are around the player is `Most`, for each kind and in `Animals.cs` for all together.

**Add a monster:** define it in `MonsterKind.cs`, which works like `AnimalKind.cs` and also says how dark it has to be, and add it to `MonsterKind.All`. Then add its PNG to `Monsters`. How many there are at once and how they fight is at the top of `Monsters.cs`.

**Add a light:** pass `glow:` with its level in its `Define` line in `Blocks.cs`.

**Add a recipe:** add a line to `Recipe.All`. It shows up in the recipe book by itself.

**Add something a machine makes:** add a line to `Process.All`.

**Add a machine:** pass `isMachine: true` in its `Define` line, then add its lines to `Process.All`. Add a `name_loop.wav` to `Sounds` for the noise it makes while it runs.

**Add a fuel:** pass `burns:` with the seconds it lasts in its `Define` line.

**Add a built-in style:** add its name to `BlockLooks.Styles` and a folder with the same file names.

## Where later features plug in

- **Power or bigger machines:** `VoxelWorld.Tick` runs everything that works by itself, and `Machine.Burn` is where fuel is used.
- **Night:** daylight is its own kind of light in `Lighting.cs`. Dimming it in `Lighting.At` and in `Block.shader` brings monsters to the surface.
- **Falls, drowning, food:** `Health.Take` in `PlayerController` hurts the player, and `PlayerController.Landed` has the speed of a fall.
- **Loot:** `Monsters.Died` says where a monster died, and `VoxelWorld.Drops.Add` puts something on the ground.
- **Hunting:** `Animals` in `Animals.cs` has every animal with its `Box` to aim at.
