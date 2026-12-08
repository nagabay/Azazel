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
- Joints: `SkinMend` also narrows the fold at elbows, knees, wrists and ankles (the sculpts spread it over the whole limb,
  so a bent arm curved like a hose). It is a correction of what the sculpts came with, not a repaint: a proper pass in
  Blender (weights painted by hand at shoulder, elbow and knee, a twist joint in the forearm) would go further.
- Hands: every hero's closed hand crumples, because the sculpted hands are modelled half closed with the fingers partly
  grown together. Needs new hands on the models (open, fingers apart), then `SkinMend.RebuildFingers` can be switched on.
- Fitting the animations to each body (trial, Dec 8): `HumanRig.cs` describes a sculpted character to Unity as a human
  figure at run time; `Azazel > Set Up Human Animations` makes human-motion copies of both animation libraries in
  `Assets/ART/HumanAnims` (about 40 MB, not in the repo yet). Tried on the Brute in the pose test only
  (`GripTest/request.txt`: `Brute;;Jog_Fwd_Loop;0.25;;human` and `video;Brute;Walk_Loop;3`). Not used by the game yet:
  `CharacterAnimator` still plays the plain clips. Fingers are left out of the fit on purpose (see Hands).
- Result of the fitting trial (Dec 8, after the pictures were read the right way round): no gain. The heroes move the
  same fitted or not, and the cult members and townsfolk come out worse fitted (swollen hips, a crouch). Parked: the game
  keeps playing the plain clips. `HumanRig.cs`, `HumanAnimSetup.cs` and the `survey` / `video` lines of the pose test stay
  for whoever tries again. In the pose test's side-by-side pictures the LEFT figure is always the game as it is today.
- Heroes first (asked Dec 8). Tried and taken back the same day: the Brute chopping upright (`TreeChopping_Loop`) instead of
  the sword lunges; Nadav preferred the lunges. Still open, in the order they show in play: hands crumple on every grip (needs new hands on the
  models); the second hand does not hold a two-handed weapon; the Brute carries his weapon upright against his chest
  when standing; the Wrecking Maul and the Club Hammer are drawn far too big; an attack takes over the whole body, so
  a hero who strikes while moving slides; there are no sideways or backward walks in either library (only Walk, Jog,
  Sprint, Crouch forward), so those need clips from outside.
