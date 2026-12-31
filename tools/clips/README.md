# Battle clips

The game's battle clips are short videos, about three seconds each, that we draw ourselves. This folder holds everything needed to make them again. The videos are not in the repository.

| File | What it is |
|---|---|
| `render.html` | Draws a clip on the graphics card: the vehicles, the ground, fire, smoke and dust. Written for WebGPU, without other libraries. |
| `clips.txt` | The list of all clips, with the settings of each. |
| `clips.py` | Runs `render.html` in a hidden browser and turns its frames into videos. Also makes test pictures, checks finished clips and joins them for a review. |

## What you need

- A graphics card that supports WebGPU, and Microsoft Edge or Google Chrome. If the browser is not found, set `CLIP_BROWSER` to its full path.
- [ffmpeg](https://ffmpeg.org/) on the `PATH`
- Python 3.12, with the packages in `requirements.txt`: `pip install -r requirements.txt`

It was made and tested on Windows with Edge. Other systems should work but have not been tried.

## Making clips

Run these in this folder. Names may contain `*`.

```bash
python clips.py make                      # every clip that is not in out/ yet
python clips.py make "m1a1-side-*"        # only some
python clips.py make --again t80-side-moves-0
python clips.py check                     # looks for missing, frozen, dark or broken clips
python clips.py stills "t62-side-*" --frames 5,30,60    # quick test pictures, out/stills.jpg
python clips.py review "m1a1-*"           # one video with captions, out/review.mp4
```

A clip takes 40 to 100 seconds, so the whole list (more than 4,000 clips) takes many nights. If `make` is stopped, run it again: it goes on with the clips that are missing. A clip is not the same to the last pixel each time, because the smoke and fire are simulated.

## Names and settings

A name says what the clip shows: `m1a1-side-tow-missed-0` is an M1A1 seen from the side, missed by a TOW missile. A name without a weapon means a cannon. The last number is the damage before the clip starts: 0 none, 1 damaged, 2 badly damaged.

A line in `clips.txt` is `name|settings|frames|shot frame`. The clips have 30 frames a second. The shot frame is 18, or 500 if nothing is fired. The settings go to `render.html`:

| Setting | Values |
|---|---|
| `u` | vehicle: `m1`, `t80`, `m60`, `t62`, `m247`, `zsu`, `jeep` (M151), `brdm` (BRDM-2), `trkb`, `trkr` (supply trucks). Still pictures only so far: `infb`, `infr` (infantry), `comb`, `comr` (commandos); `b` is blue, `r` is red |
| `m` | what happens: `fire`, `miss`, `hit`, `kill`, `move`, `adjust`, `hide`, `turn`, `smoke`, `look` |
| `v` | `front` for the front view; without it, the side view |
| `w` | weapon: `mg`, `tow`, `hf` (Hellfire), `rpg`, `bomb`; without it, the cannon |
| `d` | damage before the clip starts: `1` or `2` |
| `mv` | `1` if the vehicle is driving when it is shot at |
| `star` | `0` to leave out the star; without it, every unit shows a blue or red star |
| `few` | `0` to leave out the extra trees and low brush nearby on the plains, as in the clips made before 2026-12-31 |
| `ter` | `hill` to hide behind a hill; without it, behind brush |

## Rules the clips follow

- A side view is for a unit that is caught off guard, a front view for two units that attack each other.
- In a side view the weapon comes from the camera's side and hits the side of the vehicle.
- A destroyed vehicle loses its turret, if it has one. A bomb leaves only pieces: no hull and no turret. No people are shown in a wreck.
- The M151 and the BRDM-2 fire missiles, the trucks a machine gun. Vehicles with wheels turn in three moves instead of on the spot.
- Damage stays until the unit is repaired, so there are clips of damaged vehicles. A crater stays only within its own clip.
- Bombs come in at about 50 degrees.
- Only the M1A1 and the T-80 have smoke. The charges go up from the turret, burst, and the smoke comes down around the tank.
- Look is seen from above the gun: over the cannon on tanks and flak, over the machine gun on trucks, over the windshield of the M151 and out of the front windows of the BRDM-2. Only the view turns: 45 degrees one way, 45 degrees past the centre the other way, and back. The gun and the turret stay still.
- Every clip exists in eight scenes: plains, forest, desert, mountains, shoal, bridge, city and airport. Except on the plains, the name starts with the scene: `forest-`, `desert-` and so on. The same plants and rocks stand in every clip; the way and the tracks of the vehicle are kept free.
- Hide is behind brush on the plains, in the forest and off the end of the bridge, behind a dune in the desert, boulders in the mountains, rocks and reeds in the shoal, in an alley in the city and in a hangar at the airport.
- A miss throws up what the ground is made of: earth, sand, grey rock, water or concrete. In the shoal there is no crater, and a moving vehicle makes waves and a wake.
- `ter=landfactory` and `ter=airfactory` are the factories. The air factory builds F-16s for blue and MiG-29s for red; it belongs to the side of the vehicle unless `own=red` or `own=blue` says otherwise. `wl=` sets the depth of the shoal in metres (0.3 when left out).
- On the bridge a miss blows a hole through the deck and the girder at its edge. A hit on the vehicle only dents the rail and marks the steel.
