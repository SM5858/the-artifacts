# Campus buildings

`build_buildings.py` builds campus buildings for the hub after the student's photos (Havemeyer, Uris, Butler Library, Lewisohn,
Mathematics, Earl, Hamilton, Dodge, Pulitzer, Furnald) and the big tree before Mathematics:

    Blender -b --python tools/campus_buildings/build_buildings.py -- <out folder> <name> --fbx

It writes a preview render (`<name>.png`, framed like the photo) and `<name>.fbx`. Copy the FBX to
`game/Assets/_Project/Art/Resources/`; `CampusHub` loads it by name, maps its materials by name, and fits it to the
building's map footprint, turned the way its front faces (`CampusHub.Modelled`: south, or east for Lewisohn,
Mathematics, Earl and Furnald). Low Library is in `tools/low_library`.
