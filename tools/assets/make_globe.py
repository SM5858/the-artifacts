"""The globe's picture for the mobile app: land and sea in the game's slate tones, drawn from Natural Earth's
public-domain land outlines (ne_50m_land.geojson, https://www.naturalearthdata.com). Longitude runs across the picture
from -180 to 180 and latitude up it from -90 to 90, as the app's globe expects.

usage: python3 -I make_globe.py <ne_50m_land.geojson> <out.png> [width]

Needs only the standard library. The data file is read as data and never run.
"""
import json
import struct
import sys
import zlib

SEA, LAND, GRID = (22, 30, 46), (104, 120, 144), (30, 40, 59)


def main(source, out, width=2048):
    height = width // 2
    land = [bytearray(width) for _ in range(height)]
    with open(source, encoding="utf-8") as f:
        data = json.load(f)
    for feature in data["features"]:
        geometry = feature["geometry"]
        polygons = geometry["coordinates"] if geometry["type"] == "MultiPolygon" else [geometry["coordinates"]]
        for polygon in polygons:
            fill(land, polygon, width, height)
    rows = []
    for j in range(height):
        latitude = 90 - (j + 0.5) * 180 / height
        row = bytearray([0])
        for i in range(width):
            longitude = (i + 0.5) * 360 / width - 180
            if land[j][i]:
                row += bytes(LAND)
            else:
                # A faint line every 30 degrees over the sea.
                near = min(abs((longitude + 15) % 30 - 15), abs((latitude + 15) % 30 - 15))
                row += bytes(GRID if near < 180 / height else SEA)
        rows.append(bytes(row))

    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(b"".join(rows), 9)) + chunk(b"IEND", b"")
    with open(out, "wb") as f:
        f.write(png)
    print(f"{out}: {width}x{height}, {len(png)} bytes")


def fill(land, polygon, width, height):
    """Even-odd scanline fill of one polygon (its outline and its holes) into the land rows."""
    rings = [[((x + 180) / 360 * width, (90 - y) / 180 * height) for x, y in ring] for ring in polygon]
    top = max(0, int(min(y for ring in rings for _, y in ring)))
    bottom = min(height - 1, int(max(y for ring in rings for _, y in ring)))
    for j in range(top, bottom + 1):
        y = j + 0.5
        crossings = []
        for ring in rings:
            for (x0, y0), (x1, y1) in zip(ring, ring[1:]):
                if (y0 <= y) != (y1 <= y):
                    crossings.append(x0 + (y - y0) * (x1 - x0) / (y1 - y0))
        crossings.sort()
        row = land[j]
        for a, b in zip(crossings[0::2], crossings[1::2]):
            first, last = max(0, int(a + 0.5)), min(width, int(b + 0.5))
            if last > first:
                row[first:last] = b"\x01" * (last - first)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 2048)
