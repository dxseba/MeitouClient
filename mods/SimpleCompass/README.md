# Simple Compass (port)

Port of *Simple Compass* (Workshop 3771008243, Nixxen; no licence stated in the item), from its DLL (`SimpleCompass.dll`, Ghidra decompile)
and `RE_Kenshi.json`. Nothing of the original is read at run time.

- **Heading** (**Verified**, decompile of the main-loop update): the camera's facing direction on the ground, degrees clockwise from north
  (world -Z), 90 = east (+X), in [0, 360); updated every frame. The number shown is the heading cut down to whole degrees. Meitou: the
  direction from `ModFrame.CameraEye` to `CameraTarget` (`AddFrame`).
- **Directions** (**Verified**, decompile): N below 22.5 or from 337.5, then NE, E, SE, S, SW, W, NW, each 45 degrees wide.
- **Button** (**Verified**, decompile of the title-screen set-up): one `Kenshi_Button1` button, centred, 1 % of the screen's height from the
  top. Text grey-brown (0.4, 0.38, 0.357), gold (0.506, 0.4, 0.208) while the pointer is over the compass.
- **Looks** (**Verified**, decompile of the click handler): a click steps "123(SE)" (0.05 by 0.02 of the screen, the look at start) →
  "SE" (0.025 by 0.02) → full (0.2 by 0.04) → back. The look is not kept across restarts.
- **Strip** (full look; **Verified**, decompile): a ring of 24 marks every 15 degrees, directions bracketed ("[N]-15-30-[NE]-60-..."). Between
  two marks the shown position moves evenly from the middle of one mark to the middle of the next. The centre character is drawn 1.5 times
  larger, with 48 characters on each side, in `Kenshi_StandardFont_Medium` boxes 5 pixels in from the button's top and sides (centre box 0.8
  font heights wide), and a red `^` 0.7 font heights under the centre. "123(SE)" sits on the button's second line.
- **Hiding** (**Verified**, decompile): the original hides with the HUD's toggle; the overlay hides with the interface (F7) and on the title.
- **Observed** in game (Meitou 0.26.0, new game, 1280 x 960): the strip and its button show on the HUD and turn with the camera.

## Port choices

- The side boxes get only the characters that fit (measured with the strip font); the original's boxes crop the rest.
- The centre box is 1.5 font heights tall round the same middle, so the larger letter is not shrunk to the box; whether the original crops its
  top and bottom is **Unknown**.
- Drawn on the overlay's HUD layer; the original's MyGUI layer "Window" has no overlay equivalent.

## Missing

- Nothing. No Harmony patches.
