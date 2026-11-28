# Campus buildings

`build_buildings.py` builds Havemeyer Hall, Uris Hall and Butler Library for the campus hub, after the student's photos:

    Blender -b --python tools/campus_buildings/build_buildings.py -- <out folder> <havemeyer|uris_hall|butler_library> --fbx

It writes a preview render (`<name>.png`, framed like the photo) and `<name>.fbx`. Copy the FBX to
`game/Assets/_Project/Art/Resources/`; `CampusHub` loads it by name, maps its materials by name, and fits it to the
building's map footprint (Butler Library is turned to face north, onto South Field). Low Library is in `tools/low_library`.
