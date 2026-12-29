"""Bake side views from the mod's own carried equipment. Run after AirObjects.bin."""
from pathlib import Path
from struct import unpack_from

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


BAKED = Path(__file__).resolve().parent.parent / "Baked"
WIDTH, HEIGHT, AA = 384, 144, 4
# Top to bottom. Magazine y,z are the carried offsets from AirGear.cs.
FEEDS = {
    "Kite": (-.009, .101),
    "Heron": (-.008, .103),
    "Clove": (-.008, .124),
    "Kestrel": (-.009, .105),
    "Peregrine": (.001, .127),
    "Condor": (.001, .127),
}


def load_meshes():
    data = (BAKED / "AirObjects.bin").read_bytes()
    magic, count = unpack_from("<II", data)
    if magic != 0x4c4f4101:
        raise ValueError("Unexpected equipment format")
    pos = 8
    wanted = set(FEEDS) | {name + "Mag" for name in FEEDS} | {"Feed"}
    meshes = {}
    for _ in range(count):
        size = 0
        for shift in range(0, 35, 7):
            b = data[pos]
            pos += 1
            size |= (b & 127) << shift
            if b < 128:
                break
        name = data[pos:pos + size].decode("utf-8")
        pos += size
        for lod in range(3):
            nv, ni = unpack_from("<II", data, pos)
            pos += 8
            if lod == 0 and name in wanted:
                verts = np.frombuffer(data, "<f4", 8 * nv, pos).reshape(-1, 8)
                idx = np.frombuffer(data, "<u2", ni, pos + 32 * nv).reshape(-1, 3)
                # +z is muzzle-forward. Discard x for the orthographic view.
                meshes[name] = verts[:, [2, 1]][idx]
            pos += 32 * nv + 2 * ni
    if pos != len(data) or wanted != meshes.keys():
        raise ValueError(f"Equipment data mismatch: {wanted - meshes.keys()}")
    return meshes


def tern_mask(size):
    # Small HUD artwork. The projection loses the gap under the optic,
    # trigger bow and cheek rest when it is filtered to about 96 pixels.
    mask = Image.new("L", tuple(size))
    draw = ImageDraw.Draw(mask)

    def path(*points, value=255):
        draw.polygon([(round(x*AA),round(y*AA)) for x,y in points],fill=value)

    def rect(x0,y0,x1,y1,value=255):
        draw.rounded_rectangle((x0*AA,y0*AA,x1*AA,y1*AA),radius=AA,fill=value)

    # Silhouette runs muzzle left, with the grip and curved magazine
    # separated by open space even at the smallest supported scale.
    rect(43,60,112,66)
    rect(35,58,54,68)
    rect(82,57,87,68)
    rect(95,54,111,69)
    rect(101,49,107,59)
    path((110,47),(265,47),(268,77),(246,78),(240,87),(186,87),
         (181,92),(156,89),(156,78),(111,76))
    rect(113,44,261,49)
    rect(119,75,130,98)
    rect(118,77,132,82)
    path((159,85),(181,85),(179,105),(173,120),(152,114),(157,101))
    path((206,84),(225,84),(238,112),(219,117))
    rect(184,84,215,96)
    rect(187,86,204,92,0)
    rect(197,85,200,89)
    path((263,49),(281,49),(303,52),(316,55),(345,56),(346,99),
         (337,99),(318,77),(264,77))
    rect(344,52,350,101)
    rect(316,60,340,65,0)
    rect(266,50,269,76,40)
    # A short optic tube and two feet. No receiver-height turret or
    # silhouette of the lens, which is invisible in profile.
    rect(209,35,215,47)
    rect(231,35,237,47)
    rect(194,25,246,37)
    rect(191,24,201,38)
    rect(240,24,249,38)
    rect(219,21,229,27)
    rect(163,54,215,58,0)
    for x in (117,131,145):
        rect(x,54,x+9,58,0)
    return mask


def profile(name, meshes):
    y, z = FEEDS[name]
    parts = [meshes[name], meshes[name + "Mag"] + [z, y]]
    if name in ("Peregrine", "Condor"):
        parts.append(meshes["Feed"] + [.193, .148])
    xy = -np.concatenate(parts)
    lo = xy.min(axis=(0, 1))
    span = xy.max(axis=(0, 1)) - lo
    size = np.array([WIDTH, HEIGHT]) * AA
    scale = np.min((size * .88 - 6 * AA) / span)
    points = np.rint((xy - lo - span / 2) * scale + (size - 1) / 2).astype(int)
    if name == "Kite":
        mask = tern_mask(size)
    else:
        mask = Image.new("L", tuple(size))
        draw = ImageDraw.Draw(mask)
        for tri in points.reshape(-1, 6).tolist():
            draw.polygon(tri, fill=255)
    # The outline follows the weapon only. No backplate or tinted padding.
    coverage = mask.resize((WIDTH, HEIGHT), Image.Resampling.LANCZOS)
    edge = coverage.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.0))
    edge = edge.point(lambda x: round(x * .70) if x > 3 else 0)
    result = Image.new("RGBA", coverage.size, (0, 0, 0, 0))
    result.putalpha(edge)
    fill = Image.new("RGBA", coverage.size, "white")
    fill.putalpha(coverage)
    result.alpha_composite(fill)
    return result


def bake_profiles():
    meshes = load_meshes()
    atlas = Image.new("RGBA", (WIDTH, HEIGHT * len(FEEDS)))
    for row, name in enumerate(FEEDS):
        tile = profile(name, meshes)
        left, top, right, bottom = tile.getbbox()
        assert min(left, WIDTH-right, top, HEIGHT-bottom) >= 4
        print(name, tile.getbbox())
        atlas.paste(tile, (0, row * HEIGHT))
    atlas.save(BAKED / "FieldProfiles.png", optimize=True)


if __name__ == "__main__":
    bake_profiles()
