# Campus map for the hub

`game/Assets/StreamingAssets/campus_map.png` is made from Columbia University's Morningside campus map (2015 PDF):

1. Render the PDF at 6000 px high: `qlmanage -t -s 6000 -o out morningsidemap_2015aug-7.pdf`.
2. Crop to map units x 300–720, y 200–860 (the PDF's points; 4.87 px each):
   `sips -c 3212 2045 --cropOffset 973 1461 full.png --out campus.png`.
3. Paint over the blue building plans (paving: campus beige inside the campus, map grey outside) and paint the green
   lawns as grass, and lay Low Plaza's square pattern in red brick: `Blender -b --python tools/campus_map/ground.py -- <folder holding map/campus.png>` writes `map/ground.png`.

`CampusHub.cs` maps these map units to the world (0.5 m per unit) and lists the building footprints in the same units.
