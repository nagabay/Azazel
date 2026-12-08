# Azazel: Lord of Evil — backlog

Things that were asked for and are not done yet. Whoever picks one up: delete it from here when it is in the game.

## Art

- **The Veteran: a little less muscular** (asked Dec 8, 2026). His sculpted model (`Assets/ART/Heroes/Veteran.fbx` +
  `Veteran_tex.png`) is too bulky for a retired Marine in his fifties: slimmer upper arms, shoulders and chest, same
  height, same clothes, same face. This needs the model itself remade (Higgsfield image-to-3D, then the same Blender
  pass the other heroes went through: rest pose matching the Doctor's, the shared skeleton with finger joints, gear
  cut into parts for `GearParts.cs`). Not done on Dec 8 because the Higgsfield account connected to Claude had 7 credits
  left. Do it as soon as there are credits; nothing in the code has to change if the file names and the skeleton stay the same.

## Gameplay

- Weapons made for another hero work with a flat penalty (40% less damage, 20% slower; `Item.MisfitDamage` /
  `Item.MisfitSpeed`) and are held the way the hero holds his own weapon. Later: a clumsy animation of their own.
- The shopkeepers' side jobs (`GameBootstrap.Jobs.cs`) are the same three on every stage (medicine case, field test,
  bring them home). Later: a job written for each region.
- A job that was taken but not finished starts over when a save is loaded (finished jobs are remembered).
- Sneaking has no crouched walk of its own yet: the hero walks at half speed with the ordinary walk.

## Characters: look and movement

- The skin of the sculpted characters is mended on import (`Assets/Scripts/Editor/SkinMend.cs`): points in the same place
  follow the same joints, and stray points are blended with their neighbours. A few small holes are left where a model
  has no surface at all (the Brute's shirt near the collar): those need the model itself patched in Blender.
- `StageTest/skindiag.txt` (one model path per line) writes a report of a model's skin to `StageTest/skindiag_out.txt`.
