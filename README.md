# MinerBuilder

A block mining and building game. Unity **6000.7.1f1**, URP.

Open the folder in Unity Hub, open `Assets/Scenes/Game.unity`, press Play.

| Input | Action |
|---|---|
| WASD, Shift, Space | Move, sprint, jump |
| Hold left mouse | Mine |
| Right mouse | Place |
| 1-9 or scroll | Pick a hotbar slot |
| Esc | Free the mouse |

## Layout

- `Assets/Scripts/Core`: world data, terrain, meshing, collision, inventory. No scene objects, covered by `Assets/Tests`.
- `Assets/Scripts/Game`: the components in the scene (world, player, mining and placing, HUD).
- `Assets/Resources/Blocks`: one 16x16 PNG per block texture.

**Add a block:** add an id and a `Define` line in `Blocks.cs`, then add its PNG with Read/Write enabled and compression off.

## Where later features plug in

- **Breaking blocks into small voxels:** `ChunkMesher`, `VoxelPhysics.Raycast` and `VoxelPhysics.Move` are the only code that assumes a block is a full cube.
- **Chests, machines, pipes:** `Inventory` isn't tied to the player, and `VoxelWorld.BlockChanged` reports every edit.
