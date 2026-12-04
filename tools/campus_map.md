# Campus ground for the hub

`game/Assets/StreamingAssets/campus_map.png` is the campus ground: our own drawing [DECIDED 2026-12-04 by the student;
until then it was made from the university's campus map (2015), which is the university's work].

    blender -b --python tools/campus_map/draw_ground.py -- game/Assets/StreamingAssets/campus_map.png

`tools/campus_map/draw_ground.py` reads no picture. It draws the streets and the blocks round the campus, the campus
paving, the lawns (`tools/campus_map/lawns.json`: rectangles in map units), the stairs as treads, and Low Plaza's
brick squares, in its own colours. Where the lawns lie was measured once, as rectangles, off the earlier picture; that
picture is no longer in the project (it stays in git history).

The picture covers map units x 300–720, y 200–860 (y down), 4.87 px per unit. `CampusHub.cs` maps these units to the
world (0.5 m per unit), lists the building footprints and stairs in the same units, and reads each ground cell's
surface from the picture's colour there (grass, paving, or Low Plaza's brick).
